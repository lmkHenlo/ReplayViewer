namespace ReplayViewer
{
    /// <summary>Whose view goes with an event.</summary>
    internal static class EventView
    {
        /// <summary>Who did it, or whom it happened to when nobody is known to have done it. 0 for neither.</summary>
        internal static int WhoOf(in MatchEvent e) => e.Actor > 0 ? e.Actor : e.Target > 0 ? e.Target : 0;
    }
}
