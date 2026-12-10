using Cyclis.Core;
using Xunit.Abstractions;

namespace Cyclis.Tests;

public class RulesTests
{
    const double Dt = 1 / 60.0;
    static readonly BoardSize Size = Tuning.Board;
    readonly ITestOutputHelper _output;

    public RulesTests(ITestOutputHelper output) => _output = output;

    // The rules must not depend on one size: the game size, a smaller and a larger one.
    public static IEnumerable<object[]> Sizes => new[] { Tuning.Board, new(24, 9), new(60, 22) }.Select(s => new object[] { s.Slots, s.Rings });

    static void Drop(World w)
    {
        w.Update(Dt, new Controls { HardDrop = true });
        for (int i = 0; i < 600 && w.Phase == Phase.Clearing; i++) w.Update(Dt, default);
        Assert.NotEqual(Phase.Clearing, w.Phase);
    }

    [Fact]
    public void FourRotationsGiveTheSamePiece()
    {
        for (int k = 0; k < Piece.KindCount; k++)
        {
            Piece a = Piece.Create(k), b = a;
            for (int i = 0; i < 4; i++) b = b.Rotated();
            Assert.Equal(4, a.Cells.Length);
            Assert.Equal(a.Cells.Select(c => (c.X, c.Y)).OrderBy(c => c), b.Cells.Select(c => (c.X, c.Y)).OrderBy(c => c));
        }
    }

    [Fact]
    public void PieceLandsOnTheWallThenOnTheStackAcrossTheSeam()
    {
        var b = new Board(Size);
        Piece i = Piece.Create(0);
        Assert.Equal(0, b.LandingRing(i, Size.Slots - 2, Size.Rings));
        b.Place(i, Size.Slots - 2, 0);
        Assert.NotEqual(0, b[1, 0]);
        Assert.Equal(0, b[2, 0]);
        Assert.Equal(1, b.LandingRing(i, 0, Size.Rings));
        Assert.Equal(0, b.LandingRing(i, 2, Size.Rings));
    }

    [Fact]
    public void FullRingsAreRemovedAndInnerRingsMoveOutward()
    {
        var b = new Board(Size);
        for (int s = 0; s < Size.Slots; s++) { b[s, 0] = 1; b[s, 2] = 2; }
        b[3, 1] = 5;
        b[4, 3] = 6;
        Assert.Equal(new[] { 0, 2 }, b.FullRings());
        b.Remove(b.FullRings());
        Assert.Equal(5, b[3, 0]);
        Assert.Equal(6, b[4, 1]);
        Assert.Empty(b.FullRings());
    }

    [Fact]
    public void PieceFallsMovesAroundTheCircleAndLocks()
    {
        var w = new World(1, Size);
        int ring = w.Ring, slot = w.Slot;
        w.Update(Dt, new Controls { Move = -1 });
        Assert.Equal(w.Board.Wrap(slot - 1), w.Slot);
        for (int i = 0; i < 60; i++) w.Update(Dt, default);
        Assert.InRange(ring - w.Ring, Tuning.WarmUpSpeed - 1, Tuning.WarmUpSpeed); // a new game starts at the warm-up speed

        Piece p = w.Current;
        for (int i = 0; i < 120 && w.Ring > 0; i++) w.Update(Dt, new Controls { SoftDrop = true });
        Assert.Equal(0, w.Ring);
        Assert.Same(p, w.Current); // lock delay: still movable
        w.Update(Dt, new Controls { Move = 2 });
        slot = w.Slot;
        for (int i = 0; i < 40; i++) w.Update(Dt, default);
        Assert.NotSame(p, w.Current);
        Assert.All(p.Cells, c => Assert.Equal(p.Kind + 1, w.Board[slot + c.X, c.Y]));
    }

    // Presses a key for a short time, then waits. Gravity is off, so only steering moves the piece.
    static void Tap(Steering steer, World w, bool right, int wait = 6)
    {
        for (int i = 0; i < 4; i++) w.Update(0, new Controls { Move = steer.Update(Dt, !right, right) });
        for (int i = 0; i < wait; i++) w.Update(0, new Controls { Move = steer.Update(Dt, false, false) });
    }

