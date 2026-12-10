using System;

namespace Cyclis.Core
{
    /// <summary>How keys and the mouse move a piece around the ring. Touch always follows the finger.</summary>
    public enum ControlMode
    {
        Classic, // right is clockwise, left counterclockwise (Steering)
        Point,   // the keys and the mouse point to a place on the screen; the piece goes there (Pointing)
    }

    /// <summary>
    /// Keys and the mouse point to a place on the screen, and the piece goes there, the short way around the ring:
    /// one step at once, then repeats while the place stays, and stops there. Thus a key always moves the piece
    /// the way it points on the screen, at the top and at the bottom of the ring alike.
    /// </summary>
    public sealed class Pointing
    {
        double _repeat;
        bool _aiming;

        /// <param name="offset">Slots from the piece to the place (positive: clockwise), or null when nothing points.</param>
        /// <param name="fresh">A new key press chose the place: step at once.</param>
        /// <returns>Slots to move now.</returns>
        public int Update(double dt, double? offset, bool fresh)
        {
            if (offset == null) { _aiming = false; return 0; }
            double o = offset.Value;
            int dir = Math.Abs(o) < 0.5 ? 0 : Math.Sign(o);
            if (fresh || !_aiming)
            {
                _aiming = true;
                _repeat = Tuning.MoveDelay;
                return dir;
            }
            if (dir == 0) return 0;
            int max = (int)Math.Round(Math.Abs(o)), move = 0;
            for (_repeat -= dt; _repeat <= 0 && Math.Abs(move) < max; _repeat += Tuning.MoveRepeat) move += dir;
            if (_repeat <= 0) _repeat = Tuning.MoveRepeat; // stopped at the place: the next step waits a full repeat
            return move;
        }
    }
}
