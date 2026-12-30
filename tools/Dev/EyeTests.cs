using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ReplayViewer.Dev
{
    /// <summary>First person: which view it is, where the eyes are and where they look.</summary>
    internal static partial class Tests
    {
        private static void EyeTests()
        {
            ThereAndBack();
            KeptFromHoleToHole();
            BesideTheBody();
            UpAndDown();
            EyesAboveTheFeet();
            EyesGoDown();
            EyesByTheReplaysTime();
            EyesThatCut();
            YourEyes();
            LooksWhileKnockedOut();
            OnTheCrosshair();
            OverAnEdge();
            CameraThatComesFree();
            RunningBack();
            EyesOfOthers();
            EyesOfAHole();
            UprightPeople();
            WhoDives();
            Tries();
            EyesReported();
        }

        private static void ThereAndBack()
        {
            ViewChoice v = Views(3);
            Check(v.FirstPerson() && Shows(v, ViewKind.FirstPerson, 0) && !v.IsOwn, "F: through your eyes, which isn't what you saw on your screen");
            Check(v.FirstPerson() && v.IsOwn, "and F again: back");
            Check(v.ThirdPerson() && v.FirstPerson() && v.FirstPerson() && Shows(v, ViewKind.ThirdPerson, 0), "back to third person when it was that");
            Check(v.FirstPerson() && v.ThirdPerson() && Shows(v, ViewKind.ThirdPerson, 0) && v.ThirdPerson() && v.IsOwn, "Space goes from it to third person, and from there to the player's view as ever");
            Check(v.FirstPerson() && v.Ball() && Shows(v, ViewKind.Ball, 0) && v.Ball() && Shows(v, ViewKind.FirstPerson, 0), "V goes to the ball and back to it");
            Check(v.FirstPerson() && v.IsOwn, "and F still goes back to where it came from");
            Check(v.Ball() && v.FirstPerson() && Shows(v, ViewKind.FirstPerson, 0) && v.FirstPerson() && Shows(v, ViewKind.Ball, 0) && v.Ball() && v.IsOwn, "from the ball, too");
            v.FirstPerson();
            v.Ball();
            Check(v.FirstPerson() && Shows(v, ViewKind.FirstPerson, 0) && v.FirstPerson() && v.IsOwn, "F and V never lead round and round between the two");
            v.Ball();
            v.FirstPerson();
            Check(v.Ball() && Shows(v, ViewKind.Ball, 0) && v.Ball() && v.IsOwn, "nor V and F");
            v.LetGo();
            Check(v.FirstPerson() && Shows(v, ViewKind.FirstPerson, 0) && v.FirstPerson() && v.IsOwn, "from the free camera, and back to the player's view");
            Check(v.Show(ViewKind.FirstPerson) && v.Watch(2) && Shows(v, ViewKind.FirstPerson, 2) && v.Cycle(+1) && Shows(v, ViewKind.FirstPerson, 0) && v.Cycle(-1) && Shows(v, ViewKind.FirstPerson, 2), "switching players keeps it");
            v.Show(ViewKind.Player);
            Check(v.Show(ViewKind.FirstPerson) && v.FirstPerson() && Shows(v, ViewKind.Player, 2), "its button and then F: the player's view");

            v = Views(3, ball: i => i == 0);
            Check(v.Ball() && v.FirstPerson() && v.Cycle(+1) && Shows(v, ViewKind.FirstPerson, 1) && v.FirstPerson() && Shows(v, ViewKind.Player, 1), "back from somebody who has no ball it is their view");

            v = Views(3, here: i => i != 0);
            Check(v.FirstPerson() && v.Cycle(+1) && v.Cycle(+1) && v.Cycle(+1) && v.Watched == 1, "you are skipped in it while you aren't there");
            Check(v.Watch(0) && v.IsOwn, "and your key goes to what you saw");
            v = Views(2, left: i => i == 0);
            Check(!v.FirstPerson() && !v.Show(ViewKind.FirstPerson) && v.IsOwn, "somebody who has left has no eyes, you as well");
        }

        private static void KeptFromHoleToHole()
        {
            bool gone = false;
            ViewChoice v = Views(3, left: i => i == 2 || i == 1 && gone);
            v.Begin(ViewKind.FirstPerson, 1);
            Check(Shows(v, ViewKind.FirstPerson, 1) && !v.Refresh() && v.FirstPerson() && Shows(v, ViewKind.Player, 1), "the next hole goes on with it, and F goes to the player's view there");
            v.Begin(ViewKind.FirstPerson, 0);
            Check(Shows(v, ViewKind.FirstPerson, 0) && !v.Refresh(), "with you, too");
            v.Begin(ViewKind.FirstPerson, 2);
            Check(v.IsOwn, "without them it is what you saw");
            v.Begin(ViewKind.FirstPerson, 1);
            gone = true;
            Check(v.Refresh() && Shows(v, ViewKind.Free, 1), "when they leave, it is the free camera");
            Check(Enum.GetValues(typeof(ViewKind)).Cast<ViewKind>().SequenceEqual(new[] { ViewKind.Player, ViewKind.FirstPerson, ViewKind.ThirdPerson, ViewKind.Ball, ViewKind.Free }), "the order of the tabs");
        }

        private static void BesideTheBody()
        {
            foreach (float straight in new[] { 0f, 10, 45, 60, -10, -60 })
                Check(EyeLook.Beside(straight) == straight, $"{straight} beside the body the eyes follow the camera");
            Check(Near(EyeLook.Beside(90), 50.6, .1) && Near(EyeLook.Beside(120), 30, .01) && Near(EyeLook.Beside(150), 9.4, .1), $"further around they turn back ahead: {EyeLook.Beside(90)} {EyeLook.Beside(120)} {EyeLook.Beside(150)}");
            Check(EyeLook.Beside(180) == 0 && EyeLook.Beside(-180) == 0, "and look ahead when the camera looks at the face");
            float most = 0;
            bool evenly = true;
            for (float at = -180; at < 180; at += .25f)
            {
                float step = EyeLook.Beside(at + .25f) - EyeLook.Beside(at);
                most = Math.Max(most, Math.Abs(step));
                evenly &= Near(EyeLook.Beside(at), -EyeLook.Beside(-at), 1e-4) && Math.Abs(EyeLook.Beside(at)) <= EyeLook.Widest;
            }
            Check(most <= .2501f && evenly, "never a jump, and the same to both sides: " + most);
        }

        private static void UpAndDown()
        {
            Check(Near(EyeLook.Down(-88, 20), -88, .001) && Near(EyeLook.Down(20, 20), 4, .001) && Near(EyeLook.Down(88, 20), 88, .001), $"straight up and down stay, and a camera at rest is about level: {EyeLook.Down(20, 20)}");
            Check(EyeLook.Down(-90, 20) == -88 && EyeLook.Down(90, 20) == 88, "never over the head");
            bool back = true, rises = true;
            foreach (float rest in new[] { 20f, 15, 0, 200, -200, float.NaN })
                for (float at = -88; at <= 88; at += 1)
                {
                    back &= Near(EyeLook.Behind(EyeLook.Down(at, rest), rest), at, .01);
                    rises &= at == -88 || EyeLook.Down(at, rest) > EyeLook.Down(at - 1, rest);
                }
            Check(back && rises, "one leads back from the other, wherever the game's camera rests");
        }

        /// <summary>Somebody who stands and whose camera is behind them.</summary>
        private static EyeSight Stands(double time, Vector3 at, float facing = 0, float size = 1, Vector3? off = null)
        {
            var now = new EyeSight { Time = Ticks.From(time), Place = at, Facing = facing, Size = size, Head = at + Vector3.up * (HeadNames.HeadHeight * size) + (off ?? Vector3.zero) };
            CameraFrom(ref now, facing, 20);
            return now;
        }

        private static void CameraFrom(ref EyeSight now, float yaw, float pitch) =>
            now.Sees(new CameraPose { R = Rotation.FromAngles(yaw, pitch), P = now.Place + Vector3.up * 1.8f - Rotation.FromAngles(yaw, pitch) * Vector3.forward * 6 });

        private static EyeLook Eyes(Func<Vector3, Vector3, float> ahead = null) => new EyeLook(20, ahead ?? ((_, __) => float.PositiveInfinity));

        private static (float Yaw, float Pitch) LooksTo(CameraPose view)
        {
            Rotation.Angles(view.R, out float yaw, out float pitch);
            return (yaw, pitch);
        }

        private static bool Close(Vector3 a, Vector3 b, double off = 1e-3) => (a - b).magnitude <= off;

        private static void EyesAboveTheFeet()
        {
            Check(Close(Eyes().Move(Stands(0, Somewhere), true).P, Somewhere + Vector3.up * 1.5f), "the eyes are 1.5 m over the feet");
            Check(Close(Eyes().Move(Stands(0, Somewhere, size: 3), true).P, Somewhere + Vector3.up * 4.5f), "and higher for a giant");
            CameraPose level = Eyes().Move(Stands(0, Somewhere, 70), true);
            Check(Close(level.R * Vector3.right, Rotation.FromAngles(70, 0) * Vector3.right) && Near(LooksTo(level).Pitch, 4, .01) && Near(LooksTo(level).Yaw, 70, .01), "looking ahead and about level");
            Check(Close(Eyes().Move(Stands(0, Somewhere, off: new Vector3(.1f, -.2f, 0)), true, .3f).P, Somewhere + new Vector3(.03f, 1.44f, 0)), "with 30 % of what the head moves");
            Check(Close(Eyes().Move(Stands(0, Somewhere, off: Vector3.down * .2f), true).P, Somewhere + Vector3.up * 1.5f) && Close(Eyes().Move(Stands(0, Somewhere, off: Vector3.down * .2f), true, 1).P, Somewhere + Vector3.up * 1.3f), "or none of it, as at first, or all");
            EyeSight rides = Stands(0, Somewhere, off: Vector3.down * .5f);
            rides.Rides = true;
            Check(Close(Eyes().Move(rides, true).P, Somewhere + Vector3.up), "whoever sits is lower by all of it");
            EyeSight lost = Stands(0, Somewhere);
            lost.Head = new Vector3(float.NaN, 0, 0);
            Check(Close(Eyes().Move(lost, true).P, Somewhere + Vector3.up * 1.5f), "a head that is nowhere doesn't count");
        }

        private static void EyesGoDown()
        {
            Check(EyeLook.ShareAt(0, .3f) == .3f && EyeLook.ShareAt(.35f, .3f) == .3f && EyeLook.ShareAt(.9f, .3f) == 1 && EyeLook.ShareAt(5, .3f) == 1, "small movements count for a share, large ones for all of them");
            foreach (float share in new[] { 0, .3f, 1 })
            {
                float last = 0, most = 0, least = 1;
                for (float off = 0; off < 2; off += .01f)
                {
                    float now = off * EyeLook.ShareAt(off, share);
                    most = Math.Max(most, now - last);
                    least = Math.Min(least, now - last);
                    last = now;
                }
                Check(most > 0 && most < .03f && least >= 0, $"smoothly from one to the other, and never back, with {share}: {most}");
            }
            Check(EyeLook.ShareAt(.35f, 0) == 0 && EyeLook.ShareAt(.9f, 0) == 1, "also when small ones don't count at all");
            Check(Close(Eyes().Move(Stands(0, Somewhere, off: Vector3.down), true).P, Somewhere + Vector3.up * .5f), "so the view goes down with somebody who falls");
            Check(Close(Eyes().Move(Stands(0, Somewhere, size: 3, off: Vector3.down), true, .3f).P, Somewhere + Vector3.up * (4.5f - .3f), .02), "a metre isn't much for a giant");
            // Somebody who dives lies along the way, with the head low and ahead of the feet.
            Vector3 dives = new Vector3(.7f, -.9f, 0);
            Check(Close(Eyes().Move(Stands(0, Somewhere, off: dives), true).P, Somewhere + Vector3.up * 1.5f + dives), "in a dive the eyes are at the head, however little of small movements counts");
        }

        private static void EyesByTheReplaysTime()
        {
            Vector3 low = Vector3.down * .2f;
            EyeLook Moved() { EyeLook one = Eyes(); one.Move(Stands(1, Somewhere), true, 1); return one; }
            float Height(CameraPose view) => view.P.y - Somewhere.y;
            EyeLook eyes = Moved();
            float soon = Height(eyes.Move(Stands(1.12, Somewhere, off: low), false, 1));
            Check(Near(soon, 1.5 - .2 * .632, .002), "the head's movement comes softly: " + soon);
            Check(Height(eyes.Move(Stands(1.12, Somewhere, off: low), false, 1)) == soon, "in a pause nothing moves");
            Check(Near(Height(Moved().Move(Stands(.88, Somewhere, off: low), false, 1)), soon, 1e-4), "in reverse it is as soft");
            eyes = Moved();
            for (int i = 1; i <= 12; i++)
                eyes.Move(Stands(1 + i * .01, Somewhere, off: low), false, 1);
            Check(Near(Height(eyes.Move(Stands(1.12, Somewhere, off: low), false, 1)), soon, .001), "and the same at any number of frames");
            EyeSight hidden = Stands(1.5, Somewhere + Vector3.right);
            hidden.Head = null;
            Check(Near(Height(eyes.Move(hidden, false, 1)), soon, .001), "while there is no head to be found, it stays as it was");
            EyeSight turned = Stands(1.3, Somewhere, 40);
            turned.Yaw = 0;
            Check(Near(LooksTo(Moved().Move(turned, false)).Yaw, 0, .01), "a body that turns under a camera that doesn't leaves the view alone");
            EyeSight blind = Stands(1, Somewhere);
            blind.HasCamera = turned.HasCamera = false;
            eyes = Eyes();
            eyes.Move(blind, true);
            Check(Near(LooksTo(eyes.Move(turned, false)).Yaw, 40 * .632, .1), "without a camera the view turns with the body, softly: " + LooksTo(eyes.Move(turned, false)).Yaw);
        }

        private static void EyesThatCut()
        {
            EyeLook eyes = Eyes();
            eyes.Move(Stands(1, Somewhere), true, 1);
            EyeSight far = Stands(1.01, Somewhere * 5, 170, off: Vector3.down * .4f);
            CameraPose there = eyes.Move(far, true, 1);
            Check(Close(there.P, Somewhere * 5 + Vector3.up * 1.1f) && Near(LooksTo(there).Yaw, 170, .01), "somebody else, or somewhere else: all of it at once");
            far.Head = null;
            Check(Close(eyes.Move(far, true, 1).P, Somewhere * 5 + Vector3.up * 1.5f), "what somebody else's head did is nothing to do with one that isn't found");
            far.Head = Somewhere * 5 + Vector3.up;
            far.Time++;
            Check(Close(eyes.Move(far, false, 1).P, Somewhere * 5 + Vector3.up * 1.22f), "and when it is, it is there at once");
        }

        private static void YourEyes()
        {
            foreach ((float camera, double yaw) in new[] { (0f, 0.0), (30, 30), (60, 60), (90, 50.6), (120, 30), (180, 0), (-90, -50.6) })
            {
                EyeSight now = Stands(0, Somewhere, 100);
                CameraFrom(ref now, 100 + camera, 40);
                (float Yaw, float Pitch) to = LooksTo(Eyes().Move(now, true));
                Check(Faces(to.Yaw, 100 + yaw, .1) && Near(to.Pitch, EyeLook.Down(40, 20), .01), $"a camera {camera} beside you: {to.Yaw} {to.Pitch}");
            }
            EyeLook eyes = Eyes();
            float last = 0, most = 0;
            for (int i = 0; i <= 720; i++)
            {
                EyeSight now = Stands(i * .01, Somewhere);
                CameraFrom(ref now, i, 20);
                float yaw = LooksTo(eyes.Move(now, i == 0)).Yaw;
                most = Math.Max(most, Math.Abs(Rotation.Between(last, yaw)));
                last = yaw;
            }
            Check(most < 1.01f, "all the way around you, twice, there is no jump: " + most);
        }

        /// <summary>The largest turn from one frame to the next, in degrees, over a made-up stretch at 100 frames a second.</summary>
        private static float LargestTurn(EyeLook eyes, Func<double, EyeSight> at, double from, double to, out CameraPose last, double step = .01)
        {
            last = eyes.Move(at(from), true);
            float most = 0;
            for (int i = 1; i <= (int)Math.Round(Math.Abs(to - from) / step); i++)
            {
                CameraPose now = eyes.Move(at(from + (to > from ? i : -i) * step), false);
                most = Math.Max(most, (float)Rotation.Angle(last.R, now.R));
                last = now;
            }
            return most;
        }

        private static void LooksWhileKnockedOut()
        {
            // The camera looks 150 beside the body, which spins once it is hit at 1 s and is up again at 3 s.
            EyeSight At(double time)
            {
                bool down = time >= 1 && time < 3;
                EyeSight now = Stands(time, Somewhere, down ? (float)(time - 1) * 500 % 360 : 0);
                now.IsKnockedOut = down;
                CameraFrom(ref now, 150, 20);
                return now;
            }
            float most = LargestTurn(Eyes(), At, 0, 2.5, out CameraPose view);
            Check(Faces(LooksTo(view).Yaw, 150, .01) && Near(LooksTo(view).Pitch, 4, .01), "knocked out they look where the camera does, whatever the body does: " + LooksTo(view));
            Check(most < 8, "and turn there softly: " + most);
            most = LargestTurn(Eyes(), At, 2.5, 6, out view);
            Check(Faces(LooksTo(view).Yaw, 9.4, .1) && most < 30, "and softly back: " + most + " to " + LooksTo(view));
            most = LargestTurn(Eyes(), At, 6, -2, out view);
            Check(Faces(LooksTo(view).Yaw, 9.4, .3) && most < 30, "in reverse as well: " + most + " to " + LooksTo(view));
        }

        private static void OnTheCrosshair()
        {
            foreach (float distance in new[] { 3f, 5, 20, 400 })
            {
                EyeSight now = Stands(0, Somewhere, 30);
                now.AimsItem = true;
                CameraFrom(ref now, 30, 12);
                Vector3 way = Rotation.FromAngles(30, 12) * Vector3.forward, spot = now.CameraAt + way * (6 + distance);
                CameraPose view = Eyes((from, along) => Vector3.Dot(spot - from, along)).Move(now, true);
                Check(Close((spot - view.P).normalized, view.R * Vector3.forward, 1e-3), $"the middle of the picture is on the spot {distance} m ahead: {LooksTo(view)}");
            }
            EyeSight far = Stands(0, Somewhere, 30);
            far.AimsItem = true;
            CameraFrom(ref far, 50, -25);
            (float Yaw, float Pitch) to = LooksTo(Eyes().Move(far, true));
            Check(Near(to.Yaw, 50, .01) && Near(to.Pitch, -25, .01), "with nothing there it is as the camera looked: " + to);
            Vector3 asked = default;
            LooksTo(Eyes((from, _) => { asked = from; return 0; }).Move(far, true));
            Check(Near(Vector3.Dot(asked - (Somewhere + Vector3.up * 1.5f), Rotation.FromAngles(50, -25) * Vector3.forward), 1, .01), "what is between the camera and the eyes isn't what was aimed at");
            to = LooksTo(Eyes((_, __) => float.NaN).Move(far, true));
            Check(Near(to.Yaw, 50, .01) && Near(to.Pitch, -25, .01), "nor is what is nowhere");
        }

        private static void OverAnEdge()
        {
            // An item is aimed from 1 s to 3 s. At 2 s the crosshair goes from a wall over its edge.
            EyeSight At(double time)
            {
                EyeSight now = Stands(time, Somewhere);
                now.AimsItem = time >= 1 && time < 3;
                CameraFrom(ref now, 25, 35);
                return now;
            }
            double clock = 0;
            EyeLook Looks() => Eyes((_, __) => clock < 2 ? 2 : float.PositiveInfinity);
            EyeSight Clocked(double time) => At(clock = time);
            float most = LargestTurn(Looks(), Clocked, 1.5, 2.5, out CameraPose view);
            Check(most < 2 && Near(LooksTo(view).Pitch, 35, .6), "over an edge the view turns softly: " + most + " to " + LooksTo(view));
            most = LargestTurn(Looks(), Clocked, 0, 1.5, out _);
            Check(most > 0 && most < 4, "and into aiming: " + most);
            most = LargestTurn(Looks(), Clocked, 2.8, 4, out view);
            Check(most < 4 && Near(LooksTo(view).Pitch, EyeLook.Down(35, 20), .01), "and out of it: " + most);
            most = LargestTurn(Looks(), Clocked, 4, 0, out _);
            Check(most < 4, "and in reverse: " + most);
            EyeLook paused = Looks();
            LargestTurn(paused, Clocked, 0, 1.05, out view);
            Check(Rotation.Angle(paused.Move(Clocked(1.05), false).R, view.R) < 1e-3, "in a pause in between it stands still");
        }

        /// <summary>The camera was against a wall behind you, and goes back as far as it may while you aim at something near.</summary>
        private static void CameraThatComesFree()
        {
            foreach ((float from, float wall) in new[] { (3f, 2f), (2, 2), (1, 1.2f), (5, 2) })
            {
                Vector3 way = Rotation.FromAngles(0, 10) * Vector3.forward;
                EyeSight At(double time)
                {
                    EyeSight now = Stands(time, Somewhere);
                    now.AimsItem = true;
                    now.CameraAt = Somewhere + Vector3.up * 1.8f - way * Mathf.Min(6, from + (float)Math.Max(time - 1, 0) * 24);
                    now.Pitch = 10;
                    return now;
                }
                EyeLook eyes = Eyes((start, along) => (Somewhere.z + wall - start.z) / along.z);
                float most = LargestTurn(eyes, At, .9, 2, out CameraPose view);
                Check(most < .5f && Faces(LooksTo(view).Yaw, 0, .1) && LooksTo(view).Pitch > -20, $"a camera that goes from {from} m back to 6 m leaves the aim alone: {most} to {LooksTo(view)}");
            }
        }

        /// <summary>Somebody turns round in a fifth of a second and runs towards their camera.</summary>
        private static void RunningBack()
        {
            EyeSight At(double time)
            {
                EyeSight now = Stands(time, Somewhere, Mathf.Clamp01((float)(time - 1) / .2f) * 180);
                CameraFrom(ref now, 0, 20);
                return now;
            }
            float most = LargestTurn(Eyes(), At, .5, 4, out CameraPose view);
            Check(most < 6 && Faces(LooksTo(view).Yaw, 180, 1), "the view comes round calmly: " + most + " to " + LooksTo(view));
        }

        private static void EyesOfOthers()
        {
            EyeSight At(double time)
            {
                EyeSight now = Stands(time, Somewhere, 10);
                now.IsRecorded = false;
                now.Sees(80, time < 1 ? 20 : 30);
                now.AimsItem = time >= 1;
                return now;
            }
            (float Yaw, float Pitch) to = LooksTo(Eyes().Move(At(0), true));
            Check(Near(to.Yaw, 80, .01) && Near(to.Pitch, 4, .01), "another's eyes look where their camera was worked out to, about level: " + to);
            float most = LargestTurn(Eyes((_, __) => 1), At, 0, 2, out CameraPose view);
            Check(Near(LooksTo(view).Yaw, 80, .01) && Near(LooksTo(view).Pitch, 30, .01) && most < 4, "with an item up and down as they aimed, softly: " + most + " " + LooksTo(view));
        }

        private static void EyesOfAHole()
        {
            Vector3 cart = new Vector3(0, 2, 100);
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Here(9, EntityKind.Spawned).Pose(9, 0, cart, 90)
                .Pose(1, 0, Somewhere, 30).Pose(1, 4, Vector3.up, 20, carrier: 9).Pose(1, 6, Somewhere, 0, Mark.Jump).Size(1, 0, 2)
                .Step(1, StepKind.Look, 0, Visible).Step(1, StepKind.Look, 1, Aims).Step(1, StepKind.Look, 2, Aims | (int)Look.KnockedOut).Step(1, StepKind.Look, 3, Aims).Make(10);
            EyeSight At(double time) => EyeSight.Of(hole, hole.Entity(1), Ticks.From(time));
            Check(At(.5).Place == Somewhere && Near(At(.5).Facing, 30, .01) && At(.5).Size == 2 && !At(.5).AimsItem && !At(.5).HasCamera && At(.5).Head == null, "where somebody stands");
            Check(At(1.5).AimsItem && At(2.5).IsKnockedOut && !At(2.5).AimsItem, "whoever is knocked out aims nothing");
            Check(At(5).Rides && Close(At(5).Place, cart + Vector3.up) && Near(At(5).Facing, 110, .01) && !At(5).AimsItem, "in a cart it is their own place, and nothing is aimed there");
        }

        private static void UprightPeople()
        {
            Vector3 ahead = Vector3.forward, chest = Vector3.up;
            Check(Near(UprightBodies.To(Vector3.forward * 5, 1, chest, ahead), 5 - UprightBodies.Radius, 1e-3), "somebody ahead");
            Check(Near(UprightBodies.To(Vector3.forward * 5, 3, chest, ahead), 5 - 3 * UprightBodies.Radius, .01), "a giant is wider");
            Check(float.IsInfinity(UprightBodies.To(Vector3.back * 5, 1, chest, ahead)) && float.IsInfinity(UprightBodies.To(Vector3.forward * 5 + Vector3.right * .4f, 1, chest, ahead)), "not behind, nor beside");
            Check(float.IsInfinity(UprightBodies.To(Vector3.forward * 5, 1, Vector3.up * 1.75f, ahead)) && !float.IsInfinity(UprightBodies.To(Vector3.forward * 5, 1, Vector3.up * 1.65f, ahead)) && !float.IsInfinity(UprightBodies.To(Vector3.forward * 5, 2, Vector3.up * 1.75f, ahead)), "over the head there is nothing");
            Check(Near(UprightBodies.To(Vector3.zero, 1, Vector3.up * 5, Vector3.down), 5 - UprightBodies.Tall, 1e-3) && Near(UprightBodies.To(Vector3.up * 5, 1, Vector3.zero, Vector3.up), 5, 1e-3), "from above and from below");
            Check(float.IsInfinity(UprightBodies.To(Vector3.zero, 1, chest, ahead)), "whoever the way begins in is looked past");
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Player(2, "Mossy").Player(3, "Pip").Here(1, EntityKind.Player).Here(2, EntityKind.Player).Here(3, EntityKind.Player)
                .Pose(1, 0, Vector3.forward * 2).Pose(2, 0, Vector3.forward * 5).Pose(3, 0, Vector3.forward * 9)
                .Step(1, StepKind.Look, 0, Visible).Step(2, StepKind.Look, 0, Visible).Step(2, StepKind.Look, 5, 0).Step(3, StepKind.Look, 0, Visible).Make(10);
            List<Watchable> people = new Watchables(hole).All;
            float First(double time) => UprightBodies.Ahead(hole, people, people[0], Ticks.From(time), chest, ahead);
            Check(Near(First(1), 5 - UprightBodies.Radius, 1e-3) && Near(First(6), 9 - UprightBodies.Radius, 1e-3), "the first of those who show, and never the one who looks: " + First(1) + " " + First(6));
        }

        private static void WhoDives()
        {
            int dive = SwingStates.Of("Base Layer.In air.Dive.Regular dive.", "Regular dive landing")[0];
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Pose(1, 0, Somewhere).Plays(1, 0, 0, 5).Plays(1, 0, 1, dive).Plays(1, 0, 2, 5).Make(10);
            EntityTrack me = hole.Entity(1);
            Check(dive == unchecked((int)747627809) && !Falls.Dives(me, Ticks.From(.5)) && Falls.Dives(me, Ticks.From(1.5)) && !Falls.Dives(me, Ticks.From(5.5)), "a dive lasts until they stand again");
            Check(!Falls.Dives(new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Make(1).Entity(1), 0), "nothing is known without what they did");
        }

        private static void Tries()
        {
            var trial = new EyeTrial();
            Check(!trial.HidesAround, "without a try it is as it is meant");
            Check(trial.SwitchAround() == "Trial: shields and smoke hidden" && trial.HidesAround && trial.SwitchAround() == "Trial: shields and smoke shown" && !trial.HidesAround, "what is around a body");
        }

        private static void EyesReported()
        {
            var report = new WatchReport("a", "0.1.0", "1.5.1-868");
            Check(!report.Text().Contains("First person"), "nothing is said of it when nobody was looked through");
            report.Eyes.NearPlane(.1f);
            report.Eyes.NearPlane(.05f);
            report.Eyes.Parts(true, 6);
            report.Eyes.Parts(true, 4);
            for (int i = 0; i <= 10; i++)
                report.Eyes.Pass(EyesDoing.Swing, 1 + i * .02f, 1.4f, .5);
            report.Eyes.Pass(EyesDoing.InAir, null, .8f, 1);
            report.Eyes.Pass(EyesDoing.InAir, float.NaN, 100, 1);
            report.Eyes.Moved(EyesDoing.Swing, 2.5f, 90);
            report.Eyes.Moved(EyesDoing.Swing, 1, 40);
            report.Eyes.Seen(false, 100, false, 7);
            report.Eyes.Seen(true, 0, true, 2);
            foreach (float metres in new[] { 0, .2f, .5f, .005f, .3f, 0 })
                report.Eyes.Pulled(EyesDoing.InAir, metres, .25);
            report.Eyes.Pulled(EyesDoing.KnockedOut, .1f, .25);
            report.Eyes.Pulled(EyesDoing.InAir, .1f, .5);
            report.Eyes.Pulled(EyesDoing.InAir, 0, .5);
            foreach (float size in new[] { 1, 1.04f, 4, 2.6f, float.NaN })
                report.Eyes.OfSize(size, 2);
            report.Eyes.Effect("FirstPlaceCrown", true, 1.6);
            report.Eyes.Effect("KnockedOut", true, 3);
            report.Eyes.Effect("KnockOutShield", false, 1);
            report.Eyes.Effect("KnockOutShield", false, 1);
            report.Eyes.Seen(true, 0, false, 1);
            foreach (string name in new[] { "Hat", "Golf club", "Golf club", "Player 76561198012345678" })
                report.Eyes.Near(name);
            report.Eyes.Looked(0);
            string text = report.Text();
            foreach (string part in new[]
                     {
                         "\nFirst person: 8 s. The near plane was 0.100 m before. The head was found; at most 6 parts were only shadows.\n",
                         "\n  swing 6 s: head 1.00 / 1.10 / 1.20 m, eyes 1.40 / 1.40 / 1.40 m, at most 2.5 m and 90 degrees a second\n",
                         "\n  in the air or diving 2 s: head unknown m, eyes 0.80 / 0.80 / 100.00 m, at most 0.0 m and 0 degrees a second\n",
                         "\n  body hidden 7 s; head movement 0% 3 s, 100% 7 s; shields and smoke hidden 2 s\n",
                         "\n  sizes: 1x 4 s, 2.5x 2 s, 4x 2 s\n",
                         "\n  pulled back from walls: in the air or diving 2 times, at most 0.50 m and 0.5 s; knocked out 1 time, at most 0.10 m and 0.8 s\n",
                         "\n  effects hidden: KnockedOut 3 s, FirstPlaceCrown 2 s; left within 1 m: KnockOutShield 2 s\n",
                         "\n  drawn within 0.4 m: Golf club 2x, Hat 1x, Player # 1x. Looking took 0.000 ms a frame on average, 0.00 ms at worst\n",
                     })
                Check(text.Contains(part), "the report says \"" + part.Trim() + "\" in\n" + text);
            var plain = new WatchReport("a", "0.1.0", "1.5.1-868");
            plain.Eyes.Pass(EyesDoing.Swing, 1, 1.5f, 1);
            Check(plain.Text().Contains("\n  pulled back from walls: never\n") && plain.Text().Contains("\n  effects hidden: none; left within 1 m: none\n"), "and what didn't happen: " + plain.Text());
            for (int i = 0; i < 2000; i++)
                report.Eyes.Effect("Effect " + i, i % 2 == 0, 1);
            Check(report.Eyes.Lines().Single(line => line.StartsWith("effects hidden")).Split(',').Length == 59, "thirty effects of each at most");
            for (int i = 0; i < 2000; i++)
                report.Eyes.Near("Thing " + (char)('A' + i % 50) + (char)('A' + i / 50));
            Check(report.Eyes.Lines().Last().Split(',').Length == 31, "thirty of them at most");
            HoleTimeline hole = new HoleOf().Player(1, "Henlo", true).Here(1, EntityKind.Player).Pose(1, 0, Somewhere).Number(1, 15, 0, 1).Number(1, 6, 0, 0).Number(1, 6, 2, 0).Number(1, 6, 2.01, 7).Number(1, 6, 3, 7).Number(1, 6, 3.01, 1).Number(1, 15, 8, 1).Number(1, 15, 8.01, 0)
                .Step(1, StepKind.Look, 0, Visible).Step(1, StepKind.Look, 4, Swings).Step(1, StepKind.Look, 5, Visible).Step(1, StepKind.Look, 6, Aims).Step(1, StepKind.Look, 7, Visible | (int)Look.KnockedOut).Step(1, StepKind.Look, 7.5, Visible)
                .Plays(1, 0, 0, 5).Plays(1, 0, 5, SwingStates.Swinging[0]).Plays(1, 0, 5.8, 5).Make(10);
            EyesDoing At(double time) => EyesReport.DoingAt(hole.Entity(1), EyeSight.Of(hole, hole.Entity(1), Ticks.From(time)));
            string did = string.Join(" ", new[] { 1, 2.5, 3.5, 4.5, 5.5, 6.5, 7.2, 9 }.Select(At));
            Check(did == "Standing Running Other Swing Swing Item KnockedOut InAir", "what somebody does: " + did);
        }
    }
}