    [Theory]
    [MemberData(nameof(Sizes))]
    public void TappingGoesAllTheWayAroundWithoutStopping(int slots, int rings)
    {
        foreach (bool right in new[] { true, false })
        {
            var w = new World(1, new BoardSize(slots, rings));
            var steer = new Steering();
            for (int i = 0; i < slots * 2; i++)
            {
                int before = w.Slot;
                Tap(steer, w, right);
                Assert.Equal(w.Board.Wrap(before + (right ? 1 : -1)), w.Slot);
            }
        }
    }

    [Fact]
    public void OverlappingKeysDoNotStopThePiece()
    {
        var w = new World(1, Size);
        var steer = new Steering();
        Assert.Equal(1, steer.Update(Dt, false, true));
        Assert.Equal(-1, steer.Update(Dt, true, true));  // last pressed wins
        int moved = 0;
        for (int i = 0; i < 30; i++) moved += steer.Update(Dt, true, true);
        Assert.True(moved < -3, "a held key must repeat");
        Assert.Equal(0, steer.Update(Dt, false, true));  // back to the key that is still held, but no jump
        moved = 0;
        for (int i = 0; i < 30; i++) moved += steer.Update(Dt, false, true);
        Assert.True(moved > 3, "the key that is still held goes on after the delay");
        Assert.Equal(0, steer.Update(Dt, false, false));
    }

    [Fact]
    public void HoldingGoesAllTheWayAroundWithoutStopping()
    {
        var w = new World(1, Size);
        var steer = new Steering();
        int total = 0;
        for (int i = 0; i < 240; i++)
        {
            int move = steer.Update(Dt, false, true);
            Assert.True(move >= 0);
            total += move;
            w.Update(0, new Controls { Move = move });
        }
        Assert.True(total > Size.Slots * 2);
    }

    // The player taps, pauses, drops and turns in any order; the same key must always move the same way.
    static int Reversals()
    {
        int right = 0, reversals = 0;
        for (int seed = 0; seed < 20; seed++)
        {
            var random = new Random(seed);
            var w = new World(seed, Size);
            var steer = new Steering();
            for (int i = 0; i < 300 && w.Phase != Phase.GameOver; i++)
            {
                bool key = random.Next(2) == 0;
                int before = w.Slot;
                Tap(steer, w, key, random.Next(2) == 0 ? 6 : 60);
                int moved = w.Board.Wrap(w.Slot - before) == 1 ? 1 : w.Board.Wrap(before - w.Slot) == 1 ? -1 : 0;
                if (!key) moved = -moved;
                if (moved != 0 && right != 0 && moved != right) reversals++;
                if (moved != 0) right = moved;
                if (random.Next(12) == 0) w.Update(0, new Controls { Move = random.Next(-20, 20) });
                if (random.Next(15) == 0) Drop(w);
            }
        }
        return reversals;
    }

    [Fact]
    public void KeysNeverReverse() => Assert.Equal(0, Reversals());

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    public void RightIsAlwaysClockwise(double turn)
    {
        var w = new World(1, Size);
        MoveTo(w, turn);
        int before = w.Slot;
        Tap(new Steering(), w, true);
        Assert.Equal(w.Board.Wrap(before + 1), w.Slot);
    }

    [Fact]
    public void RollingOverTwoKeysNeverStepsBack()
    {
        for (int overlap = 1; overlap <= 9; overlap++) // frames that both keys are down
            for (int rest = 1; rest <= 9; rest++)      // frames that the first key stays down alone afterward
            {
                var steer = new Steering();
                var steps = new List<int>();
                void Frames(int n, bool left, bool right)
                {
                    for (int i = 0; i < n; i++) if (steer.Update(Dt, left, right) is int m && m != 0) steps.Add(m);
                }
                Frames(3, true, false);
                Frames(overlap, true, true);
                Frames(rest, true, false);
                Frames(20, false, false);
                Assert.Equal(-1, steps[0]);
                Assert.True(steps.Count > 1, "the second key moves the piece");
                Assert.All(steps.GetRange(1, steps.Count - 1), m => Assert.Equal(1, m)); // a long overlap may repeat, but never back
            }
    }

