using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ReplayViewer.Dev
{
    /// <summary>Opening, changing and closing holes in any order, and the long work that does it.</summary>
    internal static partial class Tests
    {
        private static void SessionFlowTests()
        {
            LastRequestWins();
            OpeningAndClosing();
            HolesThatCantBeShown();
            OnlyAnotherHole();
            WhoIsWatchedThere();
            StaleLoads();
            RequestsInAnyOrder();
            SteppingThroughWork();
            WorkThatFails();
            WorkApart();
            WorkCutShort();
            ReadingBehindTheGame();
        }

        private static void LastRequestWins()
        {
            var f = new SessionFlow();
            Check(f.State == State.Closed && f.Wanted == null, "closed at first");
            Check(f.Open(0, 0) && !f.Open(0, 0), "one replay at a time");
            f.GoTo(3, 5);
            f.GoTo(4, 9);
            f.Loaded();
            Check(f.State == State.Loading && f.Wanted == (4, 9), "jumping while loading: the last one wins");
            f.Close();
            Check(f.State == State.Loading, "Esc while loading waits for the load");
            f.Loaded();
            Check(f.State == State.Closing, "then closes");
            f.Close();
            Check(f.State == State.Closing, "closing twice is harmless");
        }

        /// <summary>A flow that shows a hole.</summary>
        private static SessionFlow Showing(int hole = 0)
        {
            var f = new SessionFlow();
            f.Open(hole, 0);
            f.Loaded();
            return f;
        }

        private static void OpeningAndClosing()
        {
            var f = new SessionFlow();
            Check(!f.GoTo(1, 0) && f.State == State.Closed && f.Wanted == null, "nowhere to go while closed");
            f.Close();
            f.Loaded();
            f.Missed();
            f.Gone();
            Check(f.State == State.Closed && !f.Stale, "nothing else does anything while closed");

            Check(f.Open(2, 7) && f.State == State.Loading && f.Wanted == (2, 7) && !f.Stale, "opening loads the hole");
            f.Gone();
            Check(f.State == State.Loading, "it isn't gone while it loads");
            Check(!f.Open(3, 8) && f.Wanted == (2, 7), "a second opening changes nothing");
            f.Loaded();
            Check(f.State == State.Showing && f.Wanted == null && !f.Stale, "then it shows, and nothing more is wanted");
            Check(!f.Open(3, 8) && f.State == State.Showing && f.Wanted == null, "nor does one while it shows");
            f.Loaded();
            f.Missed();
            f.Gone();
            Check(f.State == State.Showing, "nothing was loading, so nothing changes");

            Check(f.GoTo(5, double.MaxValue) && f.State == State.Loading && f.Wanted == (5, double.MaxValue) && !f.Stale, "another hole is loaded");
            f.Loaded();
            Check(f.State == State.Showing && f.Wanted == null, "and shows");

            f.Close();
            Check(f.State == State.Closing && f.Wanted == null && !f.Stale, "closing begins at once while a hole shows");
            Check(!f.Open(1, 0) && !f.GoTo(1, 0) && f.State == State.Closing && f.Wanted == null, "and can't be stopped");
            f.Loaded();
            f.Missed();
            Check(f.State == State.Closing, "it ends only when all is gone");
            f.Gone();
            Check(f.State == State.Closed && f.Wanted == null, "then it is closed");
            Check(f.Open(1, 0) && !f.Stale && f.Wanted == (1, 0), "and another replay can be opened");
            f.Missed();
            Check(f.State == State.Closing, "which remembers nothing of the one before");
        }

        private static void HolesThatCantBeShown()
        {
            var f = new SessionFlow();
            f.Open(0, 0);
            f.Missed();
            Check(f.State == State.Closing && f.Wanted == null, "with no hole to go back to, it closes");

            f = Showing(1);
            f.GoTo(2, 0);
            f.Missed();
            Check(f.State == State.Showing && f.Wanted == null, "with one, that shows again");
            f.GoTo(3, 0);
            f.Loaded();
            Check(f.State == State.Showing, "and the next can be tried");

            f = Showing(1);
            f.GoTo(2, 0);
            f.GoTo(3, 4);
            f.Missed();
            Check(f.State == State.Loading && f.Wanted == (3, 4) && !f.Stale, "another that was wanted meanwhile is loaded");
            f.Missed();
            Check(f.State == State.Showing, "and when that can't be shown either, the old one shows again");

            f = Showing(1);
            f.GoTo(2, 0);
            f.Close();
            f.Missed();
            Check(f.State == State.Closing && f.Wanted == null, "closing was asked: it closes");

            f = new SessionFlow();
            f.Open(0, 0);
            f.GoTo(1, 0);
            f.Missed();
            Check(f.State == State.Loading && f.Wanted == (1, 0) && !f.Stale, "with none shown yet, another that is wanted is loaded");
            f.Missed();
            Check(f.State == State.Closing && f.Wanted == null, "and when that can't be shown either, it closes");

            f = new SessionFlow();
            f.Open(0, 0);
            f.GoTo(1, 0);
            f.Close();
            f.Missed();
            Check(f.State == State.Closing, "unless closing was asked");
        }

        /// <summary>An event of another hole leads to somebody there. They go with that request, and with no other.</summary>
        private static void WhoIsWatchedThere()
        {
            SessionFlow f = Showing(1);
            Check(f.WantedPlayer == 0, "nobody while it shows");
            f.GoTo(2, 7, 31);
            Check(f.Wanted == (2, 7) && f.WantedPlayer == 31, "who is to be watched there");
            f.GoTo(2, 9);
            Check(f.WantedPlayer == 0, "another time there is for nobody");
            f.GoTo(3, 1, 32);
            f.Loaded();
            Check(f.Wanted == (3, 1) && f.WantedPlayer == 32, "it goes along while the hole before it is dropped");
            f.Loaded();
            Check(f.WantedPlayer == 0, "and is gone once it shows");
            f.GoTo(4, 0, 33);
            f.Missed();
            Check(f.State == State.Showing && f.WantedPlayer == 0, "nobody of a hole that can't be shown is looked for in another");
            f.Close();
            Check(!f.GoTo(5, 0, 34) && f.WantedPlayer == 0, "nor is anybody once it is closed");
        }

        private static void StaleLoads()
        {
            var f = Showing(0);
            f.GoTo(1, 0);
            f.GoTo(1, 500);
            Check(!f.Stale && f.Wanted == (1, 500), "another time in the hole that is loading needs no other load");
            f.GoTo(2, 0);
            Check(f.Stale, "another hole does");
            f.GoTo(1, 3);
            Check(!f.Stale && f.Wanted == (1, 3), "unless the first one is wanted again");
            f.GoTo(2, 6);
            f.Loaded();
            Check(f.State == State.Loading && f.Wanted == (2, 6) && !f.Stale, "after that the other one is being loaded");
            f.Close();
            Check(f.Stale && f.State == State.Loading, "closing makes it stale too");
            Check(!f.GoTo(2, 9) && f.Wanted == (2, 6), "and nothing can be wanted any more");
            f.Loaded();
            Check(f.State == State.Closing && !f.Stale && f.Wanted == null, "so it closes");
        }

        private static void OnlyAnotherHole()
        {
            var f = new SessionFlow();
            Check(!f.IsChangingHole, "nothing loads while closed");
            f.Open(0, 0);
            Check(!f.IsChangingHole, "the first hole isn't another one");
            f.Loaded();
            Check(!f.IsChangingHole, "nor does one load while it shows");
            f.GoTo(1, 0);
            Check(f.IsChangingHole, "another hole loads");
            f.GoTo(2, 0);
            Check(f.IsChangingHole, "and one after that");
            f.Loaded();
            Check(f.IsChangingHole, "until the last one is there");
            f.Missed();
            Check(!f.IsChangingHole && f.State == State.Showing, "or the one before is shown again");
            f.GoTo(1, 0);
            f.Close();
            Check(!f.IsChangingHole && f.State == State.Loading, "closing counts at once, before the load has ended");
            f.Loaded();
            Check(!f.IsChangingHole, "and to the end");
            f.Gone();
            f.Open(0, 0);
            Check(!f.IsChangingHole, "the next replay begins like the first");
        }

        /// <summary>
        /// Everything in any order: what is wanted is known exactly while something loads, and there is always a way out.
        /// </summary>
        private static void RequestsInAnyOrder()
        {
            var random = new Random(6);
            int bad = 0, stuck = 0;
            var seen = new HashSet<State>();
            for (int walk = 0; walk < 2000; walk++)
            {
                var f = new SessionFlow();
                for (int i = random.Next(12); i > 0; i--)
                {
                    State before = f.State;
                    var wanted = f.Wanted;
                    int hole = random.Next(3);
                    bool taken = true;
                    switch (random.Next(6))
                    {
                        case 0: taken = f.Open(hole, i); break;
                        case 1: taken = f.GoTo(hole, i); break;
                        case 2: f.Loaded(); break;
                        case 3: f.Missed(); break;
                        case 4: f.Close(); break;
                        case 5: f.Gone(); break;
                    }
                    seen.Add(f.State);
                    if (f.Wanted.HasValue != (f.State == State.Loading) || f.Stale && f.State != State.Loading || !taken && (f.State != before || f.Wanted != wanted))
                        bad++;
                }
                // Without closing, a load always ends in a hole or in closing.
                for (int i = 0; i < 2 && f.State == State.Loading; i++)
                    f.Loaded();
                if (f.State == State.Loading)
                    stuck++;
                f.Close();
                if (random.Next(2) == 0)
                    f.Loaded();
                else
                    f.Missed();
                f.Gone();
                if (f.State != State.Closed)
                    stuck++;
            }
            Check(seen.Count == 4 && bad == 0, $"what is wanted is known exactly while something loads, in any order ({bad} times not)");
            Check(stuck == 0, $"and every state can be left ({stuck} times not)");
        }

        private static void SteppingThroughWork()
        {
            var done = new List<string>();
            IEnumerator Inner(string name, int waits)
            {
                done.Add(name);
                for (int i = 0; i < waits; i++)
                    yield return null;
                done.Add(name + " end");
            }
            IEnumerator Outer()
            {
                done.Add("start");
                yield return null;
                yield return Inner("a", 1);
                yield return Inner("b", 0);
                yield return Inner("c", 0);
                done.Add("end");
            }
            string Step(SteppedWork w)
            {
                done.Clear();
                bool more = w.Step();
                return string.Join(",", done) + (more ? "" : ".");
            }

            var work = new SteppedWork(Outer());
            Check(done.Count == 0, "nothing is done before the first step");
            Check(Step(work) == "start", "null leaves the rest for the next step");
            Check(Step(work) == "a", "other work is done first, and begins at once: " + string.Join(",", done));
            string rest = Step(work);
            Check(rest == "a end,b,b end,c,c end,end.", "work that needn't wait takes no steps of its own: " + rest);
            Check(Step(work) == "." && Step(work) == ".", "after the end there is nothing left to do");

            work = new SteppedWork(Inner("alone", 0));
            Check(Step(work) == "alone,alone end.", "work with no waits is done in one step");

            IEnumerator Deep(int depth)
            {
                if (depth > 0)
                    yield return Deep(depth - 1);
                else
                    yield return null;
                done.Add(depth.ToString());
            }
            work = new SteppedWork(Deep(3));
            Check(Step(work) == "" && Step(work) == "0,1,2,3.", "any depth: " + string.Join(",", done));
        }

        private static void WorkThatFails()
        {
            var done = new List<string>();
            IEnumerator Bad()
            {
                try
                {
                    yield return null;
                    throw new InvalidOperationException("boom");
                }
                finally
                {
                    done.Add("inner");
                }
            }
            IEnumerator Outer()
            {
                try
                {
                    yield return Bad();
                    done.Add("not reached");
                }
                finally
                {
                    done.Add("outer");
                }
            }
            var work = new SteppedWork(Outer());
            Check(work.Step() && done.Count == 0, "all is well until it fails");
            Exception thrown = null;
            try { work.Step(); } catch (Exception e) { thrown = e; }
            Check(thrown is InvalidOperationException && thrown.Message == "boom", "what goes wrong within comes out of the step");
            Check(thrown?.StackTrace?.Contains(nameof(Bad)) == true, "and still says where it was");
            Check(string.Join(",", done) == "inner,outer", "both have cleaned up, the inner one first: " + string.Join(",", done));
            Check(!work.Step(), "and the work is over");

            IEnumerator Odd()
            {
                yield return "a moment";
            }
            thrown = null;
            try { new SteppedWork(Odd()).Step(); } catch (Exception e) { thrown = e; }
            Check(thrown is InvalidOperationException, "waiting for something it doesn't know is a mistake, not a wait of one step");
        }

        /// <summary>Work that the rest can do without.</summary>
        private static void WorkApart()
        {
            var done = new List<string>();
            IEnumerator Bad(int waits)
            {
                try
                {
                    for (int i = 0; i < waits; i++)
                        yield return null;
                    throw new InvalidOperationException("boom");
                }
                finally
                {
                    done.Add("cleaned up");
                }
            }
            IEnumerator Outer(int waits)
            {
                yield return SteppedWork.Apart(Bad(waits), e => done.Add(e.Message));
                done.Add("on");
                yield return SteppedWork.Apart(Fine(), e => done.Add("never"));
            }
            IEnumerator Fine()
            {
                done.Add("fine");
                yield return null;
                done.Add("too");
            }
            int Steps(SteppedWork w)
            {
                int steps = 1;
                while (w.Step())
                    steps++;
                return steps;
            }
            int taken = Steps(new SteppedWork(Outer(2)));
            Check(string.Join(",", done) == "cleaned up,boom,on,fine,too" && taken == 4, $"what goes wrong in it is told, and the rest goes on: {string.Join(",", done)} in {taken} steps");
            done.Clear();
            Steps(new SteppedWork(Outer(0)));
            Check(string.Join(",", done) == "cleaned up,boom,on,fine,too", "at once, too: " + string.Join(",", done));
            done.Clear();
            var work = new SteppedWork(Outer(2));
            work.Step();
            work.Dispose();
            Check(string.Join(",", done) == "cleaned up", "given up, it cleans up as well: " + string.Join(",", done));
        }

        private static void WorkCutShort()
        {
            var done = new List<string>();
            IEnumerator Inner(bool fails)
            {
                try
                {
                    while (true)
                        yield return null;
                }
                finally
                {
                    done.Add("inner");
                    if (fails)
                        throw new InvalidOperationException("clean-up");
                }
            }
            IEnumerator Outer(bool fails)
            {
                try
                {
                    yield return Inner(fails);
                }
                finally
                {
                    done.Add("outer");
                }
            }
            var work = new SteppedWork(Outer(false));
            work.Step();
            work.Dispose();
            Check(string.Join(",", done) == "inner,outer", "work that is given up cleans up, the inner one first: " + string.Join(",", done));
            work.Dispose();
            Check(done.Count == 2 && !work.Step(), "once, and then it is over");

            done.Clear();
            new SteppedWork(Outer(false)).Dispose();
            Check(done.Count == 0, "work that never began has nothing to clean up");

            work = new SteppedWork(Outer(true));
            work.Step();
            bool threw = false;
            try { work.Dispose(); } catch (InvalidOperationException) { threw = true; }
            Check(threw && string.Join(",", done) == "inner,outer", "a clean-up that fails doesn't stop the others: " + string.Join(",", done));
        }

        /// <summary>The file is read on another thread, one thing at a time, and closed when that is done.</summary>
        private static void ReadingBehindTheGame()
        {
            string path = Sample.Match(4, 20);
            var replay = new OpenReplay(path);
            Check(!replay.Busy, "nothing is read until it is asked for");
            Task open = replay.Open();
            Check(open.Wait(20000) && !replay.Busy, "a file opens");
            Check(replay.Info.Holes.Count > 0 && replay.Holes.Count > 0 && replay.Holes[0].Hole == 0 && !replay.CutOff, "and says what is in it");
            Task<HoleTimeline> hole = replay.Unpack(0);
            Check(hole.Wait(20000) && hole.Result.Length > 0, "a hole is unpacked");
            Check(Fails(replay.Unpack(99)) == ReplayFormatException.HoleDamaged, "one that isn't in the file can't be");
            Check(Fails(replay.Unpack(0)) == null, "and the next one still can");
            replay.Dispose();
            replay.Dispose();
            Check(!replay.Busy && Fails(replay.Unpack(0)) != null, "the file is let go of at once when nothing is reading it");

            for (int i = 0; i < 10; i++)
            {
                replay = new OpenReplay(path);
                Task last = replay.Open();
                if (i % 2 == 0)
                {
                    last.Wait();
                    last = replay.Unpack(0);
                }
                replay.Dispose();
                Check(SpinWait.SpinUntil(() => !replay.Busy, 20000) && last.IsCompleted && !last.IsFaulted && Fails(replay.Unpack(0)) != null,
                    "closed while it is read, a file is let go of when that is done");
            }

            string text = Sample.TempPath("sbgreplay");
            File.WriteAllText(text, "just text");
            replay = new OpenReplay(text);
            Check(Fails(replay.Open()) == ReplayFormatException.NotAReplay, "a file that isn't a replay says so");
            replay.Dispose();
            Check(!replay.Busy, "and closing that does no harm");
            replay = new OpenReplay(Sample.TempPath("sbgreplay"));
            Check(Fails(replay.Open()) == ReplayFormatException.Gone, "and so does one that isn't there");
            replay.Dispose();
        }

        /// <summary>What a task failed with, in words for the player; null when it didn't.</summary>
        private static string Fails(Task task)
        {
            try
            {
                task.GetAwaiter().GetResult();
                return null;
            }
            catch (ReplayFormatException e)
            {
                return e.Message;
            }
        }
    }
}
