using System.Collections.Generic;
using UnityEngine;

namespace ReplayViewer
{
    /// <summary>
    /// Makes a player's animator show exactly what was recorded, at any moment: which set of animations it uses, its numbers,
    /// and where its two layers are.
    /// </summary>
    internal sealed class AnimatorDriver
    {
        /// <summary>Standing, walking and running are one state, by numbers that are 0 for somebody who stands.</summary>
        private static readonly int Standing = Animator.StringToHash("Base Layer.Grounded.Ground movement");

        private readonly Animator _animator;
        private readonly AnimationSets _sets;
        private readonly LayerDriver _layers;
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
            _layers = new LayerDriver(animator, sets.Gaps.NoState);
            var tracks = new AnimTrack[AnimationCapture.Layers];
            for (int i = 0; i < tracks.Length; i++)
                tracks[i] = player.Anim(0, i);
            _layers.Follow(tracks);
            for (int i = 0; i < _numbers.Length; i++)
                _numbers[i] = player.Number(i);
            _layers.StandStill();
        }

        /// <summary>To be called when the animator was switched off: it has lost all it was told.</summary>
        internal void Forget() => _current = false;

        /// <summary>
        /// Stands upright and calm at once, as the game's wardrobe shows everyone, whatever was recorded. What is shown next is told
        /// anew.
        /// </summary>
        internal void StandAtEase()
        {
            _current = false;
            _layers.MakeReady();
            _hold.Forget();
            _hold.Set(_animator, Standing, 0);
            // Where it begins if the game has it no more.
            if (_animator.HasState(0, Standing))
                _animator.Play(Standing, 0, 0);
            _animator.Update(0);
        }

        /// <param name="set">The name of the set of animations.</param>
        internal void Show(int time, string set)
        {
            Use(set);
            if (_current && time == _time)
                return;
            if (!_current)
            {
                _layers.MakeReady();
                _hold.Forget();
            }
            _time = time;
            _current = true;

            int[] hashes = PlayerNumbers.Hashes;
            for (int i = 0; i < _numbers.Length; i++)
                if (_numbers[i] != null)
                    _animator.SetFloat(hashes[i], _numbers[i].At(time));
            _layers.Read(time);
            _hold.Set(_animator, _layers.StateOf(0), _layers.StateOf(1));
            _layers.Put();
        }

        /// <summary>For the check report: compares what it shows, once it has run, with what it was told.</summary>
        internal void Check(AnimatorChecks checks) => _layers.Check(checks, _setName);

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
            _layers.StandStill();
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
        private static readonly int UpperBodyAtRest = Animator.StringToHash("Upper body.Swing.Empty");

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
        /// <param name="upperBody">The same for the second layer.</param>
        internal void Set(Animator animator, int body, int upperBody)
        {
            for (int i = 0; i < _wanted.Length; i++)
                _wanted[i] = Parameters[i].Value;
            Meet(upperBody != 0 ? upperBody : UpperBodyAtRest);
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
