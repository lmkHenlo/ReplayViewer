using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// The portraits of the players' golfers. They are made behind the loading screen from the doubles of a hole, once their
    /// outfits are on, and kept until the replay closes. Whoever has none is shown by their profile picture.
    /// </summary>
    internal sealed class GolferPictures
    {
        /// <summary>Never fewer than there are doubles in a hole.</summary>
        private const int MostKept = 200;
        /// <summary>How long a hole waits for all of them, in seconds. After that the rest go without, until the next hole.</summary>
        private const float LongestAll = 4;
        /// <summary>So many that fail one after another, before the first that works, are enough to know that none will.</summary>
        private const int MostFailures = 3;

        private readonly PortraitBook<Sprite> _book = new PortraitBook<Sprite>(MostKept, LetGo);
        /// <summary>By their id in the hole that is loaded.</summary>
        private readonly Dictionary<int, Sprite> _now = new Dictionary<int, Sprite>();
        /// <summary>What the one who is pictured now takes, without the frame in between.</summary>
        private readonly Stopwatch _taken = new Stopwatch();
        /// <summary>Both are null when reports are off.</summary>
        private readonly WatchReport _report;
        private WatchedHole _watched;
        private Gaps _gaps;
        private int _failures;
        private bool _hasWorked, _isOff;
        /// <summary>Two shots have been good once, or they haven't been and a mask was, so that the others start with that.</summary>
        private bool _shotsWork, _maskFirst;
        /// <summary>What there is to say of each way that was tried for the one who is pictured now, and what was wrong with it.</summary>
        private readonly List<string> _tries = new List<string>(), _problems = new List<string>();
        /// <summary>One of the ways broke off. It may go well in the next hole.</summary>
        private bool _hasBroken;

        internal GolferPictures(WatchReport report)
        {
            _report = report;
            if (report != null)
                report.Sheet = new PortraitSheet();
        }

        /// <summary>Null for a player of the hole without one.</summary>
        internal Sprite Of(int player) => _now.TryGetValue(player, out Sprite portrait) ? portrait : null;

        /// <summary>To be called when a hole goes. The next one has other ids for the same players. What was made is kept.</summary>
        internal void Leave() => _now.Clear();

        /// <summary>
        /// For stepped work: makes those that a hole needs and that aren't there yet, one in each frame. In the frame in which one is
        /// pictured, the next is made ready.
        /// </summary>
        /// <param name="players">The doubles by their id, before anything of the hole has been shown of them.</param>
        /// <param name="camera">The hole's.</param>
        /// <param name="stop">Says that the hole isn't wanted any more.</param>
        internal IEnumerator Make(Dictionary<int, StandIn> players, Camera camera, Gaps gaps, WatchedHole watched, Func<bool> stop)
        {
            _now.Clear();
            _book.NewHole();
            _gaps = gaps;
            _watched = watched;
            if (_isOff || !GameAccess.Works(GameAccess.ShowGolfers) || !GameAccess.Works(GameAccess.ShowOutfits))
                yield break;
            long begin = Stopwatch.GetTimestamp();
            double end = Time.realtimeSinceStartupAsDouble + LongestAll;
            PortraitStudio studio = null;
            try
            {
                foreach (KeyValuePair<int, StandIn> one in players)
                {
                    if (stop() || _isOff)
                        yield break;
                    string looks = one.Value.Looks;
                    if (looks == null)
                        Tell(one.Key, "has no outfit");
                    else if (_book.Find(looks, out Sprite known))
                    {
                        _now[one.Key] = known;
                        Tell(one.Key, known != null ? "has one already" : "has none, as before");
                    }
                    else if (!one.Value.IsDressed)
                        Tell(one.Key, "none, the outfit is late");
                    else if (Time.realtimeSinceStartupAsDouble > end)
                        Tell(one.Key, "none, there was no time left");
                    else if (Ready(one.Key, one.Value, camera, ref studio))
                    {
                        yield return null;
                        if (stop())
                            yield break;
                        Make(one.Key, looks, studio);
                    }
                }
            }
            finally
            {
                studio?.LetGo();
                Check(studio);
                if (watched != null)
                    watched.PortraitTime = WatchReport.Milliseconds(Stopwatch.GetTimestamp() - begin);
            }
        }

        /// <summary>Whether somebody waits for their picture now.</summary>
        private bool Ready(int player, StandIn who, Camera camera, ref PortraitStudio studio)
        {
            _taken.Restart();
            try
            {
                studio ??= new PortraitStudio(camera);
                studio.Ready(who);
                _taken.Stop();
                return true;
            }
            catch (Exception e)
            {
                string problem = MessageTally.Causes(e);
                Fail(problem, studio == null);
                Check(studio);
                TellTaken(player, "none, " + problem, studio);
                return false;
            }
        }

        private void Make(int player, string looks, PortraitStudio studio)
        {
            _taken.Start();
            _tries.Clear();
            _problems.Clear();
            _hasBroken = false;
            bool wasMaskFirst = _maskFirst;
            Sprite portrait = null;
            try
            {
                PortraitWay first = _maskFirst ? PortraitWay.Mask : PortraitWay.Shots, second = _maskFirst ? PortraitWay.Shots : PortraitWay.Mask;
                PortraitPicture picture = Take(studio, first);
                // Whatever isn't put back would be so once more.
                if (picture == null && studio.NotPutBack == null)
                    picture = Take(studio, second);
                if (picture != null)
                    portrait = Print(picture);
            }
            catch (Exception e)
            {
                _hasBroken = true;
                _problems.Add(MessageTally.Causes(e));
                _tries.Add(MessageTally.Causes(e));
            }
            finally
            {
                studio.Release();
            }
            _taken.Stop();
            if (portrait != null)
            {
                _hasWorked = true;
                _failures = 0;
            }
            else if (_hasBroken)
                Fail(string.Join("; ", _problems), false);
            else
                _gaps.Add(One(string.Join("; ", _problems)));
            if ((portrait != null || !_hasBroken) && _book.Keep(looks, portrait))
                _now[player] = portrait;
            Check(studio);
            TellTaken(player, $"{(portrait != null ? "made" : "none")}, {string.Join("; ", _tries)}", studio);
            if (_maskFirst != wasMaskFirst)
                _watched?.Portraits.Add("two shots haven't been good so far and a mask was, so from now on a mask is tried first");
        }

        /// <summary>Tries one way. Null when nothing came of it that can be shown.</summary>
        private PortraitPicture Take(PortraitStudio studio, PortraitWay way)
        {
            string name = way == PortraitWay.Shots ? "two shots" : "mask";
            PortraitPicture picture;
            try
            {
                picture = studio.Take(way);
            }
            catch (Exception e)
            {
                _hasBroken = true;
                _problems.Add($"{name}: {MessageTally.Causes(e)}");
                _tries.Add(_problems[_problems.Count - 1]);
                return null;
            }
            string result = picture.Problem == null ? name : $"{name}: {picture.Problem}";
            if (_report != null)
                _tries.Add($"{result} ({(_report.Sheet.Add(picture, studio.OnBlack, studio.OnWhite) ? $"number {_report.Sheet.Count} on the sheet, " : "")}{picture.Words()}{studio.HowMasked})");
            if (picture.Problem != null)
            {
                _problems.Add(result);
                return null;
            }
            if (way == PortraitWay.Shots)
                _shotsWork = true;
            else if (!_shotsWork)
                _maskFirst = true;
            return picture;
        }

        /// <summary>Whatever isn't put back would be so again with the next one.</summary>
        private void Check(PortraitStudio studio)
        {
            if (studio?.NotPutBack == null)
                return;
            _isOff = true;
            _gaps.Add($"After a player's portrait something isn't as it was ({studio.NotPutBack}), so no more are taken.");
        }

        /// <param name="all">There is no way to take any.</param>
        private void Fail(string problem, bool all)
        {
            _failures++;
            _isOff |= all || !_hasWorked && _failures >= MostFailures;
            _gaps.Add(_isOff ? $"The golfers of the players can't be pictured, so their cards show profile pictures ({problem})." : One(problem));
        }

        private static string One(string problem) => $"The golfer of a player can't be pictured ({problem}).";

        private static Sprite Print(PortraitPicture picture)
        {
            // Nothing in a scene knows of them, and the engine could take them for left over when the next one is loaded.
            var texture = new Texture2D(PortraitPicture.Width, PortraitPicture.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontUnloadUnusedAsset };
            try
            {
                texture.LoadRawTextureData(picture.Pixels);
                texture.Apply(false, true);
                Sprite portrait = Sprite.Create(texture, new Rect(0, 0, PortraitPicture.Width, PortraitPicture.Height), Vector2.zero, 100, 0, SpriteMeshType.FullRect);
                portrait.hideFlags = HideFlags.DontUnloadUnusedAsset;
                return portrait;
            }
            catch
            {
                Object.Destroy(texture);
                throw;
            }
        }

        /// <param name="studio">Null when there is none.</param>
        private void TellTaken(int player, string what, PortraitStudio studio)
        {
            Tell(player, FormattableString.Invariant($"{what}, {_taken.Elapsed.TotalMilliseconds:F1} ms"));
            if (studio != null)
                TellHow(studio);
        }

        private void Tell(int player, string what) => _watched?.Portraits.Add($"player {player}: {what}");

        /// <summary>One line for each hole. It is written anew after everyone, as anyone can need another camera than those before.</summary>
        private void TellHow(PortraitStudio studio)
        {
            const string Begin = "taken ";
            if (_watched == null)
                return;
            string facts = "in a way that can't be told";
            new GuardedStep("saying how portraits are taken", () => facts = studio.Facts()).Run();
            _watched.Portraits.RemoveAll(line => line.StartsWith(Begin));
            _watched.Portraits.Insert(0, Begin + facts);
        }

        /// <summary>All of them. Can be called any time.</summary>
        internal void LetGo()
        {
            _now.Clear();
            _book.Clear();
        }

        private static void LetGo(Sprite portrait)
        {
            if (portrait == null)
                return;
            Object.Destroy(portrait.texture);
            Object.Destroy(portrait);
        }
    }
}
