using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ReplayViewer
{
    /// <summary>
    /// A player's double: the game's own wardrobe character, which goes where the player was, wears and holds what they
    /// did, and moves as they moved.
    /// </summary>
    internal sealed class StandIn
    {
        private readonly EntityTrack _track;
        /// <summary>They recorded the replay.</summary>
        internal readonly bool IsMe;
        private readonly CastKit _kit;
        private readonly NodeTrack _size, _spineTurn;
        private readonly StepTrack _spineShown;
        private GameObject _body;
        private Transform _root;
        /// <summary>Null when the character no longer has such a part.</summary>
        private Transform _bones, _spine;
        private AnimatorDriver _animation;
        // Null when this version of the game lacks something for them. They name types of the game that the rest can do
        // without, so they are only touched in methods of their own.
        private Clothes _clothes;
        private HeldItems _hands;
        private OwnBody _own;
        private GuardedStep _hide;
        /// <summary>For that: how near the camera is to these eyes, and something new hangs on the body.</summary>
        private float _closeness;
        private bool _added;
        /// <summary>All materials of the body and of what hangs on it. Asking for them makes a list and copies, so it is done once for whatever is new.</summary>
        private readonly List<Material> _materials = new List<Material>();
        /// <summary>For how near they were last told to fade.</summary>
        private float _faded;
        private string _looks;
        private int _fade = -1;
        private bool _on, _out, _marked;

        private StandIn(PlayerRecord player, EntityTrack track, CastKit kit)
        {
            _track = track;
            IsMe = player.Me;
            _kit = kit;
            _size = track.Node(PlayerNodes.Bones);
            _spineTurn = track.Node(PlayerNodes.Spine);
            _spineShown = track.Step(StepKind.Shown, PlayerNodes.Spine);
        }

        internal GameObject Body => _body;

        /// <summary>Null while they aren't shown.</summary>
        internal Transform Chest => _on ? _spine : null;

        /// <summary>What their portrait shows: two with the same have the same portrait. Null for one without an outfit.</summary>
        internal string Looks => _looks;

        /// <summary>All of the outfit is on that will be.</summary>
        internal bool IsDressed => _clothes != null && AreClothesOn();

        /// <summary>
        /// For stepped work: makes a double at the first recorded place and starts loading the outfit. It takes a frame of
        /// its own, so that the loading screen keeps moving.
        /// </summary>
        internal static IEnumerator Create(PlayerRecord player, EntityTrack track, CastKit kit, Action<StandIn> done)
        {
            var made = new StandIn(player, track, kit);
            try
            {
                made.Build(player);
            }
            catch
            {
                made.LetGo();
                throw;
            }
            done(made);
            yield return null;
        }

        /// <summary>Starts loading the player's skin for one of their balls.</summary>
        internal void DressBall(GameObject ball)
        {
            if (_clothes != null)
                LoadBall(ball);
        }

        /// <summary>
        /// Sits for their portrait: stands at ease, without anything that was recorded. To be called before anything of the hole is
        /// shown, as nobody is faint, giant or knocked out by then.
        /// </summary>
        internal Sitter Sit()
        {
            _animation.StandAtEase();
            var sitter = new Sitter { Root = _root, Head = Bone("Chest/Neck/Head"), LeftShoulder = Bone("Chest/L_Clav/L_Shoulder"), RightShoulder = Bone("Chest/R_Clav/R_Shoulder") };
            // Particles come and go.
            foreach (Renderer part in _body.GetComponentsInChildren<Renderer>())
                if (part.enabled && (part is SkinnedMeshRenderer || part is MeshRenderer) && !IsHeld(part))
                    sitter.Parts.Add(part);
            return sitter;
        }

        /// <summary>The portrait is taken.</summary>
        internal void GetUp() => _animation.Forget();

        private Transform Bone(string path)
        {
            Transform bone = _root.Find("Bones/Root/Spine1/Spine2/" + path);
            return bone != null ? bone : throw new InvalidOperationException($"The game's player model has no \"{path}\".");
        }

        /// <summary>To be called before the animations run.</summary>
        /// <param name="isInside">The view is from where they are, and nothing of them is in it.</param>
        /// <param name="followed">The camera is with this one.</param>
        internal void Move(int time, bool isInside, bool followed)
        {
            if (_out)
                return;
            PlayerLook look = PlayerLook.At(_track, time);
            bool on = _kit.Hole.PlaceOf(_track, time, out Vector3 place, out Quaternion turn) && look.Shown && !isInside;
            if (on != _on)
                Switch(on);
            if (!on)
                return;
            _root.SetPositionAndRotation(place, turn);
            _animation.Show(time, look.Animations);
            // Something new hangs on the body: at first all of it.
            bool added = !_marked;
            _marked = true;
            if (_hands != null)
                added |= Hold(time, look);
            if (_clothes != null)
                added |= Dress(look, added);
            _added |= added;
            _kit.Fade?.Put(_fade, place, followed);
        }

        /// <summary>To be called every frame once the camera is where it is in it.</summary>
        /// <param name="closeness">How near it is to this player's eyes: from 1 at them to 0.</param>
        internal void Film(float closeness)
        {
            if (!_on)
                return;
            _closeness = closeness;
            // When the head can't be hidden all of the body fades, as it does near every other camera.
            float faded = _hide.Run() ? closeness : 0;
            if (_fade >= 0 && (_added || faded != _faded))
            {
                if (_added)
                    NearFade.Collect(_body, _materials);
                _kit.Fade.Mark(_fade, _materials, _faded = faded);
            }
            _added = false;
        }

        /// <summary>What of the body would be in front of its own eyes is only a shadow. In every other view all of it is as it was.</summary>
        private void HideOwn()
        {
            if (_closeness > 0)
                _own.Hide(!Settings.FirstPersonBody.Value, _added);
            else if (_own.IsOn)
                _own.Show();
        }

        private void HidingFailed()
        {
            Notices.ShowMissing(GameAccess.HeadParts);
            _own.Show();
        }

        /// <summary>To be called every frame once the animations have run, which move these parts too.</summary>
        internal void Finish(int time)
        {
            if (!_on)
                return;
            if (_hands != null)
                FinishHands();
            if (_bones != null)
            {
                Vector3 size = Vector3.one;
                if (_size != null)
                {
                    _size.At(time, out NodePose bones);
                    size = ModelSizes.LimitGolfer(bones.S);
                }
                _bones.localScale = size;
            }
            if (_spine == null || _spineTurn == null || _spineShown == null || _spineShown.At(time) != 1)
                return;
            _spineTurn.At(time, out NodePose spine);
            _spine.localRotation = spine.R;
        }

        /// <summary>For the check report: compares what it shows with what was recorded.</summary>
        internal void Check(int time, WatchReport report)
        {
            if (!_on)
                return;
            _animation.Check(report.Animations);
            if (_hands != null)
                CheckHands(report);
            _kit.Hole.PlaceOf(_track, time, out Vector3 place, out _);
            if (_own.IsOn)
                report.Eyes.Parts(_own.HasHead, _own.Count);
            report.Place(Vector3.Distance((_bones != null ? _bones : _root).position, place), EntityKind.Player);
        }

        /// <summary>It isn't shown any more, whatever was recorded.</summary>
        internal void Leave()
        {
            _out = true;
            if (_on)
                Switch(false);
        }

        /// <summary>To be called while the hole's scene is still there.</summary>
        internal void LetGo()
        {
            _out = true;
            _on = false;
            if (_hands != null)
                ForgetHands();
            try
            {
                if (_clothes != null)
                    LetGoOfClothes();
            }
            finally
            {
                try
                {
                    if (_body != null)
                        LetGoOfSwitchers();
                }
                finally
                {
                    if (_body != null)
                        Object.Destroy(_body);
                }
            }
        }

        /// <summary>
        /// Each hand of a body listens for a change of game mode from the moment it wakes, whether or not anything is ever
        /// put in it, and destroys the outfit's club when it is told that it goes.
        /// </summary>
        private void LetGoOfSwitchers()
        {
            foreach (EquipmentSwitcher hand in _body.GetComponentsInChildren<EquipmentSwitcher>(true))
                new GuardedStep("letting go of a hand", hand.OnWillBeDestroyed).Run();
        }

        private void Build(PlayerRecord player)
        {
            _body = _kit.Models.Take(EntityKind.Player, ModelShop.Player);
            if (_body == null)
                throw new InvalidOperationException("The game has no player model.");
            _root = _body.transform;
            // It wakes up when it is switched on, and has to know its team by then.
            if (GameAccess.Works(GameAccess.ShowOutfits))
                try
                {
                    MakeClothes(player);
                }
                catch (Exception e)
                {
                    Undress(e);
                }
            _kit.Hole.PlaceOf(_track, int.MinValue, out Vector3 place, out Quaternion turn);
            _root.SetPositionAndRotation(place, turn);
            _body.SetActive(true);
            _on = true;

            if (!_body.TryGetComponent(out Animator animator))
                throw new InvalidOperationException("The game's player model has no animator.");
            _kit.Sets ??= AnimationSets.Collect(animator.runtimeAnimatorController, _kit.Gaps);
            _animation = new AnimatorDriver(animator, _track, _kit.Sets);
            _own = new OwnBody(_body, _clothes != null && GameAccess.Works(GameAccess.HeadParts) ? AddHead : (Func<List<Renderer>, bool>)null, _kit.Gaps);
            _hide = new GuardedStep("hiding a player's own head from them", HideOwn, HidingFailed);
            _bones = _root.Find("Bones");
            _spine = _root.Find("Bones/Root/Spine1");
            if (GameAccess.Works(GameAccess.ShowItems))
                MakeHands(player);
            if (_kit.Fade != null)
                _fade = _kit.Fade.Add();
            if (_clothes == null)
                return;
            _looks = PortraitBook<Sprite>.KeyOf(player.Outfit ?? new Outfit(), (int)_kit.TeamOf(player));
            try
            {
                LoadClothes();
            }
            catch (Exception e)
            {
                Undress(e);
            }
        }

        private void Switch(bool on)
        {
            _on = on;
            if (!on && _hands != null)
                ForgetHands();
            _body.SetActive(on);
            if (on)
                _animation.Forget();
            else
                _kit.Fade?.Clear(_fade);
        }

        private void MakeClothes(PlayerRecord player) => _clothes = Clothes.For(_body, player, _kit);

        private void LoadClothes() => _clothes.Load();

        private void LoadBall(GameObject ball) => _clothes.LoadBall(ball);

        /// <summary>The same as <see cref="Wear"/>. When it fails, the player goes on without their outfit.</summary>
        private bool Dress(in PlayerLook look, bool added)
        {
            try
            {
                return Wear(look, added);
            }
            catch (Exception e)
            {
                Undress(e);
                return false;
            }
        }

        /// <summary>Somebody in the game's plain look is better than nobody.</summary>
        private void Undress(Exception why)
        {
            _kit.Gaps.Add($"Not working in this hole: {GameAccess.ShowOutfits} ({MessageTally.Causes(why)}).");
            Notices.SayOnce(GameAccess.ShowOutfits, $"Not working in this hole: {GameAccess.ShowOutfits}.");
            if (_clothes != null)
                _kit.Gaps.Try("letting go of an outfit", LetGoOfClothes);
            _clothes = null;
        }

        /// <summary>Whether parts of the outfit have arrived.</summary>
        private bool Wear(in PlayerLook look, bool added)
        {
            bool arrived = _clothes.TakeArrived();
            _clothes.Show(look, added || arrived);
            return arrived;
        }

        private bool AddHead(List<Renderer> to) => _clothes != null && _clothes.AddHead(to);

        private bool AreClothesOn() => _clothes.AreOn;

        private bool IsHeld(Renderer part) => _clothes.IsHeld(part.transform);

        private void LetGoOfClothes() => _clothes.LetGo();

        private void MakeHands(PlayerRecord player) => _hands = HeldItems.For(_body, player, _kit);

        private bool Hold(int time, in PlayerLook look) => _hands.Show(time, look.Right, look.Left);

        private void FinishHands() => _hands.Finish();

        private void CheckHands(WatchReport report) => _hands.Check(report);

        private void ForgetHands() => _hands.Forget();
    }
}
