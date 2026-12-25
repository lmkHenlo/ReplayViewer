using System.Collections.Generic;

namespace ReplayViewer
{
    /// <summary>Says which picture a player of a hole has. The picture itself only comes with the first who has it.</summary>
    internal struct PictureSample
    {
        /// <summary>The player's entity in the hole.</summary>
        internal int Id;
        /// <summary>The picture's number in this match, from 0.</summary>
        internal int Number;
        /// <summary>As <see cref="SmallPicture"/> packs it, or null when the file has it already. It isn't changed once it is in here.</summary>
        internal byte[] Picture;

        /// <summary>A block holds one: the player | the number | the picture, if there is one.</summary>
        internal void Write(ByteWriter to)
        {
            to.VarS(Id);
            to.VarU((ulong)Number);
            if (Picture != null)
                to.Bytes(Picture, 0, SmallPicture.Bytes);
        }

        internal static PictureSample Read(ByteReader from)
        {
            var sample = new PictureSample { Id = from.Int(), Number = from.Count(PictureBook.Most - 1) };
            if (from.Left == 0)
                return sample;
            if (from.Left != SmallPicture.Bytes)
                throw new ReplayFormatException();
            sample.Picture = new byte[SmallPicture.Bytes];
            from.Bytes(sample.Picture, 0, SmallPicture.Bytes);
            return sample;
        }
    }

    /// <summary>The players' pictures of a match that is being recorded, each kept once however many holes and players have it.</summary>
    internal sealed class PictureNumbers
    {
        private readonly List<byte[]> _pictures = new List<byte[]>();
        private readonly Dictionary<ulong, int> _whose = new Dictionary<ulong, int>();

        /// <summary>The number of what a player had when they were looked at last.</summary>
        internal bool Knows(ulong player, out int number) => _whose.TryGetValue(player, out number);

        /// <summary>True when a player has another picture than was known, which is to be saved then.</summary>
        internal bool Learn(ulong player, byte[] picture, out PictureSample sample)
        {
            sample = new PictureSample { Number = _pictures.FindIndex(one => SmallPicture.Same(one, picture)) };
            if (sample.Number < 0)
            {
                if (_pictures.Count >= PictureBook.Most)
                    return false;
                sample.Number = _pictures.Count;
                sample.Picture = picture;
                _pictures.Add(picture);
            }
            if (Knows(player, out int last) && last == sample.Number)
                return false;
            _whose[player] = sample.Number;
            return true;
        }
    }

    /// <summary>The players' pictures of a whole replay. Whatever is wrong with one only costs that one.</summary>
    internal sealed class PictureBook
    {
        /// <summary>Pictures in one replay: 8 MB.</summary>
        internal const int Most = 1000;
        /// <summary>Blocks that are looked at: a hundred players on each of a hundred holes, and again as many.</summary>
        internal const int MostBlocks = 20000;
        /// <summary>What a block has beside the picture, at most.</summary>
        private const int MostNumbers = 20;

        private static readonly Dictionary<int, byte[]> _nobody = new Dictionary<int, byte[]>();

        private readonly Dictionary<int, byte[]> _pictures = new Dictionary<int, byte[]>();
        private readonly Dictionary<int, Dictionary<int, int>> _holes = new Dictionary<int, Dictionary<int, int>>();

        /// <summary>How many different ones there are.</summary>
        internal int Count => _pictures.Count;

        internal static PictureBook Load(ReplayReader reader, List<HoleIndex> holes)
        {
            var book = new PictureBook();
            int blocks = 0;
            foreach (HoleIndex hole in holes)
                foreach (ChunkRef chunk in hole.Chunks)
                {
                    if (chunk.Type != ChunkType.Pictures || chunk.Raw > SmallPicture.Bytes + MostNumbers || chunk.Stored > chunk.Raw)
                        continue;
                    if (++blocks > MostBlocks)
                        return book;
                    try
                    {
                        book.Add(hole.Hole, PictureSample.Read(new ByteReader(reader.Read(chunk))));
                    }
                    catch (ReplayFormatException)
                    {
                        // The player is shown without.
                    }
                }
            return book;
        }

        /// <summary>The pictures of a hole's players, by their entity. Whoever isn't there has none.</summary>
        internal IReadOnlyDictionary<int, byte[]> Of(int hole)
        {
            if (!_holes.TryGetValue(hole, out Dictionary<int, int> whose))
                return _nobody;
            var pictures = new Dictionary<int, byte[]>();
            foreach (KeyValuePair<int, int> one in whose)
                if (_pictures.TryGetValue(one.Value, out byte[] picture))
                    pictures[one.Key] = picture;
            return pictures;
        }

        private void Add(int hole, PictureSample sample)
        {
            if (sample.Picture != null)
                _pictures.TryAdd(sample.Number, sample.Picture);
            if (!_holes.TryGetValue(hole, out Dictionary<int, int> whose))
                _holes[hole] = whose = new Dictionary<int, int>();
            // The last one counts: a picture can change while a hole is played.
            whose[sample.Id] = sample.Number;
        }
    }
}
