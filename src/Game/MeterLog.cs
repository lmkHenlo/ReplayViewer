using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Unity.Collections;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Listens for what the game tells its swing meter about the flag and the ground, as it keeps neither. The marks can't be
    /// read later: the list they come in is being filled again by then.
    /// </summary>
    internal static class MeterLog
    {
        private static readonly GroundMark[] _marks = new GroundMark[ScreenSlots.MostMarks];
        /// <summary>
        /// The meter that was told. The next scene has another. As an object only: if its type were gone from the game, nothing
        /// at all could be recorded.
        /// </summary>
        private static Component _meter;
        /// <summary>What went wrong while listening to the marks. They aren't listened to until somebody resumes it.</summary>
        private static Exception _problem;

        internal static bool HasFlag { get; private set; }
        internal static float FlagYaw { get; private set; }
        internal static float FlagPower { get; private set; }
        internal static int Marks { get; private set; }
        /// <summary>It is told of the marks. Without that, there being none means nothing.</summary>
        internal static bool HearsMarks => _listensToMarks && _problem == null;
        private static bool _listensToMarks;

        /// <summary>In the order they are along the meter.</summary>
        internal static ref readonly GroundMark Mark(int i) => ref _marks[i];

        internal static void Listen()
        {
            Patch("SetFlagIconInternal", nameof(AfterFlag));
            Patch("HideFlagIconInternal", nameof(AfterNoFlag));
        }

        internal static void ListenToMarks()
        {
            Patch("SetTerrainLayersInternal", nameof(Listed.AfterMarks), typeof(Listed));
            Patch("HideTerrainLayersInternal", nameof(AfterNoMarks));
            _listensToMarks = true;
        }

        /// <summary>Passes on what went wrong while listening to the marks.</summary>
        internal static void Check()
        {
            if (_problem != null)
                throw new InvalidOperationException("listening to the swing meter failed", _problem);
        }

        internal static void Resume() => _problem = null;

        private static void Patch(string method, string patch, Type of = null) =>
            Plugin.Harmony.Patch(GameAccess.Method(nameof(SwingPowerBarUi), method) ?? throw new MissingMethodException(nameof(SwingPowerBarUi), method),
                postfix: new HarmonyMethod(of ?? typeof(MeterLog), patch));

        /// <summary>Nothing it was told counts for another meter.</summary>
        internal static void LookAt(Component meter)
        {
            if (ReferenceEquals(meter, _meter))
                return;
            _meter = meter;
            HasFlag = false;
            Marks = 0;
        }

        private static void AfterFlag(Component __instance, float __0, float __1)
        {
            LookAt(__instance);
            HasFlag = true;
            FlagYaw = __0;
            FlagPower = __1;
        }

        private static void AfterNoFlag(Component __instance)
        {
            LookAt(__instance);
            HasFlag = false;
        }

        private static void AfterNoMarks(Component __instance)
        {
            LookAt(__instance);
            Marks = 0;
        }

        /// <summary>
        /// Apart from the others: the methods of those are looked at when the game starts, which ends it if one names a type that
        /// is gone.
        /// </summary>
        private static class Listed
        {
            /// <summary>
            /// This runs in the middle of the game's own aiming, so nothing may get out. What is named here is all that has to be there
            /// for that: the rest is in a method of its own, as one that names a member that is gone can't run at all.
            /// </summary>
            internal static void AfterMarks(Component __instance, NativeList<PlayerGolfer.TerrainLayerNormalizedSwingPower> __0)
            {
                if (_problem != null)
                    return;
                try
                {
                    Read(__instance, __0);
                }
                catch (Exception e)
                {
                    _problem = e;
                    Marks = 0;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Read(Component meter, NativeList<PlayerGolfer.TerrainLayerNormalizedSwingPower> marks)
            {
                LookAt(meter);
                Marks = 0;
                // The game has sorted them by kind, those that aren't in use last.
                for (int i = 0; i < marks.Length && !marks[i].IsInvalid(); i++)
                {
                    PlayerGolfer.TerrainLayerNormalizedSwingPower one = marks[i];
                    if (one.layer >= 0 || one.levelHazard >= 0 || one.outOfBoundsHazard >= 0)
                        Add(new GroundMark
                        {
                            Layer = (int)one.layer, Hazard = (int)one.levelHazard, OutOfBounds = (int)one.outOfBoundsHazard, IsOutside = one.isOutOfLevelBounds,
                            IsMaybeHazard = one.isPotentialHazard, Start = one.startNormalizedPower, End = one.endNormalizedPower,
                        });
                }
            }
        }

        /// <summary>Along the meter each keeps its number for as long as the same grounds are ahead, so that less changes.</summary>
        private static void Add(in GroundMark mark)
        {
            if (Marks == _marks.Length)
                return;
            int at = Marks++;
            for (; at > 0 && _marks[at - 1].Start > mark.Start; at--)
                _marks[at] = _marks[at - 1];
            _marks[at] = mark;
        }
    }
}
