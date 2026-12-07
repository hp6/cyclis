using System;

namespace Cyclis.Core
{
    public sealed class BoardSize
    {
        public int Slots { get; } // cells around the circle
        public int Rings { get; } // cells from the wall (0) to the hub

        public BoardSize(int slots, int rings) { Slots = slots; Rings = rings; }

        /// <summary>Radius of a ring edge as a share of the wall radius. Log-polar: each ring is
        /// as deep as its cells are wide, so a piece keeps its shape and only changes size.</summary>
        public double Radius(double ring) => Math.Exp(-ring * 2 * Math.PI / Slots);
    }
}