    static void MoveTo(World w, double turn)
    {
        int slot = w.Board.Wrap((int)Math.Round(turn * w.Board.Size.Slots - w.Current.Width / 2.0));
        while (w.Slot != slot) w.Update(0, new Controls { Move = 1 });
    }

    [Fact]
    public void MovingForeverDoesNotStopTheLock()
    {
        var w = new World(1, Size);
        Piece p = w.Current;
        for (int i = 0; i < 60; i++) w.Update(Dt, new Controls { SoftDrop = true });
        for (int i = 0; i < 600 && w.Current == p; i++) w.Update(Dt, new Controls { Move = i % 2 == 0 ? 1 : -1 });
        Assert.NotSame(p, w.Current);
    }

    [Fact]
    public void BlocksStopSidewaysMovement()
    {
        var w = new World(1, Size);
        for (int r = 0; r < Size.Rings; r++) w.Board[w.Slot + w.Current.Width, r] = 1;
        int slot = w.Slot;
        w.Update(Dt, new Controls { Move = 5 });
        // The piece may only enter the wall column where its own shape leaves room; it must never overlap.
        Assert.False(w.Board.Collides(w.Current, w.Slot, w.Ring));
        Assert.InRange(w.Slot - slot, 0, 0);
    }

    [Fact]
    public void FourRotationsStayInPlace()
    {
        for (int seed = 0; seed < 20; seed++)
        {
            var w = new World(seed, Size);
            int slot = w.Slot;
            for (int i = 0; i < 4; i++) w.Update(0, new Controls { Rotate = true });
            Assert.Equal(slot, w.Slot);
        }
    }

    [Fact]
    public void CompletingARingScoresAndClears()
    {
        var w = new World(1, Size);
        var outer = w.Current.Cells.Where(c => c.Y == 0).Select(c => w.Board.Wrap(w.Slot + c.X)).ToHashSet();
        for (int s = 0; s < Size.Slots; s++) if (!outer.Contains(s)) w.Board[s, 0] = 1;
        Assert.Equal(0, w.GhostRing);
        Drop(w);
        Assert.Equal(1, w.RingsCleared);
        Assert.Equal(Tuning.PieceScore + Tuning.RingScore[1], w.Score);
    }

    [Fact]
    public void DroppingWithoutMovingEndsTheGame()
    {
        var w = new World(1, Size);
        for (int i = 0; i < 100 && w.Phase != Phase.GameOver; i++) Drop(w);
        Assert.Equal(Phase.GameOver, w.Phase);
    }

    // A simple greedy player: proves the board can be played, and measures balance.
    [Theory]
    [MemberData(nameof(Sizes))]
    public void GreedyBotClearsRings(int slots, int rings)
    {
        var Size = new BoardSize(slots, rings);
        int total = 0, pieces = 0, survived = 0;
        for (int seed = 0; seed < 10; seed++)
        {
            var w = new World(seed, Size);
            for (int n = 0; n < 300 && w.Phase != Phase.GameOver; n++)
            {
                (double cost, int rot, int slot) best = (double.MaxValue, 0, 0);
                Piece p = w.Current;
                for (int rot = 0; rot < 4; rot++, p = p.Rotated())
                    for (int s = 0; s < Size.Slots; s++)
                    {
                        double c = DemoPlayer.Cost(w.Board, p, s);
                        if (c < best.cost) best = (c, rot, s);
                    }
                for (int i = 0; i < best.rot; i++) w.Update(0, new Controls { Rotate = true });
                for (int i = 0; i < Size.Slots && w.Slot != best.slot; i++) w.Update(0, new Controls { Move = 1 });
                Drop(w);
                pieces++;
            }
            total += w.RingsCleared;
            if (w.Phase != Phase.GameOver) survived++;
        }
        _output.WriteLine($"[balance] {slots}x{rings}: {total / 10.0} rings/game, {pieces / 10} pieces/game, {survived}/10 survived");
        Assert.True(total >= 10, $"only {total} rings in 10 games");
    }

