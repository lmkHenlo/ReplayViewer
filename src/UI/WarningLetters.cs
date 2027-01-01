using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The letters on the button of the game's message that warns are gray, which is hard to read on its orange. While a question
    /// of ours is asked they look like those of the other button, but for their outline. Their gray can come from the text as well
    /// as from its material. The game only sets the material anew for each message, so the rest is put back when ours goes,
    /// whatever takes it away.
    /// </summary>
    internal static class WarningLetters
    {
        private static readonly int Face = Shader.PropertyToID("_FaceColor"), FaceTexture = Shader.PropertyToID("_FaceTex");
        /// <summary>Kept for the next question. The game's own isn't touched.</summary>
        private static Material _ours;

        /// <summary>The question, the button that warns and the other one. Null when nothing is changed.</summary>
        private static TMP_Text _question, _warning, _usual;
        private static string _asks, _warns;
        private static Look _before;

        /// <summary>All that colors the letters of a text.</summary>
        private readonly struct Look
        {
            private readonly Color _color, _drawn;
            private readonly bool _hasGradient;
            private readonly VertexGradient _gradient;
            private readonly TMP_ColorGradient _preset;
            private readonly Material _material;

            internal Look(TMP_Text of)
            {
                _color = of.color;
                _drawn = of.canvasRenderer.GetColor();
                _hasGradient = of.enableVertexGradient;
                _gradient = of.colorGradient;
                _preset = of.colorGradientPreset;
                _material = of.fontSharedMaterial;
            }

            internal Material Material => _material;

            /// <param name="asDrawn">Also as a button has faded it.</param>
            internal void PutOn(TMP_Text text, bool asDrawn)
            {
                text.color = _color;
                text.enableVertexGradient = _hasGradient;
                text.colorGradient = _gradient;
                text.colorGradientPreset = _preset;
                if (asDrawn)
                    text.canvasRenderer.SetColor(_drawn);
            }

            public override string ToString() =>
                $"color {_color}, drawn {_drawn}, gradient {(_hasGradient ? $"{_gradient.topLeft} to {_gradient.bottomRight}" : "none")}{(_preset == null ? "" : " by a preset")}, {(_material == null ? "no material" : $"face {(_material.HasProperty(Face) ? _material.GetColor(Face).ToString() : "unknown")} of {_material.name}")}";
        }

        /// <param name="asks">The question, as the game shows it.</param>
        /// <param name="warns">What the button says that warns, and <paramref name="usual"/> what the other one says.</param>
        internal static void Lighten(Component message, string asks, string warns, string usual)
        {
            PutBack();
            TMP_Text question = null, warning = null, other = null;
            foreach (TMP_Text text in message.GetComponentsInChildren<TMP_Text>())
                if (text.text == asks)
                    question = text;
                else if (text.text == warns)
                    warning = text;
                else if (text.text == usual)
                    other = text;
            if (question == null || warning == null || other == null)
            {
                Tell($"not found: {(question == null ? "the question " : "")}{(warning == null ? warns + " " : "")}{(other == null ? usual : "")}");
                return;
            }
            Look before = new Look(warning), like = new Look(other);
            Tell($"{warns}: {before}. {usual}: {like}.");
            _before = before;
            _asks = asks;
            _warns = warns;
            _question = question;
            _usual = other;
            _warning = warning;
            like.PutOn(warning, true);
            Material theirs = before.Material, white = like.Material;
            if (theirs == null || white == null || !theirs.HasProperty(Face) || !white.HasProperty(Face))
                return;
            if (_ours == null)
                _ours = new Material(theirs) { name = "Replay Viewer's warning letters" };
            _ours.SetColor(Face, white.GetColor(Face));
            if (theirs.HasProperty(FaceTexture) && white.HasProperty(FaceTexture))
                _ours.SetTexture(FaceTexture, white.GetTexture(FaceTexture));
            warning.fontSharedMaterial = _ours;
        }

        /// <summary>To be called in every frame: a button can fade its letters, and the game can put a message of its own in place of ours.</summary>
        internal static void Follow()
        {
            if (_warning is null)
                return;
            if (!IsOurs() || _usual == null || !_warning.isActiveAndEnabled)
            {
                PutBack();
                return;
            }
            Color drawn = _usual.canvasRenderer.GetColor();
            if (_warning.canvasRenderer.GetColor() != drawn)
                _warning.canvasRenderer.SetColor(drawn);
        }

        /// <summary>The message still says what we ask.</summary>
        private static bool IsOurs() => _warning != null && _question != null && _question.text == _asks && _warning.text == _warns;

        internal static void PutBack()
        {
            TMP_Text warning = _warning;
            bool isOurs = IsOurs();
            Look before = _before;
            _question = _warning = _usual = null;
            _before = default;
            // It can be gone with the whole message.
            if (warning == null)
                return;
            Tell($"{_warns} was shown with {new Look(warning)}.");
            // A message that the game has put in place of ours fades its buttons by itself.
            before.PutOn(warning, isOurs);
            if (_ours != null && warning.fontSharedMaterial == _ours)
                warning.fontSharedMaterial = before.Material;
        }

        /// <summary>The game's own colors can't be looked up outside it, so builds for checking say them.</summary>
        [System.Diagnostics.Conditional("DEV_BUILD")]
        private static void Tell(string what) => Plugin.Log.LogInfo("Letters of the question. " + what);
    }
}
