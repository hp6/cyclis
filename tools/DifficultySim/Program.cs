// A player with human limits plays the real rules at fixed fall speeds.
// It decides as well as the demo player, but reacts, presses keys and stops a held key like a person.
// Usage: DifficultySim [games] [pieces]
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Cyclis.Core;

sealed class Human
{
    public string Name;
    public double React;                // from seeing the piece to the first key
    public double ReactSd = 0.040;      // from press to press within one person (Woods et al. 2015)
    public double Tap = 0.125;          // between two presses of one key
    public double HoldSd = 0.025;       // error when a held key is released
    public double Margin = 0.08;       // plans must also work when started this much later
    public double See = 0.196;          // to notice a wrong position and start to correct it
    public Human With(Action<Human> change) { var h = (Human)MemberwiseClone(); change(h); return h; }
}

sealed class Player
{
    const double Dt = 1 / 60.0;
    readonly Human _h;
    readonly Random _random;
    public double Seconds; // game time played
    public int Missed; // pieces that did not land where planned

    public Player(Human h, int seed) { _h = h; _random = new Random(seed); }

    double Noise(double sd)
    {
        double u = 1 - _random.NextDouble(), v = _random.NextDouble();
        return sd * Math.Sqrt(-2 * Math.Log(u)) * Math.Cos(2 * Math.PI * v);
    }

    static int Short(Board b, int d) { int n = b.Size.Slots; d = b.Wrap(d); return d > n / 2 ? d - n : d; }

    // The slot after `turns` rotations without any move.
    static int TurnedSlot(Piece p, int slot, int turns)
    {
        for (int i = 0; i < turns; i++) { Piece q = p.Rotated(); slot += (p.Width - q.Width) / 2; p = q; }
        return slot;
    }

    // When each move key counts. slots > 0. A long way is held, a short way is tapped.
    List<double> MoveTimes(int slots, double start)
    {
        var t = new List<double>();
        double held = Tuning.MoveDelay + Tuning.MoveRepeat * (slots - 1), tapped = _h.Tap * (slots - 1);
        for (int i = 0; i < slots; i++)
            t.Add(start + (tapped <= held + 0.1 ? i * _h.Tap : i == 0 ? 0 : Tuning.MoveDelay + Tuning.MoveRepeat * (i - 1)));
        return t;
    }

    bool Held(int slots) => _h.Tap * (slots - 1) > Tuning.MoveDelay + Tuning.MoveRepeat * (slots - 1) + 0.1;

    // Would the plan work without mistakes? The same rules as World, on a fixed board.
    bool Reaches(World w, int turns, int target, double speed, double late)
    {
        double react = _h.React + late;
        Board b = w.Board; Piece p = w.Current; int slot = w.Slot, ring = w.Ring;
        int d = Short(b, target - TurnedSlot(p, slot, turns)), dir = Math.Sign(d);
        List<double> moves = MoveTimes(Math.Abs(d), react);
        double end = Math.Max(moves.Count > 0 ? moves[^1] : react, react + (turns - 1) * _h.Tap) + (Held(Math.Abs(d)) ? 0.12 : 0.03);
        double fall = 0, lck = 0; int resets = 0, mi = 0, ti = 0;
        for (double t = 0; t < end; t += Dt)
        {
            bool Try(Piece q, int s)
            {
                if (b.Collides(q, s, ring)) return false;
                p = q; slot = b.Wrap(s);
                if (resets < Tuning.MaxLockResets) { if (lck > 0) resets++; lck = 0; }
                return true;
            }
            while (mi < moves.Count && moves[mi] <= t) { if (!Try(p, slot + dir)) return false; mi++; }
            while (ti < turns && react + ti * _h.Tap <= t) { Piece q = p.Rotated(); if (!Try(q, slot + (p.Width - q.Width) / 2)) return false; ti++; }
            fall += Dt * speed;
            while (fall >= 1 && !b.Collides(p, slot, ring - 1)) { fall--; ring--; lck = 0; }
            if (b.Collides(p, slot, ring - 1)) { fall = 0; lck += Dt; if (lck >= Tuning.LockDelay) return false; }
        }
        // It must still come to the same place as from the hub.
        return b.Wrap(slot) == b.Wrap(target) && b.LandingRing(p, slot, ring) == b.LandingRing(p, slot, b.Size.Rings);
    }

