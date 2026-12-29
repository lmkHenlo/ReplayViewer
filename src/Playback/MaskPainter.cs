using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// Draws where a golfer is, in black on white, without the game's renderer: whatever effects that has, they can't touch it.
    /// See <see cref="PortraitMask"/> for what is made of it.
    /// </summary>
    internal sealed class MaskPainter
    {
        /// <summary>One of the engine's own, which every game has.</summary>
        private const string Plain = "Hidden/Internal-Colored";
        /// <summary>From here on in a material's order of drawing it is drawn as see-through, and before that as cut out.</summary>
        private const int SeeThrough = (int)RenderQueue.Transparent, CutOut = (int)RenderQueue.AlphaTest;

        private Material _black;
        private CommandBuffer _commands;
        private int _pieces, _cutOut, _seeThrough;

        /// <param name="camera">Whose view it is. The film is a square, so its lens is, too.</param>
        internal void Draw(Camera camera, List<Renderer> parts, RenderTexture film)
        {
            _pieces = _cutOut = _seeThrough = 0;
            try
            {
                Prepare();
                _commands.Clear();
                _commands.SetRenderTarget(film);
                _commands.ClearRenderTarget(true, true, Color.white);
                // The engine turns it over itself where a texture needs that. The camera's own lens has the shape of the screen while it has no film.
                _commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, Matrix4x4.Perspective(camera.fieldOfView, 1, camera.nearClipPlane, camera.farClipPlane));
                foreach (Renderer part in parts)
                    Add(part);
                Graphics.ExecuteCommandBuffer(_commands);
            }
            catch
            {
                // What is only half ready must not draw the next one.
                LetGo();
                throw;
            }
        }

        private void Prepare()
        {
            _commands ??= new CommandBuffer { name = "Replay portrait mask" };
            if (_black != null)
                return;
            Shader plain = Shader.Find(Plain);
            if (plain == null)
                throw new InvalidOperationException("The engine has no plain shader.");
            _black = new Material(plain);
            // That shader mixes in the colours that a mesh can have at its corners. With nothing of them, and nothing of what is
            // there, it is black whatever they are. White could not be drawn that way.
            _black.SetInt("_SrcBlend", (int)BlendMode.Zero);
            _black.SetInt("_DstBlend", (int)BlendMode.Zero);
            _black.SetInt("_Cull", (int)CullMode.Off);
            _black.SetInt("_ZWrite", 0);
            _black.SetInt("_ZTest", (int)CompareFunction.Always);
        }

        private void Add(Renderer part)
        {
            // The game hides parts of an outfit in this way.
            if (part == null || part.forceRenderingOff || part.shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                return;
            int pieces = PiecesOf(part);
            Material[] materials = part.sharedMaterials;
            for (int i = 0; i < materials.Length && pieces > 0; i++)
            {
                if (materials[i] == null)
                    continue;
                int order = materials[i].renderQueue;
                if (order >= SeeThrough)
                {
                    _seeThrough++;
                    continue;
                }
                if (order >= CutOut)
                    _cutOut++;
                _pieces++;
                // Materials that are left over are for the last piece once more.
                _commands.DrawRenderer(part, _black, Math.Min(i, pieces - 1), 0);
            }
        }

        private static int PiecesOf(Renderer part)
        {
            Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            return mesh != null ? mesh.subMeshCount : 0;
        }

        /// <summary>For the check report.</summary>
        internal string Words() => $"{_pieces} pieces, {_cutOut} of them cut out, {_seeThrough} see-through not in it";

        /// <summary>Can be called any time.</summary>
        internal void LetGo()
        {
            _commands?.Release();
            _commands = null;
            if (_black != null)
                Object.Destroy(_black);
            _black = null;
        }
    }
}
