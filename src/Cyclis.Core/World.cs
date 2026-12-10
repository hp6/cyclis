using System;
using System.Collections.Generic;

namespace Cyclis.Core
{
    public enum Phase { Falling, Clearing, GameOver }

    public sealed class World
    {
        readonly Random _random;
        readonly Queue<int> _bag = new Queue<int>();
        List<int> _clearing = new List<int>();
        double _timer, _fall, _lock;
        int _lockResets;

        public Board Board { get; }
        public Phase Phase { get; private set; }
        public Piece Current { get; private set; }
        public Piece Next { get; private set; }
        public int Slot { get; private set; } // first slot of the current piece
        public int Ring { get; private set; } // outermost ring of the current piece
        public int Score { get; private set; }
        public int RingsCleared { get; private set; }
        public int Pieces { get; private set; }     // pieces that came to rest and scored
        public double Seconds { get; private set; } // time played, without pauses
        public int Level => 1 + RingsCleared / Tuning.RingsPerLevel;
        public IReadOnlyList<int> ClearingRings => _clearing;
        public double ClearProgress => Phase == Phase.Clearing ? 1 - _timer / Tuning.ClearTime : 0;

        /// <summary>Rings per second, to measure one speed; null in a real game.</summary>
        public double? FixedFallSpeed { get; set; }

        public double FallSpeed => FixedFallSpeed ?? SpeedAt(RingsCleared, Seconds);

        /// <summary>The difficulty curve: rings per second after a number of cleared rings.</summary>
        public static double SpeedAfter(int rings) =>
            Tuning.FallSpeedLimit * Math.Pow(Tuning.FallSpeed / Tuning.FallSpeedLimit, Math.Exp(-rings / Tuning.FallSpeedRings));

        /// <summary>The curve, limited by the warm-up at the start of a game. Seconds: time played.</summary>
        public static double SpeedAt(int rings, double seconds)
        {
            double curve = SpeedAfter(rings), held = Math.Min(curve, WarmUpLimit(seconds));
            double k = Math.Clamp((seconds - Tuning.WarmUpEnd) / Tuning.WarmUpRelease, 0, 1);
            return held + (curve - held) * k * k * (3 - 2 * k);
        }

        /// <summary>The warm-up limit: the same shape as the curve, but over time instead of rings. SpeedAt lets go of it after WarmUpEnd.</summary>
        public static double WarmUpLimit(double seconds)
        {
            double limit = Tuning.FallSpeedLimit, start = Math.Log(Tuning.WarmUpSpeed / limit);
            double scale = Tuning.WarmUpEnd / -Math.Log(Math.Log(Tuning.WarmUpEndSpeed / limit) / start);
            return limit * Math.Exp(start * Math.Exp(-seconds / scale));
        }

        public int GhostRing => Board.LandingRing(Current, Slot, Ring);
        bool Grounded => Board.Collides(Current, Slot, Ring - 1);

        /// <summary>A piece came to rest; the argument is its kind.</summary>
        public event Action<int> PieceLanded;

        /// <summary>Full rings start to clear; the argument is how many at once (1 to 4).</summary>
        public event Action<int> RingsFilled;

        public World(int seed, BoardSize size)
        {
            Board = new Board(size);
            _random = new Random(seed);
            Next = Draw();
            Spawn();
        }

        public void Update(double dt, Controls input)
        {
            if (Phase != Phase.GameOver) Seconds += dt;
            if (Phase == Phase.Falling)
            {
                for (int i = Math.Abs(input.Move); i > 0; i--)
                    if (!TryPlace(Current, Slot + Math.Sign(input.Move), Ring)) break;
                if (input.Rotate) Rotate();
                if (input.HardDrop)
                {
                    Ring = GhostRing;
                    Lock();
                }
                else Fall(dt, input.SoftDrop ? Math.Max(Tuning.SoftDropSpeed, FallSpeed) : FallSpeed);
            }
            else if (Phase == Phase.Clearing)
            {
                _timer -= dt;
                if (_timer > 0) return;
                Board.Remove(_clearing);
                _clearing = new List<int>();
                Spawn();
            }
        }

        void Fall(double dt, double speed)
        {
            _fall += dt * speed;
            while (_fall >= 1 && !Grounded)
            {
                _fall -= 1;
                Ring--;
                _lock = 0;
            }
            if (!Grounded) return;
            _fall = 0;
            _lock += dt;
            if (_lock >= Tuning.LockDelay) Lock();
        }

        bool TryPlace(Piece piece, int slot, int ring)
        {
            if (Board.Collides(piece, slot, ring)) return false;
            Current = piece;
            Slot = Board.Wrap(slot);
            Ring = ring;
            if (_lockResets < Tuning.MaxLockResets)
            {
                if (_lock > 0) _lockResets++;
                _lock = 0;
            }
            return true;
        }

        void Rotate()
        {
            Piece turned = Current.Rotated();
            int slot = Slot + (Current.Width - turned.Width) / 2; // stay centered
            foreach (int shift in new[] { 0, 1, -1, 2, -2 }) // kick sideways out of a tight spot
                if (TryPlace(turned, slot + shift, Ring)) return;
        }

        void Lock()
        {
            bool fits = Board.Place(Current, Slot, Ring);
            PieceLanded?.Invoke(Current.Kind);
            if (!fits)
            {
                Phase = Phase.GameOver;
                return;
            }
            Score += Tuning.PieceScore;
            Pieces++;
            _clearing = Board.FullRings();
            if (_clearing.Count == 0)
            {
                Spawn();
                return;
            }
            Score += Tuning.RingScore[_clearing.Count] * Level;
            RingsCleared += _clearing.Count;
            _timer = Tuning.ClearTime;
            Phase = Phase.Clearing;
            RingsFilled?.Invoke(_clearing.Count);
        }

        // A new piece starts at the center, at the angle of the previous piece.
        void Spawn()
        {
            Piece piece = Next;
            if (Current != null) Slot = Board.Wrap(Slot + (Current.Width - piece.Width) / 2);
            Current = piece;
            Next = Draw();
            Ring = Board.Size.Rings - piece.Height;
            _fall = _lock = 0;
            _lockResets = 0;
            Phase = Board.Collides(piece, Slot, Ring) ? Phase.GameOver : Phase.Falling;
        }

        Piece Draw()
        {
            if (_bag.Count == 0)
            {
                var kinds = new int[Piece.KindCount];
                for (int i = 0; i < kinds.Length; i++) kinds[i] = i;
                for (int i = kinds.Length - 1; i > 0; i--)
                {
                    int j = _random.Next(i + 1);
                    (kinds[i], kinds[j]) = (kinds[j], kinds[i]);
                }
                foreach (int k in kinds) _bag.Enqueue(k);
            }
            return Piece.Create(_bag.Dequeue());
        }
    }
}
