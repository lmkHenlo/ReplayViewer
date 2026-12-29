using System;

namespace ReplayViewer
{
    /// <summary>What there is to see in a box for a key, or of a row with such boxes.</summary>
    internal enum KeyBoxState
    {
        /// <summary>The key that is set, or that one can be added.</summary>
        Rests,
        /// <summary>That a key is to be pressed for it.</summary>
        Waits,
        /// <summary>The key that is to go there, but something else has.</summary>
        Asks,
    }

    /// <summary>A row of the Controls tab with keys in it. What a click on its parts does is up to <see cref="KeyTab"/>.</summary>
    internal abstract class RowOfKeys : OptionRow
    {
        /// <summary>The part of it that puts its usual keys back.</summary>
        internal const int Default = 5;
        private const string Held = " (hold)";

        private protected readonly KeyTab Tab;
        internal readonly KeySetting Setting;

        private protected RowOfKeys(KeyTab tab, string words, KeySetting setting, FootWords foot) : base(words, foot)
        {
            Tab = tab;
            Setting = setting;
        }

        /// <summary>What it is called in a sentence.</summary>
        internal string Name => Words.EndsWith(Held, StringComparison.Ordinal) ? Words.Substring(0, Words.Length - Held.Length) : Words;

        /// <summary>The row stands out when one of its boxes does.</summary>
        internal abstract KeyBoxState Marked { get; }

        internal override string FootAt(int part) => part == Default ? "Puts the usual keys of this row back." : Foot;

        private protected static bool IsOnDefault(float x) => x >= OptionsLook.DefaultArea.X && x < OptionsLook.DefaultArea.Right;
    }

    /// <summary>The two boxes for the keys of one action.</summary>
    internal sealed class KeyRow : RowOfKeys
    {
        internal const int Key = 1, Alternative = 2, ClearKey = 3, ClearAlternative = 4;
        private const string AboutBox = "The x clears this key. Default puts the whole row back.";

        /// <summary>Which one of a list it is, from 0.</summary>
        internal readonly int Number;
        /// <summary>It stands under the row of its list.</summary>
        internal readonly bool IsOneOfMany;

        // Texts are only made when the keys are others.
        private KeyPair[] _seen;
        private int _changes;
        private readonly string[] _names = new string[2], _feet = new string[2];
        private string _more;

        internal KeyRow(KeyTab tab, string words, KeySetting setting, FootWords foot = null) : base(tab, words, setting, foot) { }

        internal KeyRow(KeyTab tab, string words, KeySetting setting, int number) : base(tab, words, setting, null)
        {
            Number = number;
            IsOneOfMany = true;
        }

        private static bool IsSecond(int part) => part == Alternative || part == ClearAlternative;

        internal KeyPlace PlaceOf(int part) => new KeyPlace(Setting, Number, IsSecond(part));

        internal override double State
        {
            get
            {
                LookAgain();
                return _changes;
            }
        }

        /// <summary>What the key in one of the boxes is called. Empty without one.</summary>
        internal string KeyIn(bool isSecond)
        {
            LookAgain();
            return _names[isSecond ? 1 : 0];
        }

        private void LookAgain()
        {
            // The setting makes them anew whenever it is read.
            if (ReferenceEquals(_seen, Setting.Actions))
                return;
            _seen = Setting.Actions;
            _changes++;
            for (int i = 0; i < _names.Length; i++)
            {
                string name = _names[i] = Setting.Of(Number).Of(i == 1).Name;
                _feet[i] = name.Length == 0 ? null : Tab.IsTooLong(name) ? name + ". " + AboutBox : AboutBox;
            }
            int more = Setting.TakesAny ? Beyond() : 0;
            _more = more == 0 ? null : $"The settings file has {more} more for this, and {(more == 1 ? "it works" : "they work")} as well.";
        }

        /// <summary>How many keys there are that the two boxes have no room for.</summary>
        private int Beyond()
        {
            int all = 0;
            for (int i = 1; i < _seen.Length; i++)
                all += (_seen[i].First.IsNone ? 0 : 1) + (_seen[i].Second.IsNone ? 0 : 1);
            return all;
        }

        /// <summary>What the key is called that something else has.</summary>
        internal string Wanted => Tab.Wanted;

