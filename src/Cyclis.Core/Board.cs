using System.Collections.Generic;

namespace Cyclis.Core
{
    /// <summary>Polar grid. Ring 0 touches the wall; slots wrap around.</summary>
    public sealed class Board
    {
        readonly int[,] _cells;

        public BoardSize Size { get; }

        public Board(BoardSize size)
        {
            Size = size;
            _cells = new int[size.Slots, size.Rings];
        }

        public int Wrap(int slot) => ((slot % Size.Slots) + Size.Slots) % Size.Slots;

        public int this[int slot, int ring]
        {
            get => _cells[Wrap(slot), ring];
            set => _cells[Wrap(slot), ring] = value;
        }

        public bool Collides(Piece piece, int slot, int ring)
        {
            foreach (Cell c in piece.Cells)
            {
                int r = ring + c.Y;
                if (r < 0 || (r < Size.Rings && this[slot + c.X, r] != 0)) return true;
            }
            return false;
        }

        /// <summary>The ring where the piece stops when it falls outward from the given ring.</summary>
        public int LandingRing(Piece piece, int slot, int ring)
        {
            while (!Collides(piece, slot, ring - 1)) ring--;
            return ring;
        }

        /// <summary>Returns false if the piece sticks out into the center.</summary>
        public bool Place(Piece piece, int slot, int ring)
        {
            bool fits = true;
            foreach (Cell c in piece.Cells)
            {
                int r = ring + c.Y;
                if (r >= Size.Rings) fits = false;
                else this[slot + c.X, r] = piece.Kind + 1;
            }
            return fits;
        }

        public List<int> FullRings()
        {
            var full = new List<int>();
            for (int r = 0; r < Size.Rings; r++)
            {
                int s = 0;
                while (s < Size.Slots && _cells[s, r] != 0) s++;
                if (s == Size.Slots) full.Add(r);
            }
            return full;
        }

        /// <summary>Removes the rings and moves everything inside them outward.</summary>
        public void Remove(ICollection<int> rings)
        {
            int to = 0;
            for (int r = 0; r < Size.Rings; r++)
            {
                if (rings.Contains(r)) continue;
                for (int s = 0; s < Size.Slots; s++) _cells[s, to] = _cells[s, r];
                to++;
            }
            for (; to < Size.Rings; to++)
                for (int s = 0; s < Size.Slots; s++) _cells[s, to] = 0;
        }
    }
}
