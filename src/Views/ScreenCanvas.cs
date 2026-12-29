using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// A display of our own that looks like the game's: copies of its parts, at the same place on the screen. The game's own
    /// stays switched off as it is, so that nothing of it runs. Copies are made while they are off and lose their scripts
    /// before they wake, so none of them listens, plays a sound or takes the original's place. It belongs to the hole's scene.
    /// </summary>
    internal sealed class ScreenCanvas
    {
        /// <summary>The scripts of the game that only do what they are told. Those of libraries that draw are kept as well.</summary>
        private static readonly HashSet<string> Kept = new HashSet<string>
        {
            "TeamColorImageHandler", "TeamColorImageAdjustment", "RailgunReticleFillBar", "RailgunReticleFillBarFullscreen", "RailgunReticleFillBarSimple",
        };
        private static readonly string[] Libraries = { "UnityEngine.UI", "TMPro", "SoftMasking", "Coffee.UIExtensions" };

        private readonly GameObject _root;
        private readonly Canvas _canvas;
        private readonly Transform _original, _workshop;
        private readonly List<GameObject> _made;
        /// <summary>The empty places of ours that stand for what the game's parts are in.</summary>
        private readonly Dictionary<Transform, Transform> _places = new Dictionary<Transform, Transform>();
        /// <summary>Which came before the others in the game's display, for all of ours. The later ones are drawn over them.</summary>
        private readonly Dictionary<Transform, int> _order = new Dictionary<Transform, int>();

        /// <summary>The pixels to one unit of the display.</summary>
        internal float Scale => _canvas.scaleFactor;

        /// <summary>How big it is, in its own units.</summary>
        internal Vector2 Size => Root.rect.size;

        private RectTransform Root => (RectTransform)_root.transform;

        /// <summary>The game's own display.</summary>
        internal Transform Original => _original;

        /// <summary>
        /// Whether something of the game's is on it, and has a place there for a copy. What is no part of a display itself, or is in
        /// something that isn't, has none.
        /// </summary>
        internal bool Has(Transform original)
        {
            for (; original != null; original = original.parent)
            {
                if (original == _original)
                    return true;
                if (!(original is RectTransform))
                    return false;
            }
            return false;
        }

        /// <summary>Where a point of a part is, from the top left of the display and in its units.</summary>
        /// <param name="at">0 for the part's left and top, 1 for its right and bottom.</param>
        internal Vector2 PointOf(RectTransform part, Vector2 at)
        {
            Rect its = part.rect;
            return PointIn(part, new Vector3(Mathf.Lerp(its.xMin, its.xMax, at.x), Mathf.Lerp(its.yMax, its.yMin, at.y), 0));
        }

        /// <summary>The same for a point as the part itself has it.</summary>
        internal Vector2 PointIn(Transform part, Vector3 inside)
        {
            Rect all = Root.rect;
            Vector3 there = Root.InverseTransformPoint(part.TransformPoint(inside));
            return new Vector2(there.x - all.xMin, all.yMax - there.y);
        }

        /// <summary>A way to the right and down on the display, as a change of the place of something within another part.</summary>
        internal Vector2 Within(Transform part, Vector2 way) => part.InverseTransformVector(Root.TransformVector(new Vector3(way.x, -way.y, 0)));

        /// <param name="made">Gets every copy, as soon as there is one.</param>
        internal ScreenCanvas(List<GameObject> made)
        {
            _made = made;
            GameplayScreenspaceUiCanvas game = Find<GameplayScreenspaceUiCanvas>();
            _original = game.transform;
            _root = new GameObject("Replay screen") { layer = game.gameObject.layer };
            _root.SetActive(false);
            _canvas = _root.AddComponent<Canvas>();
            Take(game.GetComponent<Canvas>());
            Take(game.GetComponent<CanvasScaler>());
            if (game.TryGetComponent(out CanvasAspectWidthScaler own))
            {
                var ours = _root.AddComponent<CanvasAspectWidthScaler>();
                ours.minAspectScaleHeight = own.minAspectScaleHeight;
                ours.belowAspectWidthValue = own.belowAspectWidthValue;
            }
            _places.Add(_original, _root.transform);
            var workshop = new GameObject("Workshop");
            workshop.SetActive(false);
            _workshop = workshop.transform;
            _workshop.SetParent(_root.transform, false);
            _root.SetActive(true);
        }

        private void Take(Canvas from)
        {
            _canvas.renderMode = from.renderMode;
            _canvas.worldCamera = from.worldCamera;
            _canvas.planeDistance = from.planeDistance;
            _canvas.sortingLayerID = from.sortingLayerID;
            _canvas.sortingOrder = from.sortingOrder;
            _canvas.targetDisplay = from.targetDisplay;
            _canvas.pixelPerfect = from.pixelPerfect;
            _canvas.additionalShaderChannels = from.additionalShaderChannels;
        }

        private void Take(CanvasScaler from)
        {
            var scaler = _root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = from.uiScaleMode;
            scaler.referencePixelsPerUnit = from.referencePixelsPerUnit;
            scaler.scaleFactor = from.scaleFactor;
            scaler.referenceResolution = from.referenceResolution;
            scaler.screenMatchMode = from.screenMatchMode;
            scaler.matchWidthOrHeight = from.matchWidthOrHeight;
            scaler.physicalUnit = from.physicalUnit;
            scaler.fallbackScreenDPI = from.fallbackScreenDPI;
            scaler.defaultSpriteDPI = from.defaultSpriteDPI;
            scaler.dynamicPixelsPerUnit = from.dynamicPixelsPerUnit;
        }

        /// <summary>One of the hole's scene, whether it is on or not.</summary>
        internal static T Find<T>() where T : Component
        {
            T[] all = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return all.Length > 0 ? all[0] : throw new InvalidOperationException($"The hole's scene has no {typeof(T).Name}.");
        }

        /// <summary>
        /// A copy that is still off and has its scripts, which say what is what in it. It is to be given to <see cref="Show"/>.
        /// </summary>
        internal T Copy<T>(T original) where T : Component
        {
            GameObject copy = Object.Instantiate(original.gameObject, _workshop, false);
            _made.Add(copy);
            return copy.GetComponent<T>();
        }

        /// <summary>Takes what a copy mustn't have off it, and puts it on the display where the original is, or in another part.</summary>
        /// <param name="within">What the original is in, or what the copies of a model of the game's go in.</param>
        /// <param name="order">The original's number there.</param>
        internal void Show(GameObject copy, Transform within, int order = int.MaxValue)
        {
            // The game hides parts by these, for its menus as well as for good.
            foreach (UiVisibilityController hides in copy.GetComponentsInChildren<UiVisibilityController>(true))
                if (hides.TryGetComponent(out CanvasGroup group))
                    group.alpha = 1;
            Strip.Scripts(copy, IsKept);
            // The mouse is for the viewer.
            foreach (Graphic graphic in copy.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            Put(copy.transform, PlaceOf(within), order);
            copy.SetActive(true);
        }

        /// <summary>Parts can be made at any time, and still go where the game has them among the others.</summary>
        private void Put(Transform part, Transform within, int order)
        {
            part.SetParent(within, false);
            _order[part] = order;
            for (int i = 0; i < within.childCount - 1; i++)
                if (_order.TryGetValue(within.GetChild(i), out int other) && other > order)
                {
                    part.SetSiblingIndex(i);
                    return;
                }
        }

        private static bool IsKept(Type script) => Kept.Contains(script.Name) || Array.Exists(Libraries, library => IsIn(script.Namespace, library));

        private static bool IsIn(string space, string library) =>
            space != null && space.StartsWith(library, StringComparison.Ordinal) && (space.Length == library.Length || space[library.Length] == '.');

        /// <summary>Where a part is comes from all that it is in, so that is made as well, empty.</summary>
        private Transform PlaceOf(Transform original)
        {
            // Something of ours already.
            if (original.IsChildOf(_root.transform))
                return original;
            if (_places.TryGetValue(original, out Transform place))
                return place;
            if (original.parent == null)
                throw new InvalidOperationException($"{original.name} isn't on the game's display.");
            var from = (RectTransform)original;
            var made = (RectTransform)new GameObject(original.name, typeof(RectTransform)) { layer = original.gameObject.layer }.transform;
            Put(made, PlaceOf(original.parent), original.GetSiblingIndex());
            made.anchorMin = from.anchorMin;
            made.anchorMax = from.anchorMax;
            made.pivot = from.pivot;
            made.sizeDelta = from.sizeDelta;
            made.anchoredPosition = from.anchoredPosition;
            made.localRotation = from.localRotation;
            made.localScale = from.localScale;
            _places.Add(original, made);
            return made;
        }

        /// <summary>What fades all of ours that is in a part of the game's display.</summary>
        internal CanvasGroup Group(Transform original)
        {
            GameObject place = PlaceOf(original).gameObject;
            return place.TryGetComponent(out CanvasGroup there) ? there : place.AddComponent<CanvasGroup>();
        }

        /// <summary>A private field of one of the game's scripts.</summary>
        internal static T Part<T>(object script, string field)
        {
            Type type = script.GetType();
            FieldInfo found = GameAccess.Field(type.Name, field) ?? throw new MissingFieldException(type.Name, field);
            return (T)found.GetValue(script);
        }

        internal void LetGo()
        {
            if (_root != null)
                Object.Destroy(_root);
        }
    }
}
