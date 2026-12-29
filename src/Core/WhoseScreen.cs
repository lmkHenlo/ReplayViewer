using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Whose display a frame shows, and so what there is of it. It is made once a frame from the view, and all parts ask it.
    /// While the camera glides, it is already that of the view it goes to. The default is nobody's: nothing shows.
    /// </summary>
    internal readonly struct WhoseScreen
    {
        private readonly HoleTimeline _hole;
        private readonly RebuiltScreens _others;
        private readonly Watchable _who;
        private readonly ViewKind _kind;
        private readonly bool _isMe, _isSaved, _glides;

        /// <summary>A hole is there to be watched.</summary>
        internal readonly bool IsOn;
        /// <summary>It is what the player who recorded the replay saw, with all that was over it.</summary>
        internal readonly bool IsExact;
        /// <summary>The player it is about. Null for the free camera, and when nobody is known.</summary>
        internal readonly EntityTrack Player;
        /// <summary>The team whose colours it has, by the game's number. 0 for none.</summary>
        internal readonly int Team;

        /// <param name="who">The player who is watched, or was last.</param>
        /// <param name="isMe">They recorded the replay.</param>
        /// <param name="glides">The camera is still on its way there.</param>
        internal WhoseScreen(Viewer viewer, RebuiltScreens others, Watchable who, bool isMe, ViewKind kind, bool glides, int time)
        {
            _hole = viewer.Hole;
            _others = others;
            _who = who;
            _kind = kind;
            _isMe = isMe;
            _glides = glides;
            IsOn = true;
            bool isOwn = isMe && kind == ViewKind.Player;
            IsExact = isOwn && !glides;
            // While you watched somebody your screen was about them. Seen from outside, you are who is followed.
            _isSaved = isOwn || isMe && kind != ViewKind.Free && !viewer.Watches(time);
            Player = kind == ViewKind.Free ? null : isOwn ? viewer.PlayerAt(time) : who.Track;
            Team = isOwn ? viewer.TeamAt(time) : viewer.TeamOf(Player, time);
        }

        /// <summary>The player whose own view it is, however they were busy then. Null in all other views.</summary>
        internal EntityTrack Own => _kind == ViewKind.Player ? _who?.Track : null;

        /// <summary>The recorded screen, where it is about the one who is followed. Null in all other views.</summary>
        internal ScreenTrack Saved => _isSaved ? _hole.Screen : null;

        /// <summary>The screen that the item slots are from. Null for none, like the others.</summary>
        internal ScreenTrack Slots => Saved ?? Theirs;

        internal ScreenTrack Meter => Saved ?? (_isMe ? null : Theirs);

        /// <summary>One belongs to the middle of the picture that a player saw, so it waits until the camera is there.</summary>
        internal ScreenTrack Crosshair => _glides || _kind != ViewKind.Player ? null : Saved ?? Theirs;

        private ScreenTrack Theirs => Player == null ? null : _others.Of(Player);

        /// <summary>Somebody else is followed, and this replay is from before everyone's items were saved.</summary>
        internal bool LacksItems => !_isMe && Player != null && !_others.HasItems;

        /// <summary>Their ball has a marker. The one that the camera is around needs none.</summary>
        internal bool HasBall => Player != null && _kind != ViewKind.Ball;

        /// <summary>Where distances are measured from. False when there is no such place, as for someone who only joined to watch.</summary>
        /// <param name="camera">Where the camera is.</param>
        internal bool MeasuresFrom(int time, Vector3 camera, out Vector3 from)
        {
            from = camera;
            if (_kind == ViewKind.Free)
                return IsOn;
            if (_kind != ViewKind.Ball)
                return Player != null && _hole.PlaceOf(Player, time, out from, out _);
            bool isKnown = Followed.Find(_hole, _who, true, time, out Followed ball);
            from = ball.P;
            return isKnown;
        }
    }
}
