using System;
using System.Collections.Generic;
using System.Text;

namespace ReplayViewer
{
    /// <summary>
    /// Keeps portraits for as long as a replay is open, by what they show, so that the next hole doesn't make them again. That
    /// one couldn't be made is kept, too. There is an end to how many; those of the hole that is loaded are never thrown out.
    /// </summary>
    internal sealed class PortraitBook<T> where T : class
    {
        private sealed class Page
        {
            internal T Portrait;
            /// <summary>The last hole that it was wanted for.</summary>
            internal int Hole;
        }

        private readonly Dictionary<string, Page> _pages = new Dictionary<string, Page>();
        private readonly int _most;
        private readonly Action<T> _letGo;
        private int _hole;

        internal PortraitBook(int most, Action<T> letGo)
        {
            _most = most;
            _letGo = letGo;
        }

        /// <summary>The parts of an outfit that a portrait doesn't show: the club, the ball, the shoes and the effect of scoring.</summary>
        private static bool IsSeen(int part) => part != OutfitParts.Club && part != OutfitParts.GolfBall && part != OutfitParts.Shoes && part != OutfitParts.ScoreEffect;

        internal static string KeyOf(Outfit outfit, int team)
        {
            var key = new StringBuilder().Append(team).Append(' ').Append(outfit.Skin);
            for (int part = 0; part < Outfit.Parts; part++)
                if (IsSeen(part))
                    key.Append(' ').Append(outfit.Keys[part]).Append(':').Append(outfit.Variations[part]);
            return key.ToString();
        }

        internal void NewHole() => _hole++;

        /// <param name="portrait">Null when it is known that there can't be one.</param>
        internal bool Find(string key, out T portrait)
        {
            bool known = _pages.TryGetValue(key, out Page page);
            portrait = known ? page.Portrait : null;
            if (known)
                page.Hole = _hole;
            return known;
        }

        /// <summary>False when there is no room. The portrait has been let go of then.</summary>
        internal bool Keep(string key, T portrait)
        {
            if (!_pages.ContainsKey(key) && _pages.Count >= _most && !MakeRoom())
            {
                LetGo(portrait);
                return false;
            }
            if (_pages.TryGetValue(key, out Page before) && before.Portrait != portrait)
                LetGo(before.Portrait);
            _pages[key] = new Page { Portrait = portrait, Hole = _hole };
            return true;
        }

        internal void Clear()
        {
            foreach (Page page in _pages.Values)
                LetGo(page.Portrait);
            _pages.Clear();
        }

        /// <summary>Throws out the one that wasn't wanted for the longest time.</summary>
        private bool MakeRoom()
        {
            string oldest = null;
            int hole = _hole;
            foreach (KeyValuePair<string, Page> one in _pages)
                if (one.Value.Hole < hole)
                {
                    oldest = one.Key;
                    hole = one.Value.Hole;
                }
            if (oldest == null)
                return false;
            LetGo(_pages[oldest].Portrait);
            _pages.Remove(oldest);
            return true;
        }

        private void LetGo(T portrait)
        {
            if (portrait != null)
                _letGo(portrait);
        }
    }
}
