using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>The volumes of a replay's groups, and what muffles them.</summary>
    internal static partial class Tests
    {
        private static void SoundGroupTests()
        {
            GroupsOfSounds();
            Volumes();
            Filters();
            MuffledHearing();
            NothingIsLeftInAFilter();
            BackdropsGoOn();
            TheSoundTab();
        }

        private static void GroupsOfSounds()
        {
            foreach ((string name, SoundGroup group) in new[]
            {
                ("event:/SFX/Golf Cart/Engine", SoundGroup.Effects), ("event:/SFX/Announcer/In Game/Alternative/3", SoundGroup.Announcer), (Announcer, SoundGroup.Announcer), ("event:/Ambience/Wind", SoundGroup.Ambience),
                ("event:/Ambience/Water Camera In", SoundGroup.Effects), ("event:/Ambience/Underwater", SoundGroup.Effects), ("event:/Music/City Theme", SoundGroup.Music), ("event:/SFX/UI/Game Match UI/Start Whistle", SoundGroup.Effects), ("event:/Ambience/Crow ambience", SoundGroup.Ambience)
            })
                Check(SoundRules.GroupOf(name) == group, $"{name} belongs to {group}");
        }

        private static double ToneLevel(float[] sound, int from, int count) => Math.Sqrt(2 * sound.Skip(from).Take(count).Average(x => (double)x * x));

        private static void Volumes()
        {
            var data = new SegmentData();
            data.Hears(1, 1, SoundChange.Starts, Charging);
            data.Hears(2, 11, SoundChange.Starts, Announcer);
            HoleTimeline hole = HoleWith(data);
            SoundClip Copies(CopyKey key) => key.Script != null ? Humming(key) : Noise.Clip(Noise.Tone(5));
            double LevelWith(SoundLevels levels, double at)
            {
                var heard = new Heard(hole, Copies) { Replay = wall => (wall + at, 1) };
                heard.Mixer.Levels = levels;
                return LoudAt(heard.Until(1), .5);
            }
            double effects = LevelWith(SoundLevels.Usual, 2), announcer = LevelWith(new SoundLevels { Overall = .5f, Announcer = 1 }, 12);
            Check(effects > .1 && announcer > .1, $"both are heard: {effects:0.00} {announcer:0.00}");
            Check(Math.Abs(LevelWith(new SoundLevels { Overall = 1, Effects = .5f }, 2) - effects) < .001 && LevelWith(new SoundLevels { Overall = .5f, Announcer = 1, Ambience = 1, Music = 1 }, 2) == 0, "effects go by their own volume and that of all");
            Check(Math.Abs(LevelWith(new SoundLevels { Overall = .5f, Announcer = .25f }, 12) - announcer / 4) < .001, "so does the announcer");
            Check(LevelWith(new SoundLevels { Effects = 1, Announcer = 1 }, 2) == 0, "with none at all nothing is heard");
            // Muted and back while it plays.
            var muted = new Heard(hole, Copies);
            muted.Each = wall => muted.Mixer.Levels = wall > 2 && wall < 3 ? default : SoundLevels.Usual;
            muted.Until(4);
            Check(LoudAt(muted, 2.5) == 0 && LoudAt(muted, 1.9) > .1 && LoudAt(muted, 3.2) > .1 && Roughest(muted.Left) < .025, $"it can be muted and comes back without a click: {Roughest(muted.Left):0.0000}");
        }

        private static void Filters()
        {
            double Passes(double hz, Tone tone)
            {
                var filter = new ToneFilter();
                var all = new float[48000];
                for (int i = 0; i < all.Length; i += 480)
                {
                    var left = Enumerable.Range(i, 480).Select(k => (float)Math.Sin(2 * Math.PI * hz * k / 48000)).ToArray();
                    filter.Go(left, (float[])left.Clone(), tone);
                    left.CopyTo(all, i);
                }
                return 20 * Math.Log10(Math.Max(ToneLevel(all, 24000, 24000), 1e-6));
            }
            var some = new Tone(3, -2, -20, 2000, 0);
            foreach ((double hz, double wanted) in new[] { (60.0, 3.0), (100, 3), (900, -2), (1000, -2), (7000, -20), (12000, -20) })
                Check(Math.Abs(Passes(hz, some) - wanted) < .7, $"{hz} Hz by {wanted} dB: {Passes(hz, some):0.00}");
            Check(Passes(2000, new Tone(0, 0, -80, 1200, 0)) is double two && two < -15 && two > -40 && Passes(4800, new Tone(0, 0, -80, 1200, 0)) < -44, "above where the high ones begin it falls by 24 dB an octave");
            var same = new ToneFilter();
            float[] some_ = Noise.Tone(.01), was = (float[])some_.Clone();
            same.Go(some_, (float[])some_.Clone(), Tone.AsItIs);
            Check(some_.SequenceEqual(was) && !same.IsOn, "with nothing to change it changes nothing at all");
        }

        private static void MuffledHearing()
        {
            uint water = NodePath.Hash("Camera In Water"), flash = NodePath.Hash("Flash intensity");
            SegmentData With(string muffles, uint node, params (double At, float Value)[] amounts)
            {
                var data = new SegmentData();
                data.Hears(1, 0, SoundChange.GoesOn, Charging, 1);
                data.Hears(2, 2, SoundChange.Starts, muffles);
                foreach ((double at, float value) in amounts)
                    data.Sets(2, at, node, value);
                data.Hears(2, 4, SoundChange.Stops);
                data.Hears(2, 4.1, SoundChange.Over);
                return data;
            }
            // A tone of 3 kHz, which only low ones are left of under water.
            SoundClip High(CopyKey key) => SoundClip.GoingRound(Enumerable.Range(0, key.Script.Length).Select(i => (float)(.4 * Math.Sin(i * 2 * Math.PI * 3000 / 48000))).ToArray(), Enumerable.Range(0, key.Script.Length).Select(i => (float)(.4 * Math.Sin(i * 2 * Math.PI * 3000 / 48000))).ToArray());
            double Lost(Heard heard, double at) => 20 * Math.Log10(Math.Max(LoudAt(heard, at), 1e-7) / LoudAt(heard, 1.5));
            foreach ((string name, uint node, float amount, double least, double most) in new (string, uint, float, double, double)[]
            {
                ("snapshot:/underwater", water, 1f, 30.0, 60.0), ("snapshot:/underwater", water, .5f, 10, 17), ("event:/Ambience/Underwater", 0, 1, 30, 60), ("snapshot:/camera flash", flash, .5f, 4, 10), ("snapshot:/ice", 0, 1, 6, 9), ("snapshot:/electromagnet shield muffled", 0, 1, -3, 3)
            })
            {
                Heard heard = new Heard(HoleWith(With(name, node, node == 0 ? Array.Empty<(double, float)>() : new[] { (2.0, amount) })), key => key.About.Name == Charging ? High(key) : Noise.Clip(new float[480])).Until(6);
                Check(-Lost(heard, 3) >= least && -Lost(heard, 3) <= most, $"{name} at {amount} takes {-Lost(heard, 3):0.0} dB of a high tone");
                Check(Math.Abs(Lost(heard, 1.9)) < .2 && Math.Abs(Lost(heard, 4.4)) < .2 && Roughest(heard.Left) < .12, $"only while it goes, and without a click: {Roughest(heard.Left):0.000}");
            }
            Heard other = new Heard(HoleWith(With("snapshot:/underwater", water, (2, 1))), High);
            other.Mixer.Ear(Vector3.zero, Quaternion.identity, false);
            Check(other.Plan.Mufflings.Count == 1 && other.Plan.Playable == 2 && other.Plan.Unknown.Count == 0, "it is counted as something that is played");
            Heard back = new Heard(HoleWith(With("snapshot:/underwater", water, (2, 1))), High) { Replay = At(6, -1) }.Until(5.5);
            Check(LoudAt(back, 3) < .01 && LoudAt(back, 1) > .1 && LoudAt(back, 5) > .1, "in reverse it's there at the same time of the replay");
            Muffling all = Muffling.By(new Sound { Key = "snapshot:/electromagnet shield muffled", From = 0, Stopped = 20000 });
            Check(all.At(2500) is float quarter && Math.Abs(quarter - .5) < .01 && all.At(10000) == 1 && Math.Abs(all.At(21000) - .5) < .01 && all.At(22001) == 0 && all.At(-1) == 0, "the shield comes in half a second and goes in a fifth");
            foreach (SoundGroup group in Enum.GetValues(typeof(SoundGroup)))
                foreach (Muffling.Kind kind in Enum.GetValues(typeof(Muffling.Kind)))
                    Check(Muffling.Of(kind, group, 0).Equals(Tone.AsItIs) || Math.Abs(Muffling.Of(kind, group, 0).High) < 1e-4 && Muffling.Of(kind, group, 1).Level <= 0, $"{kind} changes {group} by nothing when there's none of it");
        }

        private static void NothingIsLeftInAFilter()
        {
            foreach (string muffles in new[] { null, "event:/Ambience/Underwater", "snapshot:/ice", "snapshot:/camera flash", "snapshot:/electromagnet shield muffled" })
            {
                var data = new SegmentData();
                data.Hears(1, 1, SoundChange.Starts, Charging);
                if (muffles != null)
                    data.Hears(2, 1, SoundChange.Starts, muffles);
                HoleTimeline hole = HoleWith(data);
                double Jump(Func<double, (double, double)> replay) => Roughest(Aloud(new Heard(hole, key => key.About.Name == Charging ? Humming(key) : Noise.Clip(new float[480])) { Replay = replay }, 2).Skip(20000).ToArray());
                double steady = Jump(wall => (3 + wall, 1)), most = 0;
                for (int i = 0; i < 6; i++)
                {
                    double at = 1 + i * .0137;
                    foreach (Func<double, (double, double)> after in new Func<double, (double, double)>[] { wall => (3 + at, 0), wall => (3 + 2 * at - wall, -1), wall => (3 + at + 4 * (wall - at), 4), wall => (20 + wall, 1) })
                        most = Math.Max(most, Jump(wall => wall < at ? (3 + wall, 1) : after(wall)));
                }
                Check(most < 1.2 * steady + .001, $"with {muffles ?? "nothing"} a pause, reverse, another speed and a jump come without a click: {most:0.0000}, usually {steady:0.0000}");
            }
            var filter = new ToneFilter();
            float[] left = new float[480], right = new float[480];
            for (int i = 0; i < 300; i++)
            {
                for (int k = 0; k < 480; k++)
                    left[k] = right[k] = i < 50 ? (float)Math.Sin(k * .1) : 0;
                filter.Go(left, right, new Tone(3, 0, -40, 1200, 0));
                if (i == 50)
                    Check(left.Any(x => x != 0), "what was in a filter rings on for a moment");
            }
            Check(left.Concat(right).All(x => x == 0), "and then it is silent for good, without numbers that are too small for the processor");
        }

        private static void BackdropsGoOn()
        {
            // A tone that is there all the time, in step with the feed.
            float At(long place) => (float)(.4 * Math.Sin(2 * Math.PI * 250 * place / 48000));
            var mixer = new SoundMixer(new ClipShelf());
            HoleTimeline hole = HoleWith(new SegmentData());
            mixer.Play(hole, SoundPlan.Of(hole.Sounds, hole.Length, About), null);
            mixer.Levels = new SoundLevels { Overall = 1, Ambience = 1 };
            var track = new BackdropFeed.Track(SoundGroup.Ambience) { Begins = 9600 };
            BackdropFeed feed = mixer.Backdrops;
            feed.Tracks = new[] { track };
            void Fill(long until)
            {
                for (long i = feed.Written; i < until; i++)
                    track.Left[i % BackdropFeed.Room] = track.Right[i % BackdropFeed.Room] = At(i);
                feed.Written = until;
            }
            var heard = new List<float>();
            long Stamp(int hop) => (long)((50 + hop * .01) * System.Diagnostics.Stopwatch.Frequency);
            var made = new float[960];
            int next = 0;
            double clock = 0;
            double rate = 1;
            // As the way to the speakers does it.
            void Make(int hops, bool isAnew = false)
            {
                for (int i = 0; i < hops; i++, next++)
                {
                    mixer.Clock.Post(Stamp(next), 100000 + clock, rate);
                    clock += rate * 100;
                    mixer.Render(made, Stamp(next), isAnew && i == 0);
                    for (int k = 0; k < 480; k++)
                    {
                        float now = made[2 * k];
                        if (next * 480 + k < heard.Count)
                            heard[next * 480 + k] = now + (isAnew && i == 0 ? (1 - (k + 1f) / 480) * heard[next * 480 + k] : 0);
                        else
                            heard.Add(now);
                    }
                }
            }
            Fill(200 * 480);
            Make(60);
            double usual = .4 * 2 * Math.PI * 250 / 48000;
            Check(heard.Take(9600).All(x => x == 0) && heard.Skip(9600).Take(1440).Max() < .1 && heard.Skip(9600).Take(9600).Max() > .2, "it comes in once there is something to hear");
            Check(Enumerable.Range(55 * 480, 5 * 480).All(i => Math.Abs(heard[i] - At(i)) < 1e-3), "a backdrop comes in and then is as it is");
            // Another speed: what was ready is made anew.
            next -= 5;
            rate = -4;
            Make(30, true);
            Check(Enumerable.Range(50 * 480, 30 * 480).All(i => Math.Abs(heard[i] - At(i)) < 1e-3), "another speed is made anew from the same place, and nothing of that is heard");
            next -= 5;
            rate = 0;
            Make(20, true);
            Check(heard.Skip(81 * 480).All(x => x == 0) && Roughest(heard) < 1.1 * usual, $"a pause is silent without a click: {Roughest(heard):0.0000}");
            long stood = feed.Read;
            Check(stood == 80 * 480, $"it stands where it was heard last: {stood / 480.0}");
            rate = 1;
            int from = next;
            Make(20);
            Check(Enumerable.Range((from + 2) * 480, 15 * 480).All(i => Math.Abs(heard[i] - At(stood + i - from * 480)) < 1e-3), "and goes on from there");
            // Too little is ready.
            Make(150);
            Check(feed.Gaps == 1 && heard.Skip(heard.Count - 4800).All(x => x == 0) && Roughest(heard) < 1.1 * usual, $"when nothing is ready it fades out, and that is counted: {feed.Gaps} {Roughest(heard):0.0000}");
            Fill(feed.Written + 48000);
            Make(20);
            Check(heard.Skip(heard.Count - 2400).Max() > .3, "and comes back");
            track.Volume = 0;
            Make(40);
            Check(track.Now == 0 && heard.Skip(heard.Count - 480).All(x => x == 0), "one that should go fades out");

            var data = new SegmentData();
            data.Hears(1, 0, SoundChange.GoesOn, "event:/Ambience/Wind", 5);
            data.Hears(2, 5, SoundChange.Starts, "event:/Music/City Theme");
            data.Hears(2, 9, SoundChange.Stops);
            SoundPlan plan = SoundPlan.Of(Book(data, 20), Ticks.From(20), (name, _) => new SoundAbout { Name = name });
            string There(double at) => string.Join(" ", plan.Backdrops.Where(b => b.IsThere(Ticks.From(at), plan.Length)).Select(b => b.Group));
            Check(There(0) == "Ambience" && There(6) == "Ambience Music" && There(9.5) == "Ambience" && There(20) == "Ambience" && plan.All.Count == 0, "what goes on behind a hole is there when it was: " + There(6));
        }

        private static void TheSoundTab()
        {
            Controls();
            var tabs = new OptionTabs();
            OptionTab tab = tabs.All[1];
            Check(string.Join(" ", tabs.All.Select(one => one.Name)) == "Viewer Sound Controls", "the Sound tab is between the others");
            Check(tab.Rows.Where(row => !(row is HeadingRow)).Select(row => row.Words).SequenceEqual(new[] { "Overall volume", "Effects", "Announcer", "Ambience", "Music", "Music volume" }), "with a row for each volume");
            tab.Press(tab.Rows.OfType<SwitchRow>().Single(), 1);
            Settings.EffectsVolume.Value = 30;
            Settings.ShowWind.Value = true;
            Check(Settings.PlayMusic.Value && InFile(_optionsFile)["Sound.PlayMusic"] == "true", "a click on the switch turns music on, and is saved");
            tab.PutBack();
            Check(!Settings.PlayMusic.Value && Settings.EffectsVolume.Value == 100 && Settings.ShowWind.Value, "its button puts back what is in it, and nothing else");
            Settings.ShowWind.Value = false;
            foreach (OptionRow row in tab.Rows)
                Check(row is HeadingRow || row.Foot.EndsWith(".") && row.Foot.Length < 125, $"what there is to say of {row.Words} is short");
        }
    }
}
