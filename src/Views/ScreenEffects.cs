using System.Collections.Generic;
using Game.Rendering.CRT;
using Game.Rendering.FlashFrame;
using Game.Rendering.ImpactFrame;
using Game.Rendering.StealthFrame;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// The effects over the whole screen: the smoke's tint, camera flashes, flashes of explosions and the old television. The
    /// game draws them itself for as long as its switches are on. Those outlive the hole, so all of them are put back.
    /// </summary>
    internal sealed class ScreenEffects : ScreenPart
    {
        /// <summary>What the game had set before anything was changed.</summary>
        private struct Before
        {
            internal bool Flash, Stealth, Impact, Crt;
            internal float Bright, Duplicate, Offset, Blend;
            internal Texture2D StealthColours, ImpactColours;
            internal Color Noise;
            internal Vector2 ImpactAt;
        }

        private readonly HoleTimeline _hole;
        private readonly Viewer _viewer;
        /// <summary>Each null when the hole's scene has no such thing.</summary>
        private readonly FlashFrameFeature _flash;
        private readonly StealthFrameFeature _stealth;
        private readonly ImpactFrameFeature _impact;
        private readonly StealthOverlayTeamColorData[] _stealthTeams;
        private readonly List<ImpactFrameTeamData> _impactTeams;
        private Before _before;
        private bool _changed;

        internal ScreenEffects(ScreenKit kit)
        {
            _hole = kit.Hole;
            _viewer = kit.Viewer;
            if (SingletonBehaviour<FlashFrameController>.HasInstance)
                _flash = GameAccess.ScreenFields.Flash(SingletonBehaviour<FlashFrameController>.Instance);
            if (SingletonBehaviour<StealthOverlayController>.HasInstance)
            {
                _stealth = GameAccess.ScreenFields.Stealth(SingletonBehaviour<StealthOverlayController>.Instance);
                _stealthTeams = GameAccess.StealthFields.Teams(SingletonBehaviour<StealthOverlayController>.Instance);
            }
            if (!SingletonBehaviour<CameraModuleController>.HasInstance)
                return;
            ImpactFrameController impact = GameAccess.FlashFields.Controller(SingletonBehaviour<CameraModuleController>.Instance);
            _impact = GameAccess.FlashFields.Feature(impact);
            _impactTeams = GameAccess.FlashFields.Teams(impact);
        }

        /// <summary>For the check report: whether any of it is on. Nothing is in the main menu.</summary>
        internal static bool IsAnyOn => FlashFrameFeature.Enabled || StealthFrameFeature.Enabled || ImpactFrameFeature.Enabled || CRTFeature.Enabled;

        internal override void Show(int time, in WhoseScreen whose)
        {
            if (!whose.IsExact)
            {
                PutBack();
                return;
            }
            Remember();
            ScreenTints now = ScreenTints.At(_hole.Screen, time);
            // Someone may have turned these off for their eyes' sake, whatever they had when this was recorded. For a camera's
            // flash the game has another colour then.
            FlashFrameFeature.Enabled = now.Flash;
            ImpactFrameFeature.Enabled = now.Impact && GameSettings.All.General.ExplosionFlashes;
            CRTFeature.Enabled = now.Crt && GameSettings.All.Graphics.CrtEnabled;
            StealthFrameFeature.Enabled = now.Stealth;
            if (_flash != null)
            {
                _flash.passSettings.brightOverlayBlend = now.FlashBright;
                _flash.passSettings.duplicateFrameBlend = now.FlashDuplicate;
                _flash.passSettings.duplicateFrameOffsetMultiplier = now.FlashOffset;
            }
            if (_stealth != null)
            {
                _stealth.passSettings.blend = now.StealthBlend;
                if (now.Stealth)
                    Tint((Team)_viewer.TeamAt(time));
            }
            ImpactFrameFeature.DistortionCenter = now.ImpactAt;
            if (_impact != null && now.Impact)
                foreach (ImpactFrameTeamData team in _impactTeams)
                    if (team.team == (Team)now.ImpactTeam)
                        _impact.passSettings.lut = team.lutTexture;
        }

        /// <summary>As StealthOverlayController.SetTeam does it.</summary>
        private void Tint(Team team)
        {
            foreach (StealthOverlayTeamColorData colours in _stealthTeams)
                if (colours.team == team)
                {
                    _stealth.passSettings.lut = colours.lut;
                    _stealth.passSettings.noiseColor = colours.noiseColor;
                }
        }

        private void Remember()
        {
            if (_changed)
                return;
            _before = new Before
            {
                Flash = FlashFrameFeature.Enabled, Stealth = StealthFrameFeature.Enabled, Impact = ImpactFrameFeature.Enabled, Crt = CRTFeature.Enabled,
                ImpactAt = ImpactFrameFeature.DistortionCenter,
            };
            if (_flash != null)
            {
                _before.Bright = _flash.passSettings.brightOverlayBlend;
                _before.Duplicate = _flash.passSettings.duplicateFrameBlend;
                _before.Offset = _flash.passSettings.duplicateFrameOffsetMultiplier;
            }
            if (_stealth != null)
            {
                _before.Blend = _stealth.passSettings.blend;
                _before.StealthColours = _stealth.passSettings.lut;
                _before.Noise = _stealth.passSettings.noiseColor;
            }
            if (_impact != null)
                _before.ImpactColours = _impact.passSettings.lut;
            _changed = true;
        }

        private void PutBack()
        {
            if (!_changed)
                return;
            _changed = false;
            FlashFrameFeature.Enabled = _before.Flash;
            StealthFrameFeature.Enabled = _before.Stealth;
            ImpactFrameFeature.Enabled = _before.Impact;
            CRTFeature.Enabled = _before.Crt;
            ImpactFrameFeature.DistortionCenter = _before.ImpactAt;
            if (_flash != null)
            {
                _flash.passSettings.brightOverlayBlend = _before.Bright;
                _flash.passSettings.duplicateFrameBlend = _before.Duplicate;
                _flash.passSettings.duplicateFrameOffsetMultiplier = _before.Offset;
            }
            if (_stealth != null)
            {
                _stealth.passSettings.blend = _before.Blend;
                _stealth.passSettings.lut = _before.StealthColours;
                _stealth.passSettings.noiseColor = _before.Noise;
            }
            if (_impact != null)
                _impact.passSettings.lut = _before.ImpactColours;
        }

        internal override void LetGo() => PutBack();
    }
}
