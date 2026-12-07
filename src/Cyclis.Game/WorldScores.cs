using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Cyclis.Core;

namespace Cyclis.Game
{
    /// <summary>
    /// The world top 10, kept by the score server in server/. Requests run in the background;
    /// the game reads the latest state each frame. One client serves desktop and web (the browser's fetch).
    /// </summary>
    public sealed class WorldScores
    {
        /// <summary>The deployed server (server/README.md). Null: no world list, the game only keeps its own scores.</summary>
        public const string Address = "https://scores.cyclis.workers.dev";

        public const int Count = 10;

        public enum State { Loading, Ready, Failed }

        public readonly struct Entry
        {
            public readonly string Name, Date;
            public readonly int Score, Rings;
            public Entry(string name, int score, int rings, string date) { Name = name; Score = score; Rings = rings; Date = date; }
        }

        public enum Sent { None, Sending, Done }

        // Everything the game reads, replaced whole when a request ends: safe to read from the game loop on desktop.
        sealed class Now
        {
            public State State = State.Loading;
            public IReadOnlyList<Entry> Scores = Array.Empty<Entry>();
            public Sent Sent;
            public int Place;
            public string Error;
            public Now With(Action<Now> change)
            {
                var copy = (Now)MemberwiseClone();
                change(copy);
                return copy;
            }
        }

        static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        readonly string _url;
        volatile Now _now = new Now();
        bool _loading;

        public WorldScores(string address) => _url = string.IsNullOrEmpty(address) ? null : address.TrimEnd('/') + "/v1/scores";

        public bool Enabled => _url != null;
        public State Status => _now.State;
        public IReadOnlyList<Entry> Scores => _now.Scores;
        public Sent SendState => _now.Sent;
        /// <summary>Once sent: 1 to 10 the place of the game, 0 not on the list, -1 not sent (then Error says why).</summary>
        public int Place => _now.Place;
        public string Error => _now.Error;

        /// <summary>The game would make the list as it is now. An equal score stays below the older one.</summary>
        public bool Qualifies(int score)
        {
            Now now = _now;
            return Enabled && now.State == State.Ready && score > 0
                && (now.Scores.Count < Count || score > now.Scores[Count - 1].Score);
        }

        public async void Refresh()
        {
            if (!Enabled || _loading) return;
            _loading = true;
            try
            {
                string json = await Http.GetStringAsync(_url);
                IReadOnlyList<Entry> scores = Read(json, out _);
                _now = _now.With(n => { n.State = State.Ready; n.Scores = scores; });
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                Console.Error.WriteLine("World scores: " + e.Message);
                if (_now.State != State.Ready) _now = _now.With(n => n.State = State.Failed);
            }
            finally { _loading = false; }
        }

        /// <param name="name">Three of A to Z and 0 to 9.</param>
        public async void Send(string name, World game)
        {
            if (!Enabled) return;
            string body = string.Format(CultureInfo.InvariantCulture,
                "{{\"board\":\"{0}\",\"name\":\"{1}\",\"score\":{2},\"rings\":{3},\"pieces\":{4},\"seconds\":{5:0.###}}}",
                Tuning.ScoreBoard, name, game.Score, game.RingsCleared, game.Pieces, game.Seconds);
            _now = _now.With(n => { n.Sent = Sent.Sending; n.Place = 0; n.Error = null; });
            try
            {
                using var content = new StringContent(body, Encoding.UTF8, "application/json");
                using HttpResponseMessage response = await Http.PostAsync(_url, content);
                string json = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                {
                    string error = response.StatusCode == System.Net.HttpStatusCode.Conflict ? "UPDATE THE GAME"
                        : (int)response.StatusCode == 429 ? "TRY AGAIN LATER" : "NOT ACCEPTED";
                    Console.Error.WriteLine("World scores: " + (int)response.StatusCode + " " + json);
                    _now = _now.With(n => { n.Sent = Sent.Done; n.Place = -1; n.Error = error; });
                    return;
                }
                IReadOnlyList<Entry> scores = Read(json, out int place);
                _now = _now.With(n => { n.State = State.Ready; n.Scores = scores; n.Sent = Sent.Done; n.Place = place; });
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
            {
                Console.Error.WriteLine("World scores: " + e.Message);
                _now = _now.With(n => { n.Sent = Sent.Done; n.Place = -1; n.Error = "NO CONNECTION"; });
            }
        }

        /// <summary>Forgets the last sent game, so the next game over starts clean.</summary>
        public void ClearSent() => _now = _now.With(n => { n.Sent = Sent.None; n.Place = 0; n.Error = null; });

        // { "board": "1", "place": 3, "scores": [{ "name", "score", "rings", "date" }] }
        static IReadOnlyList<Entry> Read(string json, out int place)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            place = root.TryGetProperty("place", out JsonElement p) ? p.GetInt32() : 0;
            var list = new List<Entry>();
            foreach (JsonElement e in root.GetProperty("scores").EnumerateArray())
            {
                if (list.Count == Count) break;
                list.Add(new Entry(e.GetProperty("name").GetString(), e.GetProperty("score").GetInt32(),
                    e.GetProperty("rings").GetInt32(), e.GetProperty("date").GetString()));
            }
            return list;
        }
    }
}