    [Fact]
    public void EachLandingIsReportedOnceWithItsKind()
    {
        var w = new World(1, Size);
        var heard = new List<int>();
        w.PieceLanded += heard.Add;
        var kinds = new List<int>();
        for (int i = 0; i < 3; i++)
        {
            kinds.Add(w.Current.Kind);
            Drop(w);
        }
        kinds.Add(w.Current.Kind); // this one lands by itself
        for (int i = 0; i < 1000 && heard.Count < 4; i++) w.Update(Dt, default);
        Assert.Equal(kinds, heard);
    }

    [Fact]
    public void EachClearIsReportedOnceWithItsRingCount()
    {
        var w = new World(3, Size);
        var demo = new DemoPlayer();
        var heard = new List<int>();
        w.RingsFilled += n =>
        {
            Assert.Equal(Phase.Clearing, w.Phase);
            Assert.Equal(n, w.ClearingRings.Count);
            heard.Add(n);
        };
        for (int i = 0; i < 60 * 240 && w.Phase != Phase.GameOver; i++) w.Update(Dt, demo.Update(Dt, w));
        Assert.NotEmpty(heard);
        Assert.All(heard, n => Assert.InRange(n, 1, 4));
        Assert.Equal(w.RingsCleared, heard.Sum());
    }

    [Fact]
    public void DemoPlayerPlaysAndClearsRings()
    {
        var w = new World(3, Size);
        var demo = new DemoPlayer();
        int quickFrames = 0;
        for (int i = 0; i < 60 * 240 && w.Phase != Phase.GameOver; i++)
        {
            w.Update(Dt, demo.Update(Dt, w));
            if (w.Score < 240) quickFrames++;
        }
        Assert.NotEqual(Phase.GameOver, w.Phase);
        Assert.True(w.RingsCleared >= 2, $"only {w.RingsCleared} rings in 4 minutes");
        Assert.InRange(quickFrames, 1, 60 * 5);
    }

    [Fact]
    public void TopScoresKeepTheTenBestInOrder()
    {
        var t = new TopScores();
        var day = new DateTime(2026, 12, 3);
        Assert.Equal(0, t.Add(0, 0, day));
        for (int i = 1; i <= 12; i++) Assert.Equal(1, t.Add(i * 100, i, day));
        Assert.Equal(TopScores.Count, t.Entries.Count);
        Assert.Equal(1200, t.Best);
        Assert.Equal(300, t.Entries[^1].Score);
        Assert.Equal(0, t.Add(300, 9, day));   // equal to the last one: the older game stays
        Assert.Equal(10, t.Add(301, 9, day));
        Assert.Equal(2, t.Add(1200, 99, day)); // equal to the best one: below it
        Assert.Equal(t.Entries.Select(e => e.Score).OrderByDescending(x => x), t.Entries.Select(e => e.Score));
    }

    [Fact]
    public void TopScoresSurviveSavingAndDamage()
    {
        var t = new TopScores();
        t.Add(500, 3, new DateTime(2026, 12, 3, 15, 30, 0));
        t.Add(900, 5, new DateTime(2026, 1, 9));
        TopScores copy = TopScores.Parse(t.ToText());
        Assert.Equal(t.ToText(), copy.ToText());
        Assert.Equal("900 5 2026-01-09\n500 3 2026-12-03", copy.ToText());
        Assert.Empty(TopScores.Parse(null).Entries);
        Assert.Equal(new[] { 700 }, TopScores.Parse("junk\n700 2 2026-12-03\r\n-5 1 2026-12-03\n99999999999 1 2026-12-03\n10 1 soon").Entries.Select(e => e.Score));
    }

