using System;
using System.Collections.Generic;
using System.Reflection;
using Game.Rendering.FlashFrame;
using Game.Rendering.ImpactFrame;
using Game.Rendering.StealthFrame;
using HarmonyLib;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The one place private game members are looked up. Everything the mod depends on is listed in
    /// <see cref="Needs"/> and checked at startup; a missing member turns off only the feature that needs it.
    /// "dev.sh check" makes the same checks on the game's DLLs.
    /// </summary>
    internal static class GameAccess
    {
        internal enum Kind { Type, Method, Property, Field, StaticField }

        internal readonly struct Need
        {
            /// <summary>Full type name; a nested type as "Outer+Inner".</summary>
            internal readonly string Type;
            /// <summary>Null for <see cref="Kind.Type"/>.</summary>
            internal readonly string Member;
            internal readonly Kind Kind;
            internal readonly string Feature;

            internal Need(string type, string member, Kind kind, string feature)
            {
                Type = type;
                Member = member;
                Kind = kind;
                Feature = feature;
            }

            public override string ToString() => Member == null ? Type : Type + "." + Member;
        }

        private const BindingFlags Declared = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static |
                                              BindingFlags.Public | BindingFlags.NonPublic;

        // The features, in words a player understands: the log says "Turned off: recording outfits".
        internal const string Matches = "recording matches", Players = "recording players", Animation = "recording animations",
            Scores = "recording scores", Outfits = "recording outfits", Pictures = "recording players' pictures", Balls = "recording balls", View = "recording your camera",
            ScreenEffects = "recording screen effects", FlashTeams = "recording the team colours of explosion flashes", Crosshairs = "recording crosshairs",
            Items = "recording everyone's items", LockOns = "recording what you lock on to", Meter = "recording the swing meter", Marks = "recording the grounds on the swing meter", Slots = "recording your item slots", Preview = "recording the line of a shot", Countdown = "recording the countdown to the end of a hole",
            Events = "recording what happens", Feed = "recording hits, knockouts and finishes", QuickChats = "recording quick chat", Overhead = "recording texts over heads", Sounds = "recording sounds",
            Objects = "recording carts and other objects", Hazards = "recording pendulums and lava spitters",
            ThrownItems = "recording thrown items", HitTees = "recording tees that fly off", Ice = "recording ice around frozen things", HeldItems = "recording items in hand",
            Extras = "recording effects on players", Effects = "recording effects", Storms = "recording storm clouds",
            Teams = "recording the team colours of effects", Slashes = "recording how strong swings look", KnockoutColours = "recording the colours of knockouts",
            Fireballs = "recording how fireballs grow", Flames = "recording how flames grow", Lightning = "recording the size of lightning",
            Celebrations = "recording effects for holing out", Looks = "recording every change in how objects look",
            Smoked = "recording who is hidden by smoke", Blinded = "recording who is blinded", SpringBoots = "recording spring boots", Aiming = "recording who aims",
            ExitCause = "telling a lost connection from leaving", Outcome = "telling how you did in a match",
            Playback = "playing replays", Colours = "showing the course's colours", Scenery = "showing mist and other scenery effects",
            Shuffled = "showing shuffled objects", Wind = "showing the wind", Invites = "joining from an invite while a replay is open",
            Connection = "keeping a replay open when the connection drops",
            ShowPlayers = "showing players", ShowOutfits = "showing outfits", ShowItems = "showing items in hand", ShowBalls = "showing balls",
            NearFade = "fading players near the camera", ShowObjects = "showing carts and other objects", ShowHazards = "showing pendulums and lava spitters",
            ShowThrown = "showing thrown items", ShowTees = "showing tees that fly off", ShowIce = "showing ice around frozen things", ShowWalls = "showing walls",
            ShowEffects = "showing effects", ShowStorms = "showing storm clouds", ShowScorches = "showing scorch marks", ShowExtras = "showing effects on players",
            ShowTeams = "showing the team colours of effects", ShowSlashes = "showing how strong swings were", ShowKnockoutColours = "showing the colours of knockouts",
            ShowFireballs = "showing how fireballs grow", ShowFlames = "showing how flames grow", ShowLightning = "showing the size of lightning",
            ShowShots = "showing railgun shots in full length", ShowShieldBreaks = "showing how shields burst", ShowGiantSteps = "showing the steps of giants",
            ShowIceFloors = "showing how ice floors break", ShowTethers = "showing sparks on tethers", ShowGiantExtras = "showing effects on giants",
            ShowStars = "showing stars over players who are knocked out", ShowCelebrations = "showing effects for holing out",
            ShowScreenEffects = "showing effects over your screen", ShowSparkles = "showing the sparkles of camera flashes", ShowFade = "fading the display in camera flashes", ShowWindSign = "showing how strong the wind is", ShowMeter = "showing the swing meter",
            ShowCharges = "showing how far others draw back a swing or charge an item", ShowSlots = "showing item slots", ShowLockOns = "showing what you locked on to", ShowCrosshairs = "showing crosshairs",
            ShowProgress = "showing the bar toward the hole", ShowMarkers = "showing distance markers", ShowGroundAhead = "working out the ground on swing meters", ShowPreview = "showing the line of a shot", ShowCountdown = "showing the countdown to the end of a hole",
            ShowOverhead = "showing texts over heads", ShowNames = "names above players", ShowSurface = "the look under water and lava",
            ShowGolfers = "golfer portraits",
            HeadParts = "hiding only the head in first person", HeadExtras = "hiding what an outfit has on the head in first person", CrosshairSpots = "looking at what is aimed at in first person", EyeRoom = "keeping first person out of walls", OthersScope = "looking through another player's railgun scope",
            Orbiting = "following others with the game's own camera", Pointer = "turning the camera with the mouse", MouseFeel = "the game's own mouse settings",
            ReplaysButton = "the Replays button in the main menu", ReplayList = "the list of replays", MenuHiding = "hiding the main menu behind the list of replays",
            ListPictures = "pictures in the list of replays", ListSounds = "sounds in the list of replays", ListPad = "using the list of replays with a controller",
            PlaySounds = "playing a replay's sounds";

        /// <summary>The one script here that is a library's and not the game's own.</summary>
        internal const string Trail = "Ara.AraTrail";
        private const string TrailLibrary = "AraTrail";
        /// <summary>How the types of the engine's renderer begin, which is a library, too.</summary>
        private const string Renderer = "UnityEngine.Rendering.Universal.", RendererLibrary = "Unity.RenderPipelines.Universal.Runtime";

        /// <summary>And those of its sound engine.</summary>
        private const string SoundEngine = "FMOD", SoundLibrary = "FMODUnity";

        internal static readonly Need[] Needs =
        {
            new Need("CourseManager", "MatchState", Kind.Property, Matches),
            new Need("CourseManager", "CurrentHoleCourseIndex", Kind.Property, Matches),
            new Need("BNetworkManager", "IsChangingScene", Kind.Property, Matches),
            new Need("GameManager", "CurrentCourse", Kind.Property, Matches),
            new Need("HoleData", null, Kind.Type, Matches),
            new Need("CourseData", "Holes", Kind.Property, Matches),
            new Need("GameManager", "LocalPlayerInfo", Kind.Property, Matches),
            new Need("Mirror.NetworkClient", "isConnected", Kind.Property, Matches),

            new Need("BNetworkManager", "IsOfflineOrLoggedOut", Kind.Property, ExitCause),
            new Need("BNetworkManager", "CurrentlyPlayingOffline", Kind.Property, ExitCause),

            new Need("GameManager", "RemotePlayers", Kind.Property, Players),
            new Need("PlayerInfo", "PlayerId", Kind.Property, Players),
            new Need("PlayerId", "Guid", Kind.Property, Players),
            new Need("PlayerId", "PlayerName", Kind.Property, Players),
            new Need("PlayerInfo", "ActiveGolfCartSeat", Kind.Property, Players),
            new Need("PlayerMovement", "IsVisible", Kind.Property, Players),
            new Need("PlayerMovement", "IsKnockedOut", Kind.Property, Players),
            new Need("EquipmentSwitcher", "NetworkequipmentType", Kind.Property, Players),

            new Need("PlayerInfo", "IsSmokeBombInvisibilityActive", Kind.Property, Smoked),
            new Need("PlayerInfo", "IsBlinded", Kind.Property, Blinded),
            new Need("PlayerInfo", "SpringBoots", Kind.Property, SpringBoots),
            new Need("PlayerInfo", "AsGolfer", Kind.Property, Aiming),
            new Need("PlayerInfo", "NetworkedIsAimingSwing", Kind.Property, Aiming),
            new Need("PlayerInfo", "NetworkedIsAimingItem", Kind.Property, Aiming),
            new Need("PlayerGolfer", "IsAimingSwing", Kind.Property, Aiming),
            new Need("PlayerInventory", "IsAimingItem", Kind.Property, Aiming),

            new Need("PlayerAnimatorIo", "animator", Kind.Field, Animation),
            new Need("PlayerAnimatorIo", "SpineStraighteningWeight", Kind.Property, Animation),
            new Need("PlayerInfo", "Spine1Bone", Kind.Property, Animation),
            new Need("PlayerInfo", "BonesParent", Kind.Property, Animation),

            new Need("CourseManager", "PlayerStates", Kind.Property, Scores),
            new Need("CourseManager+PlayerState", "matchStrokes", Kind.Field, Scores),
            new Need("CourseManager+PlayerState", "courseScore", Kind.Field, Scores),
            new Need("CourseManager+PlayerState", "matchResolution", Kind.Field, Scores),
            new Need("CourseManager+PlayerState", "isInSpectatorMode", Kind.Field, Scores),
            new Need("CourseManager", "GetSortedPlayerStates", Kind.Method, Outcome),
            new Need("CourseManager", "TeamStates", Kind.Property, Outcome),
            new Need("MatchSetupMenu", "CurrentGameMode", Kind.Property, Outcome),

            new Need("PlayerCosmetics+Loadout", "Get", Kind.Method, Outfits),
            new Need("PlayerId", "MediumIcon", Kind.Property, Pictures),
            new Need("PlayerIconManager", "AllocateIcon", Kind.Method, Pictures),
            new Need("PlayerIconManager", "ReturnIcon", Kind.Method, Pictures),
            new Need("PlayerIconManager+IconSize", null, Kind.Type, Pictures),
            new Need("PlayerCosmetics", "Switcher", Kind.Property, Outfits),
            new Need("PlayerCosmetics", "victoryDance", Kind.Field, Outfits),

            new Need("Mirror.NetworkClient", "spawned", Kind.StaticField, Balls),
            new Need("GolfBall", "IsHidden", Kind.Property, Balls),
            new Need("GolfBall", "Owner", Kind.Property, Balls),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Balls),

            new Need("GameManager", "Camera", Kind.Property, View),
            new Need("CameraModuleController", "CurrentModuleType", Kind.Property, View),

            new Need("FlashFrameController", "flashFrame", Kind.Field, ScreenEffects),
            new Need("StealthOverlayController", "stealthFrame", Kind.Field, ScreenEffects),
            new Need("Game.Rendering.FlashFrame.FlashFrameFeature", "Enabled", Kind.Property, ScreenEffects),
            new Need("Game.Rendering.StealthFrame.StealthFrameFeature", "Enabled", Kind.Property, ScreenEffects),
            new Need("Game.Rendering.ImpactFrame.ImpactFrameFeature", "DistortionCenter", Kind.Property, ScreenEffects),
            new Need("Game.Rendering.CRT.CRTFeature", "Enabled", Kind.Property, ScreenEffects),

            new Need("CameraModuleController", "impactFrameController", Kind.Field, FlashTeams),
            new Need("ImpactFrameController", "impactFrame", Kind.Field, FlashTeams),
            new Need("ImpactFrameController", "teamData", Kind.Field, FlashTeams),
            new Need("ImpactFrameTeamData", "lutTexture", Kind.Field, FlashTeams),

            new Need("ReticleManager", "currentReticle", Kind.Field, Crosshairs),
            new Need("ReticleManager", "railgunZoomReticle", Kind.Field, Crosshairs),
            new Need("ReticleManager", "fireballReticle", Kind.Field, Crosshairs),
            new Need("ReticleType", null, Kind.Type, Crosshairs),
            new Need("RailgunReticle", "previousProgress", Kind.Field, Crosshairs),
            new Need("FireballReticle", "valueRamp", Kind.Field, Crosshairs),
            new Need("ValueRamp", "increasing", Kind.Field, Crosshairs),

            new Need("LockOnTargetUiManager", "activeTargets", Kind.Field, LockOns),
            new Need("LockOnTargetUi", null, Kind.Type, LockOns),
            new Need("LockOnTarget", "GetLockOnPosition", Kind.Method, LockOns),
            new Need("LockOnTarget", "AsEntity", Kind.Property, LockOns),

            new Need("GameManager", "LocalPlayerAsGolfer", Kind.Property, Meter),
            new Need("PlayerGolfer", "SwingNormalizedCharge", Kind.Property, Meter),
            new Need("PlayerGolfer", "SwingNormalizedPower", Kind.Property, Meter),
            new Need("PlayerGolfer", "IsChargingSwing", Kind.Property, Meter),
            new Need("PlayerGolfer", "IsSwinging", Kind.Property, Meter),
            new Need("SwingPowerBarUi", "SetFlagIconInternal", Kind.Method, Meter),
            new Need("SwingPowerBarUi", "HideFlagIconInternal", Kind.Method, Meter),
            new Need("SwingPowerBarUi", "SetTerrainLayersInternal", Kind.Method, Marks),
            new Need("SwingPowerBarUi", "HideTerrainLayersInternal", Kind.Method, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "layer", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "levelHazard", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "outOfBoundsHazard", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "isOutOfLevelBounds", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "isPotentialHazard", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "startNormalizedPower", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "endNormalizedPower", Kind.Field, Marks),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "IsInvalid", Kind.Method, Marks),

            new Need("Hotkeys", "CurrentMode", Kind.Property, Slots),
            new Need("Hotkeys", "SelectedIndex", Kind.Property, Slots),
            new Need("Hotkeys", "hotkeyUis", Kind.Field, Slots),
            new Need("Hotkeys", "hotkeyPreviewUis", Kind.Field, Slots),
            new Need("Hotkeys", "isInventoryPitchVisible", Kind.Field, Slots),
            new Need("HotkeyUi", "icon", Kind.Field, Slots),
            new Need("PlayerInventory", "GetEffectiveSlot", Kind.Method, Slots),
            new Need("PlayerInventory", "GetUsesForSlot", Kind.Method, Slots),
            new Need("InventorySlot", "itemType", Kind.Field, Slots),
            new Need("PlayerGolfer", "SwingPitch", Kind.Property, Slots),
            new Need("PlayerSpectator", "TargetPlayer", Kind.Property, Slots),
            new Need("UiSettings", "UnknownItemIcon", Kind.Property, Slots),
            new Need("GolfCartSettings", "MaxPassengers", Kind.Property, Slots),

            new Need("PlayerInfo", "Inventory", Kind.Property, Items),
            new Need("PlayerInfo", "NetworkedEquippedItemIndex", Kind.Property, Items),
            new Need("PlayerInfo", "ActiveGolfCartSeat", Kind.Property, Items),
            new Need("PlayerInventory", "slots", Kind.Field, Items),
            new Need("PlayerInventory", "EquippedItemIndex", Kind.Property, Items),
            new Need("PlayerInventory", "GetEffectivelyEquippedItem", Kind.Method, Items),
            new Need("PlayerInventory", "GetEffectiveSlot", Kind.Method, Items),
            new Need("PlayerInventory", "GetUsesForSlot", Kind.Method, Items),
            new Need("PlayerInventory", "CanSelectItemAtAll", Kind.Method, Items),
            new Need("InventorySlot", "itemType", Kind.Field, Items),

            new Need("SwingTrajectoryPreview", "isVisible", Kind.Field, Preview),
            new Need("SwingTrajectoryPreview", "worldOrigin", Kind.Field, Preview),
            new Need("SwingTrajectoryPreview", "direction", Kind.Field, Preview),

            new Need("MatchEndCountdown", "isVisible", Kind.Field, Countdown),
            new Need("MatchEndCountdown", "isInOvertime", Kind.Field, Countdown),
            new Need("MatchEndCountdown", "displayedTime", Kind.Field, Countdown),

            new Need("InfoFeed", "ShowMessage", Kind.Method, Feed),
            new Need("InfoFeed+IMessageData", null, Kind.Type, Feed),
            new Need("InfoFeedIconType", null, Kind.Type, Feed),
            new Need("StrokesUnderParType", null, Kind.Type, Feed),
            new Need("InfoFeed+ItemHitMessageData", "responsiblePlayer", Kind.Field, Feed),
            new Need("InfoFeed+ItemHitMessageData", "hitPlayer", Kind.Field, Feed),
            new Need("InfoFeed+ItemHitMessageData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+KnockoutMessageData", "responsiblePlayer", Kind.Field, Feed),
            new Need("InfoFeed+KnockoutMessageData", "knockedOutPlayer", Kind.Field, Feed),
            new Need("InfoFeed+KnockoutMessageData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+EliminationMessaqeData", "responsiblePlayer", Kind.Field, Feed),
            new Need("InfoFeed+EliminationMessaqeData", "knockedOutPlayer", Kind.Field, Feed),
            new Need("InfoFeed+EliminationMessaqeData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+SelfKnockoutMessageData", "playerGuid", Kind.Field, Feed),
            new Need("InfoFeed+SelfKnockoutMessageData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+SelfEliminationMessageData", "playerGuid", Kind.Field, Feed),
            new Need("InfoFeed+SelfEliminationMessageData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "playerGuid", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "displayPlacement", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "strokesUnderParType", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "strokesUnderPar", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "isChipIn", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "distance", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "isSpeedrun", Kind.Field, Feed),
            new Need("InfoFeed+FinishedHoleMessageData", "time", Kind.Field, Feed),
            new Need("InfoFeed+DominatingMessageData", "dominatingPlayerGuid", Kind.Field, Feed),
            new Need("InfoFeed+DominatingMessageData", "dominatedPlayerGuid", Kind.Field, Feed),
            new Need("InfoFeed+RevengeMessageData", "previouslyDominatedPlayerGuid", Kind.Field, Feed),
            new Need("InfoFeed+RevengeMessageData", "previouslyDominatingPlayerGuid", Kind.Field, Feed),
            new Need("InfoFeed+BallDeflectionMessageData", "responsiblePlayer", Kind.Field, Feed),
            new Need("InfoFeed+BallDeflectionMessageData", "deflectedBallOwner", Kind.Field, Feed),
            new Need("InfoFeed+BallDeflectionMessageData", "icon", Kind.Field, Feed),
            new Need("InfoFeed+SelfBallDeflectionMessageData", "player", Kind.Field, Feed),
            new Need("InfoFeed+SelfBallDeflectionMessageData", "icon", Kind.Field, Feed),

            new Need("TextChatManager", "UserCode_RpcDisplayQuickChatMessage__QuickChatMessageType__PlayerInfo", Kind.Method, QuickChats),
            new Need("TextChatManager", "CanDisplayMessageFrom", Kind.Method, QuickChats),
            new Need("QuickChatMessageType", null, Kind.Type, QuickChats),
            new Need("PlayerInfo", "PlayerId", Kind.Property, QuickChats),
            new Need("PlayerId", "Guid", Kind.Property, QuickChats),

            new Need("FMOD.Studio.EventInstance", "start", Kind.Method, Sounds),
            new Need("FMOD.Studio.EventInstance", "stop", Kind.Method, Sounds),
            new Need("FMODUnity.RuntimeManager", "FindOrAddAttachedInstance", Kind.Method, Sounds),
            new Need("FMODUnity.RuntimeManager", "DetachInstanceFromGameObject", Kind.Method, Sounds),
            new Need("FMODUnity.RuntimeManager", "StudioSystem", Kind.Property, Sounds),
            new Need("FMOD.GUID", "Data1", Kind.Field, Sounds),
            new Need("FMOD.RESULT", null, Kind.Type, Sounds),
            new Need("FMOD.Studio.STOP_MODE", null, Kind.Type, Sounds),
            new Need("FMOD.Studio.EventDescription", null, Kind.Type, Sounds),
            new Need("PauseMenu", "IsPaused", Kind.Property, Sounds),
            new Need("FMODUnity.RuntimeManager", "CoreSystem", Kind.Property, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "StudioSystem", Kind.Property, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "HasBankLoaded", Kind.Method, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "OnDestroy", Kind.Method, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "OnApplicationPause", Kind.Method, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "instance", Kind.StaticField, PlaySounds),
            new Need("FMODUnity.RuntimeManager", "currentPlatform", Kind.Field, PlaySounds),
            new Need("FMODUnity.Platform", "LoadPlugins", Kind.Method, PlaySounds),
            new Need("FMODUnity.Settings", "MasterBanks", Kind.Field, PlaySounds),
            new Need("FMODUnity.StudioListener", "AttenuationObject", Kind.Property, PlaySounds),
            new Need("GameManager", "Camera", Kind.Property, Sounds),

            new Need("PlayerInfo", "PopUpText", Kind.Method, Overhead),
            new Need("PlayerInfo", "Movement", Kind.Property, Overhead),
            new Need("PlayerMovement", "IsVisible", Kind.Property, Overhead),
            new Need("PlayerInfo", "PlayerId", Kind.Property, Overhead),
            new Need("PlayerId", "Guid", Kind.Property, Overhead),

            new Need("Mirror.NetworkClient", "spawned", Kind.StaticField, Objects),
            new Need("Mirror.NetworkIdentity", "sceneId", Kind.Field, Objects),
            new Need("Mirror.NetworkIdentity", "assetId", Kind.Property, Objects),
            new Need("IngameSceneBootstrap", "Instance", Kind.Property, Objects),
            new Need("SingletonInitializer", null, Kind.Type, Objects),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Objects),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Objects),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Objects),
            new Need("GolfBall", null, Kind.Type, Objects),

            new Need("Brimstone.Level.EntitySpawnerBase", "SpawnInstance", Kind.Method, Hazards),
            new Need("IngameSceneBootstrap", "Awake", Kind.Method, Hazards),
            new Need("IngameSceneBootstrap", "Instance", Kind.Property, Hazards),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Hazards),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Hazards),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Hazards),

            new Need("ThrownUsedItem", "ActiveInstances", Kind.StaticField, ThrownItems),
            new Need("ThrownUsedItem", "Type", Kind.Property, ThrownItems),
            new Need("ThrownUsedItemType", null, Kind.Type, ThrownItems),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, ThrownItems),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, ThrownItems),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, ThrownItems),

            new Need("HitGolfTee", "Initialize", Kind.Method, HitTees),
            new Need("GolfTeeManager", "ReturnHitTee", Kind.Method, HitTees),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, HitTees),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, HitTees),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, HitTees),

            new Need("FreezeBombIceBlock", "Initialize", Kind.Method, Ice),
            new Need("FreezeBombIceBlock", "InformReturnedToPool", Kind.Method, Ice),
            new Need("FreezeBombIceBlock", "vfx", Kind.Field, Ice),
            new Need("FrozenEntityVfx", null, Kind.Type, Ice),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Ice),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Ice),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Ice),

            new Need("PlayerInfo", "RightHandEquipmentSwitcher", Kind.Property, HeldItems),
            new Need("PlayerInfo", "LeftHandEquipmentSwitcher", Kind.Property, HeldItems),
            new Need("EquipmentSwitcher", "CurrentEquipment", Kind.Property, HeldItems),
            new Need("Equipment", "Type", Kind.Property, HeldItems),
            new Need("Equipment", "HasCosmetics", Kind.Property, HeldItems),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, HeldItems),

            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Extras),

            new Need("VfxPersistentData", "TryGetPooledVfxInternal", Kind.Method, Effects),
            new Need("PoolableParticleSystem", "ReturnToPool", Kind.Method, Effects),
            new Need("VfxType", null, Kind.Type, Effects),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Effects),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Effects),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Effects),

            new Need("VfxPersistentData", "GetUnusedThunderstormCloudInternal", Kind.Method, Storms),
            new Need("VfxPersistentData", "GetUnusedThunderstormSpiritInternal", Kind.Method, Storms),
            new Need("VfxPersistentData", "ReturnThunderstormCloudInternal", Kind.Method, Storms),
            new Need("VfxPersistentData", "ReturnThunderstormSpiritInternal", Kind.Method, Storms),
            new Need("ThunderstormCloudVfx", null, Kind.Type, Storms),
            new Need("ThunderstormSpiritVfx", null, Kind.Type, Storms),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Storms),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Storms),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Storms),

            new Need("TeamColorVfxHandler", "SetTeam", Kind.Method, Teams),
            new Need("SwingSlashVfx", "SetDataInternal", Kind.Method, Slashes),
            new Need("KnockOutVfxVisuals", "SetColor", Kind.Method, KnockoutColours),
            new Need("FireballVfx", "SetProgress", Kind.Method, Fireballs),
            new Need("BurningIdleVfx", "SetProgress", Kind.Method, Flames),
            new Need("ThunderstormLightningSizeAdjustment", "SetDistanceFromCloud", Kind.Method, Lightning),

            new Need("PlayerInfo", "Cosmetics", Kind.Property, Celebrations),
            new Need("PlayerCosmetics", "Switcher", Kind.Property, Celebrations),
            new Need("PlayerCosmeticsSwitcher", "scoreVfx", Kind.Field, Celebrations),
            new Need("PlayerCosmeticsSwitcher", "CurrentScoreVfxRuntimeKey", Kind.Property, Celebrations),
            new Need("PlayerScoreVfxSwitcher", "ParticleSystem", Kind.Property, Celebrations),
            new Need("BPredictedRigidbody", "GetFirstVisualsContainer", Kind.Method, Celebrations),
            new Need("BPredictedRigidbody", "IsApplyingVisualSmoothing", Kind.Property, Celebrations),
            new Need("BPredictedRigidbody", "visualsContainers", Kind.Field, Celebrations),

            // The scripts of RigScripts and RigTables. One that is gone costs only what they say of it.
            new Need("FreezeBombIceBlock", null, Kind.Type, Looks),
            new Need("ThunderstormSpiritVfx", null, Kind.Type, Looks),
            new Need("ThunderstormCloudVfx", null, Kind.Type, Looks),
            new Need("PoolableParticleSystem", null, Kind.Type, Looks),
            new Need("LookAtCamera", null, Kind.Type, Looks),
            new Need("ForceRotation", null, Kind.Type, Looks),
            new Need("BLevelOfDetailParticles", null, Kind.Type, Looks),
            new Need(Trail, "emit", Kind.Field, Looks),
            new Need("Shake", "shakeTarget", Kind.Field, Looks),
            new Need("VfxDistanceScaler", "scaleTarget", Kind.Field, Looks),
            new Need("TrailVfx", "ribbonParticles", Kind.Field, Looks),
            new Need("MineVfx", null, Kind.Type, Looks),
            new Need("ItemSpawnerFillingVisuals", null, Kind.Type, Looks),
            new Need("TrafficVehicle", null, Kind.Type, Looks),
            new Need("GolfCartVfx", null, Kind.Type, Looks),
            new Need("MetalGeyserVfx", null, Kind.Type, Looks),
            new Need("WallVfx", null, Kind.Type, Looks),
            new Need("LevelHazardHeightController", null, Kind.Type, Looks),
            new Need("RailgunEquipmentVfx", null, Kind.Type, Looks),
            new Need("ThrownUsedItemMaterialHandler", null, Kind.Type, Looks),
            new Need("RespawnVfx", null, Kind.Type, Looks),
            new Need("TerrainExplosionDecal", null, Kind.Type, Looks),
            new Need("KnockedOutStar", null, Kind.Type, Looks),

            new Need("MainMenu", null, Kind.Type, Playback),
            new Need("MainMenu", "Awake", Kind.Method, ReplaysButton),
            new Need("MainMenu", "startGameButton", Kind.Field, ReplaysButton),
            new Need("MainMenuButton", "OnLocaleChanged", Kind.Method, ReplaysButton),
            new Need("MainMenuButton", "defaultWidth", Kind.Field, ReplaysButton),
            new Need("MainMenuButton", "defaultFontSize", Kind.Field, ReplaysButton),
            new Need("LocalizationManager", "CurrentLanguage", Kind.Property, ReplaysButton),

            new Need("MenuNavigation", "IsAtTopOfStack", Kind.Method, ReplayList),
            new Need("MenuNavigation", "add_OnExitEvent", Kind.Method, ReplayList),
            new Need("FullScreenMessage", "Show", Kind.Method, ReplayList),
            new Need("FullScreenMessage", "Hide", Kind.Method, ReplayList),
            new Need("FullScreenMessage", "IsDisplayingAnyMessage", Kind.Property, ReplayList),
            new Need("FullScreenMessage", "Instance", Kind.Property, ReplayList),
            new Need("FullScreenMessage+MessageOptions", null, Kind.Type, ReplayList),
            new Need("FullScreenMessage+ButtonEntry", null, Kind.Type, ReplayList),
            new Need("GameManager", "RichTextNoParse", Kind.Method, ReplayList),

            new Need("MainMenu", "Update", Kind.Method, MenuHiding),
            new Need("MainMenu", "animator", Kind.Field, MenuHiding),
            new Need("HoleData", "ScreenshotsThumbnail", Kind.Property, ListPictures),
            new Need("UiSfx", "type", Kind.Field, ListSounds),
            new Need("UiSfx+Type", null, Kind.Type, ListSounds),
            new Need("ControllerSelectable", "selectable", Kind.Field, ListPad),
            new Need("ControllerSelectable", "highlight", Kind.Field, ListPad),
            new Need("ControllerSelectable", "highlightColor", Kind.Field, ListPad),
            new Need("ControllerSelectable", "Selectable", Kind.Property, ListPad),
            new Need("ControllerSelectable", "add_Selected", Kind.Method, ListPad),
            new Need("MenuNavigation", "defaultSelection", Kind.Field, ListPad),
            new Need("MenuNavigation", "Select", Kind.Method, ListPad),
            new Need("MenuNavigation", "Selected", Kind.Property, ListPad),
            new Need("InputManager", "UsingGamepad", Kind.Property, ListPad),

            new Need("LoadingScreen", "Show", Kind.Method, Playback),
            new Need("LoadingScreen", "Hide", Kind.Method, Playback),
            new Need("LoadingScreen", "IsVisible", Kind.Property, Playback),
            new Need("LoadingScreen", "IsFadingScreenIn", Kind.Property, Playback),
            new Need("LoadingScreen", "IsFadingScreenOut", Kind.Property, Playback),
            new Need("InputManager", "CurrentModeMask", Kind.Property, Playback),
            new Need("GameManager", "AllCourses", Kind.Property, Playback),
            new Need("CourseCollection", "allHoles", Kind.Field, Playback),
            new Need("HoleData", "Scene", Kind.Property, Playback),
            new Need("GameManager", "Camera", Kind.Property, Playback),
            new Need("IngameSceneBootstrap", "HasInstance", Kind.Property, Playback),
            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, Playback),
            new Need("CameraModuleController", null, Kind.Type, Playback),
            new Need("BUpdate", "DeregisterCallback", Kind.Method, Playback),
            new Need("GolfHole", "IsMainHole", Kind.Property, Playback),
            new Need("Mirror.NetworkClient", "active", Kind.Property, Playback),
            new Need("Mirror.NetworkServer", "active", Kind.Property, Playback),
            new Need("Mirror.NetworkManager", "singleton", Kind.Property, Playback),
            new Need("Mirror.NetworkManager", "offlineScene", Kind.Field, Playback),

            new Need("PlayerCosmeticsSwitcher", "headRoot", Kind.Field, HeadParts),
            new Need("PlayerCosmeticsSwitcher", "headRenderer", Kind.Field, HeadParts),
            new Need("PlayerCosmeticsSwitcher", "mouthRenderer", Kind.Field, HeadParts),
            new Need("PlayerCosmeticsSwitcher", "skinnedVfxBones", Kind.Field, HeadExtras),
            new Need("GameManager", "LayerSettings", Kind.Property, CrosshairSpots),
            new Need("LayerSettings", "CameraCollidablesMask", Kind.Property, CrosshairSpots),
            new Need("GameManager", "LayerSettings", Kind.Property, EyeRoom),
            new Need("LayerSettings", "CameraCollidablesMask", Kind.Property, EyeRoom),
            new Need("GameManager", "ItemSettings", Kind.Property, OthersScope),
            new Need("ItemSettings", "RailgunZoomCameraLocalHeight", Kind.Property, OthersScope),
            new Need("ItemSettings", "RailgunZoomInitialFov", Kind.Property, OthersScope),
            new Need("ItemSettings", "RailgunZoomFinalFov", Kind.Property, OthersScope),
            new Need("ItemSettings", "RailgunZoomFovChangeDuration", Kind.Property, OthersScope),
            new Need("RailgunChargeUpVfx", "thirdPersonParticles", Kind.Field, OthersScope),
            new Need("RailgunChargeUpVfx", "firstPersonParticles", Kind.Field, OthersScope),

            new Need("CameraModuleController", "TryGetOrbitModule", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "initialPitch", Kind.Field, Orbiting),
            new Need("OrbitCameraModule", "SetSubject", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetSubjectLocalBounds", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetYaw", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetPitch", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetRoll", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetCameraSpaceTrackingOffset", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetUseHorizontalTrackingSpeedForVertical", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "SetDistanceAddition", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "UpdateModule", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "ForceUpdateModule", Kind.Method, Orbiting),
            new Need("OrbitCameraModule", "FieldOfView", Kind.Property, Orbiting),
            new Need("CameraModule", "position", Kind.Field, Orbiting),
            new Need("CameraModule", "rotation", Kind.Field, Orbiting),
            new Need("PlayerMovement", "uprightCollider", Kind.Field, Orbiting),
            new Need("CapsuleColliderSettings", "Scale", Kind.Method, Orbiting),
            new Need("CapsuleColliderSettings", "ToLocalBounds", Kind.Method, Orbiting),
            new Need("TransformExtensions", "GetLocalCompoundBounds", Kind.Method, Orbiting),
            new Need("GolfCartInfo", null, Kind.Type, Orbiting),
            new Need("GolfBall", null, Kind.Type, Orbiting),
            new Need("Mirror.NetworkManager", "playerPrefab", Kind.Field, Orbiting),
            new Need("Mirror.NetworkManager", "spawnPrefabs", Kind.Field, Orbiting),
            new Need("GameManager", "CameraGameplaySettings", Kind.Property, Orbiting),
            new Need("GameManager", "GolfSettings", Kind.Property, Orbiting),
            new Need("GameManager", "ItemSettings", Kind.Property, Orbiting),
            new Need("GolfSettings", "SwingHitBoxLocalCenter", Kind.Property, Orbiting),
            new Need("ItemSettings", "JumboBurgerSwingHitBoxLocalCenter", Kind.Property, Orbiting),
            new Need("ItemSettings", "JumboBurgerGiantFormScale", Kind.Property, Orbiting),
            new Need("ItemSettings", "JumboBurgerCameraDistanceAddition", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "IntoSwingAimTransitionDuration", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "OutOfSwingAimTransitionDuration", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "SwingAimVerticalTrackingOffset", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "SwingAimDistanceAddition", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "MaxSwingChargeDistanceAddition", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "IntoFreezeBombAimTransitionDuration", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "FreezeBombAimHorizontalTrackingOffset", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "FreezeBombAimVerticalTrackingOffset", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "FreezeBombAimDistanceAddition", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "IntoThunderstormAimTransitionDuration", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "ThunderstormAimVerticalTrackingOffset", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "ThunderstormAimDistanceAddition", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "IntoWallAimTransitionDuration", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "WallAimVerticalTrackingOffset", Kind.Property, Orbiting),
            new Need("CameraGameplaySettings", "WallAimDistanceAddition", Kind.Property, Orbiting),

            new Need("LevelBoundsTracker", "CurrentOutOfBoundsHazardWorldHeightLocalOnly", Kind.Property, ShowSurface),
            new Need("LevelBoundsTracker", "CurrentSecondaryHazardLocalOnly", Kind.Property, ShowSurface),
            new Need("SecondaryOutOfBoundsHazard", "Type", Kind.Property, ShowSurface),
            new Need("MainOutOfBoundsHazard", "Type", Kind.Property, ShowSurface),
            new Need("BoundsManager", null, Kind.Type, ShowSurface),
            new Need("OutOfBoundsHazard", null, Kind.Type, ShowSurface),
            new Need("PostProcessingManager", "SetDistanceBelowOutOfBoundsHazardSurface", Kind.Method, ShowSurface),

            new Need("InputManager", "SetCursorForceLocked", Kind.Method, Pointer),
            new Need("InputManager", "CurrentModeMask", Kind.Property, Pointer),

            new Need("GameSettings", "All", Kind.Property, MouseFeel),
            new Need("GameSettings+AllSettings", "Controls", Kind.Property, MouseFeel),
            new Need("GameSettings+AllSettings", "Graphics", Kind.Property, MouseFeel),
            new Need("GameSettings+ControlSettings", "Mouse", Kind.Property, MouseFeel),
            new Need("GameSettings+GraphicsSettings", "FieldOfView", Kind.Property, MouseFeel),

            new Need("PostProcessingManager", "courseVolume", Kind.Field, Colours),
            new Need("HoleData", "PostProcessingVolumeProfileOverride", Kind.Property, Colours),
            new Need("HoleData", "ParentCourse", Kind.Property, Colours),
            new Need("CourseData", "VolumeProfile", Kind.Property, Colours),

            new Need("AmbientVfxManager", "seed", Kind.Field, Scenery),
            new Need("AmbientVfxManager", "OnSeedChanged", Kind.Method, Scenery),

            new Need("ObjectRandomizationManager", "seed", Kind.Field, Shuffled),
            new Need("ObjectRandomizationManager", "OnSeedChanged", Kind.Method, Shuffled),

            new Need("HoleData", "ParentCourse", Kind.Property, Wind),
            new Need("GameManager", "SharedPrefabs", Kind.Property, Wind),
            new Need("SharedPrefabsCollection", "GetCourseWindPrefabs", Kind.Method, Wind),
            new Need("CourseWindVfx", "SetInterpolation", Kind.Method, Wind),

            new Need("BNetworkManager", "ConnectToEosLobby", Kind.Method, Invites),
            new Need("BNetworkManager", "EosLobbyToConnectToFromMainMenu", Kind.Property, Invites),

            new Need("BNetworkManager", "CurrentlyPlayingOffline", Kind.Property, Connection),

            new Need("GameManager", "SharedPrefabs", Kind.Property, ShowPlayers),
            new Need("SharedPrefabsCollection", "drivingRangeStaticScenePrefabs", Kind.Field, ShowPlayers),
            new Need("CustomizationMenuPreview", "playerModelPrefab", Kind.Field, ShowPlayers),

            new Need("PlayerCosmeticsSwitcher", "isCharacterPreview", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "characterPreviewTeam", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "cosmeticsSettings", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSettings", "skinColors", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "bodyRenderer", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "shoesRenderer", Kind.Field, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "SetSkinColor", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "SetKnockedOut", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "SetIsBlinded", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "SetRenderingFeature", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "ApplyActiveRenderFeaturesToChildren", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsSwitcher", "CancelLoading", Kind.Method, ShowOutfits),
            new Need("PlayerCosmetics+Loadout", "Apply", Kind.Method, ShowOutfits),
            new Need("PlayerCosmetics+Loadout", "Get", Kind.Method, ShowOutfits),
            new Need("PlayerCosmeticsObjectSwitcher", "OverrideModel", Kind.Method, ShowOutfits),

            new Need("PlayerCosmeticsSwitcher", "rightHand", Kind.Field, ShowGolfers),
            new Need("PlayerCosmeticsSwitcher", "leftHand", Kind.Field, ShowGolfers),
            new Need("UnityEngine.Rendering.Universal.CameraExtensions", "GetUniversalAdditionalCameraData", Kind.Method, ShowGolfers),
            new Need("UnityEngine.Rendering.Universal.LightExtensions", "GetUniversalAdditionalLightData", Kind.Method, ShowGolfers),
            new Need("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData", "volumeLayerMask", Kind.Property, ShowGolfers),
            new Need("UnityEngine.Rendering.Universal.UniversalAdditionalLightData", "renderingLayers", Kind.Property, ShowGolfers),

            new Need("PlayerCosmeticsSwitcher", "rightHand", Kind.Field, ShowItems),
            new Need("PlayerCosmeticsSwitcher", "leftHand", Kind.Field, ShowItems),
            new Need("EquipmentSwitcher", "GetEquipment", Kind.Method, ShowItems),
            new Need("EquipmentSwitcher", "OnWillBeDestroyed", Kind.Method, ShowItems),
            new Need("EquipmentManager", "GetUnusedEquipment", Kind.Method, ShowItems),
            new Need("Equipment", null, Kind.Type, ShowItems),
            new Need("GameManager", "LayerSettings", Kind.Property, ShowItems),
            new Need("LayerSettings", "ItemsLayer", Kind.Property, ShowItems),
            new Need("MineVfx", "SetTeam", Kind.Method, ShowItems),
            new Need("GolfCartEquipment", "SetTeam", Kind.Method, ShowItems),
            new Need("RailgunEquipmentVfx", "SetTeam", Kind.Method, ShowItems),
            new Need("ElectromagnetEquipment", "SetTeam", Kind.Method, ShowItems),
            new Need("FireballEquipment", "SetTeam", Kind.Method, ShowItems),
            new Need("GameManager", "AllItems", Kind.Property, ShowItems),
            new Need("ItemCollection", "Count", Kind.Property, ShowItems),
            new Need("ItemCollection", "GetItemAtIndex", Kind.Method, ShowItems),
            new Need("ItemData", "AnimatorOverrideController", Kind.Property, ShowItems),
            new Need("ItemData", "AnimatorItemUseOnlyOverrideController", Kind.Property, ShowItems),
            new Need("GameManager", "ItemSettings", Kind.Property, ShowItems),
            new Need("ItemSettings", "SmokeBombInvisibilityAnimatorController", Kind.Property, ShowItems),
            new Need("ItemSettings", "JumboBurgerGiantFormAnimatorController", Kind.Property, ShowItems),
            new Need("ItemSettings", "BurningAnimatorController", Kind.Property, ShowItems),

            new Need("Mirror.NetworkManager", "singleton", Kind.Property, ShowBalls),
            new Need("Mirror.NetworkManager", "spawnPrefabs", Kind.Field, ShowBalls),

            new Need("PlayerShaderDataManager", "playerPositions", Kind.Field, NearFade),

            new Need("Mirror.NetworkManager", "singleton", Kind.Property, ShowObjects),
            new Need("Mirror.NetworkManager", "spawnPrefabs", Kind.Field, ShowObjects),
            new Need("Mirror.NetworkIdentity", "assetId", Kind.Property, ShowObjects),
            new Need("Mirror.NetworkIdentity", "sceneId", Kind.Field, ShowObjects),
            new Need("IngameSceneBootstrap", "Instance", Kind.Property, ShowObjects),
            new Need("SingletonInitializer", null, Kind.Type, ShowObjects),

            new Need("Brimstone.Level.EntitySpawnerBase", "SpawnInstance", Kind.Method, ShowHazards),
            new Need("IngameSceneBootstrap", "Awake", Kind.Method, ShowHazards),

            new Need("ThrownUsedItemManager", "prefabPerType", Kind.StaticField, ShowThrown),
            new Need("ThrownUsedItem", null, Kind.Type, ShowThrown),
            new Need("ThrownUsedItemType", null, Kind.Type, ShowThrown),

            new Need("GolfTeeManager", "hitTeePrefab", Kind.Field, ShowTees),
            new Need("HitGolfTee", null, Kind.Type, ShowTees),

            new Need("FreezeBombManager", "iceBlockPrefab", Kind.Field, ShowIce),
            new Need("FreezeBombIceBlock", "vfx", Kind.Field, ShowIce),
            new Need("FrozenEntityVfx", null, Kind.Type, ShowIce),

            new Need("Wall", null, Kind.Type, ShowWalls),
            new Need("WallManager", "wallTypeByPrefab", Kind.Field, ShowWalls),
            new Need("WallVariantVisuals", null, Kind.Type, ShowWalls),
            new Need("WallType", null, Kind.Type, ShowWalls),
            new Need("HoleData", "ParentCourse", Kind.Property, ShowWalls),
            new Need("CourseData", "WallPrefabVariantType", Kind.Property, ShowWalls),

            new Need("VfxPersistentData", "vfxPools", Kind.Field, ShowEffects),
            new Need("ObjectPool`1", "Prefab", Kind.Property, ShowEffects),
            new Need("ObjectPool`1", "PrefabLoaded", Kind.Property, ShowEffects),
            new Need("PoolableParticleSystem", null, Kind.Type, ShowEffects),
            new Need("VfxType", null, Kind.Type, ShowEffects),

            new Need("VfxPersistentData", "thunderstormCloudPrefab", Kind.Field, ShowStorms),
            new Need("VfxPersistentData", "thunderstormSpiritPrefab", Kind.Field, ShowStorms),
            new Need("ThunderstormCloudVfx", null, Kind.Type, ShowStorms),
            new Need("ThunderstormSpiritVfx", null, Kind.Type, ShowStorms),

            new Need("TerrainExplosionDecal", "texturePool", Kind.Field, ShowScorches),
            new Need("TerrainExplosionDecal", "texture", Kind.Field, ShowScorches),
            new Need("TerrainExplosionDecal", "erosionOffset", Kind.Field, ShowScorches),

            new Need("TeamColorVfxHandler", "SetTeam", Kind.Method, ShowTeams),
            new Need("TeamColorVfxAdjustment", null, Kind.Type, ShowTeams),
            new Need("SwingSlashVfx", "SetData", Kind.Method, ShowSlashes),
            new Need("KnockOutVfxVisuals", "SetColor", Kind.Method, ShowKnockoutColours),
            new Need("KnockOutVfxColor", null, Kind.Type, ShowKnockoutColours),
            new Need("FireballVfx", "SetProgress", Kind.Method, ShowFireballs),
            new Need("BurningIdleVfx", "SetProgress", Kind.Method, ShowFlames),
            new Need("ThunderstormLightningSizeAdjustment", "SetDistanceFromCloud", Kind.Method, ShowLightning),
            new Need("RailgunShootVfx", "SetPoints", Kind.Method, ShowShots),
            new Need("RailgunShootVfx", "beams", Kind.Field, ShowShots),
            new Need("ElectromagnetShieldBreakVfx", "SetRadius", Kind.Method, ShowShieldBreaks),
            new Need("JumboBurgerFootstepVfx", "UpdateFromScale", Kind.Method, ShowGiantSteps),
            new Need("IceBreakableFloorVfx", "particleData", Kind.Field, ShowIceFloors),
            new Need("IceBreakableVfxParticleData", "particles", Kind.Field, ShowIceFloors),
            new Need("IceBreakableVfxParticleData", "areaEmissionRatio", Kind.Field, ShowIceFloors),
            new Need("SwitcherooTetherVfx", "lineParticles", Kind.Field, ShowTethers),
            new Need("SwitcherooTetherBreakVfx", "lineParticles", Kind.Field, ShowTethers),
            new Need("SwitcherooTetherSuccessVfx", "lineParticles", Kind.Field, ShowTethers),
            new Need("PlayerStateVfx", "speedUpDropletsVfx", Kind.Field, ShowGiantExtras),
            new Need("PlayerStateVfx", "speedUpDropletsSizeRange", Kind.Field, ShowGiantExtras),
            new Need("PlayerStateVfx", "chilledScalingParticles", Kind.Field, ShowGiantExtras),
            new Need("ChilledVfxParticleData", "UpdateFromNormalizedScale", Kind.Method, ShowGiantExtras),
            new Need("PlayerMovementVfx", "InformCharacterScaleChanged", Kind.Method, ShowGiantExtras),
            new Need("GameManager", "ItemSettings", Kind.Property, ShowGiantExtras),
            new Need("ItemSettings", "JumboBurgerGiantFormScale", Kind.Property, ShowGiantExtras),

            new Need("KnockedOutVfx", "starTemplate", Kind.Field, ShowStars),
            new Need("KnockedOutVfx", "starContainer", Kind.Field, ShowStars),
            new Need("KnockedOutStar", null, Kind.Type, ShowStars),

            new Need("PlayerCosmeticsMetadata", "model", Kind.Field, ShowCelebrations),

            new Need("FlashFrameController", "flashFrame", Kind.Field, ShowScreenEffects),
            new Need("StealthOverlayController", "stealthFrame", Kind.Field, ShowScreenEffects),
            new Need("StealthOverlayController", "teamData", Kind.Field, ShowScreenEffects),
            new Need("StealthOverlayTeamColorData", "lut", Kind.Field, ShowScreenEffects),
            new Need("CameraModuleController", "impactFrameController", Kind.Field, ShowScreenEffects),
            new Need("ImpactFrameController", "impactFrame", Kind.Field, ShowScreenEffects),
            new Need("ImpactFrameController", "teamData", Kind.Field, ShowScreenEffects),
            new Need("ImpactFrameTeamData", "lutTexture", Kind.Field, ShowScreenEffects),
            new Need("Game.Rendering.CRT.CRTFeature", "Enabled", Kind.Property, ShowScreenEffects),
            new Need("GameSettings+GeneralSettings", "ExplosionFlashes", Kind.Property, ShowScreenEffects),
            new Need("GameSettings+GraphicsSettings", "CrtEnabled", Kind.Property, ShowScreenEffects),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowSparkles),
            new Need("UiVisibilityController", null, Kind.Type, ShowSparkles),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowSparkles),
            new Need("FlashScreenVfx", "canvasGroup", Kind.Field, ShowSparkles),
            new Need("FlashScreenVfx", "uiParticle", Kind.Field, ShowSparkles),
            new Need("FlashScreenVfx", "sparkleParticles", Kind.Field, ShowSparkles),
            new Need("FlashScreenVfx", "brightColor", Kind.Field, ShowSparkles),
            new Need("FlashScreenVfx", "darkColor", Kind.Field, ShowSparkles),
            new Need("GameSettings+GeneralSettings", "CameraFlashes", Kind.Property, ShowSparkles),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowFade),
            new Need("UiVisibilityController", null, Kind.Type, ShowFade),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowFade),
            new Need("HudManager", "canvasGroup", Kind.Field, ShowFade),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowCountdown),
            new Need("UiVisibilityController", null, Kind.Type, ShowCountdown),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowCountdown),
            new Need("MatchEndCountdown", "time", Kind.Field, ShowCountdown),
            new Need("MatchEndCountdown", "overtimeLabel", Kind.Field, ShowCountdown),
            new Need("MatchEndCountdown", "preOvertimeUrgencyThreshold", Kind.Field, ShowCountdown),
            new Need("MatchEndCountdown", "urgencyPopSizeFactor", Kind.Field, ShowCountdown),
            new Need("MatchEndCountdown", "urgencyPopDuration", Kind.Field, ShowCountdown),
            new Need("MatchEndCountdown", "urgencyColor", Kind.Field, ShowCountdown),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowWindSign),
            new Need("UiVisibilityController", null, Kind.Type, ShowWindSign),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowWindSign),
            new Need("HoleProgressBarUi", "strokesLabel", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "settings", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "windSpeedLabel", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "arrow", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "arrowStripes", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "arrowOutline", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "background", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "backgroundStripes", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "windDirectionObject", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "windSpeedObject", Kind.Field, ShowWindSign),
            new Need("WindInfoUi", "parent", Kind.Field, ShowWindSign),
            new Need("WindInfoUiSettings", null, Kind.Type, ShowWindSign),
            new Need("CourseData", "WindBackroundColor", Kind.Property, ShowWindSign),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowMeter),
            new Need("UiVisibilityController", null, Kind.Type, ShowMeter),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowMeter),
            new Need("SwingPowerBarUi", "powerFill", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "overchargeFill", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "fillGroup", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "powerLevel", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "powerLevelGroup", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "powerLabel", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "flagIcon", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "terrainLayerSectionParent", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "terrainLayerSectionTemplate", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "terrainLayerBrightness", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "overchargeFillColor", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "overchargedPopScaleAddition", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "overchargedPopDuration", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "releasePopScaleAddition", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "releasePopDuration", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "powerLevelFadeDuration", Kind.Field, ShowMeter),
            new Need("SwingPowerBarUi", "flagMaxYawXPosition", Kind.Field, ShowMeter),
            new Need("UiSettings", "SwingPowerBarFlagPreviewMaxYaw", Kind.Property, ShowMeter),
            new Need("TerrainManager", "Settings", Kind.Property, ShowMeter),
            new Need("TerrainSettings", "LayerSettings", Kind.Field, ShowMeter),
            new Need("TerrainSettings", "OutOfBoundsHazardSettings", Kind.Field, ShowMeter),
            new Need("TerrainLayerSettings", "SwingPowerBarColor", Kind.Property, ShowMeter),
            new Need("OutOfBoundsHazardSettings", "SwingPowerBarColor", Kind.Property, ShowMeter),
            new Need("HazardSettings", "levelHazardsByType", Kind.Field, ShowMeter),
            new Need("HazardSettings", "SwingPowerBarOutOfBoundsHazardOVerlayTexture", Kind.Property, ShowMeter),
            new Need("LevelHazardSettings", "swingPowerBarOverlayTexture", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "settings", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "windSpeedLabel", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "arrow", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "arrowStripes", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "arrowOutline", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "background", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "backgroundStripes", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "windDirectionObject", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "windSpeedObject", Kind.Field, ShowMeter),
            new Need("WindInfoUi", "parent", Kind.Field, ShowMeter),

            new Need("BoundsManager+LevelHazardInstance", null, Kind.Type, ShowGroundAhead),
            new Need("BoundsManager", "LevelBoundsCurveStartIndices", Kind.Property, ShowGroundAhead),
            new Need("BoundsManager", "LevelBoundsWorldCurves", Kind.Property, ShowGroundAhead),
            new Need("BoundsManager", "SecondaryOutOfBoundsHazardInstances", Kind.Property, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "airDragCoefficient", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "allTerrainHeightOverrides", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "allTerrainHeights", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "allTerrainLayerWeights", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "allTerrainOverrides", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "baseInitialSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "deltaTime", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "estimatedDistances", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "fullInitialSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "globalTerrainLayerIndicesPerLevelTerrainLayer", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "initialWorldPosition2d", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "levelHazards", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "mainOutOfBoundsHazardHeight", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "mainOutOfBoundsHazardMaxHeight", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "mainOutOfBoundsHazardType", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "normalizedInitialSpeeds", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "pitchRad", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "secondaryOutOfBoundsHazards", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "spatiallyHashedTerrains", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "terrainSize", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "verticalGravity", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateFirstGroundHitDistancesJob", "yawRad", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "absoluteVerticalGravity", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "allTerrainHeightOverrides", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "allTerrainHeights", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "allTerrainLayerWeights", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "allTerrainOverrides", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballFullStopLinearDamping", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballFullStopMaxDampingSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballFullStopMinDampingSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballMass", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballMaxAngularSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballRadius", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "ballTerrainPhysicsSettingsPerTerrainLayer", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "baseInitialSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "deltaTime", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "estimatedDistances", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "fullInitialSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "globalTerrainLayerIndicesPerLevelHazard", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "globalTerrainLayerIndicesPerLevelTerrainLayer", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "horizontalDirection", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "initialWorldPosition2d", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "levelHazards", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "mainOutOfBoundsHazardHeight", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "mainOutOfBoundsHazardMaxHeight", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "mainOutOfBoundsHazardType", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "movementDirectionRightInitialAngularSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "normalizedInitialSpeeds", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "secondaryOutOfBoundsHazards", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "spatiallyHashedTerrains", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.CalculateGroundRollStopDistancesJob", "terrainSize", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetBezierWindingAnglesSwingDistanceEstimationJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetBezierWindingAnglesSwingDistanceEstimationJob", "curves", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetBezierWindingAnglesSwingDistanceEstimationJob", "estimatedDistances", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetBezierWindingAnglesSwingDistanceEstimationJob", "windingAnglesRad", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", "curveCount", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", "splineCount", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", "splineCurveStartIndices", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", "windingAnglesRad", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.GetWindingNumbersFromAnglesSwingDistanceEstimationJob", "windingNumbers", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "desiredDistance", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "estimatedDistances", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "isPutt", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "normalizedInitialSpeeds", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "requiredNormalizedSpeed", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessDistanceEstimationsJob", "terrainLayerNormalizedSwingPowers", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessLevelBoundsUpdateSwingDistanceEstimationResultsJob", null, Kind.Type, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessLevelBoundsUpdateSwingDistanceEstimationResultsJob", "estimatedDistances", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessLevelBoundsUpdateSwingDistanceEstimationResultsJob", "levelBoundsSplineCount", Kind.Field, ShowGroundAhead),
            new Need("Brimstone.BallDistanceJobs.ProcessLevelBoundsUpdateSwingDistanceEstimationResultsJob", "levelBoundsWindingNumbers", Kind.Field, ShowGroundAhead),
            new Need("GameManager", "GolfBallSettings", Kind.Property, ShowGroundAhead),
            new Need("GameManager", "GolfSettings", Kind.Property, ShowGroundAhead),
            new Need("GameManager", "HazardSettings", Kind.Property, ShowGroundAhead),
            new Need("GameManager", "ItemSettings", Kind.Property, ShowGroundAhead),
            new Need("GameManager", "UiSettings", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "FullStopLinearDamping", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "FullStopMaxDampingSpeed", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "FullStopMinDampingSpeed", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "JumboBurgerGiantSwingLinearAirDragFactor", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "LinearAirDragFactor", Kind.Property, ShowGroundAhead),
            new Need("GolfBallSettings", "RocketDriverSwingLinearAirDragFactor", Kind.Property, ShowGroundAhead),
            new Need("GolfSettings", "BallPrefab", Kind.Property, ShowGroundAhead),
            new Need("GolfSettings", "SwingHitBoxLocalCenter", Kind.Property, ShowGroundAhead),
            new Need("GolfSettings", "SwingHitBoxSize", Kind.Property, ShowGroundAhead),
            new Need("HazardSettings", "globalTerrainLayerIndicesPerLevelHazard", Kind.Field, ShowGroundAhead),
            new Need("Hittable", null, Kind.Type, ShowGroundAhead),
            new Need("Hittable", "SwingSettings", Kind.Property, ShowGroundAhead),
            new Need("ItemSettings", "JumboBurgerSwingHitBoxLocalCenter", Kind.Property, ShowGroundAhead),
            new Need("ItemSettings", "JumboBurgerSwingHitBoxSize", Kind.Property, ShowGroundAhead),
            new Need("LevelHazard", null, Kind.Type, ShowGroundAhead),
            new Need("LevelHazardHeightController", null, Kind.Type, ShowGroundAhead),
            new Need("LevelHazardHeightController", "TargetHeight", Kind.Property, ShowGroundAhead),
            new Need("MainOutOfBoundsHazard", "Height", Kind.Property, ShowGroundAhead),
            new Need("MainOutOfBoundsHazard", "Type", Kind.Property, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "endNormalizedPower", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "IsInvalid", Kind.Method, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "isOutOfLevelBounds", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "isPotentialHazard", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "layer", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "levelHazard", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "outOfBoundsHazard", Kind.Field, ShowGroundAhead),
            new Need("PlayerGolfer+TerrainLayerNormalizedSwingPower", "startNormalizedPower", Kind.Field, ShowGroundAhead),
            new Need("SwingHittableSettings", "JumboBurgerGiantSwingHitSpinSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerJumboBurgerGiantPuttHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerJumboBurgerGiantSwingHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerPuttHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerRocketDriverPuttHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerRocketDriverSwingHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MaxPowerSwingHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MinPowerJumboBurgerGiantPuttHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MinPowerJumboBurgerGiantSwingHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MinPowerRocketDriverPuttHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "MinPowerRocketDriverSwingHitSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "ProjectilePostHitSpinSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "RocketDriverSwingHitSpinSpeed", Kind.Property, ShowGroundAhead),
            new Need("SwingHittableSettings", "SwingHitSpinSpeed", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "AllTerrainHeightOverrides", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "AllTerrainHeights", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "AllTerrainLayerWeights", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "AllTerrainOverrides", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "GlobalTerrainLayerIndicesPerLevelTerrainLayer", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "SpatiallyHashedJobsTerrains", Kind.Property, ShowGroundAhead),
            new Need("TerrainManager", "TerrainSize", Kind.Property, ShowGroundAhead),
            new Need("TerrainSettings", "JobsBallTerrainCollisionMaterialPerTerrainLayer", Kind.Property, ShowGroundAhead),
            new Need("UiSettings", "SwingPowerBarFlagPreviewMaxYaw", Kind.Property, ShowGroundAhead),
            new Need("PlayerGolfer+SwingDistanceEstimation", null, Kind.Type, ShowGroundAhead),
            new Need("TerrainManager+JobsTerrain", null, Kind.Type, ShowGroundAhead),
            new Need("TerrainLayerSettings+JobsPhysicsData", null, Kind.Type, ShowGroundAhead),
            new Need("MatchSetupRules+Rule", "SwingPower", Kind.StaticField, ShowGroundAhead),

            new Need("GameManager", "GolfSettings", Kind.Property, ShowCharges),
            new Need("GameManager", "ItemSettings", Kind.Property, ShowCharges),
            new Need("GolfSettings", "SwingChargeRiseDuration", Kind.Property, ShowCharges),
            new Need("GolfSettings", "SwingRegularFullChargeCoyoteTime", Kind.Property, ShowCharges),
            new Need("GolfSettings", "MaxSwingOvercharge", Kind.Property, ShowCharges),
            new Need("ItemSettings", "RocketDriverBaseNormalizedSwingPower", Kind.Property, ShowCharges),
            new Need("ItemSettings", "RocketDriverFullNormalizedSwingPower", Kind.Property, ShowCharges),
            new Need("ItemSettings", "JumboBurgerGiantFormBaseNormalizedSwingPower", Kind.Property, ShowCharges),
            new Need("ItemSettings", "JumboBurgerGiantFormFullNormalizedSwingPower", Kind.Property, ShowCharges),
            new Need("ItemSettings", "RailgunChargeDuration", Kind.Property, ShowCharges),
            new Need("ItemSettings", "FireballChargeDuration", Kind.Property, ShowCharges),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowSlots),
            new Need("UiVisibilityController", null, Kind.Type, ShowSlots),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowSlots),
            new Need("Hotkeys", "hotkeyUis", Kind.Field, ShowSlots),
            new Need("Hotkeys", "hotkeyPreviewUis", Kind.Field, ShowSlots),
            new Need("Hotkeys", "inventoryGroup", Kind.Field, ShowSlots),
            new Need("Hotkeys", "swingGroup", Kind.Field, ShowSlots),
            new Need("Hotkeys", "inventoryPitchGroup", Kind.Field, ShowSlots),
            new Need("Hotkeys", "swingPitchLabel", Kind.Field, ShowSlots),
            new Need("Hotkeys", "inventoryPitchLabel", Kind.Field, ShowSlots),
            new Need("Hotkeys", "swingPitchFill", Kind.Field, ShowSlots),
            new Need("Hotkeys", "golfCartSeatIcons", Kind.Field, ShowSlots),
            new Need("Hotkeys", "inventoryPitchFadeInTime", Kind.Field, ShowSlots),
            new Need("Hotkeys", "inventoryPitchFadeOutTime", Kind.Field, ShowSlots),
            new Need("Hotkeys", "defaultGolfClubIcon", Kind.Field, ShowSlots),
            new Need("Hotkeys", "cycleLeftButtonPrompt", Kind.Field, ShowSlots),
            new Need("Hotkeys", "cycleRightButtonPrompt", Kind.Field, ShowSlots),
            new Need("Hotkeys", "swingButtonPromptsGroup", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "icon", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "rectTransform", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "usesParent", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "useTemplate", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "useNormalizedSpacing", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "selectScale", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "selected", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "isInitialized", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "defaultSize", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "disarmed", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "buttonPrompt", Kind.Field, ShowSlots),
            new Need("HotkeyUi", "nameLocalizeStringEvent", Kind.Field, ShowSlots),
            new Need("ItemCollection", "TryGetItemData", Kind.Method, ShowSlots),
            new Need("ItemData", "Icon", Kind.Property, ShowSlots),
            new Need("ItemData", "LocalizedName", Kind.Property, ShowSlots),
            new Need("UiSettings", "GolfClubLocalizedName", Kind.Property, ShowSlots),
            new Need("UiSettings", "UnknownItemIcon", Kind.Property, ShowSlots),
            new Need("PlayerCosmeticsMetadata", "icon", Kind.Field, ShowSlots),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowLockOns),
            new Need("UiVisibilityController", null, Kind.Type, ShowLockOns),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowLockOns),
            new Need("LockOnTargetUiManager", "targetUiPrefab", Kind.Field, ShowLockOns),
            new Need("LockOnTargetUi", "container", Kind.Field, ShowLockOns),
            new Need("CameraModuleController", "WorldToScreenPoint", Kind.Method, ShowLockOns),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowCrosshairs),
            new Need("UiVisibilityController", null, Kind.Type, ShowCrosshairs),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowCrosshairs),
            new Need("ReticleManager", "disallowedReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "duelingPistolReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "elephantGunReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "rocketLauncherReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "freezeBombReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "flashCameraReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "thunderstormReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "railgunNonZoomReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "railgunZoomReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "fireballReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "switcherooReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleManager", "wallReticle", Kind.Field, ShowCrosshairs),
            new Need("ReticleType", null, Kind.Type, ShowCrosshairs),
            new Need("TeamColorImageHandler", "SetTeam", Kind.Method, ShowCrosshairs),
            new Need("RailgunReticle", "fillBars", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "ringRotators", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "ringRotatorMultiplierRange", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "dialPivot", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "outerReticle", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "outerReticleScaleRange", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticle", "outerReticleAnimator", Kind.Field, ShowCrosshairs),
            new Need("RailgunReticleFillBar", "SetProgress", Kind.Method, ShowCrosshairs),
            new Need("Rotator", "rotationSpeed", Kind.Field, ShowCrosshairs),
            new Need("FireballReticle", "rotationPivot", Kind.Field, ShowCrosshairs),
            new Need("FireballReticle", "rotationSpeedRange", Kind.Field, ShowCrosshairs),
            new Need("FireballReticle", "valueRamp", Kind.Field, ShowCrosshairs),
            new Need("FireballReticle", "curveAnimators", Kind.Field, ShowCrosshairs),
            new Need("ValueRamp", "rampSpeed", Kind.Field, ShowCrosshairs),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowProgress),
            new Need("UiVisibilityController", null, Kind.Type, ShowProgress),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowProgress),
            new Need("HoleProgressBarUi", "strokesLabel", Kind.Field, ShowProgress),
            new Need("HoleProgressBarUi", "strokesFadeInDuration", Kind.Field, ShowProgress),
            new Need("HoleProgressBarUi", "playerEntryParent", Kind.Field, ShowProgress),
            new Need("HoleProgressBarUi", "playerEntryPrefab", Kind.Field, ShowProgress),
            new Need("HoleProgressBarPlayerEntryUi", "teamBorder", Kind.Field, ShowProgress),
            new Need("HoleProgressBarPlayerEntryUi", "playerIcon", Kind.Field, ShowProgress),
            new Need("HoleProgressBarPlayerEntryUi", "speakingIcon", Kind.Field, ShowProgress),
            new Need("HoleProgressBarPlayerEntryUi", "localPlayerScale", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "settings", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "windSpeedLabel", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "arrow", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "arrowStripes", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "arrowOutline", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "background", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "backgroundStripes", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "windDirectionObject", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "windSpeedObject", Kind.Field, ShowProgress),
            new Need("WindInfoUi", "parent", Kind.Field, ShowProgress),
            new Need("GolfTeeingPlatform", "MinPlayerCount", Kind.Property, ShowProgress),
            new Need("TeamSettings", "TryGetTeamData", Kind.Method, ShowProgress),
            new Need("TeamData", "HoleProgressBarPlayerTeamColor", Kind.Property, ShowProgress),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowMarkers),
            new Need("UiVisibilityController", null, Kind.Type, ShowMarkers),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowMarkers),
            new Need("WorldspaceIconManager", "worldspaceIconPrefab", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconManager", "holeIcon", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconManager", "holeIconSettings", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconManager", "ballIcon", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconManager", "ballIconSettings", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "icon", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "offscreenArrow", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "onscreenArrow", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "offscreenArrowPivot", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "canvasGroup", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUi", "distanceLabel", Kind.Field, ShowMarkers),
            new Need("WorldspaceIconUiSettings", "WorldOffset", Kind.Property, ShowMarkers),
            new Need("WorldspaceIconUiSettings", "FadeStartDistance", Kind.Property, ShowMarkers),
            new Need("WorldspaceIconUiSettings", "OffscreenDistanceFromScreenEdge", Kind.Property, ShowMarkers),
            new Need("CameraModuleController", "WorldToScreenPoint", Kind.Method, ShowMarkers),

            new Need("SwingTrajectoryPreview", "lineRenderer", Kind.Field, ShowPreview),
            new Need("SwingTrajectoryPreview", "distance", Kind.Field, ShowPreview),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowOverhead),
            new Need("UiVisibilityController", null, Kind.Type, ShowOverhead),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowOverhead),
            new Need("TextPopupManager", "popupPrefab", Kind.Field, ShowOverhead),
            new Need("TextPopupManager", "defaultPopupSettings", Kind.Field, ShowOverhead),
            new Need("TextPopupManager", "penaltyPopupSettings", Kind.Field, ShowOverhead),
            new Need("TextPopupUi", "text", Kind.Field, ShowOverhead),
            new Need("TextPopupUiSettings", "Color", Kind.Property, ShowOverhead),
            new Need("TextPopupUiSettings", "MaxTextSize", Kind.Property, ShowOverhead),
            new Need("TextPopupUiSettings", "MinScale", Kind.Property, ShowOverhead),
            new Need("TextPopupUiSettings", "FinalHeightOffset", Kind.Property, ShowOverhead),
            new Need("GameManager", "UiSettings", Kind.Property, ShowOverhead),
            new Need("UiSettings", "PlayerTextPopupLocalOffset", Kind.Property, ShowOverhead),
            new Need("UiSettings", "PlayerTextPopupWorldOffset", Kind.Property, ShowOverhead),
            new Need("CameraModuleController", "WorldToScreenPoint", Kind.Method, ShowOverhead),

            new Need("GameplayScreenspaceUiCanvas", null, Kind.Type, ShowNames),
            new Need("UiVisibilityController", null, Kind.Type, ShowNames),
            new Need("CanvasAspectWidthScaler", null, Kind.Type, ShowNames),
            new Need("NameTagManager", "nameTagPrefab", Kind.Field, ShowNames),
            new Need("NameTagManager", "playerNameTagSettings", Kind.Field, ShowNames),
            new Need("NameTagUi", "tag", Kind.Field, ShowNames),
            new Need("NameTagUiSettings", "FadeStartDistance", Kind.Property, ShowNames),
            new Need("NameTagUiSettings", "FadeEndDistance", Kind.Property, ShowNames),
            new Need("NameTagUiSettings", "MinScale", Kind.Property, ShowNames),
            new Need("NameTagUiSettings", "MaxTextSize", Kind.Property, ShowNames),
            new Need("NameTagUiSettings", "MinTextSizeDistance", Kind.Property, ShowNames),
            new Need("NameTagUiSettings", "MaxTextSizeDistance", Kind.Property, ShowNames),
            new Need("GameManager", "UiSettings", Kind.Property, ShowNames),
            new Need("UiSettings", "PlayerNameTagLocalOffset", Kind.Property, ShowNames),
            new Need("UiSettings", "PlayerNameTagWorldOffset", Kind.Property, ShowNames),
            new Need("GameManager", "TeamSettings", Kind.Property, ShowNames),
            new Need("TeamSettings", "TryGetTeamData", Kind.Method, ShowNames),
            new Need("TeamData", "NameColor", Kind.Property, ShowNames),
            new Need("CameraModuleController", "WorldToScreenPoint", Kind.Method, ShowNames),

            new Need("Mirror.NetworkManager", "singleton", Kind.Property, ShowExtras),
            new Need("Mirror.NetworkManager", "playerPrefab", Kind.Field, ShowExtras),
        };

        // Typed access to private fields. Each group is looked up when it is first used, so that a type an update removed
        // stops only the step that asks for it.

        internal static class PlayerFields
        {
            internal static readonly AccessTools.FieldRef<PlayerAnimatorIo, Animator> Animator =
                AccessTools.FieldRefAccess<PlayerAnimatorIo, Animator>("animator");
        }

        internal static class ScreenFields
        {
            internal static readonly AccessTools.FieldRef<FlashFrameController, FlashFrameFeature> Flash =
                AccessTools.FieldRefAccess<FlashFrameController, FlashFrameFeature>("flashFrame");
            internal static readonly AccessTools.FieldRef<StealthOverlayController, StealthFrameFeature> Stealth =
                AccessTools.FieldRefAccess<StealthOverlayController, StealthFrameFeature>("stealthFrame");
        }

        /// <summary>Apart from the above, which recording needs, too.</summary>
        internal static class StealthFields
        {
            internal static readonly AccessTools.FieldRef<StealthOverlayController, StealthOverlayTeamColorData[]> Teams =
                AccessTools.FieldRefAccess<StealthOverlayController, StealthOverlayTeamColorData[]>("teamData");
        }

        internal static class FlashFields
        {
            internal static readonly AccessTools.FieldRef<CameraModuleController, ImpactFrameController> Controller =
                AccessTools.FieldRefAccess<CameraModuleController, ImpactFrameController>("impactFrameController");
            internal static readonly AccessTools.FieldRef<ImpactFrameController, ImpactFrameFeature> Feature =
                AccessTools.FieldRefAccess<ImpactFrameController, ImpactFrameFeature>("impactFrame");
            internal static readonly AccessTools.FieldRef<ImpactFrameController, List<ImpactFrameTeamData>> Teams =
                AccessTools.FieldRefAccess<ImpactFrameController, List<ImpactFrameTeamData>>("teamData");
        }

        internal static class ReticleFields
        {
            internal static readonly AccessTools.FieldRef<ReticleManager, ReticleType> Current = AccessTools.FieldRefAccess<ReticleManager, ReticleType>("currentReticle");
            internal static readonly AccessTools.FieldRef<ReticleManager, RailgunReticle> Scope = AccessTools.FieldRefAccess<ReticleManager, RailgunReticle>("railgunZoomReticle");
            internal static readonly AccessTools.FieldRef<ReticleManager, FireballReticle> Fireball = AccessTools.FieldRefAccess<ReticleManager, FireballReticle>("fireballReticle");
            internal static readonly AccessTools.FieldRef<RailgunReticle, float> Charge = AccessTools.FieldRefAccess<RailgunReticle, float>("previousProgress");
            internal static readonly AccessTools.FieldRef<FireballReticle, ValueRamp> Ramp = AccessTools.FieldRefAccess<FireballReticle, ValueRamp>("valueRamp");
            internal static readonly AccessTools.StructFieldRef<ValueRamp, bool> IsRising = AccessTools.StructFieldRefAccess<ValueRamp, bool>("increasing");
        }

        internal static class LockOnFields
        {
            internal static readonly AccessTools.FieldRef<LockOnTargetUiManager, Dictionary<LockOnTarget, LockOnTargetUi>> Marks =
                AccessTools.FieldRefAccess<LockOnTargetUiManager, Dictionary<LockOnTarget, LockOnTargetUi>>("activeTargets");
        }

        internal static class SlotFields
        {
            /// <summary>The slots at the bottom, and the small ones above them that show your items in a cart.</summary>
            internal static readonly AccessTools.FieldRef<Hotkeys, HotkeyUi[]> Large = AccessTools.FieldRefAccess<Hotkeys, HotkeyUi[]>("hotkeyUis");
            internal static readonly AccessTools.FieldRef<Hotkeys, HotkeyUi[]> Small = AccessTools.FieldRefAccess<Hotkeys, HotkeyUi[]>("hotkeyPreviewUis");
            internal static readonly AccessTools.FieldRef<Hotkeys, bool> HasAngle = AccessTools.FieldRefAccess<Hotkeys, bool>("isInventoryPitchVisible");
            internal static readonly AccessTools.FieldRef<HotkeyUi, UnityEngine.UI.Image> Icon = AccessTools.FieldRefAccess<HotkeyUi, UnityEngine.UI.Image>("icon");
        }

        /// <summary>Apart from the above, as everyone's items are recorded without a display.</summary>
        internal static class ItemFields
        {
            /// <summary>What is in a slot of someone's inventory, counting what your game has done before the host said so.</summary>
            internal static readonly Func<PlayerInventory, int, InventorySlot> Item =
                AccessTools.MethodDelegate<Func<PlayerInventory, int, InventorySlot>>(Method(nameof(PlayerInventory), "GetEffectiveSlot"));
        }

        internal static class PreviewFields
        {
            internal static readonly AccessTools.FieldRef<SwingTrajectoryPreview, bool> IsVisible = AccessTools.FieldRefAccess<SwingTrajectoryPreview, bool>("isVisible");
            internal static readonly AccessTools.FieldRef<SwingTrajectoryPreview, Vector3> From = AccessTools.FieldRefAccess<SwingTrajectoryPreview, Vector3>("worldOrigin");
            internal static readonly AccessTools.FieldRef<SwingTrajectoryPreview, Vector3> Direction = AccessTools.FieldRefAccess<SwingTrajectoryPreview, Vector3>("direction");
        }

        internal static class CountdownFields
        {
            internal static readonly AccessTools.FieldRef<MatchEndCountdown, bool> IsVisible = AccessTools.FieldRefAccess<MatchEndCountdown, bool>("isVisible");
            internal static readonly AccessTools.FieldRef<MatchEndCountdown, bool> IsOvertime = AccessTools.FieldRefAccess<MatchEndCountdown, bool>("isInOvertime");
            internal static readonly AccessTools.FieldRef<MatchEndCountdown, int> Seconds = AccessTools.FieldRefAccess<MatchEndCountdown, int>("displayedTime");
        }

        internal static class ChatFields
        {
            /// <summary>Whether you see what somebody says. The last is true for a quick message.</summary>
            internal static readonly Func<TextChatManager, PlayerInfo, bool, bool> IsShown =
                AccessTools.MethodDelegate<Func<TextChatManager, PlayerInfo, bool, bool>>(Method(nameof(TextChatManager), "CanDisplayMessageFrom"));
        }

        internal static class IceFields
        {
            /// <summary>The part of an ice block that is drawn.</summary>
            internal static readonly AccessTools.FieldRef<FreezeBombIceBlock, FrozenEntityVfx> Drawn =
                AccessTools.FieldRefAccess<FreezeBombIceBlock, FrozenEntityVfx>("vfx");
        }

        /// <summary>Apart from the above, which recording needs, too.</summary>
        internal static class IceModelFields
        {
            internal static readonly AccessTools.FieldRef<FreezeBombManager, FreezeBombIceBlock> Prefab =
                AccessTools.FieldRefAccess<FreezeBombManager, FreezeBombIceBlock>("iceBlockPrefab");
        }

        internal static class ThrownFields
        {
            internal static readonly AccessTools.FieldRef<Dictionary<ThrownUsedItemType, ThrownUsedItem>> Prefabs =
                AccessTools.StaticFieldRefAccess<Dictionary<ThrownUsedItemType, ThrownUsedItem>>(Field(nameof(ThrownUsedItemManager), "prefabPerType"));
        }

        internal static class TeeFields
        {
            internal static readonly AccessTools.FieldRef<GolfTeeManager, HitGolfTee> Prefab =
                AccessTools.FieldRefAccess<GolfTeeManager, HitGolfTee>("hitTeePrefab");
        }

        internal static class EffectFields
        {
            internal static readonly AccessTools.FieldRef<VfxPersistentData, Dictionary<VfxType, ObjectPool<PoolableParticleSystem>>> Pools =
                AccessTools.FieldRefAccess<VfxPersistentData, Dictionary<VfxType, ObjectPool<PoolableParticleSystem>>>("vfxPools");
        }

        internal static class StormFields
        {
            internal static readonly AccessTools.FieldRef<VfxPersistentData, ThunderstormCloudVfx> Cloud =
                AccessTools.FieldRefAccess<VfxPersistentData, ThunderstormCloudVfx>("thunderstormCloudPrefab");
            internal static readonly AccessTools.FieldRef<VfxPersistentData, ThunderstormSpiritVfx> Spirit =
                AccessTools.FieldRefAccess<VfxPersistentData, ThunderstormSpiritVfx>("thunderstormSpiritPrefab");
        }

        internal static class ScorchFields
        {
            internal static readonly AccessTools.FieldRef<TerrainExplosionDecal, Texture2D[]> Shapes =
                AccessTools.FieldRefAccess<TerrainExplosionDecal, Texture2D[]>("texturePool");
            internal static readonly AccessTools.FieldRef<TerrainExplosionDecal, Texture2D> Own =
                AccessTools.FieldRefAccess<TerrainExplosionDecal, Texture2D>("texture");
            internal static readonly AccessTools.FieldRef<TerrainExplosionDecal, float> Offset =
                AccessTools.FieldRefAccess<TerrainExplosionDecal, float>("erosionOffset");
        }

        internal static class ShotFields
        {
            internal static readonly AccessTools.FieldRef<RailgunShootVfx, ParticleSystem[]> Beams =
                AccessTools.FieldRefAccess<RailgunShootVfx, ParticleSystem[]>("beams");
        }

        internal static class IceFloorFields
        {
            internal static readonly AccessTools.FieldRef<IceBreakableFloorVfx, IceBreakableVfxParticleData[]> Parts =
                AccessTools.FieldRefAccess<IceBreakableFloorVfx, IceBreakableVfxParticleData[]>("particleData");
        }

        /// <summary>The specks along a tether: while it holds, when it breaks and when it did what it is for.</summary>
        internal static class TetherFields
        {
            internal static readonly AccessTools.FieldRef<SwitcherooTetherVfx, ParticleSystem> Specks =
                AccessTools.FieldRefAccess<SwitcherooTetherVfx, ParticleSystem>("lineParticles");
            internal static readonly AccessTools.FieldRef<SwitcherooTetherBreakVfx, ParticleSystem> Broken =
                AccessTools.FieldRefAccess<SwitcherooTetherBreakVfx, ParticleSystem>("lineParticles");
            internal static readonly AccessTools.FieldRef<SwitcherooTetherSuccessVfx, ParticleSystem[]> Done =
                AccessTools.FieldRefAccess<SwitcherooTetherSuccessVfx, ParticleSystem[]>("lineParticles");
        }

        internal static class GiantFields
        {
            internal static readonly AccessTools.FieldRef<PlayerStateVfx, ParticleSystem> Droplets =
                AccessTools.FieldRefAccess<PlayerStateVfx, ParticleSystem>("speedUpDropletsVfx");
            internal static readonly AccessTools.FieldRef<PlayerStateVfx, Vector2> DropletSizes =
                AccessTools.FieldRefAccess<PlayerStateVfx, Vector2>("speedUpDropletsSizeRange");
            internal static readonly AccessTools.FieldRef<PlayerStateVfx, ChilledVfxParticleData[]> Chilled =
                AccessTools.FieldRefAccess<PlayerStateVfx, ChilledVfxParticleData[]>("chilledScalingParticles");
        }

        internal static class StarFields
        {
            /// <summary>What the stars are copied from, and what they are in.</summary>
            internal static readonly AccessTools.FieldRef<KnockedOutVfx, KnockedOutStar> Template =
                AccessTools.FieldRefAccess<KnockedOutVfx, KnockedOutStar>("starTemplate");
            internal static readonly AccessTools.FieldRef<KnockedOutVfx, Transform> Container =
                AccessTools.FieldRefAccess<KnockedOutVfx, Transform>("starContainer");
        }

        internal static class WallFields
        {
            /// <summary>What a wall looks like on each kind of course.</summary>
            internal static readonly AccessTools.FieldRef<WallManager, Dictionary<WallType, WallVariantVisuals>> Looks =
                AccessTools.FieldRefAccess<WallManager, Dictionary<WallType, WallVariantVisuals>>("wallTypeByPrefab");
        }

        internal static class MenuFields
        {
            internal static readonly AccessTools.FieldRef<MainMenu, UnityEngine.UI.Button> StartGame =
                AccessTools.FieldRefAccess<MainMenu, UnityEngine.UI.Button>("startGameButton");
            /// <summary>How wide a button is, and how big its letters are, in no particular language. 0 until it has woken up.</summary>
            internal static readonly AccessTools.FieldRef<MainMenuButton, float> OwnWidth = AccessTools.FieldRefAccess<MainMenuButton, float>("defaultWidth"),
                OwnLetters = AccessTools.FieldRefAccess<MainMenuButton, float>("defaultFontSize");
            /// <summary>Gives a button the width and the size of letters that it has in the game's language.</summary>
            internal static readonly Action<MainMenuButton> FitToLanguage =
                AccessTools.MethodDelegate<Action<MainMenuButton>>(Method(nameof(MainMenuButton), "OnLocaleChanged"));
        }

        internal static class MenuHidingFields
        {
            internal static readonly AccessTools.FieldRef<MainMenu, Animator> Animator = AccessTools.FieldRefAccess<MainMenu, Animator>("animator");
        }

        internal static class PadFields
        {
            internal static readonly AccessTools.FieldRef<ControllerSelectable, UnityEngine.UI.Selectable> Selectable =
                AccessTools.FieldRefAccess<ControllerSelectable, UnityEngine.UI.Selectable>("selectable");
            /// <summary>What shows while a controller is on it.</summary>
            internal static readonly AccessTools.FieldRef<ControllerSelectable, CanvasGroup> Highlight =
                AccessTools.FieldRefAccess<ControllerSelectable, CanvasGroup>("highlight");
            /// <summary>What it is tinted with while the mouse is on it.</summary>
            internal static readonly AccessTools.FieldRef<ControllerSelectable, Color> HoverColour =
                AccessTools.FieldRefAccess<ControllerSelectable, Color>("highlightColor");
        }

        internal static class OrbitFields
        {
            /// <summary>How far down the camera looks when nobody has turned it.</summary>
            internal static readonly AccessTools.FieldRef<OrbitCameraModule, float> InitialPitch =
                AccessTools.FieldRefAccess<OrbitCameraModule, float>("initialPitch");
            /// <summary>What a player is to the camera, whatever they do.</summary>
            internal static readonly AccessTools.FieldRef<PlayerMovement, CapsuleCollider> Body =
                AccessTools.FieldRefAccess<PlayerMovement, CapsuleCollider>("uprightCollider");
        }

        internal static class ColourFields
        {
            internal static readonly AccessTools.FieldRef<PostProcessingManager, UnityEngine.Rendering.Volume> CourseVolume =
                AccessTools.FieldRefAccess<PostProcessingManager, UnityEngine.Rendering.Volume>("courseVolume");
        }

        internal static class SceneryFields
        {
            internal static readonly AccessTools.FieldRef<AmbientVfxManager, int> Seed =
                AccessTools.FieldRefAccess<AmbientVfxManager, int>("seed");
            /// <summary>The manager, the seed before and the one now.</summary>
            internal static readonly Action<AmbientVfxManager, int, int> OnSeedChanged =
                AccessTools.MethodDelegate<Action<AmbientVfxManager, int, int>>(Method(nameof(AmbientVfxManager), "OnSeedChanged"));
        }

        internal static class ShuffleFields
        {
            internal static readonly AccessTools.FieldRef<ObjectRandomizationManager, uint> Seed =
                AccessTools.FieldRefAccess<ObjectRandomizationManager, uint>("seed");
            internal static readonly Action<ObjectRandomizationManager, uint, uint> OnSeedChanged =
                AccessTools.MethodDelegate<Action<ObjectRandomizationManager, uint, uint>>(Method(nameof(ObjectRandomizationManager), "OnSeedChanged"));
        }

        internal static class InviteFields
        {
            /// <summary>Sets the address that the main menu joins when it starts. Null when the game has no way to.</summary>
            internal static readonly Action<string> KeepAddress =
                (Action<string>)AccessTools.PropertySetter(typeof(BNetworkManager), nameof(BNetworkManager.EosLobbyToConnectToFromMainMenu))?.CreateDelegate(typeof(Action<string>));
        }

        internal static class ModelFields
        {
            /// <summary>The character that the game's wardrobe shows.</summary>
            internal static readonly AccessTools.FieldRef<CustomizationMenuPreview, GameObject> Character =
                AccessTools.FieldRefAccess<CustomizationMenuPreview, GameObject>("playerModelPrefab");
        }

        internal static class SoundFields
        {
            private static readonly AccessTools.FieldRef<FMODUnity.RuntimeManager> Manager =
                AccessTools.StaticFieldRefAccess<FMODUnity.RuntimeManager>(Field("FMODUnity.RuntimeManager", "instance"));
            private static readonly AccessTools.FieldRef<FMODUnity.RuntimeManager, FMODUnity.Platform> Platform =
                AccessTools.FieldRefAccess<FMODUnity.RuntimeManager, FMODUnity.Platform>("currentPlatform");

            /// <summary>Gives a sound engine what the game's own has for its sounds.</summary>
            internal static void LoadPlugins(FMOD.System core)
            {
                Action<FMOD.RESULT, string> report = (result, what) => result.Must(what);
                Method("FMODUnity.Platform", "LoadPlugins").Invoke(Platform(Manager()), new object[] { core, report });
            }
        }

        internal static class ShaderFields
        {
            internal static readonly AccessTools.FieldRef<PlayerShaderDataManager, Vector4[]> Places =
                AccessTools.FieldRefAccess<PlayerShaderDataManager, Vector4[]>("playerPositions");
        }

        private static readonly HashSet<string> _brokenFeatures = new HashSet<string>();
        private static readonly Dictionary<string, Type> _types = new Dictionary<string, Type>();
        private static readonly Dictionary<(string, string), FieldInfo> _fields = new Dictionary<(string, string), FieldInfo>();
        private static readonly Dictionary<(string, string), MethodInfo> _methods = new Dictionary<(string, string), MethodInfo>();

        internal static void Init() => Init(Needs);

        internal static void Init(Need[] needs)
        {
            _brokenFeatures.Clear();
            foreach (Need need in needs)
            {
                if (Exists(need))
                    continue;
                _brokenFeatures.Add(need.Feature);
                Plugin.Log?.LogWarning($"Not found in this version of the game: {need}. Turned off: {need.Feature}.");
            }
        }

        internal static bool Works(string feature) => !_brokenFeatures.Contains(feature);

        /// <summary>Everything a feature needs is there, and it can't be used all the same.</summary>
        internal static void Lose(string feature) => _brokenFeatures.Add(feature);

        /// <summary>The features this version of the game lacks something for.</summary>
        internal static IEnumerable<string> BrokenFeatures => _brokenFeatures;

        /// <summary>The type, or null. Searching for one is slow, so each is searched for once.</summary>
        internal static Type TypeOf(string name)
        {
            if (!_types.TryGetValue(name, out Type type))
            {
                // The game loads a library when it first needs something of it. Until then its types aren't found by their
                // name alone, and would seem to be gone.
                if (name == Trail)
                    type = Type.GetType(name + ", " + TrailLibrary);
                else if (name.StartsWith(SoundEngine, StringComparison.Ordinal))
                    type = Type.GetType(name + ", " + SoundLibrary);
                else if (name.StartsWith(Renderer, StringComparison.Ordinal))
                    type = Type.GetType(name + ", " + RendererLibrary);
                _types[name] = type ??= AccessTools.TypeByName(name);
            }
            return type;
        }

        /// <summary>The field of the type or one it derives from, or null.</summary>
        internal static FieldInfo Field(string type, string name)
        {
            if (!_fields.TryGetValue((type, name), out FieldInfo field))
                _fields[(type, name)] = field = Find(type, t => t.GetField(name, Declared));
            return field;
        }

        /// <summary>The method of the type or one it derives from (the first one when overloaded), or null.</summary>
        internal static MethodInfo Method(string type, string name)
        {
            if (!_methods.TryGetValue((type, name), out MethodInfo method))
                _methods[(type, name)] = method = Find(type, t => Array.Find(t.GetMethods(Declared), m => m.Name == name));
            return method;
        }

        private static bool Exists(Need need)
        {
            switch (need.Kind)
            {
                case Kind.Type:
                    return Find(need.Type, t => t) != null;
                case Kind.Method:
                    return Method(need.Type, need.Member) != null;
                case Kind.Property:
                    return Find(need.Type, t => Array.Find(t.GetProperties(Declared), p => p.Name == need.Member)) != null;
                default:
                    FieldInfo field = Field(need.Type, need.Member);
                    return field != null && field.IsStatic == (need.Kind == Kind.StaticField);
            }
        }

        /// <summary>Asks the type, then each type it derives from, until one answers. Null when none does.</summary>
        private static T Find<T>(string type, Func<Type, T> get) where T : class
        {
            try
            {
                for (Type t = TypeOf(type); t != null; t = t.BaseType)
                {
                    T found = get(t);
                    if (found != null)
                        return found;
                }
            }
            catch (Exception)
            {
                // A member whose types are gone can't be read: the same as a missing one.
            }
            return null;
        }
    }
}