        /// <summary>That of the box which a part belongs to.</summary>
        internal KeyBoxState StateOfPart(int part) => part == Nothing || part == Default ? KeyBoxState.Rests : StateOf(IsSecond(part));

        internal KeyBoxState StateOf(bool isSecond) => Tab.Box.Is(new KeyPlace(Setting, Number, isSecond)) ? Tab.Choosing : KeyBoxState.Rests;

        internal override KeyBoxState Marked => StateOf(Tab.Box.IsSecond);

        internal override string FootAt(int part)
        {
            LookAgain();
            string box = part == Nothing || part == Default ? null : _feet[IsSecond(part) ? 1 : 0];
            return box ?? (part == Default ? base.FootAt(part) : _more ?? Foot);
        }

        internal override int At(float x) => IsOnDefault(x) ? Default : PartIn(false, x, Key, ClearKey) + PartIn(true, x, Alternative, ClearAlternative);

        private int PartIn(bool isSecond, float x, int box, int clear)
        {
            Place at = OptionsLook.KeyBox(isSecond);
            return x < at.X || x >= at.Right ? Nothing : x >= at.X + OptionsLook.ClearFrom && KeyIn(isSecond).Length > 0 ? clear : box;
        }
    }

    /// <summary>The keys of many actions alike, such as watching each of the players. A click opens it, and then each has a row of its own.</summary>
    internal sealed class KeyListRow : RowOfKeys
    {
        internal const int Itself = 1;

        private readonly string _words, _one;
        private readonly int _least, _most;
        private KeyRow[] _rows = { };

        private KeyPair[] _seen;
        private int _changes;
        private string _wordsNow, _keysNow;

        /// <param name="words">With {0} where the number of the last one goes.</param>
        /// <param name="one">What each of them is called, before its number.</param>
        /// <param name="least">So many have a row, and more when the setting has keys for more.</param>
        /// <param name="most">But never more than this, whatever is in the file.</param>
        internal KeyListRow(KeyTab tab, string words, string one, KeySetting setting, int least, int most, FootWords foot) : base(tab, words, setting, foot)
        {
            _words = words;
            _one = one;
            _least = least;
            _most = most;
        }

        internal bool IsOpen { get; private set; }

        internal void Toggle() => IsOpen = !IsOpen;

        internal string NameOf(int number) => _one + " " + (number + 1);

        /// <summary>One for each. What was there before stays the same.</summary>
        internal KeyRow[] Rows
        {
            get
            {
                int had = _rows.Length, now = Math.Max(_least, Math.Min(Setting.Actions.Length, _most));
                if (had == now)
                    return _rows;
                Array.Resize(ref _rows, now);
                for (int i = had; i < now; i++)
                    _rows[i] = new KeyRow(Tab, NameOf(i), Setting, i);
                return _rows;
            }
        }

        internal override string Words
        {
            get
            {
                LookAgain();
                return _wordsNow;
            }
        }

        /// <summary>All of its keys in a word or two, for while it is closed.</summary>
        internal string Keys
        {
            get
            {
                LookAgain();
                return _keysNow;
            }
        }

        internal override double State
        {
            get
            {
                LookAgain();
                return IsOpen ? -_changes : _changes;
            }
        }

        private void LookAgain()
        {
            if (ReferenceEquals(_seen, Setting.Actions))
                return;
            _seen = Setting.Actions;
            _changes++;
            _wordsNow = string.Format(_words, Rows.Length);
            KeyPair[] usual = Setting.Defaults;
            bool isUsual = _seen.Length == usual.Length;
            for (int i = 0; isUsual && i < usual.Length; i++)
                isUsual = _seen[i].First == usual[i].First;
            _keysNow = isUsual ? usual[0].Hint + " to " + usual[usual.Length - 1].Hint : Setting.HasKey ? "Several" : "None";
        }

        /// <summary>In place of one of its rows, while those can't be seen.</summary>
        internal override KeyBoxState Marked => !IsOpen && Tab.Box.Setting == Setting ? Tab.Choosing : KeyBoxState.Rests;

        internal override int At(float x) => IsOnDefault(x) ? Default : Itself;
    }
}