    [Fact]
    public void SpeedRisesTowardTheLimitButNeverReachesIt()
    {
        Assert.Equal(Tuning.FallSpeed, World.SpeedAfter(0), 9);
        for (int rings = 1; rings <= 300; rings++)
        {
            Assert.True(World.SpeedAfter(rings) > World.SpeedAfter(rings - 1));
            Assert.True(World.SpeedAfter(rings) < Tuning.FallSpeedLimit);
        }
        Assert.InRange(World.SpeedAfter(18) / Tuning.FallSpeedLimit, 0.48, 0.54); // the middle
        Assert.InRange(World.SpeedAfter(59) / Tuning.FallSpeedLimit, 0.945, 0.96); // the top
        Assert.Equal(Tuning.WarmUpSpeed, new World(1, Size).FallSpeed, 9);
    }

    [Fact]
    public void TheWarmUpLimitRisesFromItsStartToItsEnd()
    {
        Assert.Equal(Tuning.WarmUpSpeed, World.WarmUpLimit(0), 9);
        Assert.Equal(Tuning.WarmUpEndSpeed, World.WarmUpLimit(Tuning.WarmUpEnd), 9);
        for (double t = 0; t < 3600; t += 1) Assert.True(World.WarmUpLimit(t + 1) > World.WarmUpLimit(t));
        Assert.True(World.WarmUpLimit(3600) < Tuning.FallSpeedLimit);
        foreach (int rings in new[] { 0, 4, 10, 30 })
        {
            foreach (double t in new[] { 0.0, 60, 180 }) // the lower of the two
                Assert.Equal(Math.Min(World.SpeedAfter(rings), World.WarmUpLimit(t)), World.SpeedAt(rings, t), 9);
            foreach (double t in new[] { Tuning.WarmUpEnd + Tuning.WarmUpRelease, 600 }) // then the curve alone
                Assert.Equal(World.SpeedAfter(rings), World.SpeedAt(rings, t), 9);
            for (double t = 0; t < 400; t += 0.5) // no jumps, and never slower later
            {
                Assert.True(World.SpeedAt(rings, t + 0.5) >= World.SpeedAt(rings, t) - 1e-12);
                Assert.True(World.SpeedAt(rings, t + 0.5) - World.SpeedAt(rings, t) < 0.2);
            }
        }
        // The warm-up clock is the time played: it runs only while the game updates, so pauses do not count.
        var w = new World(1, Size);
        for (int i = 0; i < 60 * 10; i++) w.Update(Dt, default);
        Assert.InRange(w.Seconds, 9.99, 10.01);
        Assert.Equal(World.SpeedAt(w.RingsCleared, w.Seconds), w.FallSpeed, 9);
    }

    // Plays one finger stroke through the given places (pixels from the center, 60 places each second, radius 170).
    static (int Move, int Rotate, int Soft, int Hard) Finger(IEnumerable<(double X, double Y)> places, RingDrag.Response? response = null)
    {
        var drag = new RingDrag(Size.Slots) { Curve = response ?? RingDrag.Exact };
        (int Move, int Rotate, int Soft, int Hard) sum = default;
        void Add(Controls c) => sum = (sum.Move + c.Move, sum.Rotate + (c.Rotate ? 1 : 0), sum.Soft + (c.SoftDrop ? 1 : 0), sum.Hard + (c.HardDrop ? 1 : 0));
        bool first = true;
        foreach ((double x, double y) in places)
        {
            var c = new Controls();
            if (first) drag.Press(x, y); else drag.Move(x, y, Dt, 170, 10, ref c);
            first = false;
            Add(c);
        }
        var last = new Controls();
        drag.Release(10, ref last);
        Add(last);
        return sum;
    }

