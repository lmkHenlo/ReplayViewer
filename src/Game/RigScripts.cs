using System;
using System.Collections.Generic;
using System.Reflection;

namespace ReplayViewer
{
    /// <summary>What a script says of the transform it is on, or of others.</summary>
    [Flags]
    internal enum Meaning : ushort
    {
        Nothing = 0,
        /// <summary>It is recorded on its own, or as an effect, wherever it hangs: riders in a cart, ice, a storm's clouds.</summary>
        SomethingElse = 1,
        /// <summary>It is an effect from the game's pool, if its name says so.</summary>
        Pooled = 2,
        /// <summary>It turns its transform by itself, in a replay too.</summary>
        Turns = 4,
        /// <summary>It hides what is at or below it by where your camera is and looks.</summary>
        HidesByCamera = 8,
        /// <summary>It draws a trail while its field is true.</summary>
        Trail = 16,
        /// <summary>It moves the transforms in its field, to hide corrections of a networked thing's place.</summary>
        Corrects = 32,
        /// <summary>It shakes the transform in its field when the thing is hit.</summary>
        Shakes = 64,
        /// <summary>It sizes the transform in its field by how far away your camera is.</summary>
        Scales = 128,
        /// <summary>It joins the particles in its field to a ribbon that hangs on them while they play.</summary>
        Ribbons = 256,
    }

    /// <summary>What is known of one of the game's scripts.</summary>
    internal sealed class RigScript
    {
        internal Meaning Means;
        /// <summary>Null when what it means needs none.</summary>
        internal FieldInfo Field;
        /// <summary>The rows of <see cref="RigTables"/> for what is at or below it, a bit for each, and those for all meshes of the thing.</summary>
        internal uint Rows, Everywhere;
        /// <summary>The number of what the game tells it, see <see cref="RigTables.Calls"/>. 0 for most.</summary>
        internal byte Call;
    }

    /// <summary>
    /// The game's scripts that <see cref="RigShape"/> has to know. By name, so that one an update removed costs only what it
    /// says here: a class or method that names a missing type can't be used at all.
    /// </summary>
    internal static class RigScripts
    {
        /// <summary>One whose field is gone means nothing either.</summary>
        private static readonly (string Script, string Field, Meaning Means)[] Known =
        {
            ("Mirror.NetworkIdentity", null, Meaning.SomethingElse),
            ("PlayerInfo", null, Meaning.SomethingElse),
            ("FreezeBombIceBlock", null, Meaning.SomethingElse),
            ("ThunderstormSpiritVfx", null, Meaning.SomethingElse),
            ("ThunderstormCloudVfx", null, Meaning.SomethingElse),
            ("PoolableParticleSystem", null, Meaning.Pooled),
            ("LookAtCamera", null, Meaning.Turns),
            ("ForceRotation", null, Meaning.Turns),
            ("BLevelOfDetailParticles", null, Meaning.HidesByCamera),
            (GameAccess.Trail, "emit", Meaning.Trail),
            ("BPredictedRigidbody", "visualsContainers", Meaning.Corrects),
            ("Shake", "shakeTarget", Meaning.Shakes),
            ("VfxDistanceScaler", "scaleTarget", Meaning.Scales),
            ("TrailVfx", "ribbonParticles", Meaning.Ribbons),
        };

        private static readonly Dictionary<Type, RigScript> _byType = new Dictionary<Type, RigScript>();

        internal static RigScript Of(Type type)
        {
            if (_byType.TryGetValue(type, out RigScript script))
                return script;
            script = new RigScript();
            foreach ((string name, string field, Meaning means) in Known)
            {
                if (GameAccess.TypeOf(name)?.IsAssignableFrom(type) != true)
                    continue;
                FieldInfo found = field == null ? null : GameAccess.Field(name, field);
                if (field != null && found == null)
                    continue;
                script.Means |= means;
                script.Field ??= found;
            }
            RigTables.RowsOf(type, out script.Rows, out script.Everywhere);
            script.Call = RigTables.CallOf(type);
            _byType.Add(type, script);
            return script;
        }
    }
}
