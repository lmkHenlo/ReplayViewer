using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ReplayViewer.Dev
{
    /// <summary>What the options change: keys that are pressed for an action, and what has them already.</summary>
    internal static partial class Tests
    {
        private static void OptionsTests()
        {
            PressedKeys();
            ModifiersAlone();
            KeysOfTheSystem();
            EndsOfLists();
            KeysThatStay();
            WhatClashes();
            SpotsAndSaving();
            UsedHere();
            HandedOn();
            UsualKeys();
            AllAskedAtOnce();
            LeftWithout();
            WrittenAnew();
            PressedButtons();
            CuttingLikeTheRest();
            ChangedFromElsewhere();
            FileWrittenOnce();
        }

        private static string _optionsFile;

        /// <summary>The engine has it among the keys, and warns whoever names it there. Nobody can press it.</summary>
        private static readonly Key ImeSelected = (Key)Enum.Parse(typeof(Key), "IMESelected");

        /// <summary>Settings with some of the keys set, in a file of their own.</summary>
        private static KeyRebind Rebind(string keys = "")
        {
            _optionsFile = Sample.TempPath("cfg");
            File.WriteAllText(_optionsFile, "[Keys]\n" + keys);
            Settings.Bind(new ConfigFile(_optionsFile, true));
            return new KeyRebind();
        }

        private static KeyPlace FirstOf(KeySetting setting, int number = 0) => new KeyPlace(setting, number, false);

        private static KeyPlace SecondOf(KeySetting setting, int number = 0) => new KeyPlace(setting, number, true);

        private static Rebound PressFor(KeyRebind rebind, KeyPlace at, KeyOrButton key, Key modifier = Key.None)
        {
            rebind.Wait(at);
            return rebind.Press(key, modifier);
        }

        private static string Clashing(KeyRebind rebind) => string.Join(", ", rebind.Clashes);

        /// <summary>Every place whose key something else has, too.</summary>
        private static string AllClashes()
        {
            var keys = new KeyTable();
            return string.Join("; ", Settings.AllKeys.SelectMany(keys.PlacesOf).Where(at => keys.Against(at).Count > 0).Select(at => at + " with " + string.Join(", ", keys.Against(at))));
        }

        private static void PressedKeys()
        {
            KeyRebind rebind = Rebind();
            Check(AllClashes() == "", "the usual keys don't clash: " + AllClashes());
            Check(PressFor(rebind, FirstOf(Settings.Reverse), Key.Y) == Rebound.Changed && !rebind.IsWaiting && Says(Settings.Reverse) == "Y" && InFile(_optionsFile)["Keys.Reverse"] == "Y", "a key that is pressed is in the setting and in the file, and works at once");
            Check(PressFor(rebind, SecondOf(Settings.Reverse), Key.K, Key.LeftShift) == Rebound.Changed && Says(Settings.Reverse) == "Y | LeftShift+K", "one for the second place, with Shift: " + Says(Settings.Reverse));
            Check(PressFor(rebind, FirstOf(Settings.Players, 2), Key.Numpad3) == Rebound.Changed && Settings.Players.Entry.Value == "F1, F2, Numpad3, F4, F5, F6, F7, F8, F9, F10, F11, F12", "one of a list: " + Settings.Players.Entry.Value);
            Check(PressFor(rebind, SecondOf(Settings.Players, 13), Key.Numpad9) == Rebound.Changed && Settings.Players.Actions.Length == 14 && Settings.Players.Of(13).Second.Main == Key.Numpad9 && !Settings.Players.Of(12).HasKey, "also further on than it went");
            Check(rebind.Clear(FirstOf(Settings.Reverse)) == Rebound.Changed && Settings.Reverse.Entry.Value == "| LeftShift+K" && Settings.Reverse.Hint == "Shift+K", "a key that is cleared leaves the other one where it is: " + Settings.Reverse.Entry.Value);
            Check(rebind.Clear(SecondOf(Settings.Reverse)) == Rebound.Changed && !Settings.Reverse.HasKey && Settings.Reverse.Parses, "and both can go");
            Check(rebind.Press(Key.Y, Key.None) == Rebound.Nothing && !Settings.Reverse.HasKey, "a key that nothing waits for changes nothing");

            rebind.Wait(FirstOf(Settings.Reverse));
            Check(rebind.Press(Key.LeftMeta, Key.None) == Rebound.Waits && rebind.Press(Key.None, Key.None) == Rebound.Waits && rebind.IsWaiting, "the system's own key is none");
            Check(rebind.Press(ImeSelected, Key.None) == Rebound.Waits && rebind.Press(ImeSelected, Key.LeftCtrl) == Rebound.Waits && rebind.IsWaiting && !Settings.Reverse.HasKey, "nor is switching on what helps to type other scripts");
            Check(rebind.Press(Key.Escape, Key.None) == Rebound.Nothing && !rebind.IsWaiting && !Settings.Reverse.HasKey, "Esc ends the waiting, and is never taken");
            Check(PressFor(rebind, FirstOf(Settings.Back), Key.Escape, Key.LeftCtrl) == Rebound.Nothing && Only(Settings.Back) == Key.Escape, "with Ctrl neither");

            rebind = Rebind("Players = F1,F2 | Numpad2,, F4,F5,F6,F7,F8,F9,F10,F11,F12,  F13, Numpad7\n");
            Check(PressFor(rebind, FirstOf(Settings.Players, 2), Key.O) == Rebound.Changed && Settings.Players.Entry.Value == "F1,F2 | Numpad2, O, F4,F5,F6,F7,F8,F9,F10,F11,F12,  F13, Numpad7", "more keys than players that are listed stay, and so does what somebody wrote: " + Settings.Players.Entry.Value);
            string before = File.ReadAllText(_optionsFile);
            Check(rebind.Clear(FirstOf(Settings.Players, 20)) == Rebound.Changed && rebind.Clear(SecondOf(Settings.Players, 0)) == Rebound.Changed && File.ReadAllText(_optionsFile) == before, "clearing a place where nothing is leaves the file as it is");
        }

        /// <summary>A list that has got longer than usual gets shorter again with its last keys, or it would count players without a key.</summary>
        private static void EndsOfLists()
        {
            const string Twelve = "F1,F2 | Numpad2, F3, F4, F5, F6, F7, F8, F9, F10, F11, F12";
            KeyRebind rebind = Rebind("Players = " + Twelve + ", F13 | G,, J\n");
            rebind.Clear(FirstOf(Settings.Players, 12));
            Check(Settings.Players.Entry.Value == Twelve + ", | G,, J", "one before the end keeps its place: " + Settings.Players.Entry.Value);
            rebind.Clear(FirstOf(Settings.Players, 14));
            Check(Settings.Players.Entry.Value == Twelve + ", | G" && Settings.Players.Actions.Length == 13, "with the last one goes the empty one before it: " + Settings.Players.Entry.Value);
            rebind.Clear(SecondOf(Settings.Players, 12));
            Check(Settings.Players.Entry.Value == Twelve && Settings.Players.Actions.Length == 12, "down to the usual twelve, as somebody wrote them: " + Settings.Players.Entry.Value);
            rebind.Clear(FirstOf(Settings.Players, 11));
            rebind.Clear(FirstOf(Settings.Players, 10));
            Check(Settings.Players.Actions.Length == 12 && Settings.Players.Of(9).HasKey && !Settings.Players.Of(10).HasKey, "but no further: " + Settings.Players.Entry.Value);

            rebind = Rebind("Players =" + new string(',', 13) + "J\nSpots = Digit1, Digit2, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9, K\n");
            rebind.Clear(FirstOf(Settings.Players, 13));
            Check(Settings.Players.Actions.Length == 12 && !Settings.Players.HasKey, "also when none is left: \"" + Settings.Players.Entry.Value + "\"");
            PressFor(rebind, FirstOf(Settings.Zoom), Key.K);
            rebind.UseHere();
            Check(Settings.Spots.Actions.Length == 10 && Settings.Spots.Of(9).First.Main == Key.H, "one that gets another key stays: " + Settings.Spots.Entry.Value);
            PressFor(rebind, SecondOf(Settings.Zoom), Key.H);
            rebind.UseHere();
            Check(Settings.Spots.Entry.Value == (string)Settings.Spots.Entry.DefaultValue, "one whose key is used elsewhere goes, down to the usual nine: " + Settings.Spots.Entry.Value);

            rebind = Rebind("Players = F1, F2, F3\n");
            rebind.Clear(FirstOf(Settings.Players, 2));
            Check(Settings.Players.Actions.Length == 3 && !Settings.Players.Of(2).HasKey, "a list that is shorter than usual stays as long as it is: " + Settings.Players.Entry.Value);
        }

        /// <summary>Ctrl, Shift and Alt by themselves count when they go up, and only for what is held.</summary>
        private static void ModifiersAlone()
        {
            Rebind();
            foreach (KeySetting setting in new[] { Settings.FlyFaster, Settings.FlySlower, Settings.SaveSpot, Settings.Zoom, Settings.SkipFurther })
            {
                var rebind = new KeyRebind();
                Check(PressFor(rebind, SecondOf(setting), Key.RightAlt, Key.RightAlt) == Rebound.Waits && rebind.LetGo(Key.RightAlt) == Rebound.Changed && setting.Of(0).Second.Main == Key.RightAlt, setting.Name + " can be Alt alone, once that is let go of");
                rebind.Clear(SecondOf(setting));
                Check(PressFor(rebind, SecondOf(setting), Key.RightAlt, Key.RightAlt) == Rebound.Waits && rebind.Press(Key.Y, Key.RightAlt) == Rebound.Changed && setting.Of(0).Second.ToString() == "RightAlt+Y", "and with another key it is Alt with that");
                Check(rebind.LetGo(Key.Y) == Rebound.Nothing && rebind.LetGo(Key.RightAlt) == Rebound.Nothing, "letting go of them does nothing more");
                rebind.PutBack(setting);
            }
            var other = new KeyRebind();
            Check(PressFor(other, FirstOf(Settings.Reverse), Key.LeftCtrl, Key.LeftCtrl) == Rebound.Waits && other.LetGo(Key.LeftCtrl) == Rebound.Waits && other.IsWaiting && Only(Settings.Reverse) == Key.R, "for a key that is only pressed, Ctrl alone is nothing yet");
            Check(other.Refused == new KeyChord { Main = Key.LeftCtrl }, "which can be told");
            Check(other.Press(Key.LeftCtrl, Key.LeftCtrl) == Rebound.Waits && other.Refused.IsNone && other.Press(Key.K, Key.LeftCtrl) == Rebound.Changed && Says(Settings.Reverse) == "LeftCtrl+K", "and then it is with the next one");
            other.Wait(SecondOf(Settings.Zoom));
            other.Press(Key.LeftShift, Key.LeftShift);
            other.Press(Key.LeftCtrl, Key.LeftCtrl);
            Check(other.LetGo(Key.LeftCtrl) == Rebound.Waits && other.LetGo(Key.LeftShift) == Rebound.Waits, "two of them at once are neither");
            other.Press(Key.RightShift, Key.RightShift);
            Check(other.LetGo(Key.G) == Rebound.Waits && other.LetGo(Key.RightShift) == Rebound.Waits, "nor is one while something that was down before goes up");
            other.Press(Key.RightShift, Key.RightShift);
            Check(other.LetGo(Key.RightShift) == Rebound.Changed && Settings.Zoom.Of(0).Second.Main == Key.RightShift, "but the next one is");
            Check(KeyRebind.ModifierOf(Key.K, key => key == Key.RightShift || key == Key.LeftAlt) == Key.RightShift && KeyRebind.ModifierOf(Key.K, key => key == Key.A) == Key.None, "which of them is down");
        }

        /// <summary>Alt+Tab goes to another program and Alt+F4 closes the game. The press comes first, and the focus is lost only after it.</summary>
        private static void KeysOfTheSystem()
        {
            KeyRebind rebind = Rebind();
            foreach (Key alt in new[] { Key.LeftAlt, Key.RightAlt })
                foreach (Key key in new[] { Key.Tab, Key.F4 })
                    foreach (Key other in new[] { Key.None, Key.LeftShift, Key.LeftCtrl })
                    {
                        string keys = $"{other}, {alt} and {key}";
                        Check(KeyRebind.ModifierOf(key, one => one == other || one == alt) == alt, "of those that are down it is Alt that counts: " + keys);
                        rebind.Wait(SecondOf(Settings.Zoom));
                        Check(rebind.Press(alt, alt) == Rebound.Waits && rebind.Press(key, alt) == Rebound.Waits && rebind.IsWaiting && rebind.Clashes.Count == 0 && Settings.Zoom.Entry.Value == "H", "never taken: " + keys);
                        Check(rebind.LetGo(alt) == Rebound.Waits && rebind.LetGo(key) == Rebound.Waits && rebind.IsWaiting && Settings.Zoom.Entry.Value == "H", "nor is Alt alone after it: " + keys);
                    }
            Check(rebind.Press(Key.Tab, Key.LeftCtrl) == Rebound.Changed && Says(Settings.Zoom) == "H | LeftCtrl+Tab" && PressFor(rebind, SecondOf(Settings.Zoom), Key.Tab) == Rebound.Changed && Says(Settings.Zoom) == "H | Tab", "without Alt they are keys like the others");
            Check(PressFor(rebind, SecondOf(Settings.Zoom), Key.F3, Key.LeftAlt) == Rebound.Changed, "and so are others with Alt");
        }

        /// <summary>What an action has already, or can't have, is no question.</summary>
        private static void KeysThatStay()
        {
            KeyRebind rebind = Rebind("ThirdPerson = Space | Tab\n");
            foreach ((KeyPlace at, Key key) in new[] { (FirstOf(Settings.ThirdPerson), Key.Tab), (SecondOf(Settings.ThirdPerson), Key.Space), (FirstOf(Settings.ThirdPerson), Key.Space) })
                Check(PressFor(rebind, at, key) == Rebound.Nothing && !rebind.IsWaiting && rebind.Clashes.Count == 0 && Says(Settings.ThirdPerson) == "Space | Tab", $"{key} twice in one row is refused, and nobody is asked");
            foreach (Key key in new[] { Key.Digit5, Key.G })
                Check(PressFor(rebind, SecondOf(Settings.Spots, 4), key, Key.LeftCtrl) == Rebound.Waits && rebind.IsWaiting && rebind.Refused == new KeyChord { Modifier = Key.LeftCtrl, Main = key } && Settings.Spots.Of(4).Second.IsNone, "a key for a spot together with the one for saving would only save it, so it waits for another");
            Check(rebind.LetGo(Key.G) == Rebound.Waits && rebind.LetGo(Key.LeftCtrl) == Rebound.Waits && rebind.Refused.Main == Key.G, "letting go of them is nothing new");
            Check(rebind.Press(Key.G, Key.None) == Rebound.Changed && rebind.Refused.IsNone && Settings.Spots.Of(4).Second.Main == Key.G, "and the next one can be it");
        }

        private static void WhatClashes()
        {
            KeyRebind rebind = Rebind("ThirdPerson = Space | Tab\nPlayers = F1 | Numpad1, F2, F3\n");
            void Asks(KeyPlace at, KeyOrButton key, Key modifier, string who)
            {
                string before = File.ReadAllText(_optionsFile);
                Rebound got = PressFor(rebind, at, key, modifier);
                Check(got == Rebound.Clash && Clashing(rebind) == who && rebind.At.Is(at) && rebind.Wanted == new KeyChord { Main = key, Modifier = modifier } && !rebind.IsWaiting && File.ReadAllText(_optionsFile) == before, $"{rebind.Wanted} for {at} is that of {who}: {got} {Clashing(rebind)}");
                rebind.Cancel();
                Check(rebind.Clashes.Count == 0 && File.ReadAllText(_optionsFile) == before, "and can be left there");
            }
            Asks(SecondOf(Settings.Zoom), Key.X, Key.None, "NextPlayer[0]");
            Asks(FirstOf(Settings.Zoom), Key.Tab, Key.None, "ThirdPerson[0] second");
            Asks(FirstOf(Settings.Reverse), Key.P, Key.LeftCtrl, "PlayPause[0]");
            Asks(FirstOf(Settings.Reverse), Key.Numpad1, Key.None, "Players[0] second");
            Asks(FirstOf(Settings.Reverse), Key.Digit7, Key.None, "Spots[6]");
            Asks(SecondOf(Settings.Players, 1), Key.F3, Key.None, "Players[2]");
            Asks(SecondOf(Settings.Players, 5), Key.F1, Key.None, "Players[0]");
            foreach ((KeySetting setting, Key key, Key modifier) in new[] { (Settings.Reverse, Key.P, Key.None), (Settings.Reverse, Key.P, Key.RightCtrl), (Settings.Reverse, Key.X, Key.LeftCtrl), (Settings.PlayPause, Key.F3, Key.LeftShift), (Settings.PlayPause, Key.Digit1, Key.LeftShift), (Settings.PlayPause, Key.Digit1, Key.RightCtrl), (Settings.PlayPause, Key.Digit0, Key.LeftCtrl) })
            {
                rebind.PutAllBack();
                Check(PressFor(rebind, SecondOf(setting), key, modifier) == Rebound.Changed && AllClashes() == "", $"{modifier}+{key} beside {key}, or the other way round, is no clash");
            }

            Rebind();
            Rebound Alone(KeySetting setting, Key key)
            {
                rebind.Wait(FirstOf(setting));
                rebind.Press(key, key);
                return rebind.LetGo(key);
            }
            Check(Alone(Settings.SaveSpot, Key.LeftShift) == Rebound.Changed && Alone(Settings.SkipFurther, Key.LeftCtrl) == Rebound.Changed && AllClashes() == "", "Ctrl and Shift can be shared with saving a spot and skipping further");
            Check(Alone(Settings.FlyFaster, Key.LeftCtrl) == Rebound.Clash && Clashing(rebind) == "FlySlower[0]", "but not by flying faster and slower: " + Clashing(rebind));
            Check(Alone(Settings.Zoom, Key.LeftShift) == Rebound.Clash && Clashing(rebind) == "FlyFaster[0]", "or by flying and the zoom: " + Clashing(rebind));
            Check(PressFor(rebind, FirstOf(Settings.SaveSpot), Key.X) == Rebound.Clash && Clashing(rebind) == "NextPlayer[0]", "and saving on a key that is no Ctrl, Shift or Alt clashes as any other does");
        }

        /// <summary>Ctrl+1 saves the first spot as long as Ctrl is for saving, so it can't be anything else.</summary>
        private static void SpotsAndSaving()
        {
            KeyRebind rebind = Rebind("SaveSpot = LeftCtrl | RightCtrl\nSpots = Digit1, Digit2 | Numpad2\n");
            foreach ((Key modifier, Key key, string spot) in new[] { (Key.LeftCtrl, Key.Digit1, "Spots[0]"), (Key.RightCtrl, Key.Numpad2, "Spots[1] second") })
                Check(PressFor(rebind, FirstOf(Settings.Reverse), key, modifier) == Rebound.Clash && Clashing(rebind) == spot, $"{modifier}+{key} is for saving: {Clashing(rebind)}");
            Check(PressFor(rebind, FirstOf(Settings.Spots, 2), Key.P) == Rebound.Clash && Clashing(rebind) == "PlayPause[0]", "and P can't be a spot while Ctrl+P is something else: " + Clashing(rebind));
            rebind.UseHere();
            Check(Settings.Spots.Of(2).ToString() == "P" && !Settings.PlayPause.HasKey && AllClashes() == "", "used here, the other goes");

            rebind = Rebind("Reverse = LeftAlt+Digit3\nFaster = LeftAlt+Digit4 | LeftAlt+G\nSpots = Digit1, Digit2, Digit3, Digit4, LeftAlt+Y\n");
            rebind.Wait(FirstOf(Settings.SaveSpot));
            rebind.Press(Key.LeftAlt, Key.LeftAlt);
            Check(rebind.LetGo(Key.LeftAlt) == Rebound.Clash && Clashing(rebind) == "Spots[4], Reverse[0], Faster[0]", "Alt for saving is in the way of all that is on Alt and a spot's key: " + Clashing(rebind));
            rebind.UseHere();
            Check(Only(Settings.SaveSpot) == Key.LeftAlt && !Settings.Reverse.HasKey && Says(Settings.Faster) == "| LeftAlt+G" && !Settings.Spots.Of(4).HasKey && AllClashes() == "", "and used here, all of those go, as none of them can be Ctrl alone: " + Says(Settings.Faster) + " " + AllClashes());
        }

        private static void UsedHere()
        {
            KeyRebind rebind = Rebind();
            PressFor(rebind, FirstOf(Settings.Zoom), Key.X);
            rebind.UseHere();
            Check(Only(Settings.Zoom) == Key.X && Only(Settings.NextPlayer) == Key.H && rebind.Clashes.Count == 0 && AllClashes() == "", "the two keys change places: " + Says(Settings.NextPlayer));
            PressFor(rebind, SecondOf(Settings.Ball), Key.X);
            rebind.UseHere();
            Check(Says(Settings.Ball) == "V | X" && !Settings.Zoom.HasKey && AllClashes() == "", "into an empty place, the other is left without: " + Says(Settings.Zoom));
            PressFor(rebind, FirstOf(Settings.Players, 0), Key.F2);
            rebind.UseHere();
            Check(Settings.Players.Entry.Value.StartsWith("F2, F1, F3") && AllClashes() == "", "two of one list, too: " + Settings.Players.Entry.Value);
            PressFor(rebind, SecondOf(Settings.Reverse), Key.F9);
            rebind.UseHere();
            Check(Says(Settings.Reverse) == "R | F9" && !Settings.Players.Of(8).HasKey && Settings.Players.Of(9).First.Main == Key.F10, "a place of a list that is left without a key stays in it");
            string before = File.ReadAllText(_optionsFile);
            rebind.UseHere();
            Check(File.ReadAllText(_optionsFile) == before, "with nothing asked it does nothing");
            PressFor(rebind, FirstOf(Settings.Reverse), Key.V);
            rebind.Cancel();
            rebind.UseHere();
            Check(File.ReadAllText(_optionsFile) == before, "nor after no was said");

            // A file can have one key several times.
            rebind = Rebind("Reverse = G\nFaster = Y | G\nSlower = G\n");
            PressFor(rebind, FirstOf(Settings.Zoom), Key.G);
            Check(Clashing(rebind) == "Reverse[0], Faster[0] second, Slower[0]", "all who have it are named: " + Clashing(rebind));
            rebind.UseHere();
            Check(Only(Settings.Zoom) == Key.G && Only(Settings.Reverse) == Key.H && Says(Settings.Faster) == "Y" && !Settings.Slower.HasKey && AllClashes() == "", "and nobody has it any more, while the first gets the old one: " + AllClashes());
        }

        /// <summary>The key that was there goes to the other action only if it can have that.</summary>
        private static void HandedOn()
        {
            KeyRebind rebind = Rebind("SaveSpot = LeftCtrl\n");
            PressFor(rebind, FirstOf(Settings.SkipFurther), Key.X);
            rebind.UseHere();
            Check(Only(Settings.SkipFurther) == Key.X && !Settings.NextPlayer.HasKey, "Shift alone can't be the next player");
            PressFor(rebind, FirstOf(Settings.Back), Key.Z);
            rebind.UseHere();
            Check(Only(Settings.Back) == Key.Z && !Settings.PreviousPlayer.HasKey, "and Esc is handed to nobody");
            rebind = Rebind();
            PressFor(rebind, FirstOf(Settings.PlayPause), Key.Digit4);
            rebind.UseHere();
            Check(Only(Settings.PlayPause) == Key.Digit4 && !Settings.Spots.Of(3).HasKey && AllClashes() == "", "nor Ctrl+P to a spot, which that would only save");
            rebind = Rebind("Reverse = R | X\nNextPlayer = Y | R\n");
            PressFor(rebind, FirstOf(Settings.NextPlayer), Key.X);
            rebind.UseHere();
            Check(Says(Settings.NextPlayer) == "X | R" && Says(Settings.Reverse) == "R | Y", "what was wrong elsewhere stays as it was: " + Says(Settings.Reverse));
        }

        private static void UsualKeys()
        {
            KeyRebind rebind = Rebind("Reverse = G | Y\nPlayers = F5 | K, F2\nBack = Q\nCutButtons = MiddleButton\n");
            Check(rebind.PutBack(Settings.Reverse) == Rebound.Changed && Settings.Reverse.Entry.Value == "R", "the usual keys of a row");
            Check(rebind.PutBack(Settings.Players, 0) == Rebound.Changed && Settings.Players.Entry.Value == "F1, F2", "of one in a list: " + Settings.Players.Entry.Value);
            Check(rebind.PutBack(Settings.Players) == Rebound.Changed && Settings.Players.Entry.Value == (string)Settings.Players.Entry.DefaultValue, "and of all in it");
            Check(PressFor(rebind, FirstOf(Settings.Players, 13), Key.K) == Rebound.Changed && rebind.PutBack(Settings.Players, 13) == Rebound.Changed && !Settings.Players.Of(13).HasKey, "one that the usual keys don't get to has none");
            rebind.PutBack(Settings.Players);
            // Q flies down.
            Check(rebind.PutBack(Settings.Back) == Rebound.Changed && Only(Settings.Back) == Key.Escape, "Esc comes back that way");

            PressFor(rebind, FirstOf(Settings.Zoom), Key.X);
            rebind.UseHere();
            Check(rebind.PutBack(Settings.NextPlayer) == Rebound.Clash && Clashing(rebind) == "Zoom[0]" && rebind.At.Is(FirstOf(Settings.NextPlayer)) && rebind.Wanted.Main == Key.X && Only(Settings.NextPlayer) == Key.H, "something else can have a usual key by now: " + Clashing(rebind));
            rebind.UseHere();
            Check(Only(Settings.NextPlayer) == Key.X && Only(Settings.Zoom) == Key.H && AllClashes() == "", "and then they change places again");

            rebind = Rebind("Reverse = Bee\nZoom = X | Y\nNextPlayer = F3\nPlayers = Z\nSpots =\nCutButtons = MiddleButton\n[Viewer]\nLookSensitivity = 2\n");
            Check(rebind.PutBack(Settings.Reverse) == Rebound.Changed && Settings.Reverse.Parses && Settings.Reverse.Entry.Value == "R", "a setting that couldn't be read is put right");
            rebind.PutAllBack();
            Check(Settings.AllKeys.All(k => k.Entry.Value == (string)k.Entry.DefaultValue) && Says(Settings.CutButtons) == "BackButton | ForwardButton" && Settings.LookSensitivity.Value == 2 && AllClashes() == "" && InFile(_optionsFile)["Keys.Zoom"] == "H", "all keys at once, and nothing but keys");
        }

        /// <summary>However many keys come back at once, everything that has one of them is named before it loses it.</summary>
        private static void AllAskedAtOnce()
        {
            KeyRebind rebind = Rebind("Players = , , F3\nReverse = R | F1\nGoToHole = F2\n");
            string before = File.ReadAllText(_optionsFile);
            Check(rebind.PutBack(Settings.Players) == Rebound.Clash && Clashing(rebind) == "Reverse[0] second, GoToHole[0]" && File.ReadAllText(_optionsFile) == before, "putting a list back names all who have one of its keys: " + Clashing(rebind));
            Check(rebind.At.Is(FirstOf(Settings.Players)) && rebind.Wanted.Main == Key.F1, "and says which key it is that the first of them has");
            Check(rebind.UseHere() == Rebound.Changed && Settings.Players.Entry.Value == (string)Settings.Players.Entry.DefaultValue && Says(Settings.Reverse) == "R" && !Settings.GoToHole.HasKey && AllClashes() == "", "those lose them, and nothing else does");

            rebind = Rebind("Spots = Y, T\nReverse = Digit1 | Digit2\nPlayPause = LeftCtrl+Digit3\n");
            Check(rebind.PutBack(Settings.Spots) == Rebound.Clash && Clashing(rebind) == "Reverse[0], Reverse[0] second, PlayPause[0]", "both keys of one action, and what saves a spot then: " + Clashing(rebind));
            rebind.UseHere();
            Check(Says(Settings.Reverse) == "Y | T" && !Settings.PlayPause.HasKey && AllClashes() == "", "the keys that were there go to the first of them: " + Says(Settings.Reverse));

            rebind = Rebind("Reverse = LeftCtrl+Digit1\nSpots = Y | Digit1\nSaveSpot = LeftAlt | RightAlt\nFaster = LeftAlt+Y\n");
            Check(rebind.PutBack(Settings.SaveSpot) == Rebound.Clash && Clashing(rebind) == "Reverse[0]", "nobody is named for what was wrong before: " + Clashing(rebind));
        }

        /// <summary>After "use it here" it is said which actions have no key any more.</summary>
        private static void LeftWithout()
        {
            KeyRebind rebind = Rebind("Players = , , F3\nReverse = R | F1\nGoToHole = F2\nFaster = F4 | M\nSlower = F6 | F7\n");
            string Keyless() => string.Join(", ", rebind.Keyless);
            rebind.PutBack(Settings.Players);
            Check(Keyless() == "", "nobody is without a key while it is asked");
            rebind.UseHere();
            Check(Keyless() == "GoToHole[0], Slower[0]" && Says(Settings.Faster) == "| M", "who has none left is told once, and not who still has the other one: " + Keyless());
            PressFor(rebind, FirstOf(Settings.Zoom), Key.X);
            Check(Keyless() == "", "until the next key");
            rebind.UseHere();
            Check(Keyless() == "" && Only(Settings.NextPlayer) == Key.H, "two that change places both have one");
            PressFor(rebind, FirstOf(Settings.Back), Key.Z);
            rebind.UseHere();
            Check(Keyless() == "PreviousPlayer[0]", "Esc is handed to nobody: " + Keyless());

            rebind = Rebind("CutButtons = K, H, J\nZoom =\n");
            foreach ((Key key, string left) in new[] { (Key.J, ""), (Key.K, ""), (Key.H, "CutButtons[0]") })
            {
                rebind.Clear(FirstOf(Settings.Zoom));
                PressFor(rebind, FirstOf(Settings.Zoom), key);
                rebind.UseHere();
                Check(Keyless() == left, $"without {key}, what cuts {(left == "" ? "has others" : "has none")}: {Keyless()} {Says(Settings.CutButtons)}");
            }
        }

        /// <summary>A list with a wrong name in it goes by the usual keys. When it has to be written, it is those, and the log has what it was.</summary>
        private static void WrittenAnew()
        {
            KeyRebind rebind = Rebind("Spots = G, Nine, J\n");
            Check(PressFor(rebind, FirstOf(Settings.Reverse), Key.Digit2) == Rebound.Clash && Clashing(rebind) == "Spots[1]" && Settings.Spots.Entry.Value == "G, Nine, J", "the keys that count are in the way: " + Clashing(rebind));
            List<string> lines = Logged(() => rebind.UseHere());
            Check(Settings.Spots.Parses && Settings.Spots.Entry.Value == "Digit1, R, Digit3, Digit4, Digit5, Digit6, Digit7, Digit8, Digit9" && Only(Settings.Reverse) == Key.Digit2, "one of them changes, and the others are what they were: " + Settings.Spots.Entry.Value);
            Check(lines.Count == 1 && lines[0].Contains("Spots") && lines[0].Contains("\"G, Nine, J\"") && lines[0].Contains("\"Digit1, R, Digit3,"), "what somebody had written is in the log, with what it is now: " + string.Join(" / ", lines));
            lines = Logged(() =>
            {
                PressFor(rebind, FirstOf(Settings.Spots, 1), Key.G);
                PressFor(rebind, FirstOf(Settings.Zoom), Key.F3);
                rebind.UseHere();
            });
            Check(lines.Count == 0, "one that could be read is written without a word");
        }

        /// <summary>Buttons of the mouse are taken as keys are, but for the two that click.</summary>
        private static void PressedButtons()
        {
            KeyRebind rebind = Rebind("CutButtons =\n");
            Check(PressFor(rebind, SecondOf(Settings.Reverse), MouseButton.Middle) == Rebound.Changed && !rebind.IsWaiting && Settings.Reverse.Entry.Value == "R | MiddleButton" && InFile(_optionsFile)["Keys.Reverse"] == "R | MiddleButton", "a mouse button that is pressed is in the setting and in the file: " + Settings.Reverse.Entry.Value);
            Check(PressFor(rebind, FirstOf(Settings.Players, 1), MouseButton.Back, Key.LeftAlt) == Rebound.Changed && Settings.Players.Entry.Value.StartsWith("F1, LeftAlt+BackButton, F3"), "with Alt, for one of a list: " + Settings.Players.Entry.Value);
            Check(PressFor(rebind, FirstOf(Settings.Zoom), MouseButton.Forward) == Rebound.Changed && Only(Settings.Zoom) == MouseButton.Forward, "for something that is held");

            rebind.Wait(FirstOf(Settings.Faster));
            foreach (MouseButton click in new[] { MouseButton.Left, MouseButton.Right })
                Check(rebind.Press(click, Key.None) == Rebound.Waits && rebind.Press(click, Key.LeftCtrl) == Rebound.Waits && rebind.LetGo(click) == Rebound.Waits && rebind.IsWaiting && Only(Settings.Faster) == Key.UpArrow, $"the {click} one isn't taken, and the waiting goes on");
            Check(rebind.Press(MouseButton.Middle, Key.LeftCtrl) == Rebound.Changed && Says(Settings.Faster) == "LeftCtrl+MiddleButton" && AllClashes() == "", "and the next one is, beside the same without Ctrl");

            rebind.Wait(FirstOf(Settings.FlyFaster));
            rebind.Press(Key.RightShift, Key.RightShift);
            Check(rebind.LetGo(MouseButton.Back) == Rebound.Waits && rebind.LetGo(Key.RightShift) == Rebound.Waits, "Shift with a button that goes up isn't Shift alone");
            Check(PressFor(rebind, FirstOf(Settings.Reverse), MouseButton.Middle) == Rebound.Nothing && Says(Settings.Reverse) == "R | MiddleButton", "twice in one row is refused");
            Check(PressFor(rebind, FirstOf(Settings.Slower), MouseButton.Middle) == Rebound.Clash && Clashing(rebind) == "Reverse[0] second" && rebind.Wanted.Hint == "Mouse 3", "what something else has clashes: " + Clashing(rebind));
            rebind.UseHere();
            Check(Only(Settings.Slower) == MouseButton.Middle && Says(Settings.Reverse) == "R | DownArrow" && AllClashes() == "", "and can change places with a key: " + Says(Settings.Reverse));

            rebind = Rebind("CutButtons =\nReverse = LeftAlt+BackButton\nSaveSpot = LeftCtrl\n");
            PressFor(rebind, FirstOf(Settings.Spots, 0), MouseButton.Back);
            Check(PressFor(rebind, FirstOf(Settings.Faster), MouseButton.Back, Key.LeftCtrl) == Rebound.Clash && Clashing(rebind) == "Spots[0]", "a spot on a mouse button is saved with Ctrl, too: " + Clashing(rebind));
            Check(PressFor(rebind, FirstOf(Settings.SaveSpot), MouseButton.Forward) == Rebound.Changed && AllClashes() == "", "and a button can be the one for saving: " + AllClashes());
            foreach (Key key in KeyChord.Modifiers)
                Check(((KeyOrButton)key).IsModifier, key + " is held with others");
            Check(!((KeyOrButton)MouseButton.Middle).IsModifier && !default(KeyOrButton).IsModifier && !new KeyChord { Main = MouseButton.Middle }.IsModifierAlone, "a mouse button isn't");
        }

        /// <summary>The side buttons cut to the next view until something else needs one, and a key can do it as well.</summary>
        private static void CuttingLikeTheRest()
        {
            KeyRebind rebind = Rebind();
            Check(PressFor(rebind, SecondOf(Settings.PlayPause), MouseButton.Back) == Rebound.Clash && Clashing(rebind) == "CutButtons[0]" && Settings.CutButtons.HasKey, "a side button is for cutting: " + Clashing(rebind));
            rebind.UseHere();
            Check(Says(Settings.PlayPause) == "LeftCtrl+P | BackButton" && Settings.CutButtons.Entry.Value == ", ForwardButton" && AllClashes() == "", "until it is used for something else: " + Settings.CutButtons.Entry.Value);
            Check(PressFor(rebind, FirstOf(Settings.Zoom), MouseButton.Forward) == Rebound.Clash && Clashing(rebind) == "CutButtons[0] second", "so is the other one");
            rebind.UseHere();
            Check(Only(Settings.Zoom) == MouseButton.Forward && Says(Settings.CutButtons) == "| H" && AllClashes() == "", "and that gets a key for it: " + Says(Settings.CutButtons));
            Check(PressFor(rebind, FirstOf(Settings.CutButtons), Key.K) == Rebound.Changed && Settings.CutButtons.Entry.Value == "K, H" && PressFor(rebind, FirstOf(Settings.CutButtons), Key.H) == Rebound.Nothing, "keys can cut, but none twice: " + Settings.CutButtons.Entry.Value);
            rebind.Wait(FirstOf(Settings.CutButtons));
            rebind.Press(Key.RightAlt, Key.RightAlt);
            Check(rebind.LetGo(Key.RightAlt) == Rebound.Changed && Settings.CutButtons.Entry.Value == "RightAlt, H", "Alt alone, too, as it is held");
            Check(rebind.PutBack(Settings.CutButtons, 0) == Rebound.Clash && Clashing(rebind) == "PlayPause[0] second, Zoom[0]", "the usual ones can be in use by now: " + Clashing(rebind));
            rebind.UseHere();
            Check(Settings.CutButtons.Entry.Value == "BackButton, ForwardButton" && !Settings.PlayPause.Of(0).Second.IsNone && AllClashes() == "", "and come back as they were written: " + Says(Settings.PlayPause) + AllClashes());

            // Somebody can have more of them in the file than there is room for in a row.
            rebind = Rebind("CutButtons = LeftButton, BackButton, MiddleButton, RightButton\n");
            Check(AllClashes() == "" && PressFor(rebind, FirstOf(Settings.Reverse), MouseButton.Middle) == Rebound.Clash && Clashing(rebind) == "CutButtons[1]", "those that have no room are in the way as well: " + Clashing(rebind));
            rebind.UseHere();
            Check(Only(Settings.Reverse) == MouseButton.Middle && Settings.CutButtons.Entry.Value == "LeftButton, BackButton, R, RightButton" && AllClashes() == "", "and change places as well: " + Settings.CutButtons.Entry.Value);
            Check(PressFor(rebind, SecondOf(Settings.CutButtons), Key.R) == Rebound.Changed && Settings.CutButtons.Entry.Value == "LeftButton, R, RightButton", "one of them is only moved when it is pressed for a place: " + Settings.CutButtons.Entry.Value);
            PressFor(rebind, FirstOf(Settings.CutButtons), MouseButton.Middle);
            Check(Clashing(rebind) == "Reverse[0]", "taking one back is asked: " + Clashing(rebind));
            rebind.UseHere();
            Check(!Settings.Reverse.HasKey && Settings.CutButtons.Entry.Value == "MiddleButton, R, RightButton", "but the left button is given to nothing else: " + Says(Settings.Reverse));
            Check(rebind.Clear(SecondOf(Settings.CutButtons)) == Rebound.Changed && Settings.CutButtons.Entry.Value == "MiddleButton, RightButton" && rebind.Clear(FirstOf(Settings.CutButtons)) == Rebound.Changed && Settings.CutButtons.Entry.Value == ", RightButton", "cleared, they go one by one: " + Settings.CutButtons.Entry.Value);
            Check(rebind.PutBack(Settings.CutButtons, 0) == Rebound.Changed && Settings.CutButtons.Entry.Value == "BackButton, ForwardButton", "the usual ones are all that there is then");
        }

        /// <summary>The settings can change while something is asked.</summary>
        private static void ChangedFromElsewhere()
        {
            KeyRebind rebind = Rebind();
            PressFor(rebind, FirstOf(Settings.Zoom), Key.X);
            Settings.NextPlayer.Entry.Value = "Y";
            Settings.Reverse.Entry.Value = "X | T";
            Settings.Zoom.Entry.Value = "J | K";
            Check(rebind.UseHere() == Rebound.Clash && Clashing(rebind) == "Reverse[0]" && rebind.At.Is(FirstOf(Settings.Zoom)) && Says(Settings.Zoom) == "J | K", "something else that has the key by now is asked about before it loses it: " + Clashing(rebind));
            Check(rebind.UseHere() == Rebound.Changed && Says(Settings.Zoom) == "X | K" && Says(Settings.Reverse) == "J | T" && Only(Settings.NextPlayer) == Key.Y && AllClashes() == "", "and what counts is how they are when it is answered: " + Says(Settings.Zoom) + ", " + Says(Settings.Reverse));

            PressFor(rebind, FirstOf(Settings.Faster), Key.L);
            Settings.EventList.Entry.Value = "";
            Check(rebind.UseHere() == Rebound.Changed && Only(Settings.Faster) == Key.L && !Settings.EventList.HasKey, "with nothing in the way any more there is nothing to ask");
            Check(rebind.UseHere() == Rebound.Nothing, "and without a question nothing to do");
        }

        private static void FileWrittenOnce()
        {
            KeyRebind rebind = Rebind();
            var file = new FileInfo(_optionsFile);
            Settings.Change(() =>
            {
                Settings.LookSensitivity.Value = 3;
                Check(!File.ReadAllText(_optionsFile).Contains("LookSensitivity = 3"), "several changes aren't written before the last");
                Settings.GlideSeconds.Value = 1;
            });
            Dictionary<string, string> saved = InFile(_optionsFile);
            Check(saved["Viewer.LookSensitivity"] == "3" && saved["Viewer.GlideSeconds"] == "1", "then all of them are");
            Settings.GlideSeconds.Value = 0;
            Check(InFile(_optionsFile)["Viewer.GlideSeconds"] == "0", "and a single one is again at once");

            // In the place of the file there is a folder, so it can't be written.
            File.Delete(_optionsFile);
            Directory.CreateDirectory(_optionsFile);
            Check(PressFor(rebind, FirstOf(Settings.Reverse), Key.Y) == Rebound.Changed && Settings.NewProblem() != null && Only(Settings.Reverse) == Key.Y, "a file that can't be written is told of, and the key works all the same");
            Directory.Delete(_optionsFile);
            Check(PressFor(rebind, FirstOf(Settings.Reverse), Key.T) == Rebound.Changed && Settings.NewProblem() == null && InFile(_optionsFile)["Keys.Reverse"] == "T", "until it can be again");
            file.Refresh();
            Check(file.Exists, "with everything in it");
        }
    }
}
