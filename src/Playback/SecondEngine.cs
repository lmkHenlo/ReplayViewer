using System;
using System.Collections.Generic;
using System.IO;
using FMOD;
using FMOD.Studio;
using Stopwatch = System.Diagnostics.Stopwatch;
using Thread = System.Threading.Thread;

namespace ReplayViewer
{
    /// <summary>
    /// A second sound engine beside the game's, without speakers and as fast as the processor allows. It plays the game's own
    /// sounds into memory, as only the engine knows how they are made. Made, given its files and let go of on the game's thread;
    /// in between, one other thread has it to itself.
    /// </summary>
    internal sealed class SecondEngine : IDisposable
    {
        /// <summary>In seconds of real time.</summary>
        private const double MostToWait = 10, MostToStart = 3;
        /// <summary>In seconds of sound: the longest copy, and how long it has to be quiet to be over without the engine's word.</summary>
        private const double AtMost = 20, Rest = .75;
        /// <summary>In samples: how long a sound from a file may take until it's heard, and how long one may take to end once it's told to.</summary>
        private const int MostToOpen = SoundClip.Rate * 6 / 10, MostToEnd = 10 * SoundClip.Rate;

        /// <summary>The sound is at the listener, and both look the same way.</summary>
        private static readonly ATTRIBUTES_3D Here = Fmod.Here;

        private readonly Func<bool> _isStopping;
        private readonly SoundTap.Room _roomForAll = new SoundTap.Room(), _room = new SoundTap.Room();
        private readonly Dictionary<GUID, EventDescription> _byNumber = new Dictionary<GUID, EventDescription>();
        private readonly Dictionary<string, EventDescription> _byName = new Dictionary<string, EventDescription>();
        private readonly Dictionary<SoundAbout, EventDescription> _events = new Dictionary<SoundAbout, EventDescription>();
        private FMOD.Studio.System _studio;
        private FMOD.System _core;
        private ChannelGroup _master;
        private SoundTap _all;
        /// <summary>The one whose samples are in memory.</summary>
        private EventDescription _loaded;
        /// <summary>Steps in a row that made nothing.</summary>
        private int _still;

