using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>A swing, as far as it says what the ball would land on.</summary>
    internal struct SwingPlace
    {
        internal int Player;
        /// <summary>The ball, and the way that the player looks: in degrees, from north clockwise.</summary>
        internal Vector3 Ball;
        internal float Yaw;
        /// <summary>How steep it is. 0 is a putt.</summary>
        internal float Degrees;
        internal SwingKind Kind;

        /// <summary>By so much that somebody could see it on the meter.</summary>
        internal readonly bool IsOther(in SwingPlace other) =>
            Player != other.Player || Kind != other.Kind || Degrees != other.Degrees || (Ball - other.Ball).sqrMagnitude > .01f * .01f || Mathf.Abs(Mathf.DeltaAngle(Yaw, other.Yaw)) > .1f;
    }

    /// <summary>What lies ahead of a swing: the marks on the meter, and the power that reaches the hole.</summary>
    internal sealed class Ground
    {
        internal readonly List<GroundMark> Marks = new List<GroundMark>();
        /// <summary>Below 0 when no power does.</summary>
        internal float FlagPower = -1;
        /// <summary>The time of the replay that it is about.</summary>
        internal int Time;
    }

    /// <summary>Works out what lies ahead of a swing. It takes longer than there is time in a frame, so it is a little late.</summary>
    internal interface IGroundGuess
    {
        /// <summary>To be called in every frame that somebody aims.</summary>
        /// <returns>Null while it isn't known yet.</returns>
        Ground At(in SwingPlace swing, int time);

        /// <summary>Nobody aims now.</summary>
        void Rest();

        /// <summary>To be called before the hole's scene goes. Nothing may be asked of it after that.</summary>
        void LetGo();
    }

    /// <summary>
    /// The marks of the ground and the flag on the swing meter. Your own are in the replay. For everybody else, and for your own in
    /// replays that miss most of them, they are worked out as the game does it.
    /// </summary>
    internal sealed class GroundAhead
    {
        private readonly HoleTimeline _hole;
        private readonly Vector3 _cup;
        private readonly SwingReach _reach;
        /// <summary>Null when they can't be worked out.</summary>
        private IGroundGuess _guess;
        private readonly Dictionary<int, SwingAngles> _angles = new Dictionary<int, SwingAngles>();
        private readonly List<GroundMark> _marks = new List<GroundMark>();

        /// <summary>As they were for the last time that was asked for, in the order the game draws them.</summary>
        internal List<GroundMark> Marks => _marks;

        /// <summary>The flag was worked out as well: how far the hole is to the side, and the power that reaches it. Else what is saved counts.</summary>
        internal bool HasFlag { get; private set; }
        internal float FlagYaw { get; private set; }
        internal float FlagPower { get; private set; }

        /// <summary>For the check report: how close your own marks would be if they had been worked out. Null when reports are off.</summary>
        private readonly GroundReport _report;
        private readonly List<GroundMark> _saved = new List<GroundMark>();
        private int _compared = -1;

        /// <param name="guess">Null when this version of the game lacks something for it.</param>
        internal GroundAhead(HoleTimeline hole, Vector3 cup, in SwingReach reach, IGroundGuess guess, GroundReport report = null)
        {
            _report = report;
            _hole = hole;
            _cup = cup;
            _reach = reach;
            _guess = guess;
        }

        /// <summary>How strong all swings of a hole are, where 1 is usual. A file can say any number, so it stays within what the game can work with.</summary>
        internal static float Strength(IEnumerable<(string Name, float Value)> rules, string rule)
        {
            float strength = 1;
            foreach ((string name, float value) in rules)
                if (name == rule)
                    strength = Mathf.Clamp(value, 0, 100);
            return strength;
        }

        /// <summary>To be called in every frame that the meter shows.</summary>
        /// <param name="screen">The display that it is on.</param>
        internal void Look(int time, in WhoseScreen whose, ScreenTrack screen)
        {
            HasFlag = false;
            bool isOwn = ReferenceEquals(screen, _hole.Screen);
            if (_guess == null || isOwn && screen.At(time, ScreenSlots.MarksAreSaved) > 0)
            {
                if (_guess != null && _report != null && screen.At(time, ScreenSlots.MeterOpen) > 0 && IsReady(time, whose, screen, isOwn, out SwingPlace own))
                    Compare(_guess.At(own, time), screen);
                else
                    Rest();
                GroundMark.At(screen, time, _marks);
                return;
            }
            _marks.Clear();
            if (!IsReady(time, whose, screen, isOwn, out SwingPlace swing))
            {
                Rest();
                return;
            }
            Ground ahead = _guess.At(swing, time);
            if (ahead == null)
                return;
            _marks.AddRange(ahead.Marks);
            GroundMark.PutInOrder(_marks);
            // Yours is saved in every replay.
            if (isOwn || ahead.FlagPower < 0)
                return;
            HasFlag = true;
            Vector3 way = _cup - swing.Ball;
            FlagYaw = Mathf.DeltaAngle(swing.Yaw, YawOf(way));
            FlagPower = ahead.FlagPower;
        }

        /// <summary>Each result once, with what was saved for the same time.</summary>
        private void Compare(Ground ahead, ScreenTrack screen)
        {
            if (ahead == null || ahead.Time == _compared)
                return;
            _compared = ahead.Time;
            GroundMark.At(screen, ahead.Time, _saved);
            _marks.Clear();
            _marks.AddRange(ahead.Marks);
            GroundMark.PutInOrder(_marks);
            _report.Add(_saved, _marks);
            _report.AddFlag(screen.At(ahead.Time, ScreenSlots.FlagShown) > 0 ? screen.At(ahead.Time, ScreenSlots.FlagPower) : -1, ahead.FlagPower);
        }

        /// <summary>Somebody aims, and their ball is where the club would hit it.</summary>
        private bool IsReady(int time, in WhoseScreen whose, ScreenTrack screen, bool isOwn, out SwingPlace swing)
        {
            swing = default;
            // While the meter goes it has what it had last.
            NumberTrack open = screen.Slot(ScreenSlots.MeterOpen);
            int at = open == null ? -1 : open.Find(time);
            if (at > 0 && open.Values[at] <= 0)
                time = open.Times[at--] - 1;
            EntityTrack player = whose.Player, ball = whose.BallAt(time);
            if (player == null || ball == null || at < 0 || open.Values[at] <= 0 || !ball.Here(time)
                || !_hole.PlaceOf(player, time, out Vector3 stands, out Quaternion turn) || !_hole.PlaceOf(ball, time, out swing.Ball, out _))
                return false;
            swing.Player = player.Id;
            swing.Kind = RebuiltMeter.KindOf(player, time);
            if (!_reach.Has(swing.Ball, stands, turn, swing.Kind == SwingKind.Giant))
                return false;
            swing.Yaw = YawOf(turn * Vector3.forward);
            swing.Degrees = isOwn && screen.Has(time, ScreenSlots.Angle) ? screen.At(time, ScreenSlots.Angle) : AnglesOf(player, whose, screen).At(time);
            return true;
        }

        private SwingAngles AnglesOf(EntityTrack player, WhoseScreen whose, ScreenTrack screen)
        {
            if (!_angles.TryGetValue(player.Id, out SwingAngles angles))
                _angles.Add(player.Id, angles = new SwingAngles(_hole, player, screen, whose.BallAt));
            return angles;
        }

        internal static float YawOf(Vector3 way) => Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;

        /// <summary>The meter isn't there.</summary>
        internal void Rest() => _guess?.Rest();

        /// <summary>They can't be worked out after all. What is saved shows all the same.</summary>
        internal void GiveUp()
        {
            IGroundGuess guess = _guess;
            _guess = null;
            guess?.LetGo();
        }
    }
}
