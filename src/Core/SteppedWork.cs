using System;
using System.Collections;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>
    /// Long work that its owner does one step at a time, written as an IEnumerator: "yield return null" leaves the rest
    /// for the next step, and yielding another IEnumerator does that one first. What goes wrong comes out of the step it
    /// happens in, where the owner can catch it, and ends the work.
    /// </summary>
    internal sealed class SteppedWork : IDisposable
    {
        /// <summary>The work, and on top of it what it is waiting for.</summary>
        private readonly Stack<IEnumerator> _running = new Stack<IEnumerator>();

        internal SteppedWork(IEnumerator work) => _running.Push(work);

        /// <summary>False once the work is done, or has failed or been disposed.</summary>
        internal bool Step()
        {
            try
            {
                while (_running.Count > 0)
                {
                    IEnumerator work = _running.Peek();
                    if (!work.MoveNext())
                        _running.Pop();
                    else if (work.Current == null)
                        return true;
                    else
                        // Unity's own waits do nothing here, and going on without them would hide the mistake.
                        _running.Push(work.Current as IEnumerator ?? throw new InvalidOperationException("Stepped work can't wait for " + work.Current + "."));
                }
                return false;
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        /// <summary>
        /// For stepped work: does something that the rest can go on without. What goes wrong in it ends only that, and is
        /// told.
        /// </summary>
        internal static IEnumerator Apart(IEnumerator work, Action<Exception> onFail)
        {
            var steps = new SteppedWork(work);
            try
            {
                while (true)
                {
                    try
                    {
                        if (!steps.Step())
                            yield break;
                    }
                    catch (Exception e)
                    {
                        onFail(e);
                        yield break;
                    }
                    yield return null;
                }
            }
            finally
            {
                steps.Dispose();
            }
        }

        /// <summary>Gives up what is left. All its "finally" blocks run, the innermost first.</summary>
        public void Dispose()
        {
            if (_running.Count == 0)
                return;
            try
            {
                (_running.Pop() as IDisposable)?.Dispose();
            }
            finally
            {
                Dispose();
            }
        }
    }
}
