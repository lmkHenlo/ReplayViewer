using System;
using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Makes an animator show exactly what was recorded, at any moment: it stands still, and is told each time which state
    /// it is in, how far through, and what it is changing to.
    /// </summary>
    internal sealed class AnimatorDriver
    {
        /// <summary>
        /// How long a change is, as a part of the state it leaves. The animator stands still, so how far through it is comes
        /// from where it is put; a short one moves what comes on by almost nothing.
        /// </summary>
        private const float ShortChange = .01f;
        /// <summary>How far off, in rounds, what it is changing to may be.</summary>
        private const float Close = .005f;

        private struct Layer
        {
            /// <summary>Null when nothing was recorded.</summary>
            internal AnimTrack Track;
            /// <summary>What it shows. State is 0 when it is left alone, and Next is 0 when it isn't changing.</summary>
            internal AnimPose Now;
            /// <summary>The state it was put in last. It stays there while it is left alone.</summary>
            internal int Stays;
            /// <summary>
            /// How much further, in rounds, the engine puts what it is changing to than it was told: it counts the part of
            /// the change that is behind as played. That is only known from trying.
            /// </summary>
            internal float MovedOn;
            /// <summary>The offset that was asked for last.</summary>
            internal float Asked;
            internal int From, To;
            internal bool Again;
        }

        private readonly Animator _animator;
        private readonly AnimationSets _sets;
        private readonly Layer[] _layers = new Layer[AnimationCapture.Layers];
        private readonly AnimatorHold _hold = new AnimatorHold();
        /// <summary>By slot. Null when nothing was recorded.</summary>
        private readonly NumberTrack[] _numbers = new NumberTrack[PlayerNumbers.Slots.Length];
        private RuntimeAnimatorController _set;
        private string _setName = "";
        private int _time;
        /// <summary>Whether the animator still has what it was told last.</summary>
        private bool _current;

        internal AnimatorDriver(Animator animator, EntityTrack player, AnimationSets sets)
        {
            _animator = animator;
            _sets = sets;
            _set = animator.runtimeAnimatorController;
            for (int i = 0; i < _layers.Length; i++)
                _layers[i].Track = player.Anim(0, i);
            for (int i = 0; i < _numbers.Length; i++)
                _numbers[i] = player.Number(i);
            StandStill();
        }

        /// <summary>To be called when the animator was switched off: it has lost all it was told.</summary>
        internal void Forget() => _current = false;

        /// <param name="set">The name of the set of animations.</param>
        internal void Show(int time, string set)
        {
            Use(set);
            if (_current && time == _time)
                return;
            if (!_current)
                MakeReady();
            _time = time;
            _current = true;

            int[] hashes = PlayerNumbers.Hashes;
            for (int i = 0; i < _numbers.Length; i++)
                if (_numbers[i] != null)
                    _animator.SetFloat(hashes[i], _numbers[i].At(time));
            for (int i = 0; i < _layers.Length; i++)
                Read(i, time);
            _hold.Set(_animator, _layers[0].Stays, _layers[1].Stays);
            // The first layer's is always 1.
            if (_layers[1].Track != null)
                _animator.SetLayerWeight(1, _layers[1].Now.Weight);

            bool changing = false;
            for (int i = 0; i < _layers.Length; i++)
            {
                ref AnimPose now = ref _layers[i].Now;
                if (now.State != 0)
                    _animator.Play(now.State, i, now.Phase);
                changing |= now.Next != 0;
            }
            if (changing)
                Change();
        }

        /// <summary>For the check report: compares what it shows, once it has run, with what it was told.</summary>
        internal void Check(AnimatorChecks checks)
        {
            for (int i = 0; i < _layers.Length; i++)
            {
                AnimPose now = _layers[i].Now;
                // The first layer's weight is always 1.
                if (i > 0 && _layers[i].Track != null)
                    checks.Weight(now.State, _animator.GetCurrentAnimatorStateInfo(i).fullPathHash, now.Weight, _animator.GetLayerWeight(i), _setName);
                if (now.State == 0)
                    continue;
                AnimatorStateInfo state = _animator.GetCurrentAnimatorStateInfo(i);
                checks.State(now.State, now.Phase, state.fullPathHash, state.normalizedTime, _setName);
                if (now.Next != 0)
                {
                    AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(i);
                    checks.Change(now.Next, now.NextPhase, now.Blend, next.fullPathHash, next.normalizedTime, _animator.GetAnimatorTransitionInfo(i).normalizedTime, _setName);
                }
                else if (_animator.IsInTransition(i))
                    checks.Unasked(now.State, _animator.GetNextAnimatorStateInfo(i).fullPathHash, _animator.GetAnimatorTransitionInfo(i).normalizedTime, _setName);
            }
        }

        private void Use(string name)
        {
            if (name == _setName)
                return;
            _setName = name;
            RuntimeAnimatorController set = _sets.Get(name);
            if (ReferenceEquals(set, _set))
                return;
            _set = set;
            // It starts anew with it, so never the same one again.
            _animator.runtimeAnimatorController = set;
            _current = false;
            StandStill();
        }

        /// <summary>
        /// One just switched on, or given another set, may not be ready in the same frame, and says then that it has none of
        /// its states. Its parameters are at their defaults again, too.
        /// </summary>
        private void MakeReady()
        {
            _animator.Update(0);
            if (!_animator.isInitialized)
                _animator.Rebind();
            _hold.Forget();
            // It is in the states it begins with.
            _layers[0].Stays = 0;
            _layers[1].Stays = AnimatorHold.UpperBodyAtRest;
        }

        /// <summary>Also after each new set: Unity doesn't say what of this one that starts anew keeps.</summary>
        private void StandStill()
        {
            _animator.speed = 0;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // Its events call the scripts of a real player, and the place comes from the recording.
            _animator.fireEvents = false;
            _animator.applyRootMotion = false;
            // It would warn of each number that an update has removed, every frame.
            _animator.logWarnings = false;
        }

        /// <summary>Works out what a layer shows at a time, of what this version of the game has.</summary>
        private void Read(int i, int time)
        {
            ref Layer layer = ref _layers[i];
            if (layer.Track == null)
                return;
            layer.Track.At(time, out AnimPose now);
            if (now.State == 0 || now.Next != 0 && !Has(i, now.Next))
                now.Next = 0;
            // The change is over.
            if (now.Next != 0 && now.Blend >= 1)
            {
                now.State = now.Next;
                now.Phase = now.NextPhase;
                now.Next = 0;
            }
            if (now.State != 0 && !Has(i, now.State))
                now.State = now.Next = 0;
            layer.Now = now;
            if (now.State != 0)
                layer.Stays = now.State;
            if (now.State == layer.From && now.Next == layer.To)
                return;
            layer.From = now.State;
            layer.To = now.Next;
            layer.MovedOn = 0;
        }

        private bool Has(int layer, int state)
        {
            if (_animator.HasState(layer, state))
                return true;
            _sets.Misses(state);
            return false;
        }

        /// <summary>Puts the layers that are changing in the middle of their change. Each has to be in its state for that first.</summary>
        private void Change()
        {
            _animator.Update(0);
            for (int i = 0; i < _layers.Length; i++)
                if (_layers[i].Now.Next != 0)
                    Fade(i);
            _animator.Update(0);

            bool again = false;
            for (int i = 0; i < _layers.Length; i++)
            {
                ref Layer layer = ref _layers[i];
                layer.Again = layer.Now.Next != 0 && IsOff(i);
                if (!layer.Again)
                    continue;
                again = true;
                _animator.Play(layer.Now.State, i, layer.Now.Phase);
            }
            if (!again)
                return;
            _animator.Update(0);
            for (int i = 0; i < _layers.Length; i++)
                if (_layers[i].Again)
                    Fade(i);
            _animator.Update(0);
        }

        private void Fade(int i)
        {
            ref Layer layer = ref _layers[i];
            layer.Asked = Offset(layer);
            _animator.CrossFade(layer.Now.Next, ShortChange, i, layer.Asked, layer.Now.Blend);
        }

        /// <summary>Where to tell the engine to start what a layer is changing to. It may not take one before the start.</summary>
        private static float Offset(in Layer layer)
        {
            float offset = layer.Now.NextPhase - layer.MovedOn;
            return offset < 0 && layer.Now.NextPhase >= 0 ? 0 : offset;
        }

        /// <summary>
        /// Whether what a layer is changing to isn't where it should be, and asking for another offset would help. By how
        /// much the engine moved it counts for that.
        /// </summary>
        private bool IsOff(int i)
        {
            ref Layer layer = ref _layers[i];
            AnimatorStateInfo next = _animator.GetNextAnimatorStateInfo(i);
            if (next.fullPathHash != layer.Now.Next || !(Math.Abs(next.normalizedTime - layer.Now.NextPhase) > Close))
                return false;
            layer.MovedOn = next.normalizedTime - layer.Asked;
            return Offset(layer) != layer.Asked;
        }
    }

    /// <summary>
    /// Keeps the player's animator in the state it is put in. Its states have changes of their own, which the engine looks
    /// at even while it stands still: one that happens at once would show another state, and on top of one that takes time
    /// the recorded change can't be made. So its parameters are set to where no change begins: one value for all states,
    /// and for some states what they need for themselves. All other parameters stay at their defaults for that.
    /// </summary>
    internal sealed class AnimatorHold
    {
        private sealed class Parameter
        {
            internal readonly int Index, Hash, Value;
            internal readonly bool IsBool;

            private Parameter(string name, bool isBool, int value)
            {
                Index = Parameters.Count;
                Hash = Animator.StringToHash(name);
                IsBool = isBool;
                Value = value;
                Parameters.Add(this);
            }

            /// <param name="value">What it has in every state that needs nothing else.</param>
            internal static Parameter Bool(string name, bool value) => new Parameter(name, true, value ? 1 : 0);

            internal static Parameter Int(string name, int value) => new Parameter(name, false, value);
        }

        /// <summary>The state in which the second layer does nothing, and which it begins with.</summary>
        internal static readonly int UpperBodyAtRest = Animator.StringToHash("Upper body.Swing.Empty");

        private static readonly List<Parameter> Parameters = new List<Parameter>();

        // On: no state of standing or running begins to fall.
        private static readonly Parameter Grounded = Parameter.Bool("Is grounded", true);
        // Below 0: neither a dance or a sulk begins, nor does one end.
        private static readonly Parameter VictoryDance = Parameter.Int("Victory dance", -1);
        private static readonly Parameter LossAnimation = Parameter.Int("Loss animation", -1);
        // Below 0: no use of an item begins, and none ends.
        private static readonly Parameter ItemUse = Parameter.Int("Item use type", -1);
        // Below 0: no dive or knockout begins, moves on or ends.
        private static readonly Parameter Diving = Parameter.Int("Diving state", -1);
        private static readonly Parameter Knockout = Parameter.Int("Knockout state", -1);
        // On: nobody comes to from a knockout, thaws into drowning or stops drowning.
        private static readonly Parameter KnockedOut = Parameter.Bool("Is knocked out", true);
        private static readonly Parameter Frozen = Parameter.Bool("Is frozen", true);
        private static readonly Parameter Drowning = Parameter.Bool("Is drowning", true);
        // On: a swing, a charge of one, an item shown off, an aim and a ride in a golf cart aren't given up.
        private static readonly Parameter Swinging = Parameter.Bool("Is swinging", true);
        private static readonly Parameter ChargingSwing = Parameter.Bool("Is charging swing", true);
        private static readonly Parameter FlourishingItem = Parameter.Bool("Is flourishing item", true);
        private static readonly Parameter AimingItem = Parameter.Bool("Is aiming item", true);
        private static readonly Parameter InGolfCart = Parameter.Bool("Is in golf cart", true);
        // These rest at their defaults, and only some states need something else.
        private static readonly Parameter AimingSwing = Parameter.Bool("Is aiming swing", false);
        private static readonly Parameter PuttingMode = Parameter.Bool("Is in putting mode", false);
        private static readonly Parameter Emote = Parameter.Int("Emote", 0);

        /// <summary>By state, what it needs that differs from the above.</summary>
        private static readonly Dictionary<int, (Parameter Parameter, int Value)> OwnNeeds = Gather();

        private readonly int[] _set = new int[Parameters.Count], _wanted = new int[Parameters.Count];
        /// <summary>Whether the animator has what is in <see cref="_set"/>.</summary>
        private bool _known;

        /// <summary>To be called when the animator has lost what it was told.</summary>
        internal void Forget() => _known = false;

        /// <summary>Sets what keeps the two layers in their states, and only what has another value than before.</summary>
        /// <param name="body">The state the first layer is in, or 0 for the one it begins with.</param>
        /// <param name="upperBody">The state the second layer is in.</param>
        internal void Set(Animator animator, int body, int upperBody)
        {
            for (int i = 0; i < _wanted.Length; i++)
                _wanted[i] = Parameters[i].Value;
            Meet(upperBody);
            // Last, so that the body wins where the two differ.
            Meet(body);
            for (int i = 0; i < _wanted.Length; i++)
            {
                if (_known && _wanted[i] == _set[i])
                    continue;
                _set[i] = _wanted[i];
                Parameter parameter = Parameters[i];
                if (parameter.IsBool)
                    animator.SetBool(parameter.Hash, _set[i] != 0);
                else
                    animator.SetInteger(parameter.Hash, _set[i]);
            }
            _known = true;
        }

        private void Meet(int state)
        {
            if (OwnNeeds.TryGetValue(state, out (Parameter Parameter, int Value) need))
                _wanted[need.Parameter.Index] = need.Value;
        }

        private static Dictionary<int, (Parameter, int)> Gather()
        {
            var needs = new Dictionary<int, (Parameter, int)>();
            void Need(Parameter parameter, int value, string within, params string[] states)
            {
                foreach (string state in states)
                    needs.Add(Animator.StringToHash(within + state), (parameter, value));
            }

            const string Standing = "Base Layer.Grounded.", InAir = "Base Layer.In air.", Upper = "Upper body.";
            // Off, the aim is given up.
            Need(AimingSwing, 1, Standing, "Aim swing");
            // At another number the emote ends.
            string[] emotes = { "Facepalm", "Golf clap", "Point and laugh", "Thumbs up", "V pose", "Wave", "Chicken", "Fist pump", "Hands up into" };
            for (int i = 0; i < emotes.Length; i++)
                Need(Emote, i + 2, Standing + "Emote.", emotes[i]);
            Need(Emote, 10, Standing + "Emote.", "Hands up cycle");
            // On, it lands.
            Need(Grounded, 0, InAir, "Fall", "Jump.Left foot jump", "Jump.Stationary jump", "Jump.Right foot jump", "Jump.Back jump",
                "Jump.Left jump", "Jump.Right jump", "Item use.Regular item use", "Item use.Alt item use");
            // 3 leads into holding a charged item and 4 holds it. Below 0 neither goes on.
            Need(ItemUse, 3, Standing + "Use item.Item charge.", "Charge item into");
            Need(ItemUse, 4, Standing + "Use item.Item charge.", "Charge item cycle");
            Need(ItemUse, 3, Upper + "Items.Railgun.Railgun charge.", "Railgun charge into");
            Need(ItemUse, 4, Upper + "Items.Railgun.Railgun charge.", "Railgun charge cycle");
            // On, the upper body starts to charge a swing.
            Need(ChargingSwing, 0, Upper + "Swing.", "Empty");
            // Off, a charged putt turns into a charged full swing.
            Need(PuttingMode, 1, Upper + "Swing.", "Charge swing.Charge putt", "Fully charged swing cycle.Fully charged putt");
            // On, it starts to aim.
            Need(AimingItem, 0, Upper + "Items.", "Dueling pistol.Empty", "Elephant gun.Empty", "Rocket launcher.Empty", "Freeze bomb.Empty",
                "Flash camera.Empty", "Railgun.Empty");
            return needs;
        }
    }
}
