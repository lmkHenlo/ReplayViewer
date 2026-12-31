using System;
using System.Globalization;
using BepInEx.Configuration;

namespace ReplayViewer
{
    /// <summary>What the window's foot says of a row. If it names a key, that is the one that is set now.</summary>
    internal sealed class FootWords
    {
        private readonly string _words, _withoutKey;
        private readonly KeySetting _key;
        private string _hint, _made;

        /// <param name="words">With {0} where the key's name goes.</param>
        /// <param name="withoutKey">What it says when there is none.</param>
        internal FootWords(string words, KeySetting key = null, string withoutKey = null)
        {
            _words = words;
            _key = key;
            _withoutKey = withoutKey;
        }

        public static implicit operator FootWords(string words) => new FootWords(words);

        /// <summary>The same text for as long as it says the same.</summary>
        internal string Now
        {
            get
            {
                if (_key == null)
                    return _words;
                if (!ReferenceEquals(_hint, _key.Hint))
                {
                    _hint = _key.Hint;
                    _made = _hint.Length == 0 ? _withoutKey : string.Format(CultureInfo.InvariantCulture, _words, _hint);
                }
                return _made;
            }
        }
    }

    /// <summary>
    /// A row of the options window: what it says, what of it can be pressed, and what that does to its setting. Its changes only
    /// count, and whoever asks for them writes the file.
    /// </summary>
    internal abstract class OptionRow
    {
        /// <summary>A place in it where nothing can be pressed.</summary>
        internal const int Nothing = 0;

        private readonly FootWords _foot;

        internal virtual string Words { get; }
        /// <summary>Where it begins, from the top of all rows with what is free above them.</summary>
        internal float Y;

        private protected OptionRow(string words, FootWords foot)
        {
            Words = words;
            _foot = foot;
        }

        /// <summary>Null when there is nothing to say of it.</summary>
        internal string Foot => _foot?.Now;

        /// <summary>The same with the mouse on one of its parts.</summary>
        internal virtual string FootAt(int part) => Foot;

        internal virtual float Step => OptionsLook.RowStep;

        /// <summary>Another number whenever it looks different, whoever has changed the setting.</summary>
        internal virtual double State => 0;

        /// <summary>The number of the part at a place, from 1, or <see cref="Nothing"/>.</summary>
        /// <param name="x">From its left.</param>
        internal virtual int At(float x) => Nothing;

        internal virtual void Press(int part) { }

        /// <summary>That part follows the mouse for as long as the button is down.</summary>
        internal virtual bool IsDragged(int part) => false;

        /// <returns>Whether that changed anything.</returns>
        internal virtual bool Drag(float x) => false;

        /// <summary>The setting is what it was before anybody changed it.</summary>
        internal virtual void PutBack() { }
    }

    internal sealed class HeadingRow : OptionRow
    {
        /// <summary>It says over the boxes for keys which is which.</summary>
        internal readonly bool HasColumns;

        internal HeadingRow(string words, bool hasColumns = false) : base(words, null) => HasColumns = hasColumns;

        internal override float Step => OptionsLook.HeadingStep;
    }

    /// <summary>On or off. A click anywhere in the row changes it.</summary>
    internal sealed class SwitchRow : OptionRow
    {
        private readonly ConfigEntry<bool> _entry;
        private readonly string _on, _off;

        internal SwitchRow(string words, ConfigEntry<bool> entry, FootWords foot, string on = "On", string off = "Off") : base(words, foot)
        {
            _entry = entry;
            _on = on;
            _off = off;
        }

        internal bool IsOn => _entry.Value;

        internal string Value => IsOn ? _on : _off;

        internal override double State => IsOn ? 1 : 0;

        internal override int At(float x) => 1;

        internal override void Press(int part) => _entry.Value = !_entry.Value;

        internal override void PutBack() => _entry.Value = (bool)_entry.DefaultValue;
    }

    /// <summary>The colours of the viewer: a square for each look.</summary>
    internal sealed class ColoursRow : OptionRow
    {
        /// <summary>In the order of <see cref="ListPreset"/>.</summary>
        private static readonly string[] Names = { "Graphite", "Cream", "Charcoal", "Light gray", "Peach", "Mint", "Sky", "Lava" };

        private readonly ConfigEntry<ListPreset> _entry;

        internal ColoursRow(string words, ConfigEntry<ListPreset> entry, FootWords foot) : base(words, foot) => _entry = entry;

        /// <summary>A number in the file that stands for none of them is the first, as everywhere.</summary>
        internal int Chosen => _entry.Value >= 0 && (int)_entry.Value < ListPalette.Count ? (int)_entry.Value : 0;

        internal string Value => Names[Chosen];

        internal override double State => Chosen;

        internal override int At(float x)
        {
            for (int i = 0; i < ListPalette.Count; i++)
            {
                Place square = OptionsLook.Square(i).Inside(-OptionsLook.SquareRing);
                if (x >= square.X && x < square.Right)
                    return i + 1;
            }
            return Nothing;
        }

        internal override void Press(int part) => _entry.Value = (ListPreset)(part - 1);

        internal override void PutBack() => _entry.Value = (ListPreset)_entry.DefaultValue;
    }

    /// <summary>A number, from the least to the most that its setting allows, in steps.</summary>
    internal sealed class SliderRow : OptionRow
    {
        private readonly Func<float> _get;
        private readonly Action<float> _set;
        private readonly float _usual, _least, _most, _step;
        private readonly string _unit;

        /// <param name="step">All that can be reached is so far apart. What the file says can be between.</param>
        internal SliderRow(string words, ConfigEntry<float> entry, float step, string unit, FootWords foot) : base(words, foot)
        {
            var range = (AcceptableValueRange<float>)entry.Description.AcceptableValues;
            _get = () => entry.Value;
            _set = value => entry.Value = value;
            _usual = (float)entry.DefaultValue;
            _least = range.MinValue;
            _most = range.MaxValue;
            _step = step;
            _unit = unit;
        }

        internal SliderRow(string words, ConfigEntry<int> entry, int step, string unit, FootWords foot) : base(words, foot)
        {
            var range = (AcceptableValueRange<int>)entry.Description.AcceptableValues;
            _get = () => entry.Value;
            _set = value => entry.Value = (int)value;
            _usual = (int)entry.DefaultValue;
            _least = range.MinValue;
            _most = range.MaxValue;
            _step = step;
            _unit = unit;
        }

        internal string Value => _get().ToString("0.##", CultureInfo.InvariantCulture) + _unit;

        /// <summary>How far along it is, from 0 to 1.</summary>
        internal float Along => (_get() - _least) / (_most - _least);

        internal override double State => _get();

        internal override int At(float x) => x >= OptionsLook.SliderArea.X && x < OptionsLook.SliderArea.Right ? 1 : Nothing;

        internal override bool IsDragged(int part) => part != Nothing;

        internal override bool Drag(float x)
        {
            double steps = Math.Round(OptionsLook.SliderPart(x) * (_most - _least) / _step);
            // Rounded, as 0.35 isn't quite 7 times 0.05, and that would be in the file.
            float to = (float)Math.Round(Math.Min(_least + steps * _step, _most), 2);
            if (to == _get())
                return false;
            _set(to);
            return true;
        }

        internal override void PutBack() => _set(_usual);
    }
}
