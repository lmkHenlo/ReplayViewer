using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace ReplayViewer.Dev
{
    /// <summary>
    /// A match that never happened, the same every time for one seed: people run, stop, turn, swing and drive, balls
    /// fly and bounce, effects come and go. Sampled at the recorder's rates from frames of uneven length, and only what
    /// changed is saved.
    /// </summary>
    internal sealed class SampleMatch
    {
        /// <summary>All pictures that the game has for a hit.</summary>
        private static readonly InfoFeedIconType[] Icons = ((InfoFeedIconType[])Enum.GetValues(typeof(InfoFeedIconType))).Where(icon => icon != InfoFeedIconType.None).ToArray();
        private const int Slots = 17, SwingCharge = 16, Clips = 80, LevelObjects = 60, ItemSlots = 3;
        private const int FirstBall = 1001, FirstCart = 2001, FirstLevel = 3001, FirstPassing = 5001;
        private const uint Body = 0x9E3779B9, Sparks = 0x3C6EF372, Smoke = 0xDAA66D2B, Seat = 0x78DDE6E4, Beam = 0x1715609D, Arm = 0xB54CDA56;

        private sealed class Thing
        {
            internal int Id, Carrier, SavedCarrier;
            internal Vector3 P, SavedP;
            internal Quaternion R = Quaternion.identity, SavedR;
        }

        private sealed class Clip
        {
            internal int State, Next;
            internal double Phase, NextPhase, Length = 1, NextLength = 1, Blend;
        }

        private sealed class Golfer
        {
            internal int Id, Strokes, Taken;
            internal bool Here;
            internal Thing Place, Ball;
            internal double UntilTurn, Yaw, WantedYaw, Wander, Speed, Riding, Charge = -1, Flying;
            internal Vector3 Velocity;
            internal readonly Clip[] Layers = { new Clip(), new Clip() };
            internal readonly double[] Numbers = new double[Slots];
            internal readonly float[] Saved = new float[Slots];
        }

        /// <summary>A rocket or an effect.</summary>
        private sealed class Passing
        {
            internal Thing Place;
            internal EntityKind Kind;
            internal double Age, Life;
            internal Vector3 Velocity;
            internal int Sort;
            internal bool Stopped;
        }

        internal readonly HoleInfo Hole = new HoleInfo
        {
            Guid = "0123456789abcdef0123456789abcde0", Name = "Hole 1", Course = "Forest", GameVersion = "1.5.1-868", Mode = "Stroke play",
            Number = 1, Par = 4, WindAngle = 215, WindSpeed = 12, MaxWindSpeed = 40, AmbientSeed = -91823, ShuffleSeed = 77,
            Rules = { ("Hole time limit", 180), ("Item boxes", 1.5f) },
        };

        private readonly Random _random;
        private readonly int _seconds;
        private readonly Golfer[] _golfers;
        private readonly Thing[] _carts, _level;
        private readonly List<Passing> _passing = new List<Passing>();
        private readonly SegmentData _to = new SegmentData();
        private double _now, _flash, _eyeYaw;
        private Vector3 _eye;
        private float _fov = 60;
        private int _nextId = FirstPassing;

        internal SampleMatch(int seed, int players, int seconds)
        {
            _random = new Random(seed);
            _seconds = seconds;
            _golfers = Enumerable.Range(1, players).Select(id => new Golfer
            {
                Id = id,
                Here = id != Sample.LateJoiner,
                Place = new Thing { Id = id, P = new Vector3(500 + (float)_random.NextDouble() * 50, 15, 300 + id * 2) },
                Ball = new Thing { Id = FirstBall + id, P = new Vector3(500, 15, 300 + id * 2) },
            }).ToArray();
            _carts = Enumerable.Range(0, 1 + players / 8).Select(i => new Thing { Id = FirstCart + i, P = new Vector3(480, 15, 300 + i * 4) }).ToArray();
            _level = Enumerable.Range(0, LevelObjects).Select(i => new Thing { Id = FirstLevel + i, P = new Vector3(400 + i * 7, 15, 250) }).ToArray();
            Hole.Players.AddRange(_golfers.Where(g => g.Here).Select(Record));
        }

        /// <summary>The first state, then a segment with its opening for every two seconds, all in one reused object.</summary>
        internal IEnumerable<SegmentData> Parts()
        {
            foreach (Golfer g in _golfers.Where(g => g.Here))
                Appear(g);
            foreach (Thing cart in _carts)
                Appear(cart, EntityKind.Spawned, "Golf cart");
            foreach (Thing thing in _level)
            {
                Appear(thing, EntityKind.Level, ThingKey.Level("Item box", (ulong)thing.Id * 7919));
                Step(thing.Id, StepKind.Shown, 0, 1);
                Step(thing.Id, StepKind.Material, Body, 0, "Item box " + thing.Id % 6);
            }
            Watch();
            yield return _to;

            var state = new HoleState();
            var opening = new SegmentData();
            state.Begin(_to);
            bool tick = false;
            for (int start = 0; start < Ticks.From(_seconds); start += Sample.SegmentTicks)
            {
                _to.Clear();
                _to.Start = start;
                _to.End = start + Sample.SegmentTicks;
                while (_now * Ticks.PerSecond < _to.End - 1)
                    Frame(1 / 60.0 + (_random.NextDouble() - .5) * .003, tick = !tick);
                _to.Opening = opening;
                state.WriteOpening(opening);
                yield return _to;
                state.Fold(_to);
            }
        }

        private int Now => Math.Min(Ticks.From(_now), _to.End);

        private double Gauss(double spread) =>
            Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble()) * spread;

        private bool Chance(double perSecond, double dt) => _random.NextDouble() < perSecond * dt;

        private static PlayerRecord Record(Golfer g)
        {
            var record = new PlayerRecord { Id = g.Id, Name = "Player " + g.Id, Team = g.Id % 2, Me = g.Id == 1, Host = g.Id == 1 };
            for (int i = 0; i < Outfit.Parts; i++)
            {
                record.Outfit.Keys[i] = i % 5 == 4 ? "" : ((g.Id * 7 + i) % 40 * 0x1234567).ToString("x32");
                record.Outfit.Variations[i] = (sbyte)(i % 3 - 1);
            }
            record.Outfit.Skin = g.Id % 6;
            record.Outfit.VictoryDance = 2;
            return record;
        }

        // Saving

        private void Appear(Thing thing, EntityKind kind, string key, int owner = 0)
        {
            _to.Entities.Add(new EntitySample { Id = thing.Id, Time = Now, Kind = kind, Here = true, Key = key, Owner = owner });
            Save(thing, Mark.Jump);
        }

        private void Leave(int id, EntityKind kind) => _to.Entities.Add(new EntitySample { Id = id, Time = Now, Kind = kind, Key = "" });

        private void Appear(Golfer g)
        {
            Appear(g.Place, EntityKind.Player, "");
            Appear(g.Ball, EntityKind.Ball, "Ball", g.Id);
            foreach (Clip clip in g.Layers)
                clip.State = State(_random.Next(Clips));
            SaveClips(g);
            for (int slot = 0; slot < Slots; slot++)
                SaveNumber(g, slot);
            Step(g.Id, StepKind.Look, 0, (int)Look.Visible);
            Step(g.Id, StepKind.Team, 0, g.Id % 2);
            Step(g.Id, StepKind.Strokes, 0, 0);
            Step(g.Id, StepKind.Score, 0, 0);
            Step(g.Id, StepKind.RightHand, 0, 1);
            for (uint place = 1; place <= ItemSlots; place++)
                Step(g.Id, StepKind.Slot, place, new ItemSlot { Kind = SlotKind.Empty }.Number);
            Step(g.Id, StepKind.Selected, 0, 0);
        }

        /// <summary>They have another item, and it is in their hands.</summary>
        private void Take(Golfer g)
        {
            int place = 1 + g.Taken++ % ItemSlots;
            Step(g.Id, StepKind.Slot, (uint)place, new ItemSlot { Kind = SlotKind.Item, Item = 1 + (g.Id + g.Taken) % 20, Uses = 1 + g.Taken % 3, MaxUses = 3, IsGrey = true }.Number);
            Step(g.Id, StepKind.Selected, 0, place);
        }

        private static int State(int clip) => unchecked((clip + 1) * -1640531535);

        private void Step(int id, StepKind kind, uint node, int value, string text = "") =>
            _to.Steps.Add(new StepSample { Id = id, Time = Now, Kind = kind, Node = node, Value = value, Text = text });

        private void Event(EventKind kind, int actor, int target = 0, int icon = 0, int number = 0, string text = "") =>
            _to.Events.Add(new MatchEvent { Time = Now, Kind = kind, Actor = actor, Target = target, Icon = icon, Number = number, Text = text });

        /// <summary>Saves where a thing is, when that moved by over 1 mm or turned by over 0.1 degrees.</summary>
        private void Save(Thing t, Mark mark = Mark.None)
        {
            if (mark == Mark.None && t.Carrier == t.SavedCarrier && (t.P - t.SavedP).sqrMagnitude < 1e-6f && Rotation.Angle(t.R, t.SavedR) < .1)
                return;
            t.SavedP = t.P;
            t.SavedR = t.R;
            t.SavedCarrier = t.Carrier;
            _to.Poses.Add(new PoseSample { Id = t.Id, Time = Now, P = t.P, R = t.R, Mark = mark, Carrier = t.Carrier, CarrierNode = t.Carrier == 0 ? 0 : Seat });
        }

        private void SaveClips(Golfer g)
        {
            for (int layer = 0; layer < 2; layer++)
            {
                Clip c = g.Layers[layer];
                _to.Anims.Add(new AnimSample
                {
                    Id = g.Id, Time = Now, Layer = (byte)layer, State = c.State, Phase = (float)c.Phase, Next = c.Next,
                    NextPhase = (float)c.NextPhase, Blend = (float)c.Blend, Weight = 1,
                });
            }
        }

        private void SaveNumber(Golfer g, int slot)
        {
            g.Saved[slot] = (float)g.Numbers[slot];
            _to.Numbers.Add(new NumberSample { Id = g.Id, Time = Now, Slot = (byte)slot, Value = g.Saved[slot] });
        }

        // Playing

        private void Frame(double dt, bool tick)
        {
            double before = _now;
            _now += dt;
            bool At(double second) => before < second && _now >= second;

            foreach (Golfer g in _golfers)
            {
                if (g.Id == Sample.LateJoiner && At(10))
                {
                    g.Here = true;
                    _to.Players.Add(Record(g));
                    Appear(g);
                    Event(EventKind.Joined, g.Id);
                }
                if (g.Id == Sample.Leaver && At(14))
                {
                    g.Here = false;
                    Leave(g.Id, EntityKind.Player);
                    Leave(g.Ball.Id, EntityKind.Ball);
                    Event(EventKind.Left, g.Id);
                }
                if (!g.Here)
                    continue;
                Move(g, dt);
                Swing(g, dt);
                Animate(g, dt);
                if (Chance(.27, dt))
                    Use(g);
                if (At(_seconds - 1))
                {
                    Step(g.Id, StepKind.Score, 0, g.Strokes - Hole.Par);
                    Step(g.Id, StepKind.Result, 0, 1 + g.Id % 3);
                    Event(EventKind.Finished, g.Id, 0, (int)StrokesUnderParType.Birdie, g.Id, FinishDetails.Of(1, null, null));
                    Event(EventKind.Popup, g.Id, text: "Birdie +20");
                }
                if (!tick)
                    continue;
                Save(g.Place);
                Save(g.Ball);
                SaveClips(g);
                for (int slot = 0; slot < Slots; slot++)
                    if (Math.Abs(g.Numbers[slot] - g.Saved[slot]) > .0005)
                        SaveNumber(g, slot);
            }
            Pass(dt, tick);
            Scenery(dt, tick);
            Watch();
        }

        private static float Ground(Vector3 p) => 15 + 3 * (float)(Math.Sin(p.x / 17) * Math.Cos(p.z / 23));

        private static Quaternion Turned(double yaw, double pitch = 0)
        {
            yaw *= Math.PI / 360;
            pitch *= Math.PI / 360;
            return new Quaternion(0, (float)Math.Sin(yaw), 0, (float)Math.Cos(yaw)) * new Quaternion((float)Math.Sin(pitch), 0, 0, (float)Math.Cos(pitch));
        }

        private void Walk(Thing thing, double yaw, double metres)
        {
            thing.R = Turned(yaw);
            thing.P += thing.R * new Vector3(0, 0, (float)metres);
            thing.P.y = Ground(thing.P);
        }

        private Thing CartOf(Golfer g) => _carts[g.Id % _carts.Length];

        private void Move(Golfer g, double dt)
        {
            if ((g.UntilTurn -= dt) <= 0)
            {
                g.UntilTurn = .4 + _random.NextDouble() * 2.1;
                g.Speed = new[] { 0, 0, 8, 8, 8, 3 }[_random.Next(6)];
                g.WantedYaw = g.Yaw + Gauss(50);
                if (g.Speed == 0 && g.Riding <= 0 && g.Charge < 0 && g.Flying <= 0 && _random.Next(3) == 0)
                {
                    g.Charge = 0;
                    g.UntilTurn = 1.6;
                    Step(g.Id, StepKind.Look, 0, (int)(Look.Visible | Look.AimingSwing));
                }
            }
            bool moving = g.Speed > 0;
            // Hands wander: the facing drifts by about 12 degrees a second, one way for a while and then another.
            g.Wander += (moving ? Gauss(5) : 0) - g.Wander * dt * 5;
            g.Yaw += (g.WantedYaw - g.Yaw) * .08 + g.Wander * dt;

            Thing cart = CartOf(g);
            if (g.Riding > 0)
            {
                Walk(cart, g.Yaw, 14 * dt);
                if ((g.Riding -= dt) > 0)
                    return;
                g.Place.P = cart.P + new Vector3(2, 0, 0);
                g.Place.Carrier = 0;
                Save(g.Place, Mark.Jump);
            }
            else if (g.Charge < 0 && Chance(1 / 40.0, dt) && _golfers.All(o => o.Place.Carrier != cart.Id))
            {
                g.Riding = 5;
                g.Place.Carrier = cart.Id;
                g.Place.P = new Vector3(-.4f, .6f, .1f);
                g.Place.R = Quaternion.identity;
                Save(g.Place, Mark.Jump);
                return;
            }

            Vector3 before = g.Place.P;
            Walk(g.Place, g.Yaw, g.Speed * dt);
            // Six of the animator's numbers change while running, eased like the game's own. The speed follows the slope,
            // and one of them is which foot is in front.
            double[] n = g.Numbers;
            double off = (g.WantedYaw - g.Yaw) * Math.PI / 180;
            void Ease(int slot, double to) => n[slot] += ((moving ? to : 0) - n[slot]) * dt * 9;
            Ease(4, Math.Cos(off));
            Ease(5, Math.Sin(off));
            Ease(6, g.Speed * (1 - (g.Place.P.y - before.y) / Math.Max(g.Speed * dt, 1e-3) * .2));
            Ease(7, g.WantedYaw - g.Yaw);
            n[8] = moving ? Math.Sign(Math.Sin(_now * 9 + g.Id)) : n[8];
            Ease(9, Math.Abs(Math.Sin(off)));
        }

        private void Swing(Golfer g, double dt)
        {
            if (g.Charge >= 0)
            {
                g.Charge += dt;
                g.Numbers[SwingCharge] = Math.Min(1, g.Charge);
                if (g.Charge < 1.2)
                    return;
                g.Charge = -1;
                g.Numbers[SwingCharge] = 0;
                g.Flying = 2 + _random.NextDouble() * 4;
                g.Velocity = Turned(_random.NextDouble() * 360) * new Vector3(0, 14, 25);
                Step(g.Id, StepKind.Look, 0, (int)Look.Visible);
                Step(g.Id, StepKind.Strokes, 0, ++g.Strokes);
                return;
            }
            if (g.Flying <= 0)
                return;
            g.Flying -= dt;
            g.Velocity.y -= 9.8f * (float)dt;
            Thing ball = g.Ball;
            ball.P += g.Velocity * (float)dt;
            // At most about 30 radians a second, which is the game's own limit.
            float turn = (float)dt / 2;
            ball.R = Rotation.Normalized(new Quaternion(g.Velocity.z * turn, 2 * turn, -g.Velocity.x * turn, 1) * ball.R);
            if (ball.P.y >= Ground(ball.P) || g.Velocity.y > 0)
                return;
            ball.P.y = Ground(ball.P);
            g.Velocity = new Vector3(g.Velocity.x * .8f, -g.Velocity.y * .45f, g.Velocity.z * .8f);
            Save(ball, Mark.Corner);
        }

        private void Animate(Golfer g, double dt)
        {
            foreach (Clip c in g.Layers)
            {
                c.Phase += dt / c.Length;
                if (c.Next == 0)
                {
                    if (!Chance(1 / 1.2, dt))
                        continue;
                    c.Next = State(_random.Next(Clips));
                    c.NextLength = .6 + _random.NextDouble() * 1.9;
                }
                c.NextPhase += dt / c.NextLength;
                c.Blend += dt / .2;
                if (c.Blend < 1)
                    continue;
                c.State = c.Next;
                c.Phase = c.NextPhase;
                c.Length = c.NextLength;
                c.Next = 0;
                c.NextPhase = c.Blend = 0;
            }
        }

        /// <summary>A golfer uses an item: a rocket flies off, or an effect plays where they are or on them.</summary>
        private void Use(Golfer g)
        {
            Take(g);
            bool rocket = _random.Next(8) == 0, carried = !rocket && _random.Next(3) == 0;
            var p = new Passing
            {
                Place = new Thing { Id = _nextId++, P = carried ? new Vector3(0, 1, 0) : g.Place.P, R = Turned(g.Yaw), Carrier = carried ? g.Id : 0 },
                Kind = rocket ? EntityKind.Spawned : EntityKind.Effect, Life = rocket ? 2.5 : 1.5, Sort = _random.Next(4),
                Velocity = rocket ? Turned(g.Yaw) * new Vector3(0, 0, 30) : Vector3.zero,
            };
            _passing.Add(p);
            int id = p.Place.Id;
            Appear(p.Place, p.Kind, rocket ? "Rocket" : "Effect " + _random.Next(40), g.Id);
            Step(id, StepKind.Particles, Sparks, 1);
            Step(id, StepKind.Particles, Smoke, 1);
            if (p.Sort == 2)
                _to.Calls.Add(new CallSample { Id = id, Time = Now, Call = 6, A = g.Place.P, B = g.Ball.P, X = 1, Z = -.5f });
            if (rocket)
                Event(EventKind.ItemHit, g.Id, _golfers[_random.Next(_golfers.Length)].Id, (int)Icons[_random.Next(Icons.Length)]);
        }

        private void Pass(double dt, bool tick)
        {
            foreach (Passing p in _passing)
            {
                int id = p.Place.Id;
                p.Age += dt;
                p.Place.P += p.Velocity * (float)dt;
                if (p.Age >= p.Life)
                {
                    Leave(id, p.Kind);
                    continue;
                }
                if (!p.Stopped && p.Age > .6)
                {
                    p.Stopped = true;
                    Step(id, StepKind.Particles, Sparks, 0);
                    Step(id, StepKind.Particles, Smoke, 0);
                }
                if (!tick)
                    continue;
                Save(p.Place);
                float left = 1 - (float)(p.Age / p.Life);
                if (p.Stopped)
                    continue;
                if (p.Sort == 0)
                    for (byte point = 0; point < 2; point++)
                        _to.Lines.Add(new LineSample { Id = id, Time = Now, Node = Beam, Point = point, P = p.Place.P + new Vector3(0, point, left), Width = left * .2f });
                if (p.Sort == 1)
                    _to.Shaders.Add(new ShaderSample { Id = id, Time = Now, Node = Body, Property = 3, V = new Vector4(left, .25f, 0, 1) });
                if (p.Sort == 3)
                    _to.Nodes.Add(new NodeSample { Id = id, Time = Now, Node = Arm, P = new Vector3(0, 1 - left, 0), R = Turned(left * 90), S = Vector3.one * left });
            }
            _passing.RemoveAll(p => p.Age >= p.Life);
        }

        /// <summary>Carts move, four pendulums swing, item boxes empty and fill, and now and then the screen flashes.</summary>
        private void Scenery(double dt, bool tick)
        {
            if (tick)
                foreach (Thing cart in _carts)
                    Save(cart);
            for (int i = 0; i < _level.Length; i++)
            {
                int id = _level[i].Id;
                if (i < 4 && tick)
                    _to.Nodes.Add(new NodeSample { Id = id, Time = Now, Node = Arm, P = new Vector3(0, 3, 0), R = Turned(0, 60 * Math.Sin(_now * 2 + i)), S = Vector3.one });
                if (i >= 20 && Chance(.03, dt))
                {
                    Step(id, StepKind.Drawn, Body, _random.Next(2));
                    Step(id, StepKind.Material, Body, 0, "Item box " + _random.Next(6));
                }
            }
            if (_flash <= 0 ? !Chance(1 / 8.0, dt) : !tick)
                return;
            _flash = _flash <= 0 ? 1 : Math.Max(0, _flash - .05);
            _to.Screen.Add(new ScreenSample { Time = Now, Slot = 1, Value = (float)_flash });
        }

        private void Watch()
        {
            Golfer me = _golfers[0];
            Vector3 want = (me.Riding > 0 ? CartOf(me).P : me.Place.P) + Turned(me.Yaw) * new Vector3(.6f, 2.4f, -5);
            _eye = _now == 0 ? want : _eye + (want - _eye) * .15f + new Vector3((float)Gauss(.003), (float)Gauss(.003), (float)Gauss(.003));
            _eyeYaw += (me.Yaw - _eyeYaw) * .12;
            _fov += ((me.Charge >= 0 ? 50 : 60) - _fov) * .05f;
            _to.Camera.Add(new CameraSample { Time = Now, P = _eye, R = Turned(_eyeYaw, 14 + 4 * Math.Sin(_now)), Fov = _fov, FirstPerson = me.Charge >= 0 });
        }
    }
}
