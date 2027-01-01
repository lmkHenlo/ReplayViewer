using System;

namespace ReplayViewer
{
    /// <summary>
    /// One step of the plugin's work. If it throws (for example a game member it reads was renamed in an update),
    /// it is logged once with its name, its clean-up runs, and it is turned off for the session, so the error isn't
    /// logged every frame and the other steps still run. A step with more chances than one can be given the next with
    /// <see cref="Again"/>: one moment in which something wasn't there needn't cost the rest of the day.
    /// </summary>
    internal sealed class GuardedStep
    {
        internal readonly string Name;
        private readonly Action _body;
        private readonly Action _onFail, _onAgain;
        private readonly int _chances;
        private int _failures;

        internal bool Off { get; private set; }

        /// <summary>What went wrong, once it is off.</summary>
        internal string Problem { get; private set; }

        /// <summary>It has failed as often as it may.</summary>
        internal bool IsOver => _failures >= _chances;

        /// <param name="chances">How often it may fail before it stays off for the session.</param>
        /// <param name="onAgain">What to clear before it may run again.</param>
        internal GuardedStep(string name, Action body, Action onFail = null, int chances = 1, Action onAgain = null)
        {
            _chances = chances;
            Name = name;
            _body = body;
            _onFail = onFail;
            _onAgain = onAgain;
        }

        /// <summary>
        /// What it failed in is over, so it may run again, unless it has failed as often as it may. For one that is on, this clears what
        /// went wrong around it since it last ran.
        /// </summary>
        internal void Again()
        {
            if (Off && IsOver)
                return;
            Off = false;
            Problem = null;
            _onAgain?.Invoke();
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
                _failures++;
                Problem = MessageTally.Causes(e);
                Plugin.Log?.LogError($"Turned off {(IsOver ? "for this session" : "until the next match")}: {Name} failed ({Problem}).\n{e.StackTrace}");
                try
                {
                    _onFail?.Invoke();
                }
                catch (Exception cleanUp)
                {
                    Plugin.Log?.LogError($"Cleaning up after {Name} also failed ({MessageTally.Causes(cleanUp)}).");
                }
                return false;
            }
        }
    }
}
