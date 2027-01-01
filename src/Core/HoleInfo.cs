using System;
using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>What a player wears: the parts of the game's cosmetics loadout, in its order.</summary>
    internal sealed class Outfit
    {
        internal const int Parts = 14;
        /// <summary>A part's key is an asset id, or empty for nothing.</summary>
        private const int KeyLength = 32;

        internal string[] Keys = new string[Parts];
        internal sbyte[] Variations = new sbyte[Parts];
        internal int Skin, VictoryDance;

        internal Outfit() => Array.Fill(Keys, "");

        internal void Write(ByteWriter to)
        {
            for (int i = 0; i < Parts; i++)
            {
                string key = Keys != null && i < Keys.Length ? Keys[i] : "";
                to.Text(IsKey(key) ? key : "", KeyLength);
                to.U8(unchecked((byte)(Variations != null && i < Variations.Length ? Variations[i] : 0)));
            }
            to.VarS(Skin);
            to.VarS(VictoryDance);
        }

        internal static Outfit Read(ByteReader from)
        {
            var outfit = new Outfit();
            for (int i = 0; i < Parts; i++)
            {
                string key = from.Text(KeyLength);
                if (!IsKey(key))
                    throw new ReplayFormatException();
                outfit.Keys[i] = key;
                outfit.Variations[i] = unchecked((sbyte)from.U8());
            }
            outfit.Skin = from.Int();
            outfit.VictoryDance = from.Int();
            return outfit;
        }

        /// <summary>Whether it can be a cosmetic of the game's at all, or is nothing.</summary>
        internal static bool IsKey(string key)
        {
            if (key == "")
                return true;
            if (key == null || key.Length != KeyLength)
                return false;
            foreach (char c in key)
                if (!Uri.IsHexDigit(c))
                    return false;
            return true;
        }
    }

    /// <summary>One player of a hole. A record is saved whole when it is new and again when anything in it changes.</summary>
    internal sealed class PlayerRecord
    {
        /// <summary>The player's entity in this hole.</summary>
        internal int Id;
        internal string Name = "";
        internal int Team;
        internal bool Me, Host, Spectator;
        internal Outfit Outfit = new Outfit();

        private const byte MeFlag = 1, HostFlag = 2, SpectatorFlag = 4;
        private static readonly Outfit Unknown = new Outfit();

        internal void Write(ByteWriter to)
        {
            to.VarS(Id);
            to.Text(Name, ReplayLimits.MaxName);
            to.VarS(Team);
            to.U8((byte)((Me ? MeFlag : 0) | (Host ? HostFlag : 0) | (Spectator ? SpectatorFlag : 0)));
            (Outfit ?? Unknown).Write(to);
        }

        internal static PlayerRecord Read(ByteReader from)
        {
            var player = new PlayerRecord { Id = from.Int(), Name = from.Text(ReplayLimits.MaxName), Team = from.Int() };
            byte flags = from.U8();
            player.Me = (flags & MeFlag) != 0;
            player.Host = (flags & HostFlag) != 0;
            player.Spectator = (flags & SpectatorFlag) != 0;
            player.Outfit = Outfit.Read(from);
            return player;
        }

        internal static void WriteAll(List<PlayerRecord> players, ByteWriter to)
        {
            int count = Math.Min(players?.Count ?? 0, ReplayLimits.MaxPlayers);
            to.VarU((ulong)count);
            for (int i = 0; i < count; i++)
                players[i].Write(to);
        }

        internal static void ReadAll(ByteReader from, List<PlayerRecord> into)
        {
            for (int i = from.Count(ReplayLimits.MaxPlayers); i > 0; i--)
                into.Add(Read(from));
        }
    }

    /// <summary>What is true for a whole hole: which one it is, its conditions and rules, and who is on it.</summary>
    internal sealed class HoleInfo
    {
        /// <summary>The <see cref="Mode"/> in which the players' teams count.</summary>
        internal const string Teams = "Teams";
        /// <summary>The asset id of the hole's scene.</summary>
        internal string Guid = "";
        internal string Name = "", Course = "", GameVersion = "", Mode = "";
        internal int Number, Par, WindAngle, WindSpeed, MaxWindSpeed;
        /// <summary>The random numbers the host picked for the hole's scenery.</summary>
        internal int AmbientSeed, ShuffleSeed;
        internal List<PlayerRecord> Players = new List<PlayerRecord>();
        internal List<(string Name, float Value)> Rules = new List<(string, float)>();

        /// <summary>Several times what the game has.</summary>
        private const int MaxRules = 500;

        internal void Write(ByteWriter to)
        {
            to.Text(Guid, ReplayLimits.MaxName);
            to.Text(Name, ReplayLimits.MaxName);
            to.Text(Course, ReplayLimits.MaxName);
            to.Text(GameVersion, ReplayLimits.MaxName);
            to.Text(Mode, ReplayLimits.MaxName);
            to.VarS(Number);
            to.VarS(Par);
            to.VarS(WindAngle);
            to.VarS(WindSpeed);
            to.VarS(MaxWindSpeed);
            to.VarS(AmbientSeed);
            to.VarS(ShuffleSeed);
            PlayerRecord.WriteAll(Players, to);
            int rules = Math.Min(Rules?.Count ?? 0, MaxRules);
            to.VarU((ulong)rules);
            for (int i = 0; i < rules; i++)
            {
                to.Text(Rules[i].Name, ReplayLimits.MaxName);
                to.F32(float.IsFinite(Rules[i].Value) ? Rules[i].Value : 0);
            }
        }

        internal static HoleInfo Read(ByteReader from)
        {
            var info = new HoleInfo
            {
                Guid = from.Text(ReplayLimits.MaxName),
                Name = from.Text(ReplayLimits.MaxName),
                Course = from.Text(ReplayLimits.MaxName),
                GameVersion = from.Text(ReplayLimits.MaxName),
                Mode = from.Text(ReplayLimits.MaxName),
                Number = from.Int(),
                Par = from.Int(),
                WindAngle = from.Int(),
                WindSpeed = from.Int(),
                MaxWindSpeed = from.Int(),
                AmbientSeed = from.Int(),
                ShuffleSeed = from.Int(),
            };
            PlayerRecord.ReadAll(from, info.Players);
            for (int i = from.Count(MaxRules); i > 0; i--)
                info.Rules.Add((from.Text(ReplayLimits.MaxName), from.Finite()));
            return info;
        }

        /// <summary>The same description with a player list of its own.</summary>
        internal HoleInfo Copy()
        {
            var copy = (HoleInfo)MemberwiseClone();
            copy.Players = new List<PlayerRecord>(Players ?? new List<PlayerRecord>());
            return copy;
        }
    }
}
