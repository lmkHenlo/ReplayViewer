using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Components;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// The column of buttons in the main menu. It is read before anything has been changed in it, and always fitted from what
    /// was read then: another mod can have made room for a button of its own by the time this one is there. When the column
    /// isn't what is expected here, it is left as it is.
    /// </summary>
    internal sealed class ButtonColumn
    {
        /// <summary>The button that ours is a copy of, and goes above.</summary>
        private const string Model = "Settings";

        private readonly Transform _column;
        /// <summary>Null when the column isn't as expected: then only a button is added.</summary>
        private MenuColumn _game;
        private readonly VerticalLayoutGroup _layout;
        /// <summary>What keeps the first button away from the logo.</summary>
        private RectTransform _spacer;
        private float _spacerHeight, _letters;
        /// <summary>How high all is that is above the spacer: the logo.</summary>
        private float _aboveSpacer;
        private int _above, _below, _gaps;
        /// <summary>How wide the game's own buttons are before its language makes them wider.</summary>
        private readonly Dictionary<Transform, float> _widths = new Dictionary<Transform, float>();

        // What everything was like before it was fitted last, for when that fails.
        private readonly List<(RectTransform Part, Vector2 Size)> _sizes = new List<(RectTransform, Vector2)>();
        private readonly List<(TMP_Text Label, float Size, float Most, float Least)> _texts = new List<(TMP_Text, float, float, float)>();
        private float _gap;
        private int _paddingAbove, _paddingBelow;

        // What it was fitted for last.
        private readonly List<Transform> _fitted = new List<Transform>(), _now = new List<Transform>();
        private string _language;

        internal ButtonColumn(MainMenu menu)
        {
            _column = GameAccess.MenuFields.StartGame(menu).transform.parent;
            if (_column.TryGetComponent(out _layout))
                Read();
        }

        private void Read()
        {
            Find(_now);
            if (_now.Count < 2 || _layout.childControlHeight || _layout.childControlWidth || _layout.childForceExpandHeight)
                return;
            float height = ((RectTransform)_now[0]).sizeDelta.y;
            var slots = new Slot[_now.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                var button = (RectTransform)_now[i];
                if (button.sizeDelta.y != height || !button.TryGetComponent(out MainMenuButton own))
                    return;
                // A button that woke up before the menu did can have another width by now, for the game's language. It keeps its own.
                float kept = GameAccess.MenuFields.OwnWidth(own), width = kept > 0 ? kept : button.sizeDelta.x;
                slots[i] = new Slot(i * (height + _layout.spacing), width);
                _widths[button] = width;
            }
            int first = _now[0].GetSiblingIndex();
            TMP_Text text = _now[0].GetComponentInChildren<TMP_Text>(true);
            if (first == 0 || text == null || height <= 0)
                return;
            _spacer = (RectTransform)_column.GetChild(first - 1);
            // It has to be an empty part that is there for nothing else.
            if (_spacer.childCount > 0 || _spacer.TryGetComponent(out Graphic _) || !_spacer.gameObject.activeSelf)
                return;
            for (int i = 1; i <= first; i++)
                if (_column.GetChild(i).gameObject.activeSelf)
                    _gaps++;
            _spacerHeight = _spacer.sizeDelta.y;
            _aboveSpacer = HeightAboveSpacer();
            float letters = GameAccess.MenuFields.OwnLetters(_now[0].GetComponent<MainMenuButton>());
            _letters = letters > 0 ? letters : text.fontSize;
            _above = _layout.padding.top;
            _below = _layout.padding.bottom;
            _game = new MenuColumn(slots, height, _layout.spacing);
        }

        /// <summary>
        /// The menu itself is on top: none of its screens and no message is. The column and the whole menu each have a part
        /// that says so, and either can have come first.
        /// </summary>
        internal bool IsOnTop
        {
            get
            {
                if (_column != null)
                    foreach (MenuNavigation menu in _column.GetComponentsInParent<MenuNavigation>())
                        if (menu.IsAtTopOfStack())
                            return true;
                return false;
            }
        }

        private float HeightAboveSpacer()
        {
            float height = 0;
            for (int i = _spacer.GetSiblingIndex() - 1; i >= 0; i--)
                if (_column.GetChild(i) is RectTransform part && part.gameObject.activeSelf)
                    height += part.sizeDelta.y;
            return height;
        }

        /// <summary>The buttons that show, from the top.</summary>
        private void Find(List<Transform> into)
        {
            into.Clear();
            for (int i = 0; i < _column.childCount; i++)
            {
                Transform child = _column.GetChild(i);
                if (child.gameObject.activeSelf && child.TryGetComponent(out Button _))
                    into.Add(child);
            }
        }

        /// <summary>Puts a button of ours above the settings, made from theirs.</summary>
        internal void Add(string text, UnityEngine.Events.UnityAction pressed)
        {
            Transform model = _column.Find(Model);
            if (model == null || !model.TryGetComponent(out Button _))
            {
                Find(_now);
                model = _now[_now.Count - 1];
            }
            // Its scripts wake up only once it is ours.
            var workshop = new GameObject("Replay Viewer workshop");
            workshop.SetActive(false);
            try
            {
                GameObject copy = Object.Instantiate(model.gameObject, workshop.transform, false);
                copy.name = text;
                foreach (LocalizeStringEvent translates in copy.GetComponentsInChildren<LocalizeStringEvent>(true))
                    Object.DestroyImmediate(translates);
                foreach (TMP_Text label in copy.GetComponentsInChildren<TMP_Text>(true))
                    label.text = text;
                Button button = copy.GetComponent<Button>();
                // The game's calls are saved in the event itself, so it takes another one to be rid of them.
                button.onClick = new Button.ButtonClickedEvent();
                button.onClick.AddListener(pressed);
                copy.transform.SetParent(_column, false);
                copy.transform.SetSiblingIndex(model.GetSiblingIndex());
            }
            finally
            {
                Object.Destroy(workshop);
            }
        }

        /// <summary>Fits all buttons that show, if there are others than last time or the game's language is another.</summary>
        internal void Fit()
        {
            if (_game == null || _column == null || _spacer == null)
                return;
            // Behind the game's intro its buttons may not have woken up yet, and can't be asked for their widths.
            if (!_column.gameObject.activeInHierarchy)
                return;
            Find(_now);
            string language = LocalizationManager.CurrentLanguage;
            if (language == _language && IsSame(_now, _fitted))
                return;
            _fitted.Clear();
            _fitted.AddRange(_now);
            _language = language;
            Remember();

            // Another mod can have made the logo smaller for its button. The column goes up by as much.
            float room = _aboveSpacer - HeightAboveSpacer();
            MenuColumn fit = _game.With(_now.Count, room);
            float size = fit.SizeNextTo(_game);
            for (int i = 0; i < _now.Count; i++)
                Fit((RectTransform)_now[i], fit.Slots[i].Width, fit.Height, size);
            _layout.spacing = fit.Gap;
            _layout.padding.top = _above;
            _layout.padding.bottom = _below + Mathf.RoundToInt(fit.MoreBelow(_game));
            _spacer.sizeDelta = new Vector2(_spacer.sizeDelta.x, _spacerHeight + fit.MoreAbove(_game, _gaps, room));
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_column);
            // It has worked, so this isn't to come back when a later one fails.
            _sizes.Clear();
        }

        private void Fit(RectTransform button, float width, float height, float size)
        {
            float letters = _letters;
            // Some languages need wider buttons or smaller letters. The game says which when it is asked again. It goes by the
            // button's own width and letters, which another mod can have changed.
            if (_widths.ContainsKey(button) && button.TryGetComponent(out MainMenuButton game))
            {
                GameAccess.MenuFields.FitToLanguage(game);
                width += button.sizeDelta.x - GameAccess.MenuFields.OwnWidth(game);
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                float own = GameAccess.MenuFields.OwnLetters(game);
                if (label != null && own > 0)
                    letters *= label.fontSize / own;
            }
            button.sizeDelta = new Vector2(width, height);
            foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
                SetLetters(label, letters * size);
        }

        /// <summary>One that finds its own size gets no bigger than this. It can still get smaller, for a long text.</summary>
        private static void SetLetters(TMP_Text label, float size)
        {
            if (label.enableAutoSizing)
            {
                label.fontSizeMin = Mathf.Min(label.fontSizeMin, size);
                label.fontSizeMax = size;
            }
            label.fontSize = size;
        }

        private void Remember()
        {
            _sizes.Clear();
            _texts.Clear();
            _sizes.Add((_spacer, _spacer.sizeDelta));
            foreach (Transform button in _now)
            {
                _sizes.Add(((RectTransform)button, ((RectTransform)button).sizeDelta));
                foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
                    _texts.Add((label, label.fontSize, label.fontSizeMax, label.fontSizeMin));
            }
            _gap = _layout.spacing;
            _paddingAbove = _layout.padding.top;
            _paddingBelow = _layout.padding.bottom;
        }

        /// <summary>For when fitting has failed: all is as it was before, whoever made it so.</summary>
        internal void PutBack()
        {
            if (_sizes.Count == 0)
                return;
            foreach ((RectTransform part, Vector2 size) in _sizes)
                if (part != null)
                    part.sizeDelta = size;
            foreach ((TMP_Text label, float size, float most, float least) in _texts)
                if (label != null)
                {
                    label.fontSizeMin = least;
                    label.fontSizeMax = most;
                    label.fontSize = size;
                }
            _layout.spacing = _gap;
            _layout.padding.top = _paddingAbove;
            _layout.padding.bottom = _paddingBelow;
        }

        private static bool IsSame(List<Transform> a, List<Transform> b)
        {
            if (a.Count != b.Count)
                return false;
            for (int i = 0; i < a.Count; i++)
                if (!ReferenceEquals(a[i], b[i]))
                    return false;
            return true;
        }
    }
}