    static IEnumerable<(double, double)> Arc(double radius, double from, double to, int frames)
    {
        for (int i = 0; i <= frames; i++)
        {
            double a = (from + (to - from) * i / frames) * Math.PI / 180;
            yield return (radius * Math.Sin(a), -radius * Math.Cos(a)); // 0 is at the top, clockwise
        }
    }

    static IEnumerable<(double, double)> Ray(double angle, double from, double to, int frames)
    {
        double a = angle * Math.PI / 180;
        for (int i = 0; i <= frames; i++)
        {
            double r = from + (to - from) * i / frames;
            yield return (r * Math.Sin(a), -r * Math.Cos(a));
        }
    }

    [Theory]
    [InlineData(0, 90), InlineData(90, 0), InlineData(180, 270), InlineData(270, 180), InlineData(300, 420), InlineData(420, 300)]
    public void DraggingTurnsThePieceAsFarAsTheFinger(double from, double to)
    {
        foreach (double radius in new[] { 80.0, 150, 220 })
            foreach (int frames in new[] { 12, 40, 120 })
            {
                var f = Finger(Arc(radius, from, to, frames));
                double want = (to - from) / 360 * Size.Slots;
                Assert.InRange(f.Move - want, -2.01, 2.01); // the first bit decides what kind of stroke it is
                Assert.Equal((0, 0, 0), (f.Rotate, f.Soft, f.Hard));
            }
    }

    [Fact]
    public void FasterFingersTurnThePieceFurther()
    {
        var drag = new RingDrag(Size.Slots);
        foreach (RingDrag.Response response in new[] { RingDrag.Default, RingDrag.Exact })
        {
            drag.Curve = response;
            Assert.Equal(response.Slow, drag.Gain(0), 6);
            Assert.Equal(response.Slow, drag.Gain(RingDrag.SlowSpeed), 6);
            Assert.Equal(response.Fast, drag.Gain(RingDrag.FastSpeed), 6);
            Assert.Equal(response.Fast, drag.Gain(1000), 6);
            for (double v = 0; v < 100; v += 1) Assert.True(drag.Gain(v + 1) >= drag.Gain(v));
        }
        // The same 90 degree stroke: slowly (2 s) and quickly (0.15 s).
        foreach (RingDrag.Response r in new[] { RingDrag.Default })
        {
            int slow = Finger(Arc(150, 0, 90, 120), r).Move, quick = Finger(Arc(150, 0, 90, 9), r).Move;
            double finger = 90 / 360.0 * Size.Slots;
            Assert.InRange(slow, r.Slow * finger - 3, r.Slow * finger + 3);
            Assert.True(quick > slow + 3, $"response {r.Name}: quick {quick}, slow {slow}");
        }
    }

