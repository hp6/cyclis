using System;

namespace Cyclis.Core
{
    /// <summary>
    /// Plays with one finger: drag around the ring to move by as much as the finger turns, tap to rotate,
    /// flick outward to drop, pull outward and hold to fall faster. All places are pixels from the center of the ring.
    /// </summary>
    public sealed class RingDrag
    {
        const double TapTime = 0.3;     // a longer touch is not a tap
        const double FlickTime = 0.25;  // an outward stroke that takes longer is a pull
        const double FlickLength = 2.5; // in slops
        const double NearCenter = 0.4;  // share of the radius: closer in, small moves would turn too far

        enum Stroke { None, Undecided, Turn, Outward }

        readonly int _slots;
        Stroke _stroke;
        double _startX, _startY, _x, _y, _time, _decided, _turn;

        public RingDrag(int slots) => _slots = slots;

        public bool Active => _stroke != Stroke.None;

        public void Press(double x, double y)
        {
            _stroke = Stroke.Undecided;
            _startX = _x = x;
            _startY = _y = y;
            _time = _turn = 0;
        }

        /// <summary>Forgets the finger: it does nothing more until it is pressed again.</summary>
        public void Cancel() => _stroke = Stroke.None;

        /// <param name="slop">How far a finger may move and still rest in its place.</param>
        public void Move(double x, double y, double dt, double radius, double slop, ref Controls controls)
        {
            if (!Active) return;
            _time += dt;
            if (_stroke == Stroke.Undecided && Math.Sqrt(Square(x - _startX) + Square(y - _startY)) > slop)
            {
                double outward = Outward(x, y);
                _stroke = outward > 1.2 * Math.Abs(Sideways(x, y)) ? Stroke.Outward : Stroke.Turn;
                _decided = _time;
            }
            bool pull = _stroke == Stroke.Outward && _time - _decided > FlickTime && Outward(x, y) > slop;
            if (pull) controls.SoftDrop = true;
            if (pull || _stroke == Stroke.Turn)
            {
                // The turn of the finger around the center, in slots. Part of a slot is kept for later.
                double angle = Math.Atan2(_x * y - _y * x, _x * x + _y * y);
                double near = Math.Min(1, Math.Sqrt(Math.Min(x * x + y * y, _x * _x + _y * _y)) / (NearCenter * radius));
                _turn += angle * near / (2 * Math.PI) * _slots;
                int move = (int)Math.Round(_turn);
                _turn -= move;
                controls.Move += move;
            }
            _x = x;
            _y = y;
        }

        /// <summary>Lifts the finger where it was last.</summary>
        public void Release(double slop, ref Controls controls)
        {
            if (_stroke == Stroke.Undecided && _time <= TapTime) controls.Rotate = true;
            if (_stroke == Stroke.Outward && _time - _decided <= FlickTime && Outward(_x, _y) > FlickLength * slop) controls.HardDrop = true;
            _stroke = Stroke.None;
        }

        static double Square(double v) => v * v;

        double Outward(double x, double y) => Math.Sqrt(x * x + y * y) - Math.Sqrt(_startX * _startX + _startY * _startY);

        // Distance across the line from the center through the start.
        double Sideways(double x, double y)
        {
            double length = Math.Sqrt(_startX * _startX + _startY * _startY);
            return length < 1 ? 0 : (_startX * y - _startY * x) / length;
        }
    }
}
