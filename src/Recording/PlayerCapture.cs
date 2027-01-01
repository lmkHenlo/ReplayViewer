using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Mirror;
using UnityEngine;
using Object = UnityEngine.Object;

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
        /// <summary>What was in each hand when it was looked at last. As objects only: their type may be gone from the game.</summary>
        internal Object InRightHand, InLeftHand;
        /// <summary>The effects that are part of them have been looked for.</summary>
        internal bool HasExtras;
        internal int TeamSaved = Nothing, Strokes = Nothing, Score = Nothing, Resolution = Nothing;
        /// <summary>What was in each item slot, and which of them was in their hands.</summary>
        internal readonly int[] Slots = new int[ScreenSlots.MostHotkeys - 1];
        internal int Selected = Nothing;

        // For the record.
        internal int Team;
        internal bool Host, Spectator, Played;
        internal Outfit Outfit;
        /// <summary>The last one saved. The writing thread has it too, so it isn't changed.</summary>
        internal PlayerRecord Record;

        internal readonly PictureTurn Picture = new PictureTurn();

        internal readonly SeenAnimation Animation = new SeenAnimation();

        internal SeenPlayer(PlayerInfo player, ulong guid, int id)
        {
            Player = player;
            Place = player.transform;
            Guid = guid;
            Id = id;
            Me = player.isLocalPlayer;
            Array.Fill(Slots, Nothing);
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
        /// <summary>The ids of all who were in the hole at any time: what somebody did can be told after they have left.</summary>
        private readonly Dictionary<ulong, int> _ids = new Dictionary<ulong, int>();
        /// <summary>Whether carts can be recorded in this version of the game. If not, a rider is saved like anyone else.</summary>
        private readonly bool _knowsCarts = GameAccess.Works(GameAccess.Objects);
        private int _round, _nextOutfit, _outfitDue, _resultDue;
        private bool _toldOfCart;

        /// <summary>Each on its own: one that an update removed mustn't cost the players.</summary>
        private readonly GuardedStep[] _details;
        private readonly GuardedStep _outcome;
        /// <summary>Who is being looked at, and what was seen of them.</summary>
        private SeenPlayer _looked;
        private Look _look;

        internal PlayerCapture(Recorder to)
        {
            _to = to;
            _outcome = to.Part(GameAccess.Outcome, () =>
            {
                if (_looked != null)
                    Result = ReadResult(_looked);
            });
            _details = new[]
            {
                Detail(GameAccess.Smoked, Look.SmokeHidden, seen => seen.Player.IsSmokeBombInvisibilityActive), Detail(GameAccess.Blinded, Look.Blinded, seen => seen.Player.IsBlinded),
                Detail(GameAccess.SpringBoots, Look.SpringBoots, seen => seen.Player.SpringBoots.activeSelf),
                Detail(GameAccess.Aiming, Look.AimingSwing, IsAimingSwing), Detail(GameAccess.Aiming, Look.AimingItem, IsAimingItem),
            };
        }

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
            _ids.Clear();
            _outfitDue = _resultDue = 0;
            _toldOfCart = false;
            Result = "";
        }

        /// <summary>A recorded player's id, or 0.</summary>
        internal int IdOf(PlayerInfo player) =>
            player != null && _byGuid.TryGetValue(player.PlayerId.Guid, out SeenPlayer seen) && ReferenceEquals(seen.Player, player) ? seen.Id : 0;

        /// <summary>The id of someone who is or was in the hole, by their guid. 0 for one whom nobody knows.</summary>
        internal int IdOf(ulong guid) => _ids.TryGetValue(guid, out int id) ? id : 0;

        /// <summary>Whether one who was here still is.</summary>
        internal bool IsHere(SeenPlayer seen) => IdOf(seen.Player) == seen.Id;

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
            MeetNewcomers();
            for (int i = _all.Count - 1; i >= 0; i--)
            {
                SeenPlayer seen = _all[i];
                if (seen.Round == _round)
                    continue;
                _all.RemoveAt(i);
                if (_byGuid.TryGetValue(seen.Guid, out SeenPlayer current) && current == seen)
                    _byGuid.Remove(seen.Guid);
                _to.Left(seen.Id);
                Say(EventKind.Left, seen.Id);
            }
        }

        /// <summary>
        /// Somebody came or left while the hole was going on. Those there from the start haven't come, and when it ends everyone
        /// goes.
        /// </summary>
        private void Say(EventKind kind, int id)
        {
            if (_to.Now > 0 && !_to.Ending)
                _to.Out.Events.Add(new MatchEvent { Time = _to.Now, Kind = kind, Actor = id });
        }

        /// <summary>Enters whoever isn't known yet. Nobody leaves by it.</summary>
        internal void MeetNewcomers()
        {
            Meet(GameManager.LocalPlayerInfo);
            List<PlayerInfo> others = GameManager.RemotePlayers;
            for (int i = 0; i < others?.Count; i++)
                Meet(others[i]);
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
                _ids[guid] = seen.Id;
                _to.Met(guid, player.PlayerId.PlayerName, false);
                Say(EventKind.Joined, seen.Id);
            }
            // Someone who reconnects can be here twice for a moment. The new one waits until the old one is gone.
            if (ReferenceEquals(seen.Player, player))
                seen.Round = _round;
        }

        private void SavePlace(SeenPlayer seen)
        {
            seen.Place.GetPositionAndRotation(out Vector3 p, out Quaternion r);
            int carrier = _knowsCarts ? InCart(seen, ref p, ref r) : 0;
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

        /// <summary>One odd cart costs only that: who is in it is saved like anyone else.</summary>
        private int InCart(SeenPlayer seen, ref Vector3 p, ref Quaternion r)
        {
            try
            {
                return PutInCart(seen.Player, ref p, ref r);
            }
            catch (Exception e)
            {
                CartFailed(e);
                return 0;
            }
        }

        /// <summary>Whether somebody sits in a cart. Not when that can't be told.</summary>
        internal bool Rides(SeenPlayer seen)
        {
            try
            {
                return IsSeated(seen.Player);
            }
            catch (Exception e)
            {
                CartFailed(e);
                return false;
            }
        }

        private void CartFailed(Exception e)
        {
            if (!_toldOfCart && !_to.Practising)
                _to.Note($"Couldn't tell which cart someone is in ({MessageTally.Causes(e)}). They are recorded without it.");
            _toldOfCart = true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool IsSeated(PlayerInfo player) => player.ActiveGolfCartSeat.IsValid();

        /// <summary>
        /// Turns a rider's place into one in the cart. Gives the cart's id, or 0 when it isn't recorded. A method of its own:
        /// one that names something the game no longer has can't run, and nobody would be recorded.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private int PutInCart(PlayerInfo player, ref Vector3 p, ref Quaternion r)
        {
            GolfCartSeat seat = player.ActiveGolfCartSeat;
            if (!seat.IsValid())
                return 0;
            // What the game puts a rider on, so it is what a cart's own place has to be saved from.
            Transform cart = seat.golfCart.AsEntity.PredictedRigidbody.GetFirstVisualsContainer();
            int carrier = _to.EntityOf(cart);
            if (carrier == 0)
                return 0;
            cart.GetPositionAndRotation(out Vector3 cartP, out Quaternion cartR);
            Quaternion back = Rotation.Conjugate(cartR);
            p = back * (p - cartP);
            r = back * r;
            return carrier;
        }

        private void SaveLook(SeenPlayer seen)
        {
            PlayerInfo player = seen.Player;
            _look = 0;
            if (player.Movement.IsVisible)
                _look |= Look.Visible;
            if (player.Movement.IsKnockedOut)
                _look |= Look.KnockedOut;
            _looked = seen;
            foreach (GuardedStep detail in _details)
                if (_to.Practising)
                    detail?.Try();
                else
                    detail?.Run();
            _looked = null;
            Look look = _look;
            _to.SaveStep(seen.Id, StepKind.Look, ref seen.Look, (int)look);
            _to.SaveStep(seen.Id, StepKind.RightHand, ref seen.RightHand, (int)player.RightHandEquipmentSwitcher.NetworkequipmentType);
            _to.SaveStep(seen.Id, StepKind.LeftHand, ref seen.LeftHand, (int)player.LeftHandEquipmentSwitcher.NetworkequipmentType);
        }

        /// <summary>One of the smaller things about how somebody looks. Without it all else of them is recorded.</summary>
        /// <param name="isSo">Names of the game only what it needs.</param>
        private GuardedStep Detail(string feature, Look look, Func<SeenPlayer, bool> isSo) => _to.Part(feature, () =>
        {
            if (_looked != null && isSo(_looked))
                _look |= look;
        });

        // What the game sends about others isn't filled in for yourself.

        private static bool IsAimingSwing(SeenPlayer seen) => seen.Me ? seen.Player.AsGolfer.IsAimingSwing : seen.Player.NetworkedIsAimingSwing;

        private static bool IsAimingItem(SeenPlayer seen) => seen.Me ? seen.Player.Inventory.IsAimingItem : seen.Player.NetworkedIsAimingItem;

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
                _looked = me;
                Result = "";
                if (!me.Spectator)
                    _outcome?.Run();
                _looked = null;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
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
                PlayerCosmeticsSwitcher.CosmeticKey part = OutfitParts.Get(now, i);
                same = last.Keys[i] == (part?.metadataKey ?? "") && last.Variations[i] == (part?.variationIndex ?? 0);
            }
            if (same)
                return;
            // A new one: the writing thread has the last.
            var outfit = new Outfit { Skin = now.skinColorIndex, VictoryDance = (int)now.victoryDance };
            for (int i = 0; i < Outfit.Parts; i++)
            {
                PlayerCosmeticsSwitcher.CosmeticKey part = OutfitParts.Get(now, i);
                outfit.Keys[i] = part?.metadataKey ?? "";
                outfit.Variations[i] = part?.variationIndex ?? 0;
            }
            seen.Outfit = outfit;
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
