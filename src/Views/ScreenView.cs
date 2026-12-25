using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// All that was on the player's screen in a hole: effects over it, crosshair, swing meter, item slots, the wind, the texts
    /// over heads and the extras. One that fails is taken away and the rest goes on.
    /// </summary>
    internal sealed class ScreenView
    {
        private sealed class One
        {
            /// <summary>What the log, the report and the screen call it.</summary>
            internal string Feature;
            /// <summary>Whether this replay has anything of it.</summary>
            internal bool IsWanted;
            /// <summary>Whether it is made only once it is needed. Null for those that always are.</summary>
            internal Func<bool> IsAskedFor;
            internal Func<ScreenKit, ScreenPart> Make;
            /// <summary>Null until it is made, and when it can't be shown.</summary>
            internal ScreenPart Now;
            internal bool IsOff;
        }

        internal readonly HoleTimeline Hole;
        /// <summary>
        /// The view is that of the player whose screen this was. Without that nothing shows but the wind and the texts over heads,
        /// which are the same for everyone.
        /// </summary>
        internal bool Own = true;

        private readonly ScreenKit _kit;
        private readonly One[] _all;
        /// <summary>The two are null when reports are off.</summary>
        private readonly WatchReport _report;
        private readonly WatchedHole _watched;

        internal ScreenView(HoleTimeline hole, Camera camera, Vector3 cup, Func<int, Transform> chestOf, WatchReport report, WatchedHole watched)
        {
            Hole = hole;
            _report = report;
            _watched = watched;
            _kit = new ScreenKit(hole, camera, cup, chestOf);
            bool Has(byte slot) => hole.Screen.Slot(slot) != null;
            bool flashes = Flashes(hole.Screen.Slot(ScreenSlots.FlashOn));
            _all = new[]
            {
                // Before all that asks where something is on the screen.
                new One { Feature = GameAccess.ShowScreenEffects, IsWanted = Has(ScreenSlots.FlashOn) || Has(ScreenSlots.StealthOn), Make = kit => new ScreenEffects(kit) },
                new One { Feature = GameAccess.ShowSparkles, IsWanted = flashes, Make = kit => new FlashSparkles(kit) },
                new One { Feature = GameAccess.ShowFade, IsWanted = flashes, Make = kit => new DisplayFade(kit) },
                new One { Feature = GameAccess.ShowWindSign, IsWanted = hole.Info.WindSpeed > 0, Make = kit => new WindDisplay(kit) },
                new One { Feature = GameAccess.ShowMeter, IsWanted = Has(ScreenSlots.MeterOpen), Make = kit => new SwingMeter(kit) },
                new One { Feature = GameAccess.ShowSlots, IsWanted = Has(ScreenSlots.HotbarMode), Make = kit => new ItemSlots(kit) },
                new One { Feature = GameAccess.ShowLockOns, IsWanted = LockOns.Any(hole), Make = kit => new LockOnMarks(kit) },
                new One { Feature = GameAccess.ShowCrosshairs, IsWanted = Has(ScreenSlots.Crosshair) || AimsThroughScope(hole), Make = kit => new Crosshairs(kit) },
                new One { Feature = GameAccess.ShowOverhead, IsWanted = OverheadTexts.Any(hole), Make = kit => new Popups(kit) },
                new One { Feature = GameAccess.ShowProgress, IsWanted = true, IsAskedFor = () => Settings.ShowProgressBar.Value, Make = kit => new ProgressBar(kit) },
                new One { Feature = GameAccess.ShowMarkers, IsWanted = true, IsAskedFor = () => Settings.ShowDistanceMarkers.Value, Make = kit => new DistanceMarkers(kit) },
                new One { Feature = GameAccess.ShowPreview, IsWanted = Has(ScreenSlots.PreviewShown), IsAskedFor = () => Settings.ShowShotPreview.Value, Make = kit => new ShotPreview(kit) },
            };
            foreach (One one in _all)
                if (one.IsWanted && one.IsAskedFor == null)
                    Make(one);
        }

        private static bool Flashes(NumberTrack flash)
        {
            for (int i = 0; i < flash?.Count; i++)
                if (flash.Values[i] > 0)
                    return true;
            return false;
        }

        private static bool AimsThroughScope(HoleTimeline hole)
        {
            for (int i = 0; i < hole.Camera.Count; i++)
                if (hole.Camera.Values[i].FirstPerson)
                    return true;
            return false;
        }

        private void Make(One one)
        {
            if (!GameAccess.Works(one.Feature))
            {
                one.IsOff = true;
                Notices.ShowMissing(one.Feature);
                return;
            }
            _kit.Begin();
            try
            {
                one.Now = one.Make(_kit);
                _watched?.OnScreen.Add(one.Feature);
            }
            catch (Exception e)
            {
                Drop(one, e);
            }
        }

        /// <summary>To be called every frame, once the camera and everyone on the hole are where they belong.</summary>
        /// <param name="isShowing">The hole is there to be watched. If not, nothing of it may cover the loading screen or the menu.</param>
        internal void Move(int time, bool isShowing)
        {
            foreach (One one in _all)
            {
                if (one.Now == null)
                {
                    if (one.IsOff || !one.IsWanted || !isShowing || one.IsAskedFor == null || !one.IsAskedFor())
                        continue;
                    Make(one);
                    if (one.Now == null)
                        continue;
                }
                _kit.Begin();
                try
                {
                    one.Now.Show(time, Own && isShowing);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            }
        }

        /// <summary>The replay goes on without it.</summary>
        private void Drop(One one, Exception e)
        {
            one.IsOff = true;
            string cause = MessageTally.Causes(e);
            Plugin.Log.LogError($"Failed: {one.Feature} ({cause}).\n{e.StackTrace}");
            _report?.Off($"{one.Feature} ({cause})");
            Notices.ShowMissing(one.Feature);
            LetGo(one);
            LetGo(one.Feature, _kit.Undo);
        }

        private static void LetGo(One one)
        {
            ScreenPart part = one.Now;
            one.Now = null;
            LetGo(one.Feature, () => part?.LetGo());
        }

        private static void LetGo(string what, Action step)
        {
            try
            {
                step();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Letting go of {what} failed ({MessageTally.Causes(e)}).\n{e.StackTrace}");
            }
        }

        /// <summary>Takes all of it off the screen, and gives the game back what it had set. Can be called again.</summary>
        internal void LetGo()
        {
            foreach (One one in _all)
            {
                one.IsOff = true;
                LetGo(one);
            }
            LetGo("the display", _kit.LetGo);
        }
    }
}
