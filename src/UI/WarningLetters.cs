using TMPro;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The letters on a button of the game's message that warns are gray, which is hard to read on its orange. In a message of
    /// ours they get the color that the other button's have. The game gives its buttons their letters anew for each message,
    /// so nothing has to be put back.
    /// </summary>
    internal static class WarningLetters
    {
        private static readonly int Face = Shader.PropertyToID("_FaceColor"), FaceTexture = Shader.PropertyToID("_FaceTex");
        /// <summary>Kept for the next message. The game's own isn't touched.</summary>
        private static Material _ours;

        /// <param name="warns">What the button says that warns, and <paramref name="usual"/> what the other one says.</param>
        internal static void Lighten(Component message, string warns, string usual)
        {
            TMP_Text gray = null, white = null;
            foreach (TMP_Text text in message.GetComponentsInChildren<TMP_Text>())
                if (text.text == warns)
                    gray = text;
                else if (text.text == usual)
                    white = text;
            Material theirs = gray == null ? null : gray.fontSharedMaterial, like = white == null ? null : white.fontSharedMaterial;
            if (theirs == null || like == null || !theirs.HasProperty(Face) || !like.HasProperty(Face))
                return;
            if (_ours == null)
                _ours = new Material(theirs) { name = "Replay Viewer's warning letters" };
            _ours.SetColor(Face, like.GetColor(Face));
            if (theirs.HasProperty(FaceTexture) && like.HasProperty(FaceTexture))
                _ours.SetTexture(FaceTexture, like.GetTexture(FaceTexture));
            gray.fontSharedMaterial = _ours;
        }
    }
}
