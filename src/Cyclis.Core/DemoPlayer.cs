namespace Cyclis.Core
{
    /// <summary>Plays the game on the title screen. It picks the lowest spot with the fewest holes.</summary>
    public sealed class DemoPlayer
    {
        const double TurnTime = 0.18, StepTime = 0.06; // human pace
        const int QuickPieces = 24;                    // placed at once, so the demo soon looks like a game in progress

        Piece _next, _trial;
        int _tried, _bestTurns, _bestSlot, _pieces;
        double _bestCost, _wait;

        public Controls Update(double dt, World world)
        {
            var controls = new Controls();
            if (world.Phase != Phase.Falling) return controls;
            if (_next != world.Next) // a new piece
            {
                _next = world.Next;
                _trial = world.Current;
                _tried = 0;
                _bestCost = double.MaxValue;
                _pieces++;
                _wait = 0;
            }
            if (_tried < 4) // one rotation for each update, to spread the work
            {
                for (int s = 0; s < world.Board.Size.Slots; s++)
                {
                    double cost = Cost(world.Board, _trial, s);
                    if (cost >= _bestCost) continue;
                    _bestCost = cost;
                    _bestTurns = _tried;
                    _bestSlot = s;
                }
                _trial = _trial.Rotated();
                _tried++;
                return controls;
            }

            bool quick = _pieces <= QuickPieces;
            _wait -= dt;
            if (_wait > 0 && !quick) return controls;
            if (_bestTurns > 0)
            {
                _bestTurns--;
                controls.Rotate = true;
                _wait = TurnTime;
                return controls;
            }
            int slots = world.Board.Size.Slots;
            int way = world.Board.Wrap(_bestSlot - world.Slot + slots / 2) - slots / 2; // the short way around
            if (way != 0)
            {
                controls.Move = quick ? way : System.Math.Sign(way);
                _wait = StepTime;
                return controls;
            }
            controls.HardDrop = true;
            return controls;
        }

        public static double Cost(Board board, Piece piece, int slot)
        {
            int ring = board.LandingRing(piece, slot, board.Size.Rings);
            double cost = 0;
            foreach (Cell c in piece.Cells)
            {
                int r = ring + c.Y;
                if (r >= board.Size.Rings) return 1e6;
                cost += r;
                for (int q = r - 1; q >= 0 && board[slot + c.X, q] == 0 && !Covers(piece, c.X, q - ring); q--) cost += 5;
            }
            return cost;
        }

        static bool Covers(Piece piece, int x, int y)
        {
            foreach (Cell c in piece.Cells) if (c.X == x && c.Y == y) return true;
            return false;
        }
    }
}