        /// <param name="game">The game's own, whose format it takes over.</param>
        /// <param name="isStopping">Asked before every few milliseconds of sound.</param>
        internal SecondEngine(FMOD.System game, Func<bool> isStopping)
        {
            _isStopping = isStopping;
            game.getSoftwareFormat(out int rate, out _, out _).Must("the game's sample rate");
            if (rate != SoundClip.Rate)
                throw new NotSupportedException($"The game's sound runs at {rate} Hz.");
            game.getDSPBufferSize(out uint block, out int blocks).Must("the game's block size");
            var settings = new FMOD.ADVANCEDSETTINGS();
            game.getAdvancedSettings(ref settings).Must("the game's codecs");
            FMOD.Studio.System.create(out _studio).Must("making the second engine");
            try
            {
                _studio.getCoreSystem(out _core).Must("its core");
                _core.setOutput(OUTPUTTYPE.NOSOUND_NRT).Must("its output");
                _core.setSoftwareFormat(rate, SPEAKERMODE.STEREO, 0).Must("its sample rate");
                _core.setDSPBufferSize(block, blocks).Must("its block size");
                _core.setSoftwareChannels(64).Must("its channels");
                // Not by the clock, so that the same steps lead to the same takes.
                var own = new FMOD.ADVANCEDSETTINGS { randomSeed = 1, maxVorbisCodecs = Math.Max(64, settings.maxVorbisCodecs), maxFADPCMCodecs = settings.maxFADPCMCodecs };
                _core.setAdvancedSettings(ref own).Must("its codecs");
                _studio.initialize(256, FMOD.Studio.INITFLAGS.SYNCHRONOUS_UPDATE, FMOD.INITFLAGS.STREAM_FROM_UPDATE, IntPtr.Zero).Must("starting it");
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal FMOD.System Core => _core;

        /// <summary>On the game's thread. One that is there already, as in another language, is left as it is.</summary>
        internal void Load(string file)
        {
            RESULT result = Direct.Load(_studio, file);
            if (result != RESULT.ERR_EVENT_ALREADY_LOADED)
                result.Must("loading " + Path.GetFileName(file));
        }

        /// <summary>After its files, on the thread that has it from now on.</summary>
        internal void Prepare()
        {
            _studio.setListenerAttributes(0, Here).Must("placing the listener");
            _core.getMasterChannelGroup(out _master).Must("its last group");
            _all = new SoundTap(_core, _roomForAll, true);
            _master.addDSP(CHANNELCONTROL_DSP_INDEX.HEAD, _all.Dsp).Must("listening in on it");
            _studio.getBankList(out Bank[] banks).Must("its files");
            foreach (Bank bank in banks)
                if (bank.getEventList(out EventDescription[] events).Ok())
                    foreach (EventDescription one in events)
                    {
                        if (one.getID(out GUID number).Ok())
                            _byNumber[number] = one;
                        if (one.getPath(out string name).Ok())
                            _byName[name] = one;
                    }
            for (int i = 0; i < 4; i++)
                Step();
        }

        /// <summary>What there is to know of a sound, by its number or else its name. Null when it isn't there.</summary>
        internal SoundAbout About(string name, SoundNameSample number)
        {
            var id = new GUID { Data1 = number.A, Data2 = number.B, Data3 = number.C, Data4 = number.D };
            if (!_byNumber.TryGetValue(id, out EventDescription found) && !_byName.TryGetValue(name, out found))
                return null;
            SoundAbout about = About(found, name);
            _events[about] = found;
            return about;
        }

        /// <summary>One that goes on by itself and is heard from far away, and one that is as loud as it can be for some way. Null for what there isn't.</summary>
        internal (SoundAbout Long, SoundAbout Wide) ForMeasuring()
        {
            SoundAbout on = null, wide = null;
            foreach (KeyValuePair<string, EventDescription> one in _byName)
            {
                SoundAbout about = About(one.Value, one.Key);
                if (!about.HasPlace || about.Name.StartsWith("snapshot:", StringComparison.Ordinal))
                    continue;
                if (!about.EndsItself && about.Nearest == 1 && one.Value.isStream(out bool isStream).Ok() && !isStream && (on == null || about.Farthest > on.Farthest))
                    on = about;
                if (about.EndsItself && about.Nearest >= 5 && (wide == null || about.Nearest > wide.Nearest))
                    wide = about;
            }
            foreach (SoundAbout about in new[] { on, wide })
                if (about != null)
                    _events[about] = _byName[about.Name];
            return (on, wide);
        }

        private static SoundAbout About(EventDescription from, string name)
        {
            from.is3D(out bool hasPlace).Must(name);
            from.isOneshot(out bool ends).Must(name);
            from.isSnapshot(out bool isSnapshot).Must(name);
            var about = new SoundAbout { Name = name, HasPlace = hasPlace, EndsItself = ends && !isSnapshot };
            if (hasPlace)
                from.getMinMaxDistance(out about.Nearest, out about.Farthest).Must(name);
            if (!from.getParameterDescriptionCount(out int count).Ok() || count == 0)
                return about;
            var settings = new List<SoundAbout.Setting>();
            for (int i = 0; i < count && settings.Count < SoundKind.MostSettings; i++)
                // The same ones as the recorder looks at.
                if (from.getParameterDescriptionByIndex(i, out PARAMETER_DESCRIPTION one).Ok() && (one.flags & (PARAMETER_FLAGS.READONLY | PARAMETER_FLAGS.AUTOMATIC)) == 0
                    && (string)one.name is string text && text != "" && !SoundRules.IsOfCamera(name, text))
                    settings.Add(new SoundAbout.Setting { Name = text, Node = NodePath.Hash(text), Least = one.minimum, Most = one.maximum, First = one.defaultvalue });
            about.Settings = settings.ToArray();
            return about;
        }

        /// <summary>Makes the next few milliseconds. Throws when all of this is being closed.</summary>
        internal void Step()
        {
            if (_isStopping())
                throw new OperationCanceledException();
            try
            {
                ulong before = Clock();
                _all.At(before);
                _studio.update().Must("its next step");
                _still = Clock() == before ? _still + 1 : 0;
            }
            catch (FmodException e)
            {
                throw new EngineStoppedException("The second engine doesn't go on.", e);
            }
            if (_still == 100)
                throw new EngineStoppedException("The second engine's clock stands still.");
            if (_all.Problem != null)
                throw new EngineStoppedException("Listening in failed.", _all.Problem);
        }

        /// <summary>
        /// A sound that is held at its first moment, with its settings, at the listener. For whoever starts it: the group that it
        /// plays through, and which of the group's effects puts it into the world, or -1.
        /// </summary>
        internal EventInstance Hold(SoundAbout about, float[] values, out ChannelGroup group, out int place)
        {
            LoadSamples(_events[about]);
            EventInstance instance = Make(about, values);
            try
            {
                for (int i = 0; !instance.getChannelGroup(out group).Ok(); i++)
                {
                    if (i == 500)
                        throw new InvalidOperationException("It never came up.");
                    Step();
                    if (i >= 20)
                        Thread.Sleep(1);
                }
                place = -1;
                group.getNumDSPs(out int count).Must("its effects");
                for (int i = 0; i < count && place < 0; i++)
                    if (group.getDSP(i, out DSP dsp).Ok() && dsp.getType(out DSP_TYPE type).Ok() && type == DSP_TYPE.PAN)
                        place = i;
                return instance;
            }
            catch
            {
                End(instance);
                throw;
            }
        }

        /// <summary>The same without waiting until it can be listened to.</summary>
        internal EventInstance Make(SoundAbout about, float[] values)
        {
            Direct.Create(_events[about], out EventInstance instance).Must("making " + about.Name);
            try
            {
                for (int i = 0; i < values.Length; i++)
                    Direct.Set(instance, about.Settings[i].Name, values[i]).Must($"{about.Name}'s setting {about.Settings[i].Name}");
                if (about.HasPlace)
                    Direct.Place(instance, Here).Must("placing " + about.Name);
                instance.setPaused(true).Must("holding " + about.Name);
                Direct.Start(instance).Must("starting " + about.Name);
                return instance;
            }
            catch
            {
                End(instance);
                throw;
            }
        }

        internal static void End(EventInstance instance)
        {
            Direct.Stop(instance, STOP_MODE.IMMEDIATE);
            Direct.Release(instance);
        }

        /// <summary>
        /// Plays a sound into memory, without its place in the world: a replay puts it where it was. The silence that some begin
        /// with stays, so that they are in time.
        /// </summary>
        internal SoundClip Copy(CopyKey key)
        {
            SoundAbout about = key.About;
            SoundScript script = key.Script;
            float[] values = script?.Of == null ? key.Values : Array.ConvertAll(about.Settings, setting => script.ValueAt(setting, 0));
            EventInstance instance = Hold(about, values, out ChannelGroup group, out int place);
            SoundTap tap = null;
            try
            {
                if (about.HasPlace)
                {
                    if (place < 0)
                        throw new InvalidOperationException("Nothing puts it into the world.");
                    group.getDSP(place, out DSP pan).Must("its place");
                    // Before the effects that some have after it.
                    pan.setBypass(true).Must("leaving its place out");
                    if (pan.getParameterInt((int)DSP_PAN._3D_ROLLOFF, out int curve).Ok())
                        about.Curve = curve;
                }
                tap = new SoundTap(_core, _room);
                group.addDSP(CHANNELCONTROL_DSP_INDEX.HEAD, tap.Dsp).Must("listening in on it");
                ulong start = LetRun(instance, tap);
                if (script != null)
                    return Follow(instance, start, key, values, tap);
                _events[about].getLength(out int length);
                double seconds = Run(instance, start, length / 1000.0, tap);
                _events[about].isStream(out bool isStream);
                return Cut(tap, (int)(seconds * SoundClip.Rate), isStream);
            }
            finally
            {
                _all.End();
                LetGo(ref tap, instance, group);
                End(instance);
                // The end of this one stays out of the next.
                if (!_isStopping())
                    for (int i = 0; i < 4; i++)
                        Step();
            }
        }

        /// <summary>
        /// The engine takes a sound's group away by itself when it has ended, and a group that is gone must not be touched.
        /// </summary>
        internal static void LetGo(ref SoundTap tap, EventInstance instance, ChannelGroup group)
        {
            if (tap == null)
                return;
            if (instance.getChannelGroup(out ChannelGroup still).Ok() && still.handle == group.handle)
                group.removeDSP(tap.Dsp);
            tap.Dispose();
            tap = null;
        }

        /// <summary>
        /// Lets go of a held sound and waits until it really runs. Loading takes real time, and this engine's time runs much
        /// faster.
        /// </summary>
        private ulong LetRun(EventInstance instance, SoundTap tap)
        {
            instance.setPaused(false).Must("letting go of it");
            var watch = Stopwatch.StartNew();
            while (true)
            {
                ulong start = Clock();
                _all.Begin(start);
                tap.Begin(start);
                Step();
                if (_all.LastLoud >= 0 || !instance.getPlaybackState(out PLAYBACK_STATE state).Ok() || state != PLAYBACK_STATE.STARTING || watch.Elapsed.TotalSeconds > MostToStart)
                    return start;
                Thread.Sleep(1);
            }
        }

        /// <summary>Until it is over. In seconds of sound.</summary>
        private double Run(EventInstance instance, ulong start, double length, SoundTap tap)
        {
            double ended = -1, passed = 0;
            while (passed < AtMost)
            {
                tap.At(Clock());
                Step();
                passed = (Clock() - start) / (double)SoundClip.Rate;
                double loud = _all.LastLoud / (double)SoundClip.Rate;
                if (ended < 0)
                {
                    if (!instance.getPlaybackState(out PLAYBACK_STATE state).Ok() || state == PLAYBACK_STATE.STOPPED)
                        ended = passed;
                    // A few never say that they are over.
                    else if (passed > length && (_all.LastLoud < 0 ? passed > MostToStart : passed - loud > Rest))
                        break;
                }
                // What rings on goes with it.
                else if (passed > ended + .1 && (passed - loud > .1 || passed > ended + 3))
                    break;
            }
            if (tap.Problem != null)
                throw new EngineStoppedException("Listening in failed.", tap.Problem);
            return passed;
        }

        /// <summary>Does to a sound that runs what is to be done to it, and keeps the part that is wanted.</summary>
        /// <param name="now">What its settings are.</param>
        private SoundClip Follow(EventInstance instance, ulong start, CopyKey key, float[] now, SoundTap tap)
        {
            SoundScript script = key.Script;
            SoundAbout.Setting[] settings = key.About.Settings;
            _events[key.About].isStream(out bool isStream);
            // Opening a file takes real time, so one that is read from a file begins when it's heard.
            int begin = isStream ? -1 : 0, stopped = -1, last = script.From + script.Length;
            while (true)
            {
                int passed = (int)(Clock() - start);
                if (begin < 0 && (tap.FirstLoud >= 0 || passed > MostToOpen))
                    begin = tap.FirstLoud >= 0 ? tap.FirstLoud : 0;
                int at = passed - begin;
                if (begin >= 0)
                {
                    if (at >= last || instance.getPlaybackState(out PLAYBACK_STATE state).Ok() && state == PLAYBACK_STATE.STOPPED)
                        break;
                    if (script.Of != null)
                        for (int i = 0; i < settings.Length; i++)
                        {
                            float value = script.ValueAt(settings[i], at);
                            if (Math.Abs(value - now[i]) > 1e-4f * (settings[i].Most - settings[i].Least))
                                Direct.Set(instance, settings[i].Name, now[i] = value, false);
                        }
                    if (stopped < 0 && script.Stop >= 0 && at >= script.Stop)
                    {
                        Direct.Stop(instance, STOP_MODE.ALLOWFADEOUT).Must("ending it");
                        stopped = passed;
                    }
                    // A few never say that they are over.
                    if (stopped >= 0 && (passed - stopped > MostToEnd || passed - Math.Max(stopped, tap.LastLoud) > Rest * SoundClip.Rate))
                        break;
                }
                tap.At(Clock());
                Step();
            }
            if (tap.Problem != null)
                throw new EngineStoppedException("Listening in failed.", tap.Problem);
            if (tap.LastLoud < 0)
                throw new InvalidOperationException("It is silent.");
            // One that ends may be over before the part that is kept, and then nothing of it is heard there.
            int from = begin + script.From, length = script.Stop < 0 ? script.Length : Math.Min(script.Length, Math.Max(tap.LastLoud + 1 - from, 1));
            (float[] left, float[] right) = tap.Take(from, length);
            return script.GoesRound ? SoundClip.GoingRound(left, right) : new SoundClip(left, right);
        }

        private static SoundClip Cut(SoundTap tap, int length, bool isStream)
        {
            if (tap.LastLoud < 0)
                throw new InvalidOperationException("It is silent.");
            (float[] left, float[] right) = tap.Take(0, Math.Min(length, tap.LastLoud + 1));
            if (!isStream)
                return new SoundClip(left, right);
            // Opening a file takes real time, so this silence isn't the sound's.
            int from = 0;
            while (Math.Abs(left[from]) < SoundTap.Quiet && Math.Abs(right[from]) < SoundTap.Quiet)
                from++;
            return new SoundClip(left.AsSpan(from).ToArray(), right.AsSpan(from).ToArray());
        }

        /// <summary>On the game's thread, when no other thread uses it any more.</summary>
        public void Dispose()
        {
            if (_all != null && _master.hasHandle())
                _master.removeDSP(_all.Dsp);
            _all?.Dispose();
            _all = null;
            if (!_studio.hasHandle())
                return;
            _studio.release();
            _studio.clearHandle();
        }

        internal ulong Clock()
        {
            _master.getDSPClock(out ulong clock, out _).Must("the second engine's clock");
            return clock;
        }

        private void LoadSamples(EventDescription description)
        {
            if (_loaded.handle == description.handle)
                return;
            if (_loaded.hasHandle())
                _loaded.unloadSampleData();
            _loaded = description;
            if (!description.loadSampleData().Ok())
                return;
            // Asked for with the next step only. Until then it says unloaded, and a sound without samples of its own always does.
            Step();
            Step();
            var watch = Stopwatch.StartNew();
            while (description.getSampleLoadingState(out LOADING_STATE state).Ok() && state != LOADING_STATE.LOADED && state != LOADING_STATE.UNLOADED)
            {
                if (state == LOADING_STATE.ERROR)
                    throw new InvalidOperationException("Its samples can't be loaded.");
                if (watch.Elapsed.TotalSeconds > MostToWait)
                    throw new TimeoutException($"Its samples didn't load within {MostToWait} seconds.");
                Step();
                Thread.Sleep(1);
            }
        }
    }
}
