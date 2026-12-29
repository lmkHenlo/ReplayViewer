using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// What has to be done to undo changes to something that isn't ours. Each is noted before the change is made, so that
    /// wherever it breaks off all is put back.
    /// </summary>
    internal sealed class PutBack
    {
        private readonly Stack<Action> _steps = new Stack<Action>();

        internal void Add(Action step) => _steps.Push(step);

        /// <summary>Undoes all, the last change first. One that fails doesn't stop the others: the first that did is returned.</summary>
        internal Exception All()
        {
            Exception problem = null;
            while (_steps.Count > 0)
                try
                {
                    _steps.Pop()();
                }
                catch (Exception e)
                {
                    problem ??= e;
                }
            return problem;
        }
    }
}
