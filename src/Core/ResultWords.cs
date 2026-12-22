namespace ReplayViewer
{
    /// <summary>How a match ended for you, as the replay list shows it.</summary>
    internal static class ResultWords
    {
        /// <summary>"1st", "2nd", "11th"; empty below 1.</summary>
        internal static string Place(int place)
        {
            if (place < 1)
                return "";
            int tens = place % 100, ones = place % 10;
            string ending = tens >= 11 && tens <= 13 ? "th" : ones == 1 ? "st" : ones == 2 ? "nd" : ones == 3 ? "rd" : "th";
            return place + ending;
        }

        internal static string Teams(int mine, int theirs) => mine > theirs ? "Won" : mine < theirs ? "Lost" : "Tied";
    }
}
