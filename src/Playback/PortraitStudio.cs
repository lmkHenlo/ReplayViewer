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

    /// <summary>How a portrait is taken.</summary>
    internal enum PortraitWay
    {
        /// <summary>On black and on white, by a camera that the game's ambient occlusion leaves alone.</summary>
        Shots,
        /// <summary>
        /// On black by a camera like the game's own, and a mask in place of white. An effect that darkens all where nobody is does
        /// no harm there.
        /// </summary>
        Mask
    }

    /// <summary>
    /// Takes the shots that portraits are made of, with a camera and a light of its own. A double is made ready in one frame and
    /// pictured in the next, as the engine draws some things by copies of their places and layers that it only renews at the end
    /// of a frame. Between the two only the double itself is changed. What is the hole's, its lights and its fog, is changed for
    /// the shots alone and put back before the frame goes on.
    /// </summary>
    internal sealed class PortraitStudio
    {
        private const float Near = .3f, Far = 20;
        /// <summary>
        /// How much light comes from everywhere, and how much from the lamp. Together it is a bit more than what it takes to see
        /// colours as they are.
        /// </summary>
        private const float AroundStrength = .45f, LampStrength = .7f;
        /// <summary>
        /// Where they stand, in metres: high above every hole, away from its reflections and whatever else goes by the place. They
        /// take turns at two spots, so that whoever was pictured last can't be in the next picture even if the engine still has
        /// them on this layer: the camera is 5 m away and sees no further than 20.
        /// </summary>
        private const float High = 500, Apart = 50;
        /// <summary>
        /// Where the shaders have the light from everywhere, for red, green and blue: the last number is what is even on all sides,
        /// and the others are how it differs. The last one is how much of the lamps' light the hole's own shade lets through.
        /// </summary>
        private static readonly int[] EvenLight = { Shader.PropertyToID("unity_SHAr"), Shader.PropertyToID("unity_SHAg"), Shader.PropertyToID("unity_SHAb") };
        private static readonly int Unshaded = Shader.PropertyToID("unity_ProbesOcclusion");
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
        /// <summary>The red of the hole's own light from everywhere. Nobody should be seen in it.</summary>
        private float _around;
        /// <summary>The layers that the game's renderer draws, or null when that can't be told.</summary>
        private (int Opaque, int Transparent)? _drawn;
        /// <summary>What was changed of the double who is ready.</summary>
        private readonly PutBack _ready = new PutBack();
        private Sitter _sitter;
        private PortraitView _view;
        private readonly MaskPainter _painter = new MaskPainter();
        /// <summary>What the engine says that the camera was, for each kind of shot.</summary>
        private readonly List<CameraType> _cameras = new List<CameraType>();
        private bool _atSecond;

        /// <summary>What isn't as it was before. Null when all is, as it should be.</summary>
        internal string NotPutBack { get; private set; }

        /// <summary>For the check report: what there is to say of the last mask. Empty after two shots.</summary>
        internal string HowMasked { get; private set; } = "";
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
            try
            {
                _drawn = RendererFacts.Layers();
            }
            catch (Exception)
            {
                // An update can have changed how it is asked. Nearly all renderers draw every layer.
            }
            _around = RenderSettings.ambientProbe[0, 0];
            _layer = FreeLayer(_drawn.HasValue ? _drawn.Value.Opaque & _drawn.Value.Transparent : -1);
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
            // URP reads these only for the mask's camera, which is like the game's own. One of reflections has them as they are
            // from the start, which is the same but for the shadows, and the lamp throws none.
            UniversalAdditionalCameraData more = _camera.GetUniversalAdditionalCameraData();
            more.renderPostProcessing = false;
            more.renderShadows = false;
            more.antialiasing = AntialiasingMode.None;
            more.dithering = false;
            more.stopNaN = false;
            more.allowXRRendering = false;
            // By these the game's own effects are set up, and would be anew for one that is somewhere else. For one of reflections
            // only the game's fog reads them.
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

        /// <param name="drawn">The layers it can be.</param>
        private static int FreeLayer(int drawn)
        {
            // The first eight are the engine's own.
            for (int layer = 31; layer > 7; layer--)
                if ((drawn >> layer & 1) != 0 && string.IsNullOrEmpty(LayerMask.LayerToName(layer)))
                    return layer;
            throw new InvalidOperationException(drawn == -1 ? "Every layer is in use." : "The game's renderer draws no layer that is free.");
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

        /// <summary>Makes a double ready. The shots come a frame later.</summary>
        internal void Ready(StandIn who)
        {
            try
            {
                _ready.Add(who.GetUp);
                _sitter = who.Sit();
                Place(_sitter.Root);
                _view = Aim(_sitter);
                foreach (Renderer part in _sitter.Parts)
                    Set(part);
            }
            catch
            {
                Release();
                throw;
            }
        }

        /// <summary>
        /// Pictures the double who is ready. They stay so, for another way, until they are released. The hole is as before after
        /// each.
        /// </summary>
        internal PortraitPicture Take(PortraitWay way)
        {
            SphericalHarmonicsL2 around = RenderSettings.ambientProbe;
            var hole = new PutBack();
            try
            {
                Light(hole);
                // The game's ambient occlusion comes over the whole picture, and is black where nothing is drawn. It leaves out the
                // cameras of reflections, and what is drawn then doesn't look for it, either.
                Be(way == PortraitWay.Shots ? CameraType.Reflection : CameraType.Game);
                Shoot(Color.black, Color.white, _black);
                if (way == PortraitWay.Shots)
                    Shoot(Color.white, Color.black, _white);
                else
                    Mask();
            }
            finally
            {
                Undo(hole);
                // Nothing here touches it, but a hole in another light would be the worst that can happen.
                if (RenderSettings.ambientProbe != around)
                    NotPutBack ??= "the light of the surroundings";
            }
            Read(_black, _onBlack);
            Read(_white, _onWhite);
            HowMasked = "";
            if (way == PortraitWay.Shots)
                return PortraitPicture.Make(_onBlack, _onWhite, _view, _isLinear);
            PortraitMask mask = PortraitMask.Fill(_onBlack, _onWhite, _isLinear);
            HowMasked = FormattableString.Invariant($", {_painter.Words()}, the mask fits by {mask.Fit * 100:F0}%{(mask.IsUpsideDown ? " and was upside down" : "")}");
            return PortraitPicture.Make(_onBlack, _onWhite, _view, _isLinear, mask.Problem);
        }

        private void Be(CameraType type)
        {
            _camera.cameraType = type;
            if (!_cameras.Contains(_camera.cameraType))
                _cameras.Add(_camera.cameraType);
        }

        /// <summary>The double who is ready is as before.</summary>
        internal void Release()
        {
            _sitter = null;
            Undo(_ready);
        }

        private void Undo(PutBack changes)
        {
            Exception problem = changes.All();
            if (problem != null)
                NotPutBack ??= MessageTally.Causes(problem);
        }

        private void Place(Transform root)
        {
            Vector3 place = root.position;
            _ready.Add(() =>
            {
                if (root != null)
                    root.position = place;
            });
            root.position = new Vector3(0, High, _atSecond ? Apart : 0);
            _atSecond = !_atSecond;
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

        /// <summary>Puts a part of the double on the layer of their own, and in a light of their own.</summary>
        private void Set(Renderer part)
        {
            GameObject on = part.gameObject;
            int layer = on.layer;
            LightProbeUsage probes = part.lightProbeUsage;
            ReflectionProbeUsage reflections = part.reflectionProbeUsage;
            _ready.Add(() =>
            {
                // The hole can be gone by then.
                if (part == null)
                    return;
                on.layer = layer;
                part.lightProbeUsage = probes;
                part.reflectionProbeUsage = reflections;
            });
            on.layer = _layer;
            part.lightProbeUsage = LightProbeUsage.CustomProvided;
            // What shines would mirror the hole.
            part.reflectionProbeUsage = ReflectionProbeUsage.Off;
            // One for a single material hides the one for all of them.
            int materials = part.HasPropertyBlock() ? part.sharedMaterials.Length : 0;
            for (int i = -1; i < materials; i++)
                SetLight(part, i);
            if (!(part is SkinnedMeshRenderer skin))
                return;
            // So that the shots have them as they stand then, whatever the engine has worked out before.
            bool anew = skin.forceMatrixRecalculationPerRender;
            _ready.Add(() =>
            {
                if (skin != null)
                    skin.forceMatrixRecalculationPerRender = anew;
            });
            skin.forceMatrixRecalculationPerRender = true;
        }

        /// <summary>
        /// Puts the light from everywhere among the values that a part has for itself. With <see cref="LightProbeUsage.CustomProvided"/>
        /// the engine takes it from there, and whatever isn't given is none, so the hole's own needn't be touched for it.
        /// </summary>
        /// <param name="material">Which one, or -1 for all of them.</param>
        private void SetLight(Renderer part, int material)
        {
            MaterialPropertyBlock before = ValuesOf(part, material);
            if (before.isEmpty && material >= 0)
                return;
            _ready.Add(() =>
            {
                if (part != null)
                    SetValues(part, material, before.isEmpty ? null : before);
            });
            MaterialPropertyBlock values = ValuesOf(part, material);
            foreach (int color in EvenLight)
                values.SetVector(color, new Vector4(0, 0, 0, AroundStrength));
            values.SetVector(Unshaded, Vector4.one);
            SetValues(part, material, values);
        }

        /// <summary>A copy of the values that a part has for itself.</summary>
        private static MaterialPropertyBlock ValuesOf(Renderer part, int material)
        {
            var values = new MaterialPropertyBlock();
            if (material < 0)
                part.GetPropertyBlock(values);
            else
                part.GetPropertyBlock(values, material);
            return values;
        }

        private static void SetValues(Renderer part, int material, MaterialPropertyBlock values)
        {
            if (material < 0)
                part.SetPropertyBlock(values);
            else
                part.SetPropertyBlock(values, material);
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
        private void Shoot(Color ground, Color wrong, RenderTexture film) => Draw(film, wrong, () =>
        {
            _camera.backgroundColor = ground;
            _camera.targetTexture = film;
            _camera.Render();
        });

        /// <summary>After the shot on black, for which the engine has worked out how they stand.</summary>
        private void Mask() => Draw(_white, Color.black, () => _painter.Draw(_camera, _sitter.Parts, _white));

        private void Draw(RenderTexture film, Color before, Action draw)
        {
            RenderTexture active = RenderTexture.active;
            try
            {
                RenderTexture.active = film;
                GL.Clear(true, true, before);
                draw();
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
            return $"on layer {_layer}, {(_isLinear ? "linear" : "gamma")} colors, {engine}, {_lightsOff} lights off, the hole's light around {FormattableString.Invariant($"{_around:F2}")}, {Drawn()}, camera {(_cameras.Count > 0 ? string.Join(" and ", _cameras) : "never used")}, {Effects()}{(_hasTag ? "" : ", the grass has no tag")}";
        }

        private string Drawn() => _drawn.HasValue ? $"layers drawn {_drawn.Value.Opaque:X8} and {_drawn.Value.Transparent:X8}" : "it can't be told which layers are drawn";

        /// <summary>It is asked by names that an update can change, and the rest is worth more.</summary>
        private static string Effects()
        {
            try
            {
                return RendererFacts.Effects();
            }
            catch (Exception e)
            {
                return $"no word of its effects ({MessageTally.Causes(e)})";
            }
        }

        /// <summary>Can be called any time, also while somebody is ready.</summary>
        internal void LetGo()
        {
            Release();
            _painter.LetGo();
            foreach (Object one in new Object[] { _rig, _black, _white, _read })
                if (one != null)
                    Object.Destroy(one);
            _rig = null;
        }
    }
}
