using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// The things of a hole where a lot goes on, the same every time for one seed: carts that never stop, item boxes that
    /// idle and are now and then taken, traffic, thrown items that tumble, turn grey and shrink, and the prints and puffs of
    /// players who never stop running. They are saved by the recorder's own rules from frames of uneven length.
    /// </summary>
    internal sealed class SampleThings
    {
        internal const int Carts = 10, Boxes = 40, Vehicles = 20, ThrownAMinute = 30, Runners = 16;
        private const int FirstId = 20001, Fill = 3, Grey = 13, Idle = 4711, Empty = 815;
        private const double ThrownLife = 5, Refill = 10, BetweenSteps = .29, RunSpeed = 6;
        private static readonly uint[] Wheels = { 31, 32, 33, 34 };
        private const uint SteeringWheel = 35, FlagPole = 36, Box = 41, Filling = 42, FillMesh = 43, FillLines = 44, Smoke = 51;

        private sealed class Thing
        {
            internal int Id;
            internal EntityKind Kind;
            internal Vector3 P, Velocity;
            internal Quaternion R = Quaternion.identity, Spin;
            internal double Yaw, Steering, WantedSteering, Roll, Age, Phase, Until, Speed = 1;
            internal bool IsTaken;
            internal SampleGate Gate;
            internal AnimGate Animation;
            internal ValueGate Shade;
        }

        private sealed class Runner
        {
            internal Vector3 P;
            internal double Yaw, Next;
            internal int Steps;
        }

        private readonly Random _random;
        private readonly List<Runner> _runners = new List<Runner>();
        private readonly List<Thing> _things = new List<Thing>();
        private TickClock _clock = new TickClock(30);
        private SegmentData _to;
        private int _nextId = FirstId;
        private double _now;

        internal SampleThings(int seed) => _random = new Random(seed);

        /// <summary>Adds how everything stands at the start.</summary>
        internal void Begin(SegmentData to)
        {
            _to = to;
            for (int i = 0; i < Carts; i++)
                Add(EntityKind.Spawned, "Golf Cart#f7fa6e50", Somewhere()).Yaw = _random.NextDouble() * 6;
            for (int i = 0; i < Vehicles; i++)
            {
                Thing vehicle = Add(EntityKind.Spawned, "Traffic vehicle car 01#9092e44e", Somewhere());
                vehicle.Yaw = _random.NextDouble() * 6;
                vehicle.Speed = 8 + _random.NextDouble() * 6;
            }
            for (int i = 0; i < Boxes; i++)
            {
                Thing box = Add(EntityKind.Level, ThingKey.Level("Course item spawner", (ulong)(i + 1) * 7919), Somewhere());
                box.Phase = _random.NextDouble();
                box.Until = _random.NextDouble() * 90;
                Step(box, StepKind.Shown, Filling, 0);
                foreach (uint mesh in new[] { Box, FillMesh, FillLines })
                    Step(box, StepKind.Material, mesh, 0, "item_box_" + mesh);
            }
            for (int i = 0; i < Runners; i++)
                _runners.Add(new Runner { P = Somewhere(), Yaw = _random.NextDouble() * 6, Next = _random.NextDouble() });
            _clock.Step(0);
            foreach (Thing thing in _things)
                Save(thing, true);
        }

        /// <summary>Goes on to the end of a segment and adds what is saved until then.</summary>
        internal void Continue(SegmentData to)
        {
            _to = to;
            while (Ticks.From(_now) < to.End)
            {
                double dt = 1 / 120.0 + (_random.NextDouble() - .5) * .003;
                if (Ticks.From(_now + dt) > to.End)
                    dt = Ticks.ToSeconds(to.End) - _now;
                _now += dt;
                if (_random.NextDouble() < ThrownAMinute / 60.0 * dt)
                    Throw();
                bool tick = _clock.Step(Now);
                foreach (Thing thing in _things)
                {
                    Move(thing, dt);
                    Save(thing, tick);
                }
                foreach (Runner runner in _runners)
                    if (_now >= runner.Next)
                        Tread(runner);
                foreach (Thing gone in _things.Where(t => t.Kind == EntityKind.Thrown && t.Age > ThrownLife))
                    _to.Entities.Add(new EntitySample { Id = gone.Id, Time = Now, Kind = gone.Kind, Key = "" });
                _things.RemoveAll(t => t.Kind == EntityKind.Thrown && t.Age > ThrownLife);
            }
        }

        private int Now => Ticks.From(_now);

        private Vector3 Somewhere() => new Vector3(300 + (float)_random.NextDouble() * 400, 15, 200 + (float)_random.NextDouble() * 400);

        private static float Ground(Vector3 p) => 15 + 3 * (float)(Math.Sin(p.x / 17) * Math.Cos(p.z / 23));

        private static Quaternion About(Vector3 axis, double angle) =>
            new Quaternion(axis.x * (float)Math.Sin(angle / 2), axis.y * (float)Math.Sin(angle / 2), axis.z * (float)Math.Sin(angle / 2), (float)Math.Cos(angle / 2));

        private Thing Add(EntityKind kind, string key, Vector3 p)
        {
            var thing = new Thing { Id = _nextId++, Kind = kind, P = p };
            _things.Add(thing);
            _to.Entities.Add(new EntitySample { Id = thing.Id, Time = Now, Kind = kind, Here = true, Key = key });
            return thing;
        }

        private void Step(Thing thing, StepKind kind, uint node, int value, string text = "") =>
            _to.Steps.Add(new StepSample { Id = thing.Id, Time = Now, Kind = kind, Node = node, Value = value, Text = text });

        private void Throw()
        {
            Thing thing = Add(EntityKind.Thrown, "RocketLauncher", Somewhere());
            thing.Velocity = About(Vector3.up, _random.NextDouble() * 6) * new Vector3(0, 5, 4);
            var spin = new Vector3((float)_random.NextDouble(), (float)_random.NextDouble(), (float)_random.NextDouble());
            thing.Spin = Rotation.Normalized(new Quaternion(spin.x * .03f, spin.y * .03f, spin.z * .03f, 1));
            Step(thing, StepKind.Material, 0, 0, "Rocket_Launcher");
            Step(thing, StepKind.Particles, Smoke, 5);
        }

        /// <summary>One step of someone who runs: a print to the left or to the right of their way, and a puff.</summary>
        private void Tread(Runner runner)
        {
            runner.Next += BetweenSteps;
            runner.Yaw += (_random.NextDouble() - .5) * .4;
            Quaternion way = About(Vector3.up, runner.Yaw);
            runner.P += way * new Vector3(0, 0, (float)(RunSpeed * BetweenSteps));
            runner.P.y = Ground(runner.P);
            float side = runner.Steps++ % 2 == 0 ? 1 : -1;
            _to.Bursts.Add(new BurstSample { Time = Now, Key = "CharacterFootprint", P = runner.P + way * new Vector3(side * .15f, 0, 0), R = way, S = new Vector3(side, 1, 1) });
            _to.Bursts.Add(new BurstSample { Time = Now, Key = "DirectionalPoofMesh", P = runner.P, R = way, S = Vector3.one });
        }

        private void Move(Thing thing, double dt)
        {
            float t = (float)dt;
            thing.Age += dt;
            switch (thing.Kind)
            {
                case EntityKind.Thrown:
                    if (thing.Velocity == Vector3.zero)
                        return;
                    thing.Velocity.y -= 9.8f * t;
                    thing.P += thing.Velocity * t;
                    thing.R = Rotation.Normalized(thing.Spin * thing.R);
                    if (thing.P.y > Ground(thing.P) || thing.Velocity.y > 0)
                        return;
                    thing.P.y = Ground(thing.P);
                    thing.Velocity = new Vector3(thing.Velocity.x * .6f, -thing.Velocity.y * .4f, thing.Velocity.z * .6f);
                    if (thing.Velocity.y < .5f)
                        thing.Velocity = Vector3.zero;
                    return;
                case EntityKind.Level:
                    thing.Phase += dt / 1.7;
                    return;
            }
            bool cart = thing.Speed == 1;
            double speed = cart ? 14 : thing.Speed;
            if ((thing.Until -= dt) <= 0)
            {
                thing.Until = .5 + _random.NextDouble() * 3;
                thing.WantedSteering = (_random.NextDouble() - .5) * (cart ? 1 : .1);
            }
            thing.Steering += (thing.WantedSteering - thing.Steering) * dt * 5;
            thing.Yaw += thing.Steering * dt;
            thing.Roll += speed / .25 * dt;
            thing.P += About(Vector3.up, thing.Yaw) * new Vector3(0, 0, (float)(speed * dt));
            thing.P.y = Ground(thing.P);
            thing.R = About(Vector3.up, thing.Yaw) * About(Vector3.right, .1 * Math.Sin(thing.P.x / 17));
        }

        private void Save(Thing thing, bool tick)
        {
            if (thing.Gate.Step(Now, thing.P, thing.R, tick, out bool alsoPrevious, out Mark previous, out Mark mark))
            {
                if (alsoPrevious)
                    _to.Poses.Add(new PoseSample { Id = thing.Id, Time = thing.Gate.PreviousTime, P = thing.Gate.PreviousP, R = thing.Gate.PreviousR, Mark = previous });
                _to.Poses.Add(new PoseSample { Id = thing.Id, Time = Now, P = thing.P, R = thing.R, Mark = mark });
            }
            if (!tick)
                return;
            if (thing.Kind == EntityKind.Level)
                SaveBox(thing);
            else if (thing.Kind == EntityKind.Thrown)
                SaveThrown(thing);
            else if (thing.Speed == 1)
                SaveCart(thing);
        }

        private void Node(Thing thing, uint node, Vector3 p, Quaternion r, float size = 1) =>
            _to.Nodes.Add(new NodeSample { Id = thing.Id, Time = Now, Node = node, P = p, R = r, S = Vector3.one * size });

        private void SaveCart(Thing cart)
        {
            for (int i = 0; i < Wheels.Length; i++)
                Node(cart, Wheels[i], new Vector3(i % 2 - .5f, .25f + .02f * (float)Math.Sin(cart.Roll / 9 + i), i / 2 * 2 - 1), About(Vector3.up, i < 2 ? cart.Steering : 0) * About(Vector3.right, cart.Roll));
            Node(cart, SteeringWheel, new Vector3(-.3f, 1, .4f), About(Vector3.forward, cart.Steering * 3));
            Node(cart, FlagPole, new Vector3(0, 1.8f, -1), About(Vector3.right, .1 * Math.Sin(cart.Roll / 7)));
        }

        private void SaveBox(Thing box)
        {
            if (_now > box.Until)
            {
                box.IsTaken = !box.IsTaken;
                box.Until = _now + (box.IsTaken ? Refill : 10 + _random.NextDouble() * 160);
                box.Phase = 0;
                box.Shade = default;
                Step(box, StepKind.Shown, Filling, box.IsTaken ? 1 : 0);
                Step(box, StepKind.Shown, Box, box.IsTaken ? 0 : 1);
            }
            box.Animation.Visit(new AnimSample { Id = box.Id, Time = Now, Node = Box, State = box.IsTaken ? Empty : Idle, Phase = (float)box.Phase, Weight = 1 }, _to.Anims);
            var fill = new Vector4((float)(1 - (box.Until - _now) / Refill), 0, 0, 0);
            if (!box.IsTaken || !box.Shade.Visit(fill))
                return;
            foreach (uint mesh in new[] { FillMesh, FillLines })
                _to.Shaders.Add(new ShaderSample { Id = box.Id, Time = Now, Node = mesh, Property = Fill, V = fill });
        }

        private void SaveThrown(Thing thing)
        {
            var grey = new Vector4(Mathf.Clamp01((float)thing.Age * 2), 0, 0, 0);
            if (thing.Shade.Visit(grey))
                _to.Shaders.Add(new ShaderSample { Id = thing.Id, Time = Now, Property = Grey, V = grey });
            if (thing.Age > ThrownLife - 1)
                Node(thing, 0, Vector3.zero, Quaternion.identity, (float)Math.Max(ThrownLife - thing.Age, 0));
        }
    }
}
