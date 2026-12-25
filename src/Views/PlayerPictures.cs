using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>The saved pictures of a hole's players, as something to show. Each is made when it is first asked for.</summary>
    internal sealed class PlayerPictures
    {
        private readonly HoleTimeline _hole;
        private readonly Dictionary<int, Sprite> _sprites = new Dictionary<int, Sprite>();
        private readonly List<Object> _made = new List<Object>();

        internal PlayerPictures(HoleTimeline hole) => _hole = hole;

        /// <summary>Null for a player without one.</summary>
        internal Sprite Of(int player)
        {
            if (_sprites.TryGetValue(player, out Sprite sprite))
                return sprite;
            if (_hole.Pictures.TryGetValue(player, out byte[] packed))
                sprite = Make(packed);
            _sprites[player] = sprite;
            return sprite;
        }

        private Sprite Make(byte[] packed)
        {
            var texture = new Texture2D(SmallPicture.Side, SmallPicture.Side, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _made.Add(texture);
            texture.LoadRawTextureData(SmallPicture.Unpack(packed));
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, SmallPicture.Side, SmallPicture.Side), Vector2.zero);
            _made.Add(sprite);
            return sprite;
        }

        internal void LetGo()
        {
            foreach (Object one in _made)
                if (one != null)
                    Object.Destroy(one);
            _made.Clear();
            _sprites.Clear();
        }
    }
}