    public void Play(World w, double speed)
    {
        // Decide: the best place that the hands can reach in time.
        Board b = w.Board; int slots = b.Size.Slots;
        var options = new List<(double cost, int turns, int slot)>();
        Piece p = w.Current;
        for (int r = 0; r < 4; r++, p = p.Rotated())
            for (int s = 0; s < slots; s++)
            {
                int way = Math.Abs(Short(b, s - TurnedSlot(w.Current, w.Slot, r)));
                options.Add((DemoPlayer.Cost(b, p, s) + 0.004 * way + 0.01 * r, r, s)); // of equal places the near one
            }
        options.Sort();
        int turns = 0, target = w.Slot;
        foreach (var o in options.Take(80))
            if (o.cost < 1e5 && Reaches(w, o.turns, o.slot, speed, 0) && Reaches(w, o.turns, o.slot, speed, _h.Margin)) { turns = o.turns; target = o.slot; break; }

        // Do it.
        Piece goal = w.Current;
        for (int i = 0; i < turns; i++) goal = goal.Rotated();
        int landed = 0;
        Action<int> count = _ => landed++;
        w.PieceLanded += count;
        double t = 0, start = Math.Max(0.1, _h.React + Noise(_h.ReactSd)), nextTurn = start, look = 0;
        int d = Short(b, target - TurnedSlot(w.Current, w.Slot, turns)), dir = Math.Sign(d), done = 0, turned = 0;
        int want = Math.Abs(d);
        if (Held(want)) want = Math.Max(1, want + (int)Math.Round(Noise(_h.HoldSd) / Tuning.MoveRepeat));
        List<double> moves = MoveTimes(want, start);
        bool correcting = false;
        while (landed == 0 && w.Phase == Phase.Falling && t < 30)
        {
            var c = new Controls();
            if (turned < turns && t >= nextTurn) { c.Rotate = true; turned++; nextTurn = t + _h.Tap; }
            if (done < moves.Count && t >= moves[done]) { c.Move = dir; done++; look = t + (correcting ? 0.03 : Held(want) ? _h.See : 0.03); }
            bool finished = done >= moves.Count && turned >= turns && t >= look;
            if (finished && !c.Rotate && c.Move == 0)
            {
                int off = Short(b, target - w.Slot);
                if (off == 0) c.HardDrop = true;
                else if (t > 20) c.HardDrop = true;
                else
                {
                    dir = Math.Sign(off); want = Math.Abs(off); done = 0; correcting = true;
                    moves = Enumerable.Range(0, want).Select(i => t + i * _h.Tap).ToList();
                    if (look > t + 1) c.HardDrop = true;
                    look = t + want * _h.Tap + 0.03;
                    // Blocked for long: let it lie.
                    if (t > 6) c.HardDrop = true;
                }
            }
            int slotBefore = w.Slot;
            if (c.HardDrop && Short(b, target - w.Slot) != 0) Missed++;
            w.Update(Dt, c);
            if (landed > 0 && !c.HardDrop && Short(b, target - slotBefore) != 0) Missed++;
            t += Dt;
        }
        w.PieceLanded -= count;
        Seconds += t;
        while (w.Phase == Phase.Clearing) { w.Update(Dt, default); Seconds += Dt; }
    }
}

static class Program
{
    static (double survive, double rings, double missed, double seconds) Measure(Human h, double speed, int games, int pieces)
    {
        var results = new (bool ok, double rings, double missed, int played)[games];
        Parallel.For(0, games, g =>
        {
            var w = new World(g, Tuning.Board) { FixedFallSpeed = speed };
            var player = new Player(h, 1000 + g);
            int n = 0;
            for (; n < pieces && w.Phase != Phase.GameOver; n++) player.Play(w, speed);
            results[g] = (w.Phase != Phase.GameOver, w.RingsCleared * 12.0 / n, player.Missed / (double)n, n);
        });
        return (results.Average(r => r.ok ? 1 : 0), results.Average(r => r.rings), results.Average(r => r.missed), results.Average(r => r.played));
    }

    static void Main(string[] args)
    {
        int games = args.Length > 0 ? int.Parse(args[0]) : 32, pieces = args.Length > 1 ? int.Parse(args[1]) : 300;
        var top = new Human { Name = "top10", React = 0.196 };
        var people = new List<Human>
        {
            top,
            top.With(h => { h.Name = "top10 late decision"; h.React = 0.397; }),
            top.With(h => { h.Name = "average"; h.React = 0.231; h.See = 0.231; h.Tap = 0.16; h.HoldSd = 0.035; }),
            top.With(h => { h.Name = "average late decision"; h.React = 0.550; h.See = 0.231; h.Tap = 0.16; h.HoldSd = 0.035; }),
            top.With(h => { h.Name = "top10 tap 6/s"; h.Tap = 1 / 6.0; }),
            top.With(h => { h.Name = "top10 tap 10/s"; h.Tap = 0.1; }),
        };
        if (args.Length > 2 && args[2] == "times") { Times(people, games); return; }
        if (args.Length > 2 && args[2] == "curves") { Curves(people, games, pieces); return; }
        double[] speeds = { 2, 4, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 20, 22, 25, 28, 32, 40, 60 };
        Console.WriteLine("player,speed,survive,efficiency,missed,pieces");
        foreach (Human h in people)
            foreach (double v in speeds)
            {
                var m = Measure(h, v, games, pieces);
                Console.WriteLine(FormattableString.Invariant($"{h.Name},{v},{m.survive:F2},{m.rings:F2},{m.missed:F3},{m.seconds:F0}"));
            }
    }

