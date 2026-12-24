using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What the particle systems of all models with one key have in common.</summary>
    internal sealed class RigSystems
    {
        /// <summary>What one system takes until that is known, in milliseconds, and how much of the newest goes into the average.</summary>
        private const float Guess = .02f, Newer = .1f;

        internal readonly string Key;
        internal readonly ParticleNode[] Nodes;
        /// <summary>Which ones the game gives another pattern each time. The others look the same as when they were recorded.</summary>
        internal readonly bool[] AreRandom;
        /// <summary>Which ones emit at all by themselves, and which of those by how far they go.</summary>
        internal readonly bool[] Emit, ByDistance;
        /// <summary>What building one of them anew takes, in milliseconds. A guess until it was done.</summary>
        internal float Cost { get; private set; }
        private bool _isKnown;

        /// <summary>Reads what a model has, and then takes from it that anything plays by itself or by chance.</summary>
        /// <param name="nodes">Its systems as they are to be played.</param>
        internal RigSystems(string key, RigShape shape, ParticleNode[] nodes)
        {
            Key = key;
            Nodes = nodes;
            Cost = Guess * nodes.Length;
            AreRandom = new bool[nodes.Length];
            Emit = new bool[nodes.Length];
            ByDistance = new bool[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                ParticleSystem system = shape.Parts[nodes[i].At].Particles;
                AreRandom[i] = system.useAutoRandomSeed;
                Emit[i] = system.emission.enabled;
                ByDistance[i] = Emit[i] && nodes[i].Facts.Delay == 0 && ParticleReader.Highest(system.emission.rateOverDistance) > 0;
                ParticleSystem.MainModule main = system.main;
                main.playOnAwake = false;
                system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.useAutoRandomSeed = false;
            }
        }

        /// <summary>One of them was built anew, and took so many milliseconds.</summary>
        internal void Took(float cost)
        {
            Cost = _isKnown ? Cost + (cost - Cost) * Newer : cost;
            _isKnown = true;
        }
    }
}
