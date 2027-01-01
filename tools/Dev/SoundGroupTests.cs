using System;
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
    }
}
