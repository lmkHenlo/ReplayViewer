using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ReplayViewer
{
    /// <summary>
    /// What of a double isn't drawn while the camera is at its eyes: the head and all that is worn on it, or the whole of it. It
    /// goes on casting its shadow, which nobody would miss for having no head. The game draws some parts anew whenever they
    /// change, so they are looked at in every frame, and are again as the game had them once the camera is somewhere else.
    /// </summary>
    internal sealed class OwnBody
    {
        private struct Part
        {
            internal Renderer Drawn;
            /// <summary>What the game last had it do.</summary>
            internal ShadowCastingMode Before;
        }

        private readonly GameObject _body;
        /// <summary>Adds what belongs to the head. False when that can't be told. Null when it never can.</summary>
        private readonly Func<List<Renderer>, bool> _addHead;
        private readonly Gaps _gaps;
        private readonly List<Part> _parts = new List<Part>();
        private readonly List<Renderer> _found = new List<Renderer>();
        private bool _isWhole;
        /// <summary>That all of it is hidden, as the head can't be told from it.</summary>
        private bool _told;

        internal OwnBody(GameObject body, Func<List<Renderer>, bool> addHead, Gaps gaps)
        {
            _body = body;
            _addHead = addHead;
            _gaps = gaps;
        }

        internal bool IsOn { get; private set; }

        /// <summary>For the check report: the head could be told from the rest, and so many parts are only shadows.</summary>
        internal bool HasHead { get; private set; }
        internal int Count => _parts.Count;

        /// <summary>To be called every frame while the camera is at these eyes, once the game has done all it does to the body.</summary>
        /// <param name="isWhole">All of it is hidden, with what is in its hands.</param>
        /// <param name="added">Something new hangs on the body.</param>
        internal void Hide(bool isWhole, bool added)
        {
            if (!IsOn || added || isWhole != _isWhole)
            {
                Show();
                IsOn = true;
                _isWhole = isWhole;
                Find();
            }
            for (int i = 0; i < _parts.Count; i++)
            {
                Part part = _parts[i];
                // The game lets go of a part when it puts another in its place.
                if (part.Drawn == null)
                    continue;
                ShadowCastingMode now = part.Drawn.shadowCastingMode;
                if (now == ShadowCastingMode.ShadowsOnly)
                    continue;
                part.Before = now;
                _parts[i] = part;
                part.Drawn.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        /// <summary>All of it is drawn as the game had it. Can be called any time.</summary>
        internal void Show()
        {
            IsOn = false;
            foreach (Part part in _parts)
                if (part.Drawn != null)
                    part.Drawn.shadowCastingMode = part.Before;
            _parts.Clear();
        }

        private void Find()
        {
            _found.Clear();
            HasHead = _addHead != null && FindHead();
            if (!HasHead && !_told)
                Notices.ShowMissing(GameAccess.HeadParts);
            _told |= !HasHead;
            if (_isWhole || !HasHead)
                AddMeshes();
            foreach (Renderer one in _found)
                _parts.Add(new Part { Drawn = one, Before = one.shadowCastingMode });
            _found.Clear();
        }

        private bool FindHead()
        {
            bool found = false;
            _gaps.Try(GameAccess.HeadParts, () => found = _addHead(_found));
            return found;
        }

        /// <summary>Particles go on: they come and go, and are seldom in front of the eyes.</summary>
        private void AddMeshes()
        {
            foreach (Renderer one in _body.GetComponentsInChildren<Renderer>(true))
                if ((one is SkinnedMeshRenderer || one is MeshRenderer) && !_found.Contains(one))
                    _found.Add(one);
        }
    }
}
