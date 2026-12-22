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
        private readonly string _name;
        private readonly Action _body;
        private readonly Action _onFail;

        internal bool Off { get; private set; }

        internal GuardedStep(string name, Action body, Action onFail = null)
        {
            _name = name;
            _body = body;
            _onFail = onFail;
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
                Plugin.Log?.LogError($"Turned off for this session: {_name} failed ({e.GetType().Name}: {e.Message}).\n{e.StackTrace}");
                try
                {
                    _onFail?.Invoke();
                }
                catch (Exception cleanUp)
                {
                    Plugin.Log?.LogError($"Cleaning up after {_name} also failed ({cleanUp.GetType().Name}: {cleanUp.Message}).");
                }
                return false;
            }
        }
    }
}
