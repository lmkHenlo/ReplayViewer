using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine.Localization;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Reads what is true for a whole hole, once, when it starts. What can't be read stays at its default: that never
    /// costs the hole.
    /// </summary>
    internal sealed class HoleReader
    {
        /// <summary>What was odd about the last hole, for the report.</summary>
        internal readonly List<string> Notes = new List<string>();

        private string _version;
        private bool _practising;

        /// <param name="number">The course's number of the hole, from 1.</param>
        internal HoleInfo Read(int number)
        {
            Notes.Clear();
            var info = new HoleInfo { Number = number };
            // Each reads in a method of its own, so that a member an update removed fails inside the try.
            Try("the game's version", () => info.GameVersion = _version ??= GameVersionLabel.GetVersion());
            Try("the game mode", () => info.Mode = MatchSetupMenu.CurrentGameMode == GameMode.Teams ? HoleInfo.Teams : RowText.UsualMode);
            Try("the hole's scene", () => info.Guid = ((HoleData)Hole()).Scene.Guid);
            Try("the hole's par", () => info.Par = ((HoleData)Hole()).Par);
            Try("the hole's name", () => info.Name = Words(((HoleData)Hole()).GetLocalizedName()));
            Try("the hole's course", () => info.Course = Words(((HoleData)Hole()).ParentCourse.LocalizedName));
            Try("the wind's direction", () => info.WindAngle = ((WindManager)Wind()).NetworkcurrentWindAngle);
            Try("the wind's speed", () => info.WindSpeed = ((WindManager)Wind()).NetworkcurrentWindSpeed);
            Try("the highest wind speed", () => info.MaxWindSpeed = WindManager.MaxPossibleWindSpeed);
            Try("the random number of the ambient effects", () => info.AmbientSeed = AmbientSeed());
            Try("the random number of the shuffled objects", () => info.ShuffleSeed = ShuffleSeed());
            Try("the rules", () => ReadRules(info));
            if (info.AmbientSeed == 0)
                Notes.Add($"Hole {number}: the random number of the ambient effects is 0, or the hole has none.");
            if (info.ShuffleSeed == 0)
                Notes.Add($"Hole {number}: the random number of the shuffled objects is 0, or the hole has none.");
            return info;
        }

        /// <summary>Fills in what is true for the whole match, at its first recorded hole.</summary>
        internal void Describe(MatchDescription match, HoleInfo first)
        {
            match.GameVersion = first.GameVersion;
            match.Mode = first.Mode;
            // A course can be made of holes from others, so its name isn't always the hole's course.
            match.Course = first.Course;
            Try("the course's name", () => match.Course = Words(CourseManager.GetCurrentCourseLocalizedName()));
            Try("the number of holes", () => match.CourseHoles = GameManager.CurrentCourse.Holes.Length);
            Try("who hosts", () => match.WasHost = NetworkServer.active);
        }

        /// <summary>Reads it all once for nothing, wherever you are: the first time is slow.</summary>
        internal HoleInfo Practise()
        {
            _practising = true;
            HoleInfo info = Read(0);
            Describe(new MatchDescription(), info);
            _practising = false;
            Notes.Clear();
            return info;
        }

        // As what every game has them be, and not by their own types: these methods are looked at when the game starts, and it would
        // end there if an update had removed a type that one of them gives.
        private static Object Hole() => GameManager.AllCourses.allHoles[CourseManager.CurrentHoleGlobalIndex];

        private static Object Wind() => SingletonNetworkBehaviour<WindManager>.Instance;

        private static int AmbientSeed() =>
            SingletonNetworkBehaviour<AmbientVfxManager>.HasInstance ? SingletonNetworkBehaviour<AmbientVfxManager>.Instance.Networkseed : 0;

        private static int ShuffleSeed() =>
            SingletonNetworkBehaviour<ObjectRandomizationManager>.HasInstance
                ? unchecked((int)SingletonNetworkBehaviour<ObjectRandomizationManager>.Instance.Networkseed)
                : 0;

        /// <summary>In the player's language.</summary>
        private static string Words(LocalizedString text) => text.GetLocalizedString() ?? "";

        private static void ReadRules(HoleInfo info)
        {
            foreach (MatchSetupRules.Rule rule in Enum.GetValues(typeof(MatchSetupRules.Rule)))
                info.Rules.Add((rule.ToString(), MatchSetupRules.GetValue(rule)));
        }

        private void Try(string what, Action read)
        {
            try
            {
                read();
            }
            catch (Exception e)
            {
                if (_practising)
                    return;
                string note = $"Couldn't read {what} ({e.GetType().Name}: {e.Message}).";
                Plugin.Log.LogWarning(note);
                Notes.Add(note);
            }
        }
    }
}
