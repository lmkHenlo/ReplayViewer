using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The item slots, or the seats of a cart, and the swing's angle. The keys beside them aren't shown, as they do something
    /// else in a replay.
    /// </summary>
    internal sealed class ItemSlots : CopiedPart
    {
        private const string NoItems = "This replay doesn't have the items of other players.";
        /// <summary>What can't be used is at half strength.</summary>
        private const float Grey = .5f;

        private readonly ScreenKit _kit;
        private readonly Key[] _large, _small;
        private readonly CanvasGroup _items, _swing, _angleBeside;
        private readonly TMP_Text _angle, _smallAngle;
        private readonly Image _angleFill;
        private readonly Sprite[] _seats;
        private readonly float _fadeIn, _fadeOut;
        private readonly ClubIcons _clubs;
        private int _shownAngle = -1;

        /// <summary>One slot, and what was set on it last.</summary>
        private sealed class Key
        {
            private readonly GameObject _whole, _name;
            private readonly Image _icon;
            private readonly RectTransform _frame, _usesParent;
            private readonly Image _use;
            private readonly float _gap, _growth;
            private readonly Vector2 _size;
            private readonly CanvasGroup _selected;
            /// <summary>Null for the small ones, which have no names.</summary>
            private readonly TMP_Text _nameText;
            private readonly List<Image> _uses = new List<Image>();
            private int _left = -1, _maxUses, _named = Unnamed;
            private const int Unnamed = -1, ClubName = 0;

            internal Key(HotkeyUi original, HotkeyUi copy)
            {
                _whole = copy.gameObject;
                _icon = ScreenCanvas.Part<Image>(copy, "icon");
                _frame = ScreenCanvas.Part<RectTransform>(copy, "rectTransform");
                _usesParent = ScreenCanvas.Part<RectTransform>(copy, "usesParent");
                _use = ScreenCanvas.Part<Image>(copy, "useTemplate");
                _gap = ScreenCanvas.Part<float>(copy, "useNormalizedSpacing");
                _growth = ScreenCanvas.Part<float>(copy, "selectScale");
                _selected = ScreenCanvas.Part<CanvasGroup>(copy, "selected");
                // The game's own can be grown by now. It remembers what it was.
                _size = ScreenCanvas.Part<bool>(original, "isInitialized") ? ScreenCanvas.Part<Vector2>(original, "defaultSize") : _frame.sizeDelta;
                ScreenCanvas.Part<Image>(copy, "disarmed").enabled = false;
                var prompt = ScreenCanvas.Part<Image>(copy, "buttonPrompt");
                if (prompt != null)
                    prompt.gameObject.SetActive(false);
                var name = ScreenCanvas.Part<LocalizeStringEvent>(copy, "nameLocalizeStringEvent");
                if (name == null)
                    return;
                _name = name.gameObject;
                _nameText = name.GetComponent<TMP_Text>();
            }

            internal bool IsThere => _whole.activeSelf;
            internal bool IsGrown => _frame.sizeDelta != _size;

            /// <summary>Where it ends on the display when it isn't grown.</summary>
            internal Vector2 Bottom(ScreenCanvas canvas)
            {
                Rect its = _frame.rect;
                return canvas.PointIn(_frame, new Vector3(its.center.x, its.yMin + _frame.pivot.y * (_frame.sizeDelta.y - _size.y), 0));
            }

            /// <param name="grown">How far it has grown for being selected.</param>
            internal void Show(in ItemSlot slot, Sprite icon, float grown, bool hasName)
            {
                bool isThere = slot.Kind != SlotKind.None;
                if (_whole.activeSelf != isThere)
                    _whole.SetActive(isThere);
                if (!isThere)
                    return;
                _icon.gameObject.SetActive(icon != null);
                if (icon != null)
                    _icon.sprite = icon;
                Color colour = _icon.color;
                colour.a = slot.IsGrey ? Grey : 1;
                _icon.color = colour;
                _frame.sizeDelta = _size * Mathf.Lerp(1, _growth, grown);
                _selected.alpha = grown;
                ShowUses(slot);
                if (_name == null)
                    return;
                int named = !hasName ? Unnamed : slot.Kind == SlotKind.Club ? ClubName : slot.Kind == SlotKind.Item && slot.Item > 0 ? slot.Item : Unnamed;
                _name.SetActive(named != Unnamed);
                if (named == _named || named == Unnamed)
                    return;
                _named = named;
                _nameText.text = NameOf(named);
            }

            private static string NameOf(int item)
            {
                LocalizedString name = item == ClubName ? GameManager.UiSettings.GolfClubLocalizedName
                    : GameManager.AllItems.TryGetItemData((ItemType)item, out ItemData data) ? data.LocalizedName : null;
                return name == null ? "" : name.GetLocalizedString();
            }

            /// <summary>As HotkeyUi.SetUses does it: so many bars as are left, of the width that all of them have room for.</summary>
            private void ShowUses(in ItemSlot slot)
            {
                if (slot.Uses == _left && slot.MaxUses == _maxUses)
                    return;
                _left = slot.Uses;
                _maxUses = slot.MaxUses;
                _usesParent.gameObject.SetActive(slot.MaxUses > 0);
                if (slot.MaxUses == 0)
                    return;
                float width = (1 - _gap * (slot.MaxUses - 1)) / slot.MaxUses;
                for (int i = 0; i < slot.Uses; i++)
                {
                    if (i == _uses.Count)
                        _uses.Add(UnityEngine.Object.Instantiate(_use, _usesParent));
                    RectTransform bar = _uses[i].rectTransform;
                    bar.gameObject.SetActive(true);
                    bar.anchorMin = new Vector2(i * (width + _gap), bar.anchorMin.y);
                    bar.anchorMax = new Vector2(i * (width + _gap) + width, bar.anchorMax.y);
                }
                for (int i = slot.Uses; i < _uses.Count; i++)
                    _uses[i].gameObject.SetActive(false);
            }
        }

        internal ItemSlots(ScreenKit kit)
        {
            _kit = kit;
            Hotkeys original = ScreenCanvas.Find<Hotkeys>(), copy = kit.Canvas.Copy(original);
            Shown = copy.gameObject;
            _large = Keys(original, copy, "hotkeyUis");
            _small = Keys(original, copy, "hotkeyPreviewUis");
            _items = ScreenCanvas.Part<CanvasGroup>(copy, "inventoryGroup");
            _swing = ScreenCanvas.Part<CanvasGroup>(copy, "swingGroup");
            _angleBeside = ScreenCanvas.Part<CanvasGroup>(copy, "inventoryPitchGroup");
            _angle = ScreenCanvas.Part<TMP_Text>(copy, "swingPitchLabel");
            _smallAngle = ScreenCanvas.Part<TMP_Text>(copy, "inventoryPitchLabel");
            _angleFill = ScreenCanvas.Part<Image>(copy, "swingPitchFill");
            _seats = ScreenCanvas.Part<Sprite[]>(copy, "golfCartSeatIcons");
            _fadeIn = ScreenCanvas.Part<float>(copy, "inventoryPitchFadeInTime");
            _fadeOut = ScreenCanvas.Part<float>(copy, "inventoryPitchFadeOutTime");
            _clubs = new ClubIcons(kit.Hole, ScreenCanvas.Part<Sprite>(copy, "defaultGolfClubIcon"));
            ScreenCanvas.Part<Image>(copy, "cycleLeftButtonPrompt").gameObject.SetActive(false);
            ScreenCanvas.Part<Image>(copy, "cycleRightButtonPrompt").gameObject.SetActive(false);
            ScreenCanvas.Part<CanvasGroup>(copy, "swingButtonPromptsGroup").alpha = 0;
            kit.Canvas.Show(Shown, original.transform.parent, original.transform.GetSiblingIndex());
            Moved = new[] { new MovedPart(kit.Canvas, Shown.transform, BottomOfSlots, ViewerLook.SlotsBottom) };
            // Asked for behind the loading screen, so that they are usually there when somebody looks. Last, as nobody lets go of
            // them when this fails.
            if (kit.Others.HasItems)
                foreach (PlayerRecord player in kit.Hole.Info.Players)
                    _clubs.Of(player.Id);
        }

        private static Key[] Keys(Hotkeys original, Hotkeys copy, string field)
        {
            HotkeyUi[] from = ScreenCanvas.Part<HotkeyUi[]>(original, field), to = ScreenCanvas.Part<HotkeyUi[]>(copy, field);
            var keys = new Key[to.Length];
            for (int i = 0; i < to.Length; i++)
                keys[i] = new Key(from[i], to[i]);
            return keys;
        }

        /// <summary>
        /// Of the lowest of them. One that is selected has grown, and may stand lower for it, so another one counts if there is
        /// one, and else the size that it had.
        /// </summary>
        private Vector2 BottomOfSlots()
        {
            var lowest = new Vector2(float.NaN, float.NaN);
            bool isGrown = true;
            foreach (Key key in _large)
            {
                if (!key.IsThere || key.IsGrown && !isGrown)
                    continue;
                Vector2 bottom = key.Bottom(_kit.Canvas);
                if (isGrown && !key.IsGrown || !(bottom.y <= lowest.y))
                    lowest = bottom;
                isGrown = key.IsGrown;
            }
            return lowest;
        }

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (whose.LacksItems)
                Notices.SayOnce(NoItems, NoItems);
            ScreenTrack screen = whose.Slots;
            HotbarState now = screen == null ? default : HotbarState.At(screen, time, _fadeIn, _fadeOut);
            if (!Switch(now.IsThere))
                return;
            _swing.alpha = now.SwingAlpha;
            _items.alpha = 1 - now.SwingAlpha;
            _angleBeside.alpha = now.AngleAlpha;
            _angleFill.fillAmount = now.AngleFill;
            if (now.Angle != _shownAngle)
            {
                _shownAngle = now.Angle;
                _angle.text = _smallAngle.text = now.Angle.ToString(CultureInfo.InvariantCulture) + "°";
            }
            int player = whose.Player?.Id ?? 0;
            for (int i = 0; i < _large.Length; i++)
            {
                ItemSlot slot = HotbarState.Slot(screen, time, i);
                // Your own are as they were.
                if (whose.Saved == null && !IsKnown(slot))
                    slot = new ItemSlot { Kind = SlotKind.Empty };
                _large[i].Show(slot, IconOf(slot, i, player), HotbarState.Grown(screen, time, i), now.HasNames && i == now.Selected);
            }
            for (int i = 0; i < _small.Length; i++)
            {
                ItemSlot slot = HotbarState.SmallSlot(screen, time, i);
                _small[i].Show(slot, IconOf(slot, i, player), 0, false);
            }
            // Once it is known which slots there are.
            MakeRoom(_kit.HasPanels);
        }

        /// <summary>False for an item that this version of the game doesn't have.</summary>
        private static bool IsKnown(in ItemSlot slot) => slot.Kind != SlotKind.Item || GameManager.AllItems.TryGetItemData((ItemType)slot.Item, out _);

        /// <summary>Null for an empty slot, and for an item that this version of the game doesn't have.</summary>
        private Sprite IconOf(in ItemSlot slot, int at, int player)
        {
            switch (slot.Kind)
            {
                case SlotKind.Club:
                    return _clubs.Of(player);
                case SlotKind.Seat:
                    return _seats.Length == 0 ? null : _seats[Math.Min(at, _seats.Length - 1)];
                case SlotKind.Unknown:
                    return GameManager.UiSettings.UnknownItemIcon;
                case SlotKind.Item:
                    return GameManager.AllItems.TryGetItemData((ItemType)slot.Item, out ItemData item) ? item.Icon : null;
                default:
                    return null;
            }
        }

        internal override void LetGo()
        {
            base.LetGo();
            _clubs?.LetGo();
        }
    }
}
