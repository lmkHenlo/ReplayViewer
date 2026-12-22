using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ReplayViewer
{
    /// <summary>
    /// Writes menu.txt, once per game start: every object of the main menu with where it is and what it shows.
    /// </summary>
    internal sealed class MenuReport
    {
        private const float Settled = 2;

        private readonly Reports _to;
        private float _since = -1;
        private bool _introDone, _done;

        internal MenuReport(Reports to) => _to = to;

        /// <summary>Called every frame while no match is on.</summary>
        internal void Step()
        {
            if (_done || !Settings.ReportsOn)
                return;
            bool up = SingletonBehaviour<MainMenu>.HasInstance;
            // Only the first menu of a game start plays the intro and says that it's over.
            _introDone |= up && GameAccess.MenuFields.IntroDone(SingletonBehaviour<MainMenu>.Instance);
            if (!up || !_introDone || LoadingScreen.IsVisible)
            {
                _since = -1;
                return;
            }
            if (_since < 0)
                _since = Time.realtimeSinceStartup;
            if (Time.realtimeSinceStartup - _since < Settled)
                return;
            _done = true;
            _to.Write("menu.txt", Read(SingletonBehaviour<MainMenu>.Instance));
        }

        private static string Read(MainMenu menu)
        {
            Canvas canvas = menu.GetComponentInParent<Canvas>(true);
            if (canvas == null)
                canvas = menu.GetComponentInChildren<Canvas>(true);
            Transform root = canvas == null ? menu.transform.root : canvas.rootCanvas.transform;
            var text = new StringBuilder();
            text.Append("Screen ").Append(Screen.width).Append(" x ").Append(Screen.height).Append(", scene ").Append(menu.gameObject.scene.name).Append('\n');
            Add(text, root, 0);
            return text.ToString();
        }

        private static void Add(StringBuilder text, Transform at, int depth)
        {
            text.Append(' ', depth * 2).Append(depth).Append(' ').Append(at.name).Append(at.gameObject.activeSelf ? "" : " (off)").Append(" [");
            bool first = true;
            foreach (Component part in at.GetComponents<Component>())
            {
                if (part is Transform)
                    continue;
                // Null when the script is missing.
                text.Append(first ? "" : ", ").Append(part == null ? "?" : part.GetType().Name);
                first = false;
            }
            text.Append(']');
            if (at is RectTransform rect)
                text.Append(" pos ").Append(Pair(rect.anchoredPosition)).Append(" size ").Append(Pair(rect.sizeDelta))
                    .Append(" anchors ").Append(Pair(rect.anchorMin)).Append(' ').Append(Pair(rect.anchorMax)).Append(" pivot ").Append(Pair(rect.pivot));
            if (at.TryGetComponent(out TMP_Text label))
                text.Append(" text \"").Append(label.text?.Replace("\n", "\\n")).Append("\" ").Append(label.font == null ? "no font" : label.font.name)
                    .Append(' ').Append(label.fontSize.ToString("0.#", CultureInfo.InvariantCulture)).Append(" #").Append(ColorUtility.ToHtmlStringRGBA(label.color));
            if (at.TryGetComponent(out Image image))
                text.Append(" image ").Append(image.sprite == null ? "none" : image.sprite.name).Append(" #").Append(ColorUtility.ToHtmlStringRGBA(image.color));
            text.Append('\n');
            for (int i = 0; i < at.childCount; i++)
                Add(text, at.GetChild(i), depth + 1);
        }

        private static string Pair(Vector2 v) => string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###})", v.x, v.y);
    }
}
