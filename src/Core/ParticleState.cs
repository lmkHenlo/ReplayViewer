namespace ReplayViewer
{
    /// <summary>
    /// What a <see cref="StepKind.Particles"/> step says of a particle system: whether it emits, how often it has started,
    /// and whether it was cleared when it stopped, so that what flew was gone at once. The value is in the files: starts * 4
    /// + 2 when cleared + 1 while emitting. 0 is a system that never played.
    /// </summary>
    internal struct ParticleState
    {
        private const int IsEmitting = 1, WasCleared = 2, OneStart = 4;

        internal int Value;
        private float _time;
        private bool _wasOff;

        internal static ParticleState Of(int value) => new ParticleState { Value = value };

        internal bool Emitting => (Value & IsEmitting) != 0;
        internal bool Cleared => (Value & WasCleared) != 0;
        internal int Starts => Value / OneStart;
        /// <summary>It has no start yet, or its object was off since it was last looked at. Held now, it counts as started.</summary>
        internal bool AwaitsStart => Value < OneStart || _wasOff;

        /// <summary>Its object was switched off, which clears it. If it emits the next time it is looked at, it has started again.</summary>
        internal void SwitchOff() => _wasOff = true;

        /// <summary>Takes in how the system is; true when that changed the value.</summary>
        /// <param name="playing">It emits, or something of it still flies.</param>
        /// <param name="paused">
        /// The game holds what is far from your camera or outside its view, and lets it play once you can see it. That is
        /// nothing the system did, but one that is held already when it is first looked at, or when it is switched on again,
        /// would play for whoever is there.
        /// </param>
        /// <param name="time">How far through it is. It goes back when the system starts again, or at the end of a round.</param>
        internal bool Visit(bool emitting, bool playing, bool paused, bool loops, float time)
        {
            if (paused)
            {
                if (!AwaitsStart)
                    return false;
                emitting = true;
            }
            bool started = emitting && (!Emitting || _wasOff || !loops && time < _time);
            _time = time;
            _wasOff = false;
            if (started)
                Value = (Starts + 1) * OneStart + IsEmitting;
            else if (Emitting && !emitting)
                Value = Starts * OneStart + (playing ? 0 : WasCleared);
            else
                return false;
            return true;
        }
    }
}
