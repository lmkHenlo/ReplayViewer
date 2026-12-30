using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// What a double wears, put on by the game's own switcher, and what shows of how they are: knocked out, blinded, in
    /// spring boots or hidden by smoke.
    /// </summary>
    internal sealed class Clothes
    {
        private readonly PlayerCosmeticsSwitcher _switcher;
        private readonly GameObject _body;
        private readonly Outfit _outfit;
        private readonly Team _team;
        private readonly PartLoads _loads;
        private readonly Gaps _gaps;
        private readonly GameObject _shoes, _springBoots;
        private PlayerCosmetics.Loadout _loadout;
        private bool _faint, _knockedOut, _blinded, _inSpringBoots, _arrived, _gone;
        /// <summary>How many parts, without the ball, still load.</summary>
        private int _loading;

        /// <summary>To be made before the body wakes up, as it asks for its team then.</summary>
        private Clothes(PlayerCosmeticsSwitcher switcher, Outfit outfit, Team team, PartLoads loads, Gaps gaps)
        {
            _switcher = switcher;
            _body = switcher.gameObject;
            _outfit = outfit;
            _team = team;
            _loads = loads;
            _gaps = gaps;
            switcher.isCharacterPreview = true;
            switcher.characterPreviewTeam = team;
            Transform shoes = _body.transform.Find("Geometry/Shoes/Shoes_Base_Default"), springBoots = _body.transform.Find("Geometry/Shoes/Spring boots");
            if (shoes == null || springBoots == null)
                return;
            _shoes = shoes.gameObject;
            _springBoots = springBoots.gameObject;
        }

        /// <summary>Null when the body can't be dressed.</summary>
        internal static Clothes For(GameObject body, PlayerRecord player, CastKit kit) =>
            body.TryGetComponent(out PlayerCosmeticsSwitcher switcher) ? new Clothes(switcher, player.Outfit ?? new Outfit(), kit.TeamOf(player), kit.Loads, kit.Gaps) : null;

        /// <summary>Starts loading the outfit. Each part goes on when it is there, and only one that fails is missing.</summary>
        internal void Load()
        {
            // The game looks the number up without a check.
            _switcher.SetSkinColor(Mathf.Clamp(_outfit.Skin, 0, _switcher.cosmeticsSettings.skinColors.Length - 1), _team);
            for (int part = 0; part < Outfit.Parts; part++)
                OutfitParts.Set(ref _loadout, part, Key(part));
            for (int part = 0; part < Outfit.Parts; part++)
                // The ball is a model of its own, and the effect of scoring isn't worn.
                if (part != OutfitParts.GolfBall && part != OutfitParts.ScoreEffect)
                    LoadPart(part).Forget();
        }

        /// <summary>Starts loading the skin of one of this player's balls. Without one it stays plain.</summary>
        internal void LoadBall(GameObject ball)
        {
            if (Key(OutfitParts.GolfBall).HasValidKey() && ball.TryGetComponent(out PlayerCosmeticsObjectSwitcher model))
                LoadSkin(model).Forget();
        }

        /// <summary>Whether all parts that are worn have arrived, or won't.</summary>
        internal bool AreOn => _loading == 0;

        /// <summary>Whether something is in a hand, and not worn.</summary>
        internal bool IsHeld(Transform part) => part.IsChildOf(_switcher.rightHand.transform) || part.IsChildOf(_switcher.leftHand.transform);

        /// <summary>
        /// Adds all that is drawn of the head: the head itself, the face, and what is worn on it. False when this body has no such
        /// parts.
        /// </summary>
        internal bool AddHead(List<Renderer> to)
        {
            if (_switcher.headRoot == null || _switcher.headRenderer == null || _switcher.mouthRenderer == null)
                return false;
            // The mouth hangs on the root, too, but nothing says that it always will.
            foreach (Renderer one in _switcher.headRoot.GetComponentsInChildren<Renderer>(true))
                to.Add(one);
            foreach (Renderer one in new[] { _switcher.headRenderer, _switcher.mouthRenderer })
                if (!to.Contains(one))
                    to.Add(one);
            if (GameAccess.Works(GameAccess.HeadExtras))
                AddExtras(to);
            return true;
        }

        /// <summary>What an outfit for the body has on the head, such as sparks. It hangs on the bone and not on the root of all else there.</summary>
        private void AddExtras(List<Renderer> to)
        {
            const int Head = (int)PlayerCosmeticsSwitcher.VfxBone.Head;
            Transform[] bones = _switcher.skinnedVfxBones;
            if (bones == null || bones.Length <= Head || bones[Head] == null)
                return;
            foreach (Renderer one in bones[Head].GetComponentsInChildren<Renderer>(true))
                if (!to.Contains(one))
                    to.Add(one);
        }

        /// <summary>Whether parts have arrived since the last time.</summary>
        internal bool TakeArrived()
        {
            bool arrived = _arrived;
            _arrived = false;
            return arrived;
        }

        /// <param name="added">Something new hangs on the body.</param>
        internal void Show(in PlayerLook look, bool added)
        {
            if (look.KnockedOut != _knockedOut)
                _switcher.SetKnockedOut(_knockedOut = look.KnockedOut);
            if (look.Blinded != _blinded)
                _switcher.SetIsBlinded(_blinded = look.Blinded);
            if (look.SpringBoots != _inSpringBoots)
            {
                _inSpringBoots = look.SpringBoots;
                if (_shoes != null)
                {
                    _shoes.SetActive(!_inSpringBoots);
                    _springBoots.SetActive(_inSpringBoots);
                }
            }
            if (look.Faint != _faint)
            {
                _switcher.SetRenderingFeature(PlayerCosmeticsSwitcher.RenderFeature.Stealth, _faint = look.Faint);
                added = true;
            }
            // The game does this by itself only for the body of a real player.
            if (added)
                _switcher.ApplyActiveRenderFeaturesToChildren(_body);
        }

        /// <summary>
        /// What still loads finds nobody to put it on, and lets go of itself. The skin of a ball is not cancelled: only
        /// without that does the game release what it was making when the ball is gone.
        /// </summary>
        internal void LetGo()
        {
            _gone = true;
            if (_switcher != null)
                _switcher.CancelLoading();
        }

        /// <summary>A new one each time: the game writes in it which variation it really used.</summary>
        private PlayerCosmeticsSwitcher.CosmeticKey Key(int part) =>
            new PlayerCosmeticsSwitcher.CosmeticKey { metadataKey = _outfit.Keys[part], variationIndex = _outfit.Variations[part] };

        private async UniTaskVoid LoadPart(int part)
        {
            _loads.Begin();
            _loading++;
            string problem = null;
            try
            {
                Material before = MaterialOf(part);
                // One part at a time: of several the game stops waiting at the first that fails.
                await _loadout.Apply(_switcher, _team, OutfitParts.Slots[part]);
                if (!_gone && !IsOn(part, before))
                    problem = "the game didn't put it on";
            }
            catch (Exception e)
            {
                problem = MessageTally.Causes(e);
            }
            _arrived = true;
            _loading--;
            Ended(part, problem);
        }

        private async UniTaskVoid LoadSkin(PlayerCosmeticsObjectSwitcher ball)
        {
            _loads.Begin();
            string problem = null;
            try
            {
                if (!await ball.OverrideModel(Key(OutfitParts.GolfBall), _switcher, PlayerCosmeticsMetadata.Category.Golfball, default))
                    problem = "the game didn't put it on";
            }
            catch (Exception e)
            {
                problem = MessageTally.Causes(e);
            }
            Ended(OutfitParts.GolfBall, problem);
        }

        private void Ended(int part, string problem)
        {
            // Once nobody wants it any more, nothing is missing.
            bool failed = problem != null && !_gone;
            _loads.End(failed);
            if (failed)
                _gaps.Add($"An outfit part couldn't be loaded: {OutfitParts.Names[part]} {_outfit.Keys[part]} ({problem}).");
        }

        /// <summary>Whether the game has put a part on, going by what it says is worn.</summary>
        private bool IsOn(int part, Material before)
        {
            string key = _outfit.Keys[part];
            if (key == "")
                return true;
            PlayerCosmetics.Loadout worn = PlayerCosmetics.Loadout.Get(_switcher, default, OutfitParts.Slots[part]);
            return OutfitParts.Get(worn, part)?.metadataKey == key && (before == null || MaterialOf(part) != before);
        }

        /// <summary>
        /// A body or shoes always bring new materials. When those can't be loaded, the game says all the same that they are
        /// worn. Null for all other parts.
        /// </summary>
        private Material MaterialOf(int part) =>
            part == OutfitParts.Body ? _switcher.bodyRenderer.sharedMaterial : part == OutfitParts.Shoes ? _switcher.shoesRenderer.sharedMaterial : null;
    }
}
