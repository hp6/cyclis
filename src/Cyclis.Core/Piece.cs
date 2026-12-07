using System;
using System.Linq;

namespace Cyclis.Core
{
    public readonly struct Cell
    {
        public readonly int X; // around the circle
        public readonly int Y; // from the outer edge of the piece toward the center
        public Cell(int x, int y) { X = x; Y = y; }
    }

    public sealed class Piece
    {
        static readonly string[][] Shapes =
        {
            new[] { "####" },       // I
            new[] { "##", "##" },   // O
            new[] { "###", ".#." }, // T
            new[] { "##.", ".##" }, // S
            new[] { ".##", "##." }, // Z
            new[] { "###", "#.." }, // L
            new[] { "###", "..#" }, // J
        };
        public static int KindCount => Shapes.Length;

        public int Kind { get; }  // 0..6; stored on the board as Kind + 1
        public Cell[] Cells { get; }
        public int Width { get; }
        public int Height { get; }

        Piece(int kind, Cell[] cells)
        {
            Kind = kind;
            Cells = cells;
            Width = cells.Max(c => c.X) + 1;
            Height = cells.Max(c => c.Y) + 1;
        }

        public static Piece Create(int kind)
        {
            string[] shape = Shapes[kind];
            return new Piece(kind, (
                from y in Enumerable.Range(0, shape.Length)
                from x in Enumerable.Range(0, shape[y].Length)
                where shape[y][x] == '#'
                select new Cell(x, y)).ToArray());
        }

        public Piece Rotated() =>
            new Piece(Kind, Array.ConvertAll(Cells, c => new Cell(Height - 1 - c.Y, c.X)));
    }
}
