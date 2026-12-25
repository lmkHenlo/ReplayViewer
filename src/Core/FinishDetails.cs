using System.Globalization;

namespace ReplayViewer
{
    /// <summary>
    /// What a replay says of a finish beside its place and its name: strokes under par, metres of a chip-in and seconds of a
    /// speedrun, as "1;42.4;12.3". The last two are empty when it was none.
    /// </summary>
    internal static class FinishDetails
    {
        private const char Between = ';';
        /// <summary>No chip-in is as long and no hole takes as long, in metres and in seconds.</summary>
        private const float Most = 10_000;

        /// <param name="chipIn">Null when it was none, and so for <paramref name="speedrun"/>.</param>
        internal static string Of(int underPar, float? chipIn, float? speedrun) =>
            underPar.ToString(CultureInfo.InvariantCulture) + Between + Text(chipIn) + Between + Text(speedrun);

        /// <summary>Reads what a file says. What can't be is 0.</summary>
        internal static void Read(string text, out int underPar, out float chipIn, out float speedrun)
        {
            string[] parts = (text ?? "").Split(Between);
            int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out underPar);
            chipIn = Number(parts, 1);
            speedrun = Number(parts, 2);
        }

        private static string Text(float? value) => value is float number && IsPossible(number) ? number.ToString("0.0", CultureInfo.InvariantCulture) : "";

        private static float Number(string[] parts, int at) =>
            at < parts.Length && float.TryParse(parts[at], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number) && IsPossible(number) ? number : 0;

        private static bool IsPossible(float number) => number > 0 && number < Most;
    }
}
