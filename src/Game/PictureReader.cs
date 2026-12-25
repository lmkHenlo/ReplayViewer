using UnityEngine;
using UnityEngine.Rendering;

namespace ReplayViewer
{
    /// <summary>
    /// Reads a player's picture, which only the graphics card has, without making the game wait for it: the answer is there some
    /// frames later. One at a time.
    /// </summary>
    internal sealed class PictureReader
    {
        private readonly byte[] _full = new byte[SmallPicture.FullBytes];
        private bool _isThere, _failed;

        internal static bool Works => SystemInfo.supportsAsyncGPUReadback;

        /// <summary>One was asked for, and nobody has taken the answer yet.</summary>
        internal bool Busy { get; private set; }

        /// <summary>The picture may be gone again right after this.</summary>
        internal void Ask(Texture picture)
        {
            RenderTexture active = RenderTexture.active;
            bool converts = GL.sRGBWrite;
            // As bytes the way they are on the screen, so that they come out the same.
            RenderTexture copy = RenderTexture.GetTemporary(SmallPicture.Side, SmallPicture.Side, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            _isThere = _failed = false;
            try
            {
                // Whatever was drawn last may have left it either way, and then the same picture would be read differently.
                GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(picture, copy);
                AsyncGPUReadback.Request(copy, 0, TextureFormat.RGBA32, answer => Arrive(answer, copy));
                Busy = true;
            }
            finally
            {
                RenderTexture.active = active;
                GL.sRGBWrite = converts;
                if (!Busy)
                    RenderTexture.ReleaseTemporary(copy);
            }
        }

        /// <summary>True once the answer is there. It is null when the picture couldn't be read.</summary>
        internal bool Take(out byte[] packed)
        {
            packed = null;
            if (!Busy || !_isThere && !_failed)
                return false;
            if (_isThere)
                packed = SmallPicture.Pack(_full);
            Busy = _isThere = _failed = false;
            return true;
        }

        // Called by Unity, on the game's thread.
        private void Arrive(AsyncGPUReadbackRequest answer, RenderTexture copy)
        {
            RenderTexture.ReleaseTemporary(copy);
            _failed = answer.hasError || answer.layerDataSize != _full.Length;
            if (_failed)
                return;
            answer.GetData<byte>().CopyTo(_full);
            _isThere = true;
        }
    }
}
