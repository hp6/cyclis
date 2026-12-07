using System;

namespace Cyclis.Core
{
    /// <summary>
    /// Plays with one finger: drag around the ring to move (further than the finger turns, more so when it is fast), tap to rotate,
    /// flick outward to drop, pull outward and hold to fall faster. All places are pixels from the center of the ring.
    /// </summary>
    public sealed class RingDrag
    {
        const double TapTime = 0.3;     // a longer touch is not a tap
        const double FlickTime = 0.25;  // an outward stroke that takes longer is a pull
        const double FlickLength = 2.5; // in slops
        const double NearCenter = 0.4;  // share of the radius: closer in, small moves would turn too far

        enum Stroke { None, Undecided, Turn, Outward }

        /// <summary>How far the piece turns for a turn of the finger: Slow times as far for a slow finger,
        /// rising smoothly to Fast times as far for a fast one (finger speed in slots per second, from SlowSpeed to FastSpeed).</summary>
        public readonly struct Response
        {
            public readonly string Name;
            public readonly double Slow, Fast;
            public Response(string name, double slow, double fast) { Name = name; Slow = slow; Fast = fast; }
        }

        public const double SlowSpeed = 10, FastSpeed = 60;
        const double SpeedSmoothing = 0.05; // seconds: one jumpy frame does not change the speed much

        /// <summary>The piece follows the finger exactly.</summary>
        public static readonly Response Exact = new Response("EXACT", 1, 1);

        /// <summary>Picked on a phone from ten options: 3 times the finger when slow, up to 7 times when fast.</summary>
        public static readonly Response Default = new Response("DEFAULT", 3, 7);

        readonly int _slots;
        Stroke _stroke;
        double _startX, _startY, _x, _y, _time, _decided, _turn, _speed;

        public RingDrag(int slots) => _slots = slots;

        public Response Curve { get; set; } = Default;

        /// <summary>Turn of the piece for each turn of the finger, at a finger speed in slots per second.</summary>
        public double Gain(double speed)
        {
            Response r = Curve;
            double k = Math.Clamp((speed - SlowSpeed) / (FastSpeed - SlowSpeed), 0, 1);
            return r.Slow + (r.Fast - r.Slow) * k * k * (3 - 2 * k);
        }

        public bool Active => _stroke != Stroke.None;

        public void Press(double x, double y)
        {
            _stroke = Stroke.Undecided;
            _startX = _x = x;
            _startY = _y = y;
            _time = _turn = _speed = 0;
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
                double slots = angle * near / (2 * Math.PI) * _slots;
                if (dt > 0) _speed += (Math.Abs(slots) / dt - _speed) * (1 - Math.Exp(-dt / SpeedSmoothing));
                _turn += slots * Gain(_speed);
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
