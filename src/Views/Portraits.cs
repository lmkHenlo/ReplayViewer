using UnityEngine;

namespace ReplayViewer
{
    /// <summary>What stands for a player on their card.</summary>
    internal readonly struct Portrait
    {
        /// <summary>Null when there is none. Then it is the first letter of their name.</summary>
        internal readonly Sprite Picture;
        /// <summary>It is as wide as there is room, and clear around the player. A profile picture is a square.</summary>
        internal readonly bool IsWide;

        internal Portrait(Sprite picture, bool isWide)
        {
            Picture = picture;
            IsWide = isWide;
        }
    }

    /// <summary>Gives the pictures of a hole's players. It is asked again whenever a card shows somebody else.</summary>
    internal interface IPortraits
    {
        /// <param name="player">Their id in the hole.</param>
        Portrait Of(int player);

        void LetGo();
    }

    /// <summary>The profile pictures that the replay has.</summary>
    internal sealed class ProfilePictures : IPortraits
    {
        private readonly PlayerPictures _pictures;

        internal ProfilePictures(HoleTimeline hole) => _pictures = new PlayerPictures(hole);

        public Portrait Of(int player) => new Portrait(_pictures.Of(player), false);

        public void LetGo() => _pictures.LetGo();
    }
}
