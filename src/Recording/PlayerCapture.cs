using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>One player of the hole and what was last saved of them, so that only changes are saved.</summary>
    internal sealed class SeenPlayer
    {
        /// <summary>No value the game has, so whatever comes first is saved.</summary>
        internal const int Nothing = int.MinValue;

        internal readonly PlayerInfo Player;
        internal readonly Transform Place;
        internal readonly ulong Guid;
        internal readonly int Id;
        internal readonly bool Me;

        /// <summary>The last round that found them in the match.</summary>
        internal int Round;
        internal SampleGate Gate;
        internal int Carrier;
        internal int Look = Nothing, RightHand = Nothing, LeftHand = Nothing;
        internal int TeamSaved = Nothing, Strokes = Nothing, Score = Nothing, Resolution = Nothing;

        // For the record.
        internal int Team;
        internal bool Host, Spectator, Played;
        internal Outfit Outfit;
        /// <summary>The last one saved. The writing thread has it too, so it isn't changed.</summary>
        internal PlayerRecord Record;

        internal readonly SeenAnimation Animation = new SeenAnimation();

        internal SeenPlayer(PlayerInfo player, ulong guid, int id)
        {
            Player = player;
            Place = player.transform;
            Guid = guid;
            Id = id;
            Me = player.isLocalPlayer;
        }
    }

    /// <summary>
    /// Records who is in the match, where they are and what shows on them, their scores and their outfits. How their
    /// bodies move is <see cref="AnimationCapture"/>'s.
    /// </summary>
    internal sealed class PlayerCapture
    {
        /// <summary>How often each player's outfit is looked at.</summary>
        private const int OutfitTicks = 5 * Ticks.PerSecond;

        private readonly Recorder _to;
        private readonly List<SeenPlayer> _all = new List<SeenPlayer>();
        private readonly Dictionary<ulong, SeenPlayer> _byGuid = new Dictionary<ulong, SeenPlayer>();
        private int _round, _nextOutfit, _outfitDue, _resultDue;

        internal PlayerCapture(Recorder to) => _to = to;

        /// <summary>Who is in the hole now.</summary>
        internal List<SeenPlayer> All => _all;

        /// <summary>
        /// Your place, or how your team did, once the hole has ended. Empty before that and when you only watched.
        /// </summary>
        internal string Result { get; private set; } = "";

        internal void NewHole()
        {
            _all.Clear();
            _byGuid.Clear();
            _outfitDue = _resultDue = 0;
            Result = "";
        }

        /// <summary>A recorded player's id, or 0.</summary>
        internal int IdOf(PlayerInfo player) =>
            player != null && _byGuid.TryGetValue(player.PlayerId.Guid, out SeenPlayer seen) && ReferenceEquals(seen.Player, player) ? seen.Id : 0;

        /// <summary>Who came and left, where everyone is, and what shows on them.</summary>
        internal void Follow()
        {
            if (_to.PlayerTick)
                Meet();
            foreach (SeenPlayer seen in _all)
            {
                // Destroyed since the last tick; the next one says that they left.
                if (seen.Player == null)
                    continue;
                SavePlace(seen);
                if (_to.PlayerTick)
                    SaveLook(seen);
            }
        }

        private void Meet()
        {
            _round++;
            Meet(GameManager.LocalPlayerInfo);
            List<PlayerInfo> others = GameManager.RemotePlayers;
            for (int i = 0; i < others?.Count; i++)
                Meet(others[i]);
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                SeenPlayer seen = _all[i];
                if (seen.Round == _round)
                    continue;
                _all.RemoveAt(i);
                if (_byGuid.TryGetValue(seen.Guid, out SeenPlayer current) && current == seen)
                    _byGuid.Remove(seen.Guid);
                _to.Left(seen.Id);
            }
        }

        private void Meet(PlayerInfo player)
        {
            if (player == null)
                return;
            // 0 until the game has filled it in.
            ulong guid = player.PlayerId.Guid;
            if (guid == 0)
                return;
            if (!_byGuid.TryGetValue(guid, out SeenPlayer seen))
            {
                seen = new SeenPlayer(player, guid, _to.IdOf(player, EntityKind.Player, "Player", 0));
                _all.Add(seen);
                _byGuid.Add(guid, seen);
                _to.Met(guid, player.PlayerId.PlayerName, false);
            }
            // Someone who reconnects can be here twice for a moment. The new one waits until the old one is gone.
            if (ReferenceEquals(seen.Player, player))
                seen.Round = _round;
        }

        private void SavePlace(SeenPlayer seen)
        {
            seen.Place.GetPositionAndRotation(out Vector3 p, out Quaternion r);
            int carrier = 0;
            GolfCartSeat seat = seen.Player.ActiveGolfCartSeat;
            if (seat.IsValid())
            {
                // What the game puts a rider on, so it is what a cart's own place has to be saved from.
                Transform cart = seat.golfCart.AsEntity.PredictedRigidbody.GetFirstVisualsContainer();
                carrier = _to.EntityOf(cart);
                if (carrier != 0)
                {
                    cart.GetPositionAndRotation(out Vector3 cartP, out Quaternion cartR);
                    Quaternion back = Rotation.Conjugate(cartR);
                    p = back * (p - cartP);
                    r = back * r;
                }
            }
            Mark mark = Mark.None;
            if (carrier != seen.Carrier)
            {
                // Places before and after can't be compared.
                seen.Carrier = carrier;
                seen.Gate = default;
                mark = Mark.Jump;
            }
            _to.SavePlace(ref seen.Gate, seen.Id, p, r, carrier, mark);
        }

        private void SaveLook(SeenPlayer seen)
        {
            PlayerInfo player = seen.Player;
            Look look = 0;
            if (player.Movement.IsVisible)
                look |= Look.Visible;
            if (player.IsSmokeBombInvisibilityActive)
                look |= Look.SmokeHidden;
            if (player.IsBlinded)
                look |= Look.Blinded;
            if (player.Movement.IsKnockedOut)
                look |= Look.KnockedOut;
            if (player.SpringBoots.activeSelf)
                look |= Look.SpringBoots;
            // What the game sends about others isn't filled in for yourself.
            if (seen.Me ? player.AsGolfer.IsAimingSwing : player.NetworkedIsAimingSwing)
                look |= Look.AimingSwing;
            if (seen.Me ? player.Inventory.IsAimingItem : player.NetworkedIsAimingItem)
                look |= Look.AimingItem;
            _to.SaveStep(seen.Id, StepKind.Look, ref seen.Look, (int)look);
            _to.SaveStep(seen.Id, StepKind.RightHand, ref seen.RightHand, (int)player.RightHandEquipmentSwitcher.NetworkequipmentType);
            _to.SaveStep(seen.Id, StepKind.LeftHand, ref seen.LeftHand, (int)player.LeftHandEquipmentSwitcher.NetworkequipmentType);
        }

        internal void SaveScores()
        {
            SeenPlayer me = null;
            SyncList<CourseManager.PlayerState> states = CourseManager.PlayerStates;
            for (int i = 0; i < states?.Count; i++)
            {
                CourseManager.PlayerState state = states[i];
                if (!_byGuid.TryGetValue(state.playerGuid, out SeenPlayer seen))
                    continue;
                seen.Team = (int)state.team;
                seen.Host = state.isHost;
                seen.Spectator = state.isInSpectatorMode;
                if (seen.Me)
                    me = seen;
                if (!seen.Spectator && !seen.Played)
                {
                    seen.Played = true;
                    _to.Met(seen.Guid, null, true);
                }
                _to.SaveStep(seen.Id, StepKind.Team, ref seen.TeamSaved, seen.Team);
                _to.SaveStep(seen.Id, StepKind.Strokes, ref seen.Strokes, state.matchStrokes);
                _to.SaveStep(seen.Id, StepKind.Score, ref seen.Score, state.courseScore);
                _to.SaveStep(seen.Id, StepKind.Result, ref seen.Resolution, (int)state.matchResolution);
            }
            // Once a second while the scores stand: at the very end the host has cleared them already.
            if (me != null && _to.Now >= _resultDue && CourseManager.MatchState == MatchState.Ended)
            {
                _resultDue = _to.Now + Ticks.PerSecond;
                Result = me.Spectator ? "" : ReadResult(me);
            }
        }

        private static string ReadResult(SeenPlayer me)
        {
            if (MatchSetupMenu.CurrentGameMode == GameMode.Teams)
            {
                var team = (Team)me.Team;
                Team other = team == Team.Red ? Team.Blue : Team.Red;
                SyncDictionary<Team, CourseManager.TeamState> teams = CourseManager.TeamStates;
                return team != Team.None && teams.TryGetValue(team, out CourseManager.TeamState ours) && teams.TryGetValue(other, out CourseManager.TeamState theirs)
                    ? ResultWords.Teams(ours.courseScore, theirs.courseScore)
                    : "";
            }
            int place = 0;
            foreach (CourseManager.PlayerState state in CourseManager.GetSortedPlayerStates())
            {
                // Those who watch are in the list too, wherever their score puts them.
                if (state.isInSpectatorMode)
                    continue;
                place++;
                if (state.playerGuid == me.Guid)
                    return ResultWords.Place(place);
            }
            return "";
        }

        /// <summary>Everyone's when they appear, then one player's at a time, so that no frame looks at more.</summary>
        internal void ReadOutfits()
        {
            foreach (SeenPlayer seen in _all)
                if (seen.Outfit == null)
                    ReadOutfit(seen);
            if (_to.Now < _outfitDue || _all.Count == 0)
                return;
            _outfitDue = _to.Now + OutfitTicks / _all.Count;
            ReadOutfit(_all[_nextOutfit++ % _all.Count]);
        }

        private static void ReadOutfit(SeenPlayer seen)
        {
            PlayerCosmetics cosmetics = seen.Player.Cosmetics;
            PlayerCosmetics.Loadout now = PlayerCosmetics.Loadout.Get(cosmetics.Switcher, cosmetics.victoryDance, PlayerCosmetics.LoadoutSlot.All, default);
            Outfit last = seen.Outfit;
            bool same = last != null && last.Skin == now.skinColorIndex && last.VictoryDance == (int)now.victoryDance;
            for (int i = 0; same && i < Outfit.Parts; i++)
            {
                PlayerCosmeticsSwitcher.CosmeticKey part = Part(now, i);
                same = last.Keys[i] == (part?.metadataKey ?? "") && last.Variations[i] == (part?.variationIndex ?? 0);
            }
            if (same)
                return;
            // A new one: the writing thread has the last.
            var outfit = new Outfit { Skin = now.skinColorIndex, VictoryDance = (int)now.victoryDance };
            for (int i = 0; i < Outfit.Parts; i++)
            {
                PlayerCosmeticsSwitcher.CosmeticKey part = Part(now, i);
                outfit.Keys[i] = part?.metadataKey ?? "";
                outfit.Variations[i] = part?.variationIndex ?? 0;
            }
            seen.Outfit = outfit;
        }

        private static PlayerCosmeticsSwitcher.CosmeticKey Part(in PlayerCosmetics.Loadout from, int part)
        {
            switch (part)
            {
                case 0: return from.head;
                case 1: return from.hair;
                case 2: return from.hat;
                case 3: return from.upperFace;
                case 4: return from.lowerFace;
                case 5: return from.body;
                case 6: return from.club;
                case 7: return from.mouth;
                case 8: return from.eyes;
                case 9: return from.cheeks;
                case 10: return from.brows;
                case 11: return from.golfBall;
                case 12: return from.shoes;
                default: return from.scoreVfx;
            }
        }

        /// <summary>A player's record, when they are new or anything in it changed. Last, so that it has this tick's values.</summary>
        internal void SaveRecords()
        {
            foreach (SeenPlayer seen in _all)
            {
                string name = seen.Player.PlayerId.PlayerName ?? "";
                PlayerRecord last = seen.Record;
                if (last != null && last.Name == name && last.Team == seen.Team && last.Host == seen.Host && last.Spectator == seen.Spectator
                    && ReferenceEquals(last.Outfit, seen.Outfit))
                    continue;
                if (last != null && last.Name != name)
                    _to.Met(seen.Guid, name, false);
                seen.Record = new PlayerRecord { Id = seen.Id, Name = name, Team = seen.Team, Me = seen.Me, Host = seen.Host, Spectator = seen.Spectator, Outfit = seen.Outfit };
                _to.Out.Players.Add(seen.Record);
            }
        }
    }
}
