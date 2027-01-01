using System;
using System.Collections.Generic;
using Game.Rendering.CRT;
using Game.Rendering.FlashFrame;
using Game.Rendering.ImpactFrame;
using Game.Rendering.StealthFrame;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// Records what was on your screen beside the world: effects over it, crosshair, swing meter and item slots. The game's own
    /// display is what it reads, so someone you watch has the slots that you saw. Whether you had it hidden isn't asked.
    /// </summary>
    internal sealed class ScreenCapture
    {
        private const int Percent = 100, Finest = 4096, Fine = 512, Coarse = 256, PlaceSteps = 128, AngleSteps = 4;
        /// <summary>The game shows what can't be used at half strength.</summary>
        private const float Grey = .75f;

        private readonly Recorder _to;
        private readonly PlayerCapture _players;
        private readonly int[] _slots = new int[ScreenSlots.Count];
        private int _phase;

        internal ScreenCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void NewHole()
        {
            Array.Fill(_slots, SeenPlayer.Nothing);
            _phase = MeterState.Idle;
        }

        internal void SaveEffects()
        {
            Set(ScreenSlots.FlashOn, FlashFrameFeature.Enabled);
            FlashFrameFeature flash = SingletonBehaviour<FlashFrameController>.HasInstance
                ? GameAccess.ScreenFields.Flash(SingletonBehaviour<FlashFrameController>.Instance)
                : null;
            if (flash != null)
            {
                Set(ScreenSlots.FlashBright, flash.passSettings.brightOverlayBlend);
                Set(ScreenSlots.FlashDuplicate, flash.passSettings.duplicateFrameBlend);
                Set(ScreenSlots.FlashOffset, flash.passSettings.duplicateFrameOffsetMultiplier);
            }
            Set(ScreenSlots.StealthOn, StealthFrameFeature.Enabled);
            StealthFrameFeature stealth = SingletonBehaviour<StealthOverlayController>.HasInstance
                ? GameAccess.ScreenFields.Stealth(SingletonBehaviour<StealthOverlayController>.Instance)
                : null;
            if (stealth != null)
                Set(ScreenSlots.StealthBlend, stealth.passSettings.blend);
            Set(ScreenSlots.ImpactOn, ImpactFrameFeature.Enabled);
            Vector2 center = ImpactFrameFeature.DistortionCenter;
            Set(ScreenSlots.ImpactX, center.x);
            Set(ScreenSlots.ImpactY, center.y);
            Set(ScreenSlots.CrtOn, CRTFeature.Enabled);
        }

        /// <summary>The game only keeps the colours of an explosion's flash, which say whose team it was.</summary>
        internal void SaveFlashTeam()
        {
            if (!ImpactFrameFeature.Enabled || !SingletonBehaviour<CameraModuleController>.HasInstance)
            {
                // It has to be there from the start.
                if (_slots[ScreenSlots.ImpactTeam] == SeenPlayer.Nothing)
                    Set(ScreenSlots.ImpactTeam, 0);
                return;
            }
            ImpactFrameController flash = GameAccess.FlashFields.Controller(SingletonBehaviour<CameraModuleController>.Instance);
            Texture colours = GameAccess.FlashFields.Feature(flash).passSettings.lut;
            List<ImpactFrameTeamData> teams = GameAccess.FlashFields.Teams(flash);
            for (int i = 0; i < teams.Count; i++)
                if (ReferenceEquals(teams[i].lutTexture, colours))
                {
                    Set(ScreenSlots.ImpactTeam, (int)teams[i].team);
                    return;
                }
        }

        internal void SaveCrosshair()
        {
            if (!SingletonBehaviour<ReticleManager>.HasInstance)
                return;
            ReticleManager crosshairs = SingletonBehaviour<ReticleManager>.Instance;
            ReticleType now = GameAccess.ReticleFields.Current(crosshairs);
            Set(ScreenSlots.Crosshair, (int)now);
            // -1 until a charge was ever shown.
            Set(ScreenSlots.RailgunCharge, Mathf.Clamp01(GameAccess.ReticleFields.Charge(GameAccess.ReticleFields.Scope(crosshairs))), Coarse);
            // Away from the screen it runs out in no time.
            Set(ScreenSlots.FireballCharging, now == ReticleType.Fireball && GameAccess.ReticleFields.IsRising(ref GameAccess.ReticleFields.Ramp(GameAccess.ReticleFields.Fireball(crosshairs))));
        }

        internal void SaveMeter()
        {
            PlayerGolfer me = GameManager.LocalPlayerAsGolfer;
            if (me == null || !SingletonBehaviour<SwingPowerBarUi>.HasInstance)
            {
                Set(ScreenSlots.MeterOpen, 0);
                return;
            }
            Set(ScreenSlots.MeterOpen, me.IsAimingSwing || me.IsSwinging);
            // They stay as they were until the next swing, and so does the meter while it fades.
            float power = me.SwingNormalizedCharge;
            if (me.IsChargingSwing)
                _phase = power > 1 ? MeterState.Over : MeterState.Charging;
            else if (_phase == MeterState.Charging || _phase == MeterState.Over)
                _phase = me.IsSwinging ? MeterState.Released : MeterState.Cancelled;
            Set(ScreenSlots.MeterPhase, _phase);
            Set(ScreenSlots.MeterPower, power, Finest);
            Set(ScreenSlots.MeterPercent, Mathf.Ceil(me.SwingNormalizedPower * Percent - .0001f));
            SaveMarks();
        }

        private void SaveMarks()
        {
            MeterLog.LookAt(SingletonBehaviour<SwingPowerBarUi>.Instance);
            Set(ScreenSlots.FlagShown, MeterLog.HasFlag);
            if (MeterLog.HasFlag)
            {
                Set(ScreenSlots.FlagYaw, MeterLog.FlagYaw, AngleSteps);
                Set(ScreenSlots.FlagPower, MeterLog.FlagPower, Fine);
            }
            Set(ScreenSlots.MarksAreSaved, MeterLog.HearsMarks);
            // They change all the time while you turn, and nobody sees more.
            if (!_to.SlowScreenTick)
                return;
            Set(ScreenSlots.MarkCount, MeterLog.Marks);
            for (int i = 0; i < MeterLog.Marks; i++)
            {
                ref readonly GroundMark mark = ref MeterLog.Mark(i);
                int slot = ScreenSlots.Marks + 3 * i;
                Set(slot, mark.Kind);
                Set(slot + 1, mark.Start, Fine);
                Set(slot + 2, mark.End, Fine);
            }
        }

        internal void SaveSlots()
        {
            if (!SingletonBehaviour<Hotkeys>.HasInstance)
                return;
            Hotkeys slots = SingletonBehaviour<Hotkeys>.Instance;
            HotkeyMode mode = Hotkeys.CurrentMode;
            PlayerSpectator watching = GameManager.LocalPlayerAsSpectator;
            PlayerInfo watched = watching != null && watching.IsSpectating ? watching.TargetPlayer : null;
            Set(ScreenSlots.Watched, _players.IdOf(watched));
            Set(ScreenSlots.HotbarMode, (int)mode);
            Set(ScreenSlots.AngleShown, GameAccess.SlotFields.HasAngle(slots));
            if (GameManager.LocalPlayerAsGolfer != null)
                Set(ScreenSlots.Angle, Mathf.Round(GameManager.LocalPlayerAsGolfer.SwingPitch));
            // While you aim a swing the slots fade out as they were, and what is selected is one of the game's angles.
            if (mode == HotkeyMode.SwingPitch)
                return;
            Set(ScreenSlots.Selected, Hotkeys.SelectedIndex);

            PlayerInventory items = mode == HotkeyMode.Spectating ? watched == null ? null : watched.Inventory : GameManager.LocalPlayerInventory;
            int seats = mode == HotkeyMode.GolfCart ? GameManager.GolfCartSettings.MaxPassengers : 0;
            HotkeyUi[] large = GameAccess.SlotFields.Large(slots), small = GameAccess.SlotFields.Small(slots);
            for (int i = 0; i < large.Length && i < ScreenSlots.MostHotkeys; i++)
                // The first is the golf club, or all are the seats of a cart.
                Set(ScreenSlots.Hotkeys + i, Read(large[i], i < seats ? SlotKind.Seat : i == 0 ? SlotKind.Club : SlotKind.Item, items, i - 1).Number);
            for (int i = 0; i < small.Length && i < ScreenSlots.MostSmallHotkeys; i++)
                Set(ScreenSlots.SmallHotkeys + i, Read(small[i], SlotKind.Item, items, i).Number);
        }

        /// <param name="kind">What it is when there is anything in it.</param>
        /// <param name="at">Its place among the items.</param>
        /// <param name="inventory">Whose items they are. As a component only, as the next.</param>
        /// <param name="shown">One of the game's slots. As a component only: the methods here are looked at when the game starts, which ends it if one names a type that is gone.</param>
        private static ItemSlot Read(Component shown, SlotKind kind, Component inventory, int at)
        {
            if (!shown.gameObject.activeSelf)
                return default;
            Image icon = GameAccess.SlotFields.Icon((HotkeyUi)shown);
            var slot = new ItemSlot { Kind = kind, IsGrey = icon.color.a < Grey };
            if (!icon.gameObject.activeSelf)
                slot.Kind = SlotKind.Empty;
            else if (kind == SlotKind.Item && ReferenceEquals(icon.sprite, GameManager.UiSettings.UnknownItemIcon))
                slot.Kind = SlotKind.Unknown;
            if (slot.Kind != SlotKind.Item)
                return slot;
            if (inventory == null)
                return new ItemSlot { Kind = SlotKind.Empty, IsGrey = slot.IsGrey };
            var items = (PlayerInventory)inventory;
            slot.Item = (int)GameAccess.ItemFields.Item(items, at).itemType;
            items.GetUsesForSlot(at, out slot.Uses, out slot.MaxUses);
            return slot;
        }

        internal void SavePreview()
        {
            if (!SingletonBehaviour<SwingTrajectoryPreview>.HasInstance)
                return;
            SwingTrajectoryPreview line = SingletonBehaviour<SwingTrajectoryPreview>.Instance;
            bool isShown = GameAccess.PreviewFields.IsVisible(line);
            Set(ScreenSlots.PreviewShown, isShown);
            if (!isShown)
                return;
            Vector3 from = GameAccess.PreviewFields.From(line), way = GameAccess.PreviewFields.Direction(line);
            Set(ScreenSlots.PreviewX, from.x, PlaceSteps);
            Set(ScreenSlots.PreviewY, from.y, PlaceSteps);
            Set(ScreenSlots.PreviewZ, from.z, PlaceSteps);
            Set(ScreenSlots.PreviewYaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, AngleSteps);
            Set(ScreenSlots.PreviewPitch, Mathf.Atan2(way.y, Mathf.Sqrt(way.x * way.x + way.z * way.z)) * Mathf.Rad2Deg, AngleSteps);
        }

        /// <summary>The same for everyone in the match, and sent to everyone.</summary>
        internal void SaveCountdown()
        {
            MatchEndCountdown countdown = SingletonNetworkBehaviour<MatchEndCountdown>.HasInstance ? SingletonNetworkBehaviour<MatchEndCountdown>.Instance : null;
            bool isShown = countdown != null && GameAccess.CountdownFields.IsVisible(countdown);
            if (isShown)
                Set(ScreenSlots.CountdownTime, Mathf.Max(GameAccess.CountdownFields.Seconds(countdown), 0));
            Set(ScreenSlots.Countdown, !isShown ? EndCountdown.None : GameAccess.CountdownFields.IsOvertime(countdown) ? EndCountdown.Overtime : EndCountdown.Running);
        }

        private void Set(int slot, bool isOn) => Set(slot, isOn ? 1 : 0);

        /// <summary>Saves a value when it changed by enough to be seen.</summary>
        /// <param name="steps">So many of them make 1.</param>
        private void Set(int slot, float value, int steps = SegmentCodec.NumberSteps)
        {
            int now = SegmentCodec.InSteps(value, steps, SegmentCodec.MaxNumber);
            if (now == _slots[slot])
                return;
            _slots[slot] = now;
            _to.Out.Screen.Add(new ScreenSample { Time = _to.Now, Slot = (byte)slot, Value = now / (float)steps });
        }
    }
}
