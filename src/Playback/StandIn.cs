using System;
using System.Collections;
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
        private readonly bool _me;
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
        private int _fade = -1;
        private bool _on, _out, _marked;

        private StandIn(PlayerRecord player, EntityTrack track, CastKit kit)
        {
            _track = track;
            _me = player.Me;
            _kit = kit;
            _size = track.Node(PlayerNodes.Bones);
            _spineTurn = track.Node(PlayerNodes.Spine);
            _spineShown = track.Step(StepKind.Shown, PlayerNodes.Spine);
        }

        internal GameObject Body => _body;

        /// <summary>Null while they aren't shown.</summary>
        internal Transform Chest => _on ? _spine : null;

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

        /// <summary>To be called before the animations run.</summary>
        /// <param name="firstPerson">The view is through the recording player's own eyes.</param>
        /// <param name="followed">The camera is with this one.</param>
        internal void Move(int time, bool firstPerson, bool followed)
        {
            if (_out)
                return;
            PlayerLook look = PlayerLook.At(_track, time);
            bool on = _kit.Hole.PlaceOf(_track, time, out Vector3 place, out Quaternion turn) && look.Shown && !(_me && firstPerson);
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
                added |= Wear(look, added);
            if (_kit.Fade == null)
                return;
            _kit.Fade.Put(_fade, place, followed);
            if (added)
                _kit.Fade.Mark(_fade, _body);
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
                    size = bones.S;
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
                MakeClothes(player);
            _kit.Hole.PlaceOf(_track, int.MinValue, out Vector3 place, out Quaternion turn);
            _root.SetPositionAndRotation(place, turn);
            _body.SetActive(true);
            _on = true;

            if (!_body.TryGetComponent(out Animator animator))
                throw new InvalidOperationException("The game's player model has no animator.");
            _kit.Sets ??= AnimationSets.Collect(animator.runtimeAnimatorController, _kit.Gaps);
            _animation = new AnimatorDriver(animator, _track, _kit.Sets);
            _bones = _root.Find("Bones");
            _spine = _root.Find("Bones/Root/Spine1");
            if (GameAccess.Works(GameAccess.ShowItems))
                MakeHands(player);
            if (_kit.Fade != null)
                _fade = _kit.Fade.Add();
            if (_clothes != null)
                LoadClothes();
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

        /// <summary>Whether parts of the outfit have arrived.</summary>
        private bool Wear(in PlayerLook look, bool added)
        {
            bool arrived = _clothes.TakeArrived();
            _clothes.Show(look, added || arrived);
            return arrived;
        }

        private void LetGoOfClothes() => _clothes.LetGo();

        private void MakeHands(PlayerRecord player) => _hands = HeldItems.For(_body, player, _kit);

        private bool Hold(int time, in PlayerLook look) => _hands.Show(time, look.Right, look.Left);

        private void FinishHands() => _hands.Finish();

        private void CheckHands(WatchReport report) => _hands.Check(report);

        private void ForgetHands() => _hands.Forget();
    }
}
