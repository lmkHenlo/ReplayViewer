using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Records which picture each player has, as the game's bar toward the hole shows it. The game gets them from Steam a while
    /// after a player has come, and shows its own one until then: that isn't saved. One is looked at each second.
    /// </summary>
    internal sealed class PictureCapture
    {
        private const int Pause = Ticks.PerSecond;
        /// <summary>How often reading the game's own one is tried.</summary>
        private const int MostTries = 10;

        private readonly Recorder _to;
        private readonly PlayerCapture _players;
        private readonly PictureReader _reader = new PictureReader();
        private PictureNumbers _numbers = new PictureNumbers();
        /// <summary>The game's own one, once it has been read. It stays the same.</summary>
        private byte[] _standard;
        private int _standardTries;
        private bool _asksStandard;
        /// <summary>Whose picture is being read, or null: also when they were in an earlier hole.</summary>
        private SeenPlayer _asked;
        private int _due = Pause;

        internal PictureCapture(Recorder to, PlayerCapture players)
        {
            _to = to;
            _players = players;
        }

        internal void NewMatch() => _numbers = new PictureNumbers();

        internal void NewHole()
        {
            _asked = null;
            // By then the hole has been started in the file.
            _due = Pause;
        }

        internal void Save()
        {
            if (_reader.Take(out byte[] picture))
                Use(picture);
            if (_to.Now < _due)
                return;
            _due = _to.Now + Pause;
            foreach (SeenPlayer seen in _players.All)
                if (!seen.Picture.Saved && _numbers.Knows(seen.Guid, out int number))
                {
                    seen.Picture.Known = true;
                    Save(seen, new PictureSample { Number = number });
                }
            if (!_reader.Busy && PictureReader.Works)
                Ask();
        }

        private void Ask()
        {
            if (_standard == null)
            {
                if (_standardTries < MostTries && SingletonBehaviour<PlayerIconManager>.HasInstance)
                    AskStandard();
                return;
            }
            SeenPlayer next = null;
            Sprite icon = null;
            foreach (SeenPlayer seen in _players.All)
            {
                if (!seen.Picture.IsDue(_to.Now) || !seen.Picture.IsBefore(next?.Picture) || seen.Player == null)
                    continue;
                Sprite theirs = seen.Player.PlayerId.MediumIcon;
                if (theirs == null || theirs.texture == null)
                    continue;
                next = seen;
                icon = theirs;
            }
            if (next == null)
                return;
            next.Picture.Looked(_to.Now);
            _asked = next;
            _reader.Ask(icon.texture);
        }

        /// <summary>The game makes every new picture as a copy of its own one, which looks a little different from the original.</summary>
        private void AskStandard()
        {
            _standardTries++;
            PlayerIconManager icons = SingletonBehaviour<PlayerIconManager>.Instance;
            Sprite copy = icons.AllocateIcon(PlayerIconManager.IconSize.Medium);
            try
            {
                _reader.Ask(copy.texture);
                _asksStandard = true;
            }
            finally
            {
                icons.ReturnIcon(copy);
            }
        }

        private void Use(byte[] picture)
        {
            if (_asksStandard)
            {
                _asksStandard = false;
                _standard = picture;
                return;
            }
            SeenPlayer seen = _asked;
            _asked = null;
            if (seen == null || picture == null || SmallPicture.Same(picture, _standard))
                return;
            seen.Picture.Read = true;
            if (_numbers.Learn(seen.Guid, picture, out PictureSample sample))
                Save(seen, sample);
        }

        private void Save(SeenPlayer seen, PictureSample sample)
        {
            sample.Id = seen.Id;
            seen.Picture.Saved = true;
            _to.Save(sample);
        }
    }
}
