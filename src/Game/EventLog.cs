using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ReplayViewer
{
    /// <summary>One thing that the game has told you, with players by their guids. Those never leave the recorder.</summary>
    internal struct ToldEvent
    {
        internal EventKind Kind;
        internal ulong Actor, Target;
        internal int Icon, Number;
        internal string Text;
    }

    /// <summary>
    /// Listens for what the game tells everyone: hits, knockouts and finishes for its feed, quick chat, and the texts that pop
    /// up over heads. It only writes them down, as they come at any point of a frame; the recorder takes them in its own time.
    /// What people type is never listened to.
    /// </summary>
    internal static class EventLog
    {
        /// <summary>What can wait at once, in case of a host who sends no end of it. It is emptied in every frame of a hole.</summary>
        internal const int Most = 200;

        private static readonly List<ToldEvent> _told = new List<ToldEvent>(16);
        /// <summary>What has failed, by its feature. It doesn't listen until somebody resumes it.</summary>
        private static readonly Dictionary<string, Exception> _failed = new Dictionary<string, Exception>();

        /// <summary>In the order they came.</summary>
        internal static IReadOnlyList<ToldEvent> Told => _told;

        internal static void Forget() => _told.Clear();

        internal static void ListenToFeed() => Patch("InfoFeed", "ShowMessage", typeof(FromFeed), nameof(FromFeed.AfterMessage));

        internal static void ListenToQuickChat()
        {
            FromQuickChat.Prepare();
            Patch("TextChatManager", "UserCode_RpcDisplayQuickChatMessage__QuickChatMessageType__PlayerInfo", typeof(FromQuickChat), nameof(FromQuickChat.AfterMessage));
        }

        internal static void ListenToOverhead() => Patch("PlayerInfo", "PopUpText", typeof(FromOverhead), nameof(FromOverhead.AfterText));

        private static void Patch(string type, string method, Type of, string patch) =>
            Plugin.Harmony.Patch(GameAccess.Method(type, method) ?? throw new MissingMethodException(type, method), postfix: new HarmonyMethod(of, patch));

        /// <summary>
        /// The classes that name the game's types, of those features that have all they need. Even looking at their methods ends
        /// the game when one names a type that is gone.
        /// </summary>
        internal static IEnumerable<Type> Listeners()
        {
            if (GameAccess.Works(GameAccess.Feed))
                yield return typeof(FromFeed);
            if (GameAccess.Works(GameAccess.QuickChats))
                yield return typeof(FromQuickChat);
            if (GameAccess.Works(GameAccess.Overhead))
                yield return typeof(FromOverhead);
        }

        private static void Tell(in ToldEvent told)
        {
            if (_told.Count < Most)
                _told.Add(told);
        }

        /// <summary>Nothing that goes wrong here may get into the game, which goes on with its own work after it. <see cref="Check"/> tells of it.</summary>
        private static void Fail(string feature, Exception e) => _failed[feature] = e;

        /// <summary>Passes on what went wrong while listening.</summary>
        internal static void Check(string feature)
        {
            if (_failed.TryGetValue(feature, out Exception problem))
                throw new InvalidOperationException("listening to the game failed", problem);
        }

        internal static void Resume(string feature) => _failed.Remove(feature);

        private static class FromFeed
        {
            internal static void AfterMessage(InfoFeed.IMessageData __0)
            {
                if (_failed.ContainsKey(GameAccess.Feed))
                    return;
                try
                {
                    Read(__0);
                }
                catch (Exception e)
                {
                    Fail(GameAccess.Feed, e);
                }
            }

            private static void Read(InfoFeed.IMessageData message)
            {
                switch (message)
                {
                    case InfoFeed.ItemHitMessageData hit:
                        Tell(EventKind.ItemHit, hit.responsiblePlayer, hit.hitPlayer, hit.icon);
                        break;
                    case InfoFeed.KnockoutMessageData knockout:
                        Tell(EventKind.Knockout, knockout.responsiblePlayer, knockout.knockedOutPlayer, knockout.icon);
                        break;
                    case InfoFeed.SelfKnockoutMessageData knockout:
                        Tell(EventKind.SelfKnockout, knockout.playerGuid, 0, knockout.icon);
                        break;
                    case InfoFeed.EliminationMessaqeData elimination:
                        Tell(EventKind.Elimination, elimination.responsiblePlayer, elimination.knockedOutPlayer, elimination.icon);
                        break;
                    case InfoFeed.SelfEliminationMessageData elimination:
                        Tell(EventKind.SelfElimination, elimination.playerGuid, 0, elimination.icon);
                        break;
                    case InfoFeed.FinishedHoleMessageData finish:
                        EventLog.Tell(new ToldEvent
                        {
                            Kind = EventKind.Finished, Actor = finish.playerGuid, Icon = (int)finish.strokesUnderParType, Number = finish.displayPlacement,
                            Text = FinishDetails.Of(finish.strokesUnderPar, finish.isChipIn ? finish.distance : (float?)null, finish.isSpeedrun ? finish.time : (float?)null),
                        });
                        break;
                    case InfoFeed.DominatingMessageData domination:
                        Tell(EventKind.Domination, domination.dominatingPlayerGuid, domination.dominatedPlayerGuid, InfoFeedIconType.None);
                        break;
                    case InfoFeed.RevengeMessageData revenge:
                        Tell(EventKind.Revenge, revenge.previouslyDominatedPlayerGuid, revenge.previouslyDominatingPlayerGuid, InfoFeedIconType.None);
                        break;
                    case InfoFeed.BallDeflectionMessageData deflection:
                        Tell(EventKind.Deflection, deflection.responsiblePlayer, deflection.deflectedBallOwner, deflection.icon);
                        break;
                    case InfoFeed.SelfBallDeflectionMessageData deflection:
                        Tell(EventKind.SelfDeflection, deflection.player, 0, deflection.icon);
                        break;
                }
            }

            private static void Tell(EventKind kind, ulong actor, ulong target, InfoFeedIconType icon) =>
                EventLog.Tell(new ToldEvent { Kind = kind, Actor = actor, Target = target, Icon = (int)icon });
        }

        private static class FromQuickChat
        {
            /// <summary>Finds what it asks the game with now, as that takes a while.</summary>
            internal static void Prepare() => _ = GameAccess.ChatFields.IsShown;

            /// <summary>It runs for messages from people you have muted, too, and for ones the game doesn't have. Then nothing shows.</summary>
            internal static void AfterMessage(TextChatManager __instance, QuickChatMessageType __0, PlayerInfo __1)
            {
                if (_failed.ContainsKey(GameAccess.QuickChats))
                    return;
                try
                {
                    if (Enum.IsDefined(typeof(QuickChatMessageType), __0) && GameAccess.ChatFields.IsShown(__instance, __1, true))
                        Tell(new ToldEvent { Kind = EventKind.QuickChat, Actor = __1.PlayerId.Guid, Icon = (int)__0 });
                }
                catch (Exception e)
                {
                    Fail(GameAccess.QuickChats, e);
                }
            }
        }

        private static class FromOverhead
        {
            /// <summary>For somebody who can't be seen the game shows none.</summary>
            internal static void AfterText(PlayerInfo __instance, string __0, bool __1)
            {
                if (_failed.ContainsKey(GameAccess.Overhead))
                    return;
                try
                {
                    if (!string.IsNullOrEmpty(__0) && __instance.Movement.IsVisible)
                        Tell(new ToldEvent { Kind = EventKind.Popup, Actor = __instance.PlayerId.Guid, Text = __0, Number = __1 ? 1 : 0 });
                }
                catch (Exception e)
                {
                    Fail(GameAccess.Overhead, e);
                }
            }
        }
    }
}
