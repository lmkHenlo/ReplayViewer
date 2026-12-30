using System;
using FMOD;
using FMOD.Studio;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// A sound that the game started and that may still be going: what was heard of it, and what is saved of it in this hole.
    /// Used again and again, as a match has thousands.
    /// </summary>
    internal sealed class HeardSound
    {
        /// <summary>The engine starts a sound a little after it was told to. Until then it can seem to be over, in seconds.</summary>
        private const double Patience = .5;

        internal EventInstance Instance;
        internal SoundKind Kind;
        /// <summary>What it goes along with, or null.</summary>
        internal Transform On;
        /// <summary>When it began, in the game's time.</summary>
        internal double At;
        /// <summary>It was told to end.</summary>
        internal bool IsStopped, IsCut;
        /// <summary>The game started it once more, which makes it another one.</summary>
        internal bool IsReplaced;
        private bool _wasPlaying;

        // What the recorder keeps of it.

        /// <summary>Its number in this hole, or 0 while it has none.</summary>
        internal int Id;
        /// <summary>When it began and when it was last looked at, in the hole's ticks.</summary>
        internal int Began, Looked;
        internal bool SaidStopped, SaidCut, HasLooked;
        /// <summary>What was saved last. A setting that never was is no number.</summary>
        internal SoundPlaceSample Place;
        internal bool HasPlace;
        internal float Volume;
        internal readonly float[] Values = new float[SoundKind.MostSettings];
        internal ValueGate PlaceGate, VolumeGate;
        internal readonly ValueGate[] Gates = new ValueGate[SoundKind.MostSettings];

        internal void Begin(EventInstance instance, SoundKind kind, Transform on, double now)
        {
            Instance = instance;
            Kind = kind;
            On = on;
            At = now;
            IsStopped = IsCut = IsReplaced = _wasPlaying = false;
            Forget();
        }

        /// <summary>Nothing of it is in this hole.</summary>
        internal void Forget()
        {
            Id = Began = Looked = 0;
            SaidStopped = SaidCut = HasLooked = HasPlace = false;
            Place = default;
            Volume = 1;
            PlaceGate = VolumeGate = default;
            for (int i = 0; i < Values.Length; i++)
                Values[i] = float.NaN;
            Array.Clear(Gates, 0, Gates.Length);
        }

        /// <summary>Asks the engine. One that was let go doesn't exist any more once it is over.</summary>
        internal bool IsGoing(double now)
        {
            if (IsReplaced || Instance.getPlaybackState(out PLAYBACK_STATE state) != RESULT.OK)
                return false;
            if (state != PLAYBACK_STATE.STOPPED)
            {
                _wasPlaying = true;
                if (Kind.Longest == 0 || now - At < Kind.Longest)
                    return true;
                // Those from before the hole aren't counted in it.
                if (Id != 0)
                    Kind.Endless++;
                return false;
            }
            return !_wasPlaying && now - At < Patience;
        }
    }
}