    // Whole games on rising speeds: how far does each kind of player come?
    static void Curves(List<Human> people, int games, int pieces)
    {
        const double V0 = Tuning.FallSpeed, Limit = Tuning.FallSpeedLimit;
        Func<double, double> Toward(double tau) => n => Limit * Math.Pow(V0 / Limit, Math.Exp(-n / tau));
        var curves = new (string, Func<double, double>)[]
        {
            ("game", n => World.SpeedAfter((int)n)), ("before", n => Math.Min(11, V0 + Math.Floor(n / 4) * 0.55)),
            ("tau 12", Toward(12)), ("tau 16", Toward(16)), ("tau 20", Toward(20)), ("tau 28", Toward(28)),
        };
        Console.WriteLine("curve,player,p10 rings,median rings,p90 rings,median pieces,median speed at end,still playing");
        foreach (var (name, speed) in curves)
            foreach (Human h in people.Take(4))
            {
                var r = new (int rings, int n, double v, bool alive)[games];
                Parallel.For(0, games, g =>
                {
                    var w = new World(g, Tuning.Board);
                    var player = new Player(h, 1000 + g);
                    int n = 0; double v = V0;
                    for (; n < pieces && w.Phase != Phase.GameOver; n++) { v = speed(w.RingsCleared); w.FixedFallSpeed = v; player.Play(w, v); }
                    r[g] = (w.RingsCleared, n, v, w.Phase != Phase.GameOver);
                });
                int[] rings = r.Select(x => x.rings).OrderBy(x => x).ToArray();
                Console.WriteLine(FormattableString.Invariant($"{name},{h.Name},{rings[games / 10]},{rings[games / 2]},{rings[games * 9 / 10]},{r.Select(x => x.n).OrderBy(x => x).ElementAt(games / 2)},{r.Select(x => x.v).OrderBy(x => x).ElementAt(games / 2):F1},{r.Average(x => x.alive ? 1 : 0):P0}"));
            }
    }

    // How long until a share of the limit? Thinking time is added to each piece, but never beyond its fall.
    static void Times(List<Human> people, int games)
    {
        const double V0 = Tuning.FallSpeed, Limit = Tuning.FallSpeedLimit;
        Console.WriteLine("player,tau,thinking s,share,rings,reached,median pieces,median minutes");
        foreach (double tau in new[] { 12.0, 16, 20 })
            foreach (int who in new[] { 0, 2 })
                foreach (double think in new[] { 0, 0.8, 1.6 })
                    foreach (double share in new[] { 0.5, 0.9, 0.95 })
                    {
                        Human h = people[who];
                        int goal = (int)Math.Ceiling(-tau * Math.Log(Math.Log(share) / Math.Log(V0 / Limit)));
                        var r = new (bool ok, int n, double sec)[games];
                        Parallel.For(0, games, g =>
                        {
                            var w = new World(g, Tuning.Board); var player = new Player(h, 1000 + g); int n = 0; double extra = 0;
                            while (w.RingsCleared < goal && w.Phase != Phase.GameOver && n < 4000)
                            {
                                double v = Limit * Math.Pow(V0 / Limit, Math.Exp(-w.RingsCleared / tau)), before = player.Seconds;
                                w.FixedFallSpeed = v; player.Play(w, v); n++;
                                double used = player.Seconds - before, fall = 9 / v + Tuning.LockDelay;
                                extra += Math.Max(0, Math.Min(think, fall - used));
                            }
                            r[g] = (w.RingsCleared >= goal, n, player.Seconds + extra);
                        });
                        var ok = r.Where(x => x.ok).ToArray();
                        if (ok.Length == 0) { Console.WriteLine(FormattableString.Invariant($"{h.Name},{tau},{think},{share},{goal},0%,-,-")); continue; }
                        Console.WriteLine(FormattableString.Invariant($"{h.Name},{tau},{think},{share},{goal},{ok.Length * 100 / games}%,{ok.Select(x => x.n).OrderBy(x => x).ElementAt(ok.Length / 2)},{ok.Select(x => x.sec).OrderBy(x => x).ElementAt(ok.Length / 2) / 60:F1}"));
                    }
    }
}
