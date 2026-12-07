using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Cyclis.Core
{
    /// <summary>The ten best games, best first. Stored as text, one line for each game: score rings date.</summary>
    public sealed class TopScores
    {
        public const int Count = 10;

        public readonly struct Entry
        {
            public readonly int Score, Rings;
            public readonly DateTime Date;
            public Entry(int score, int rings, DateTime date) { Score = score; Rings = rings; Date = date.Date; }
        }

        readonly List<Entry> _entries = new List<Entry>();

        public IReadOnlyList<Entry> Entries => _entries;
        public int Best => _entries.Count > 0 ? _entries[0].Score : 0;

        /// <summary>Adds a game. Returns its place (1 is the best), or 0 if it is not a top score.</summary>
        public int Add(int score, int rings, DateTime date)
        {
            if (score <= 0) return 0;
            int at = 0;
            while (at < _entries.Count && _entries[at].Score >= score) at++; // the older of two equal games stays above
            if (at >= Count) return 0;
            _entries.Insert(at, new Entry(score, rings, date));
            if (_entries.Count > Count) _entries.RemoveAt(Count);
            return at + 1;
        }

        public string ToText() => string.Join("\n", _entries.Select(e => FormattableString.Invariant($"{e.Score} {e.Rings} {e.Date:yyyy-MM-dd}")));

        /// <summary>Reads stored text. Damaged lines are left out, so a bad file never stops the game.</summary>
        public static TopScores Parse(string text)
        {
            var scores = new TopScores();
            foreach (string line in (text ?? "").Split('\n'))
            {
                string[] part = line.Trim().Split(' ');
                if (part.Length == 3
                    && int.TryParse(part[0], NumberStyles.None, CultureInfo.InvariantCulture, out int score)
                    && int.TryParse(part[1], NumberStyles.None, CultureInfo.InvariantCulture, out int rings)
                    && DateTime.TryParseExact(part[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime date))
                    scores.Add(score, rings, date);
            }
            return scores;
        }
    }
}
