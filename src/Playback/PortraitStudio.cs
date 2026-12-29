using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>A double who sits for their portrait: where their head is, and what is drawn of them without what they hold.</summary>
    internal sealed class Sitter
    {
        internal Transform Root, Head, LeftShoulder, RightShoulder;
        internal readonly List<Renderer> Parts = new List<Renderer>();
    }

    /// <summary>
    /// Takes the shots that portraits are made of, with a camera and a light of its own, where the double stands in the hole. For
    /// that moment they are the only thing on a layer that nothing else uses, all other lights are off and the light of the
    /// surroundings is an even white. All of it is put back before the frame goes on, so nobody else ever sees any of it.
    /// </summary>
    internal sealed class PortraitStudio
    {
        private const float Near = .3f, Far = 20;
        /// <summary>
        /// The light from everywhere, as a colour, and how much light that is. With the lamp's it is a bit more than what it takes to
        /// see colours as they are.
        /// </summary>
        private static readonly Color Around = new Color(.7f, .7f, .7f);
        private const float AroundStrength = .45f, LampStrength = .7f;
        /// <summary>Where the lamp shines, seen from the camera: from the upper left, in degrees.</summary>
        private const float LampYaw = 30, LampPitch = 35;

        private readonly byte[] _onBlack = new byte[PortraitPicture.ShotBytes], _onWhite = new byte[PortraitPicture.ShotBytes];
        private readonly bool _isLinear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        private GameObject _rig;
        private Camera _camera;
        private Light _light;
        private RenderTexture _black, _white;
        private Texture2D _read;
        private int _layer;
        /// <summary>How many lights were off for the last shots.</summary>
        private int _lightsOff;
        private bool _hasTag;
        /// <summary>The red of the light from everywhere, as the engine has it for the shots.</summary>
        private float _around;

        /// <summary>What of the hole isn't as it was before the last shots. Null when all is, as it should be.</summary>
        internal string NotPutBack { get; private set; }

        internal byte[] OnBlack => _onBlack;
        internal byte[] OnWhite => _onWhite;

        /// <param name="game">The hole's own camera, whose surroundings this one has.</param>
        internal PortraitStudio(Camera game)
        {
            try
            {
                Build(game);
            }
            catch
            {
                LetGo();
                throw;
            }
        }

        private void Build(Camera game)
        {
            _layer = FreeLayer();
            _black = Film("Replay portrait on black");
            _white = Film("Replay portrait on white");
            _read = new Texture2D(PortraitPicture.Shot, PortraitPicture.Shot, TextureFormat.RGBA32, false);

            _rig = new GameObject("Replay portraits") { layer = _layer };
            // Off, it is only drawn when it is told to.
            _rig.SetActive(false);
            KeepGrassAway(_rig);
            _camera = _rig.AddComponent<Camera>();
            _camera.enabled = false;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.cullingMask = 1 << _layer;
            _camera.nearClipPlane = Near;
            _camera.farClipPlane = Far;
            _camera.useOcclusionCulling = false;
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.allowDynamicResolution = false;
            UniversalAdditionalCameraData more = _camera.GetUniversalAdditionalCameraData();
            more.renderPostProcessing = false;
            more.renderShadows = false;
            more.antialiasing = AntialiasingMode.None;
            more.dithering = false;
            more.stopNaN = false;
            more.allowXRRendering = false;
            // The game's own effects go by them, and would be set up anew for one that is somewhere else.
            if (game.TryGetComponent(out UniversalAdditionalCameraData its))
            {
                more.volumeLayerMask = its.volumeLayerMask;
                more.volumeTrigger = its.volumeTrigger;
            }
            if (more.volumeTrigger == null)
                more.volumeTrigger = game.transform;

            var lamp = new GameObject("Lamp") { layer = _layer };
            lamp.transform.SetParent(_rig.transform, false);
            _light = lamp.AddComponent<Light>();
            _light.enabled = false;
            _light.type = LightType.Directional;
            _light.color = Color.white;
            _light.intensity = LampStrength;
            _light.shadows = LightShadows.None;
            _light.GetUniversalAdditionalLightData().renderingLayers = uint.MaxValue;
            _rig.SetActive(true);
        }

        private static int FreeLayer()
        {
            // The first eight are the engine's own.
            for (int layer = 31; layer > 7; layer--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                    return layer;
            throw new InvalidOperationException("Every layer is in use.");
        }

        /// <summary>
        /// The game gives the grass that is due to whichever camera is drawn next, unless it has this tag (TerrainGrassRenderer). The
        /// hole's own would be without for a frame.
        /// </summary>
        private void KeepGrassAway(GameObject camera)
        {
            try
            {
                camera.tag = "No Grass";
                _hasTag = true;
            }
            catch (UnityException)
            {
                // This version of the game has no such tag, so it can't ask for it.
            }
        }

        private static RenderTexture Film(string name)
        {
            var film = new RenderTexture(PortraitPicture.Shot, PortraitPicture.Shot, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = name, antiAliasing = 1 };
            if (film.Create())
                return film;
            Object.Destroy(film);
            throw new InvalidOperationException("There is no texture to draw in.");
        }

        /// <summary>Pictures a double as they stand there now.</summary>
        internal PortraitPicture Take(StandIn who)
        {
            NotPutBack = null;
            PortraitView view = default;
            SphericalHarmonicsL2 around = RenderSettings.ambientProbe;
            var back = new PutBack();
            try
            {
                back.Add(who.GetUp);
                Sitter sitter = who.Sit();
                view = Aim(sitter);
                Set(sitter, back);
                Light(back);
                Shoot(Color.black, Color.white, _black);
                Shoot(Color.white, Color.black, _white);
            }
            finally
            {
                Exception problem = back.All();
                if (problem != null)
                    NotPutBack = MessageTally.Causes(problem);
                else if (RenderSettings.ambientProbe != around)
                    NotPutBack = "the light of the surroundings";
            }
            Read(_black, _onBlack);
            Read(_white, _onWhite);
            return PortraitPicture.Make(_onBlack, _onWhite, view, _isLinear);
        }

        private PortraitView Aim(Sitter sitter)
        {
            Transform root = sitter.Root;
            PortraitView view = PortraitView.Of(root.InverseTransformPoint(sitter.Head.position), root.InverseTransformPoint(sitter.LeftShoulder.position), root.InverseTransformPoint(sitter.RightShoulder.position));
            Quaternion facing = root.rotation * view.Facing;
            _camera.transform.SetPositionAndRotation(root.TransformPoint(view.At), facing);
            _camera.fieldOfView = view.FieldOfView;
            _light.transform.rotation = facing * Rotation.FromAngles(LampYaw, LampPitch);
            return view;
        }

        /// <summary>Puts the double on the layer of their own.</summary>
        private void Set(Sitter sitter, PutBack back)
        {
            foreach (Renderer part in sitter.Parts)
            {
                GameObject on = part.gameObject;
                int layer = on.layer;
                LightProbeUsage probes = part.lightProbeUsage;
                back.Add(() =>
                {
                    on.layer = layer;
                    part.lightProbeUsage = probes;
                });
                on.layer = _layer;
                // Those of the hole know its own light.
                part.lightProbeUsage = LightProbeUsage.Off;
                if (!(part is SkinnedMeshRenderer skin))
                    continue;
                // They were just put in another pose, and the engine may have drawn them in this frame already.
                bool anew = skin.forceMatrixRecalculationPerRender;
                back.Add(() => skin.forceMatrixRecalculationPerRender = anew);
                skin.forceMatrixRecalculationPerRender = true;
            }
        }

        private void Light(PutBack back)
        {
            _lightsOff = 0;
            foreach (Light other in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (other == _light || !other.enabled)
                    continue;
                back.Add(() => other.enabled = true);
                other.enabled = false;
                _lightsOff++;
            }
            back.Add(() => _light.enabled = false);
            _light.enabled = true;

            // The hole's own ambient probe isn't touched: what the engine gives of it is already mixed with other settings, so it
            // couldn't be put back.
            float strength = RenderSettings.ambientIntensity;
            Color sky = RenderSettings.ambientSkyColor, middle = RenderSettings.ambientEquatorColor, ground = RenderSettings.ambientGroundColor;
            AmbientMode mode = RenderSettings.ambientMode;
            back.Add(() =>
            {
                RenderSettings.ambientIntensity = strength;
                (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (sky, middle, ground);
                RenderSettings.ambientMode = mode;
            });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientSkyColor = RenderSettings.ambientEquatorColor = RenderSettings.ambientGroundColor = Around;
            RenderSettings.ambientIntensity = 1;
            _around = RenderSettings.ambientProbe[0, 0];

            bool fog = RenderSettings.fog;
            back.Add(() => RenderSettings.fog = fog);
            RenderSettings.fog = false;
            // The game switches it on again for each camera, and listens for that since long before.
            back.Add(() => RenderPipelineManager.beginCameraRendering -= ClearAir);
            RenderPipelineManager.beginCameraRendering += ClearAir;
        }

        private void ClearAir(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera)
                RenderSettings.fog = false;
        }

        /// <param name="wrong">
        /// What is there before: if the engine draws nothing, without a word, nobody gets the picture of the one before them.
        /// </param>
        private void Shoot(Color ground, Color wrong, RenderTexture film)
        {
            RenderTexture active = RenderTexture.active;
            try
            {
                RenderTexture.active = film;
                GL.Clear(true, true, wrong);
                _camera.backgroundColor = ground;
                _camera.targetTexture = film;
                _camera.Render();
            }
            finally
            {
                _camera.targetTexture = null;
                RenderTexture.active = active;
            }
        }

        private void Read(RenderTexture film, byte[] to)
        {
            RenderTexture active = RenderTexture.active;
            try
            {
                RenderTexture.active = film;
                _read.ReadPixels(new Rect(0, 0, PortraitPicture.Shot, PortraitPicture.Shot), 0, 0, false);
            }
            finally
            {
                RenderTexture.active = active;
            }
            _read.GetRawTextureData<byte>().CopyTo(to);
        }

        /// <summary>For the check report: what the engine does in its own way on each computer, and with each version of the game.</summary>
        internal string Facts()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            string engine = asset == null ? "not URP"
                : FormattableString.Invariant($"{_camera.GetUniversalAdditionalCameraData().scriptableRenderer?.GetType().Name}, scale {asset.renderScale:F2}, GPU resident drawer {asset.gpuResidentDrawerMode}, light probes {asset.lightProbeSystem}, main light {asset.mainLightRenderingMode}");
            return $"on layer {_layer}, {(_isLinear ? "linear" : "gamma")} colors, {engine}, {_lightsOff} lights off, light around {Text(_around)} of {Text(AroundStrength)}{(_hasTag ? "" : ", the grass has no tag")}";
        }

        private static string Text(float number) => FormattableString.Invariant($"{number:F2}");

        internal void LetGo()
        {
            foreach (Object one in new Object[] { _rig, _black, _white, _read })
                if (one != null)
                    Object.Destroy(one);
            _rig = null;
        }
    }
}
