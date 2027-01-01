using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// All that is on the display in a hole: effects over the screen, crosshair, swing meter, item slots, the wind, the texts
    /// over heads, names and the extras. One that fails is taken away and the rest goes on.
    /// </summary>
    internal sealed class ScreenView
    {
        private sealed class One
        {
            /// <summary>What the log, the report and the screen call it.</summary>
            internal string Feature;
            /// <summary>Whether this replay has anything of it.</summary>
            internal bool IsWanted;
            /// <summary>Switches it on and off. It is made only once it is needed.</summary>
            internal ConfigEntry<bool> Setting;
            internal Func<ScreenKit, ScreenPart> Make;
            /// <summary>Null until it is made, and when it can't be shown.</summary>
            internal ScreenPart Now;
            internal bool IsOff;
            /// <summary>Its setting is off and it knows, so it isn't asked again until that changes.</summary>
            internal bool IsAway;
        }

        internal readonly HoleTimeline Hole;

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
            _kit = new ScreenKit(hole, camera, cup, chestOf) { Report = report };
            bool Has(byte slot) => hole.Screen.Slot(slot) != null;
            bool flashes = Flashes(hole.Screen.Slot(ScreenSlots.FlashOn));
            _all = new[]
            {
                // Before all that asks where something is on the screen.
                new One { Feature = GameAccess.ShowScreenEffects, IsWanted = Has(ScreenSlots.FlashOn) || Has(ScreenSlots.StealthOn), Setting = Settings.ShowScreenEffects, Make = kit => new ScreenEffects(kit) },
                new One { Feature = GameAccess.ShowSparkles, IsWanted = flashes, Setting = Settings.ShowScreenEffects, Make = kit => new FlashSparkles(kit) },
                new One { Feature = GameAccess.ShowFade, IsWanted = flashes, Setting = Settings.ShowScreenEffects, Make = kit => new DisplayFade(kit) },
                new One { Feature = GameAccess.ShowWindSign, IsWanted = hole.Info.WindSpeed > 0, Setting = Settings.ShowWind, Make = kit => new WindDisplay(kit) },
                new One { Feature = GameAccess.ShowCountdown, IsWanted = EndCountdown.IsIn(hole.Screen), Setting = Settings.ShowCountdown, Make = kit => new CountdownSign(kit) },
                new One { Feature = GameAccess.ShowMeter, IsWanted = true, Setting = Settings.ShowSwingMeter, Make = kit => new SwingMeter(kit) },
                new One { Feature = GameAccess.ShowSlots, IsWanted = true, Setting = Settings.ShowItemSlots, Make = kit => new ItemSlots(kit) },
                new One { Feature = GameAccess.ShowLockOns, IsWanted = LockOns.Any(hole), Setting = Settings.ShowCrosshairs, Make = kit => new LockOnMarks(kit) },
                new One { Feature = GameAccess.ShowCrosshairs, IsWanted = true, Setting = Settings.ShowCrosshairs, Make = kit => new Crosshairs(kit) },
                new One { Feature = GameAccess.ShowNames, IsWanted = true, Setting = Settings.ShowNames, Make = kit => new NameTags(kit) },
                new One { Feature = GameAccess.ShowOverhead, IsWanted = OverheadTexts.Any(hole), Setting = Settings.ShowTexts, Make = kit => new Popups(kit) },
                new One { Feature = GameAccess.ShowProgress, IsWanted = true, Setting = Settings.ShowProgressBar, Make = kit => new ProgressBar(kit) },
                new One { Feature = GameAccess.ShowMarkers, IsWanted = true, Setting = Settings.ShowDistanceMarkers, Make = kit => new DistanceMarkers(kit) },
                new One { Feature = GameAccess.ShowPreview, IsWanted = Has(ScreenSlots.PreviewShown), Setting = Settings.ShowShotPreview, Make = kit => new ShotPreview(kit) },
            };
            foreach (One one in _all)
                // Behind the loading screen, so that no change of view has to wait for it.
                if (one.IsWanted && one.Setting.Value)
                    Make(one);
            _kit.Others.MakeAll();
            // The engine's own layout listens since before the first canvas, so it is done by then.
            Canvas.willRenderCanvases += Settle;
        }

        private static bool Flashes(NumberTrack flash)
        {
            for (int i = 0; i < flash?.Count; i++)
                if (flash.Values[i] > 0)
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
        /// <param name="view">Null while the hole isn't there to be watched. Then nothing of it may cover the loading screen or the menu.</param>
        /// <param name="shows">What of the display is to be seen at all.</param>
        /// <param name="panels">What the viewer's panels take up of the screen.</param>
        internal void Move(int time, ViewerCamera view, WhatShows shows, PanelRoom panels)
        {
            _kit.Panels = panels;
            WhoseScreen now = view == null ? default : view.Screen(_kit.Viewer, _kit.Others, time);
            foreach (One one in _all)
            {
                bool wasAway = one.IsAway;
                one.IsAway = !one.Setting.Value;
                if (one.IsAway && wasAway)
                    continue;
                WhoseScreen whose = !one.IsAway && shows.Has(one.Feature, panels.IsTaken) ? now : default;
                if (one.Now == null)
                {
                    if (one.IsOff || !one.IsWanted || !whose.IsOn)
                        continue;
                    Make(one);
                    if (one.Now == null)
                        continue;
                }
                _kit.Begin();
                try
                {
                    one.Now.Show(time, whose);
                }
                catch (Exception e)
                {
                    Drop(one, e);
                }
            }
        }

        /// <summary>The engine has laid out what <see cref="Move"/> has shown, and draws it next.</summary>
        private void Settle()
        {
            foreach (One one in _all)
            {
                if (one.Now == null || one.IsAway)
                    continue;
                _kit.Begin();
                try
                {
                    one.Now.Settle();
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
            Canvas.willRenderCanvases -= Settle;
            foreach (One one in _all)
            {
                one.IsOff = true;
                LetGo(one);
            }
            LetGo("the display", _kit.LetGo);
        }
    }
}
