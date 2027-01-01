using System;
using System.Collections.Generic;
using System.Reflection;
using FMOD;
using FMOD.Studio;
using FMODUnity;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace ReplayViewer
{
    /// <summary>
    /// Listens for the sounds that the game starts and stops, from the start of the game on, as wind and music begin before a
    /// hole does. All of them go through the sound engine's own start. Where they are, how loud and with what settings is set
    /// every frame for many, so that isn't listened to: whoever records looks at it. It reads and never tells the engine
    /// anything. The first thing that goes wrong ends the listening and is kept for the recorder; the game's sound goes on.
    /// </summary>
    internal static class SoundLog
    {
        private const string Engine = "FMOD.Studio.EventInstance", Manager = "FMODUnity.RuntimeManager";
        /// <summary>With fewer nobody looks for those that are over.</summary>
        private const int Few = 64;
        /// <summary>Far more than the engine plays at once.</summary>
        internal const int Most = 2000;
        /// <summary>
        /// What was put on something and not started yet. The engine's manager forgets those in the next frame, and so does this.
        /// </summary>
        private const int Waiting = 64;

        private static readonly Dictionary<GUID, SoundKind> _kinds = new Dictionary<GUID, SoundKind>();
        private static readonly Dictionary<IntPtr, HeardSound> _byHandle = new Dictionary<IntPtr, HeardSound>();
        private static readonly List<HeardSound> _all = new List<HeardSound>();
        private static readonly Stack<HeardSound> _spares = new Stack<HeardSound>();
        private static readonly (IntPtr Handle, Transform On, int Frame)[] _attached = new (IntPtr, Transform, int)[Waiting];
        private static int _nextAttached, _limit = Few, _thread;
        private static bool _on, _isListening;
        private static Exception _problem;
        private static long _cost;

        /// <summary>All that may still be going, in the order they began.</summary>
        internal static IReadOnlyList<HeardSound> Going => _all;

        internal static IEnumerable<SoundKind> Kinds => _kinds.Values;

        /// <summary>How many were started that aren't recorded, or for which there was no room. Whoever counts sets it back.</summary>
        internal static int LeftOut, Missed;

        internal static void Listen()
        {
            _thread = Environment.CurrentManagedThreadId;
            // The end first: without it, what is stopped would go on in a replay.
            After(Engine, "stop", nameof(AfterStop));
            After(Manager, "FindOrAddAttachedInstance", nameof(AfterAttaching));
            After(Manager, "DetachInstanceFromGameObject", nameof(AfterDetaching));
            After(Engine, "start", nameof(AfterStart));
            _on = _isListening = true;
        }

        private static void After(string type, string method, string patch)
        {
            MethodInfo found = GameAccess.Method(type, method) ?? throw new MissingMethodException(type, method);
            Plugin.Harmony.Patch(found, postfix: new HarmonyMethod(typeof(SoundLog), patch));
        }

        /// <summary>Somebody needs it again after <see cref="Quit"/> or a failure. What the game told meanwhile is lost.</summary>
        internal static void Resume()
        {
            if (_problem != null)
                Quit();
            _problem = null;
            _on = _isListening;
        }

        /// <summary>Nobody needs it any more.</summary>
        internal static void Quit()
        {
            _on = false;
            _all.Clear();
            _byHandle.Clear();
            _spares.Clear();
            Array.Clear(_attached, 0, Waiting);
        }

        /// <summary>Passes on what went wrong while listening.</summary>
        internal static void Check()
        {
            if (_problem != null)
                throw new InvalidOperationException("listening to the game's sounds failed", _problem);
        }

        /// <summary>What listening cost since it was last asked, by the <see cref="Stopwatch"/>.</summary>
        internal static long TakeCost()
        {
            long cost = _cost;
            _cost = 0;
            return cost;
        }

        /// <summary>
        /// Asks for everything there is to know of the sounds that are loaded, so that nothing has to be asked for the first time
        /// in a match.
        /// </summary>
        internal static void Meet()
        {
            // The manager would make itself when it isn't there yet. Once a sound was heard, it is.
            if (_kinds.Count == 0)
                return;
            if (RuntimeManager.StudioSystem.getBankList(out Bank[] banks) != RESULT.OK || banks == null)
                return;
            foreach (Bank bank in banks)
                if (bank.getEventList(out EventDescription[] events) == RESULT.OK && events != null)
                    foreach (EventDescription one in events)
                        KindOf(one);
        }

        /// <summary>How fast the engine was told that the camera moves, in metres a second. Only once a sound was heard, as in <see cref="Meet"/>.</summary>
        internal static float EarSpeed() => RuntimeManager.StudioSystem.getListenerAttributes(0, out ATTRIBUTES_3D ear) != RESULT.OK ? 0
            : (float)Math.Sqrt(ear.velocity.x * ear.velocity.x + ear.velocity.y * ear.velocity.y + ear.velocity.z * ear.velocity.z);

        /// <summary>A sound is over, and whoever recorded it has said so.</summary>
        internal static void LetGo(int at)
        {
            HeardSound sound = _all[at];
            _all.RemoveAt(at);
            // One that was started again has given its place to the new one.
            if (_byHandle.TryGetValue(sound.Instance.handle, out HeardSound there) && there == sound)
                _byHandle.Remove(sound.Instance.handle);
            sound.On = null;
            _spares.Push(sound);
        }

        // In the middle of the game's code, for each sound. Nothing may get out of these.

        private static void AfterStart(EventInstance __instance, RESULT __result)
        {
            if (!_on || __result != RESULT.OK || Environment.CurrentManagedThreadId != _thread)
                return;
            long from = Stopwatch.GetTimestamp();
            try
            {
                Start(__instance);
            }
            catch (Exception e)
            {
                Fail(e);
            }
            _cost += Stopwatch.GetTimestamp() - from;
        }

        private static void AfterStop(EventInstance __instance, STOP_MODE __0, RESULT __result)
        {
            if (!_on || __result != RESULT.OK || Environment.CurrentManagedThreadId != _thread || !_byHandle.TryGetValue(__instance.handle, out HeardSound sound))
                return;
            sound.IsStopped = true;
            sound.IsCut |= __0 == STOP_MODE.IMMEDIATE;
        }

        private static void AfterAttaching(EventInstance __0, Transform __1)
        {
            if (!_on || Environment.CurrentManagedThreadId != _thread)
                return;
            // Both, as this can be a new one with the number of one that is over.
            if (_byHandle.TryGetValue(__0.handle, out HeardSound sound))
                sound.On = __1;
            _attached[_nextAttached] = (__0.handle, __1, Time.frameCount);
            _nextAttached = (_nextAttached + 1) % Waiting;
        }

        private static void AfterDetaching(EventInstance __0)
        {
            if (!_on || Environment.CurrentManagedThreadId != _thread)
                return;
            if (_byHandle.TryGetValue(__0.handle, out HeardSound sound))
                sound.On = null;
            TakeAttached(__0.handle);
        }

        private static void Fail(Exception e)
        {
            // Nothing more here, as this could fail as well. The recorder does the rest.
            _on = false;
            _problem = e;
        }

        private static void Start(EventInstance instance)
        {
            Transform on = TakeAttached(instance.handle);
            if (instance.getDescription(out EventDescription description) != RESULT.OK)
                return;
            SoundKind kind = KindOf(description);
            if (kind == null)
                return;
            if (_byHandle.TryGetValue(instance.handle, out HeardSound before))
            {
                // The engine starts it over, or it uses the number of one that is long over for another.
                before.IsReplaced = true;
                if (on == null && before.Kind == kind)
                    on = before.On;
                _byHandle.Remove(instance.handle);
            }
            if (kind.IsLeftOut || kind.IsWater && PauseMenu.IsPaused)
            {
                LeftOut++;
                return;
            }
            double now = Time.timeAsDouble;
            if (_all.Count >= _limit)
                Sweep(now);
            if (_all.Count >= Most)
            {
                Missed++;
                return;
            }
            HeardSound sound = _spares.Count > 0 ? _spares.Pop() : new HeardSound();
            sound.Begin(instance, kind, on, now);
            _all.Add(sound);
            _byHandle.Add(instance.handle, sound);
        }

        /// <summary>What a sound was just put on, or null.</summary>
        private static Transform TakeAttached(IntPtr handle)
        {
            Transform on = null;
            int frame = Time.frameCount;
            // The oldest first, as the last of several counts.
            for (int n = 0, i = _nextAttached; n < Waiting; n++, i = (i + 1) % Waiting)
                if (_attached[i].Handle == handle)
                {
                    if (frame - _attached[i].Frame <= 1)
                        on = _attached[i].On;
                    _attached[i] = default;
                }
            return on;
        }

        /// <summary>Lets go of what is over while nobody records, and waits until there are twice as many as were left before it looks again.</summary>
        private static void Sweep(double now)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
                if (_all[i].Id == 0 && !_all[i].IsGoing(now))
                    LetGo(i);
            _limit = Math.Max(Few, _all.Count * 2);
        }

        /// <summary>
        /// By its number, which stays the same however often a sound is loaded. Null for one that is gone already.
        /// </summary>
        private static SoundKind KindOf(EventDescription description)
        {
            if (description.getID(out GUID number) != RESULT.OK)
                return null;
            if (!_kinds.TryGetValue(number, out SoundKind kind))
                _kinds.Add(number, kind = new SoundKind(description, number));
            return kind;
        }
    }
}