    // Keys point to a place on the screen; from anywhere on the ring the piece gets there the short way.
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    [InlineData(0.75)]
    public void PointedKeysTakeThePieceToThatSideOfTheScreen(double start)
    {
        foreach (var (x, y) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1) })
        {
            var w = new World(1, Size);
            MoveTo(w, start);
            var pointing = new Pointing();
            double target = Math.Atan2(y, x); // screen angle, clockwise from 3 o'clock
            for (int frame = 0; frame < 180; frame++)
            {
                double piece = (w.Slot + w.Current.Width / 2.0) / Size.Slots * 2 * Math.PI - Math.PI / 2;
                double turn = Math.IEEERemainder(target - piece, 2 * Math.PI);
                w.Update(0, new Controls { Move = pointing.Update(Dt, turn / (2 * Math.PI) * Size.Slots, frame == 0) });
            }
            double end = (w.Slot + w.Current.Width / 2.0) / Size.Slots * 2 * Math.PI - Math.PI / 2;
            Assert.InRange(Math.Abs(Math.IEEERemainder(target - end, 2 * Math.PI)), 0, 2 * Math.PI / Size.Slots);
        }
    }

    [Fact]
    public void PointingGoesToThePlaceTheShortWayAndStops()
    {
        foreach (int distance in new[] { 1, 5, -7, 20 })
        {
            var pointing = new Pointing();
            int moved = 0;
            bool fresh = true;
            for (int frame = 0; frame < 120; frame++)
            {
                moved += pointing.Update(Dt, distance - moved, fresh);
                fresh = false;
                if (frame == 0) Assert.Equal(Math.Sign(distance), moved); // the first step comes at once
            }
            Assert.Equal(distance, moved); // there, and no further
        }
        var p = new Pointing();
        Assert.Equal(0, p.Update(Dt, 0.3, true));   // already there
        Assert.Equal(0, p.Update(Dt, null, false)); // nothing points
        Assert.Equal(-1, p.Update(Dt, -3, false));  // pointing again steps at once
    }

    [Fact]
    public void DraggingThereAndBackComesBack()
    {
        var there = new List<(double, double)>(Arc(150, 10, 130, 40));
        there.AddRange(Arc(150, 130, 10, 40));
        Assert.InRange(Finger(there).Move, -1, 1);
    }

    [Fact]
    public void TapRotatesAndALongTouchDoesNothing()
    {
        Assert.Equal((0, 1, 0, 0), Finger(new[] { (100.0, 50.0), (103, 52), (104, 51) }));
        Assert.Equal((0, 0, 0, 0), Finger(System.Linq.Enumerable.Repeat((100.0, 50.0), 60)));
    }

    [Theory]
    [InlineData(0), InlineData(90), InlineData(200), InlineData(315)]
    public void FlickDropsAndPullFallsFaster(double angle)
    {
        Assert.Equal((0, 0, 0, 1), Finger(Ray(angle, 90, 150, 7)));
        Assert.Equal((0, 0, 0, 0), Finger(Ray(angle, 90, 108, 7)));   // too short
        Assert.Equal((0, 0, 0, 0), Finger(Ray(angle, 150, 90, 7)) with { Move = 0 }); // inward
        var pull = Finger(Ray(angle, 90, 150, 60));
        Assert.True(pull.Soft > 20);
        Assert.Equal((0, 0, 0), (pull.Move, pull.Rotate, pull.Hard));
    }

    [Fact]
    public void ACanceledFingerDoesNothing()
    {
        var drag = new RingDrag(Size.Slots);
        var c = new Controls();
        drag.Press(100, 0);
        drag.Cancel();
        drag.Move(0, 100, Dt, 170, 10, ref c);
        drag.Release(10, ref c);
        Assert.Equal(new Controls(), c);
    }

    // The same checks as the world top 10 server (server/src/rules.js): real games must pass them.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void RealGamesPassTheServerChecks(int seed)
    {
        var w = new World(seed, Tuning.Board);
        var demo = new DemoPlayer();
        int pausedPieces = -1;
        for (int i = 0; i < 60 * 600 && w.Phase != Phase.GameOver; i++)
        {
            w.Update(Dt, demo.Update(Dt, w));
            if (i == 60 * 10) pausedPieces = w.Pieces;
        }
        Assert.True(w.Pieces > pausedPieces && pausedPieces > 0);
        double seconds = w.Seconds;
        w.Update(Dt, default); // a finished game stops its clock
        Assert.Equal(seconds, w.Seconds);

        int bonus = w.Score - Tuning.PieceScore * w.Pieces, max = 0;
        for (int i = 0; i < w.RingsCleared; i++) max += Tuning.RingScore[4] / 4 * (1 + i / Tuning.RingsPerLevel);
        _output.WriteLine($"[server] seed {seed}: score {w.Score}, rings {w.RingsCleared}, pieces {w.Pieces}, {w.Seconds:F0} s");
        Assert.True(w.RingsCleared > 0);
        Assert.True(w.Pieces * 4 >= w.RingsCleared * Tuning.Board.Slots);
        Assert.True(w.Pieces <= 12 * w.Seconds + 2);
        Assert.Equal(0, bonus % Tuning.RingScore[1]);
        Assert.InRange(bonus, Tuning.RingScore[1] * w.RingsCleared, max);
    }
}
