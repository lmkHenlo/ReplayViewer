using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ReplayViewer
{
    /// <summary>What the game's usual renderer does. A new camera has that one.</summary>
    internal static class RendererFacts
    {
        private const string Occlusion = "HTraceAORendererFeature", OcclusionSettings = "HTraceAO.Rendering.Shared.Data.Public.HTraceAOSettings";

        private static UniversalRendererData Usual()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset))
                return null;
            int usual = Array.IndexOf(asset.renderers.ToArray(), asset.scriptableRenderer);
            return usual < 0 ? null : asset.rendererDataList.ToArray()[usual] as UniversalRendererData;
        }

        /// <summary>The layers that it draws, or null when that can't be told. Whatever a camera sees, what isn't on them is left out.</summary>
        internal static (int Opaque, int Transparent)? Layers()
        {
            UniversalRendererData data = Usual();
            return data == null ? ((int, int)?)null : (data.opaqueLayerMask, data.transparentLayerMask);
        }

        /// <summary>For the check report: its effects that are on. The game's ambient occlusion comes over all that a camera draws, so it is told apart.</summary>
        internal static string Effects()
        {
            UniversalRendererData data = Usual();
            if (data == null)
                return "it can't be told which effects are on";
            string occlusion = "no HTrace";
            var others = new List<string>();
            foreach (ScriptableRendererFeature feature in data.rendererFeatures)
            {
                if (feature == null)
                    continue;
                string name = feature.GetType().Name;
                if (name == Occlusion)
                    occlusion = "HTrace " + (feature.isActive ? HowItOccludes(feature.GetType().Assembly) : "off");
                else if (feature.isActive)
                    others.Add(name);
            }
            return $"ambient occlusion: {occlusion}, other effects: {(others.Count > 0 ? string.Join(" ", others) : "none")}";
        }

        /// <summary>Asked by name, so that nothing else depends on it.</summary>
        private static string HowItOccludes(Assembly its)
        {
            object all = its.GetType(OcclusionSettings)?.GetProperty("ActiveProfile")?.GetValue(null);
            object general = Value(all, "GeneralSettings");
            return general == null ? "on" : $"{Value(general, "AmbientOcclusionMode")} {Value(general, "InjectionPoint")}";
        }

        private static object Value(object of, string field) => of?.GetType().GetField(field)?.GetValue(of);
    }
}
