using System;

namespace ReplayViewer
{
    /// <summary>
    /// One step of the plugin's work. If it throws (for example a game member it reads was renamed in an update),
    /// it is logged once with its name, its clean-up runs, and it is turned off for the session, so the error isn't
    /// logged every frame and the other steps still run.
    /// </summary>
    internal sealed class GuardedStep
    {
        internal readonly string Name;
        private readonly Action _body;
        private readonly Action _onFail;

        internal bool Off { get; private set; }

        /// <summary>What went wrong, once it is off.</summary>
        internal string Problem { get; private set; }

        internal GuardedStep(string name, Action body, Action onFail = null)
        {
            Name = name;
            _body = body;
            _onFail = onFail;
        }

        /// <summary>Runs the step when it may fail: nothing is logged or turned off.</summary>
        internal void Try()
        {
            if (Off)
                return;
            try
            {
                _body();
            }
            catch (Exception)
            {
                // Run will say so if it goes on.
            }
        }

        /// <summary>Runs the step; false when it is off or has just failed.</summary>
        internal bool Run()
        {
            if (Off)
                return false;
            try
            {
                _body();
                return true;
            }
            catch (Exception e)
            {
                Off = true;
                // A game's error can name a player's account.
                Problem = MessageTally.WithoutIds($"{e.GetType().Name}: {e.Message}");
                Plugin.Log?.LogError($"Turned off for this session: {Name} failed ({Problem}).\n{e.StackTrace}");
                try
                {
                    _onFail?.Invoke();
                }
                catch (Exception cleanUp)
                {
                    Plugin.Log?.LogError($"Cleaning up after {Name} also failed ({cleanUp.GetType().Name}: {MessageTally.WithoutIds(cleanUp.Message)}).");
                }
                return false;
            }
        }
    }
}
