namespace Cyclis.Core
{
    /// <summary>Turns held left/right into slot moves: right is always clockwise, left always counterclockwise.</summary>
    public sealed class Steering
    {
        bool _left, _right;
        int _direction; // the active key: -1 left, +1 right, 0 none
        double _repeat;

        public int Update(double dt, bool left, bool right)
        {
            // The last key pressed wins; releasing it goes back to the other one.
            int direction = _direction;
            if (right && !_right) direction = 1;
            else if (left && !_left) direction = -1;
            else if (direction > 0 && !right) direction = left ? -1 : 0;
            else if (direction < 0 && !left) direction = right ? 1 : 0;
            bool pressed = (right && !_right) || (left && !_left);
            _left = left;
            _right = right;

            int move = 0;
            if (direction != _direction)
            {
                // A new press steps at once. Going back to a key that is still held does not:
                // fingers overlap for a moment, and the brick would jump one step back.
                move = pressed ? direction : 0;
                _repeat = pressed ? Tuning.MoveDelay : Tuning.MoveReturn;
                _direction = direction;
            }
            else if (direction != 0)
            {
                for (_repeat -= dt; _repeat <= 0; _repeat += Tuning.MoveRepeat) move += direction;
            }
            return move;
        }
    }
}
