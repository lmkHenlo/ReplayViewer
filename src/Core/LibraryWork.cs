using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace ReplayViewer
{
    /// <summary>
    /// Does what takes the disk off the game's thread, one thing after the other. What came of it is handed over by
    /// <see cref="Look"/>, on the thread that calls it.
    /// </summary>
    internal sealed class LibraryWork
    {
        private readonly ConcurrentQueue<Action> _done = new ConcurrentQueue<Action>();
        private Task _last = Task.CompletedTask;

        /// <param name="then">Gets what came of the work, or the default and what went wrong.</param>
        internal void Do<T>(Func<T> work, Action<T, Exception> then)
        {
            _last = _last.ContinueWith(_ =>
            {
                T result = default;
                Exception problem = null;
                try
                {
                    result = work();
                }
                catch (Exception e)
                {
                    problem = e;
                }
                _done.Enqueue(() => then(result, problem));
            }, TaskScheduler.Default);
        }

        /// <summary>To be called every frame.</summary>
        internal void Look()
        {
            while (_done.TryDequeue(out Action then))
                then();
        }

        /// <summary>For the tests: waits until all is done that was asked for.</summary>
        internal bool Flush(int milliseconds) => _last.Wait(milliseconds);
    }
}
