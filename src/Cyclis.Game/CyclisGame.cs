using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Cyclis.Core;

namespace Cyclis.Game
{
    /// <summary>Shared source: compiled against MonoGame (desktop) and KNI (web).</summary>
    public class CyclisGame : Microsoft.Xna.Framework.Game
    {
        static readonly Color Background = new Color(14, 18, 32);
        static readonly Color Empty = new Color(26, 33, 54);
        static readonly Color TextColor = new Color(223, 230, 245);
        static readonly Color[] PieceColors =
        {
            new Color(77, 208, 225), new Color(255, 213, 79), new Color(186, 104, 200), new Color(129, 199, 132),
            new Color(229, 95, 95), new Color(255, 152, 67), new Color(92, 133, 240),
        };

        readonly GameInput _input;
        ShapeBatch _shapes;
        RingLandscape _landscape;
        readonly TitleSky _sky = new TitleSky();
        GameSounds _sounds;
        MusicLevels _levels;
        readonly RingGlow _glow = new RingGlow(Tuning.Board);
        // What to do, and the key or gesture that does it.
        ControlMode _controls = ControlMode.Classic;
        static readonly string[] ControlNames = { "CLASSIC", "POINT" };
        static readonly (string Name, string How)[] KeyHelp =
            { ("MOVE", "A D"), ("ROTATE", "W"), ("FASTER", "S"), ("DROP", "SPACE"), ("PAUSE", "P"), ("SOUND", "M"), ("SCORES", "T") };
        static readonly (string Name, string How)[] PointHelp =
            { ("MOVE", "POINT: W A S D"), ("MOUSE", "AIMS"), ("ROTATE", "SPACE, CLICK"), ("FASTER", "Z"), ("DROP", "SHIFT, RIGHT CLICK"), ("PAUSE", "P"), ("SOUND", "M"), ("SCORES", "T") };
        static readonly (string Name, string How)[] TouchHelp =
            { ("MOVE", "DRAG AROUND"), ("ROTATE", "TAP"), ("DROP", "FLICK OUT"), ("FASTER", "PULL OUT") };
        bool _title = true;
        DemoPlayer _demo = new DemoPlayer(); // plays on the title screen
        bool _paused;
        bool _muted = true;    // the game opens silent
        bool _inviteSound = true; // the sound button glows until it is used, or for a while
        const float InviteTime = 20, InviteFade = 3; // seconds after the page opens
        float _time;
        readonly IMusic _music;
        readonly IScoreStore _store;
        readonly IScreen _screen;
        readonly TopScores _scores;
        readonly WorldScores _world;
        bool _showScores;
        bool _showWorld; // the scores screen shows the world list
        bool _waitWorld; // a game was sent: show the world list when the answer comes
        bool _naming;    // typing a name for the world list
        readonly char[] _name = "AAA".ToCharArray();
        int _cursor;
        double _namingDelay;
        int _selected; // in the pause menu
        int _place; // of the last game in the top scores, 0 if none
        double _restartDelay;

        protected World World { get; private set; }

        /// <param name="scoreServer">The world top 10 server; null for none.</param>
        public CyclisGame(IMusic music = null, IScoreStore store = null, IScreen screen = null, string scoreServer = WorldScores.Address)
        {
            _screen = screen;
            _input = new GameInput(screen?.Touch ?? false);
            _music = music;
            _store = store;
            _scores = TopScores.Parse(store?.Load("scores"));
            string name = store?.Load("name");
            if (name != null && name.Length == 3 && name.All(c => Letters.IndexOf(c) >= 0)) name.CopyTo(0, _name, 0, 3);
            if (int.TryParse(store?.Load("controls"), out int controls) && controls >= 0 && controls < ControlNames.Length) _controls = (ControlMode)controls;
            _world = new WorldScores(scoreServer);
            _world.Refresh();
            new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = 900,
                PreferredBackBufferHeight = 700,
            };
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
            World = NewWorld();
        }

        static World NewWorld() => new World(Environment.TickCount, Tuning.Board);

        // Only a real game makes sounds; the demo on the title screen is silent.
        void StartGame()
        {
            _place = 0;
            _paused = false;
            World = NewWorld();
            _world.ClearSent();
            _world.Refresh(); // to know at the end whether the game makes the world list
            World.PieceLanded += _sounds.Brick;
            World.RingsFilled += _sounds.Clear;
        }

        void EndGame()
        {
            _place = _scores.Add(World.Score, World.RingsCleared, DateTime.Now);
            if (_place > 0) _store?.Save("scores", _scores.ToText());
        }

        const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789"; // for names, in the order the arrows go

        void OpenScores()
        {
            _showScores = true;
            _world.Refresh();
        }

        void UpdateNaming(double dt, Action pressed, int index)
        {
            _namingDelay += dt;
            if (_namingDelay < 0.6) return; // keys still held from the game
            void Turn(int i, int by) => _name[i] = Letters[(Letters.IndexOf(_name[i]) + by + Letters.Length) % Letters.Length];
            if (_input.Typed != '\0')
            {
                _name[_cursor] = _input.Typed;
                _cursor = Math.Min(2, _cursor + 1);
            }
            if (_input.Erase || _input.ArrowLeft) _cursor = Math.Max(0, _cursor - 1);
            if (_input.ArrowRight) _cursor = Math.Min(2, _cursor + 1);
            if (_input.ArrowUp) Turn(_cursor, 1);
            if (_input.ArrowDown) Turn(_cursor, -1);
            if (pressed == Action.LetterUp || pressed == Action.LetterDown)
            {
                _cursor = index;
                Turn(index, pressed == Action.LetterUp ? 1 : -1);
            }
            if (_input.Enter || pressed == Action.Send)
            {
                _naming = false;
                string name = new string(_name);
                _store?.Save("name", name);
                _world.Send(name, World);
                _waitWorld = true;
            }
            else if (_input.Close || pressed == Action.Skip) _naming = false;
        }

        void ShowTitle()
        {
            _title = true;
            _paused = false;
            World = NewWorld();
            _demo = new DemoPlayer();
        }

        void UpdateDemo(double dt)
        {
            if (World.Phase == Phase.GameOver)
            {
                World = NewWorld();
                _demo = new DemoPlayer();
            }
            World.Update(dt, _demo.Update(dt, World));
        }

        void UpdatePauseMenu(Action pressed, int count)
        {
            if (_input.Up) _selected = (_selected + count - 1) % count;
            if (_input.Down) _selected = (_selected + 1) % count;
            if (_input.Pause || _input.Close || pressed == Action.Resume) _paused = false;
            else if (pressed == Action.Restart)
            {
                EndGame(); // the score so far still counts
                StartGame();
            }
            else if (pressed == Action.Title)
            {
                EndGame();
                ShowTitle();
            }
            else if (pressed == Action.Controls)
            {
                _controls = (ControlMode)(((int)_controls + 1) % ControlNames.Length);
                _store?.Save("controls", ((int)_controls).ToString());
            }
        }

        enum Action { None, Sound, Scores, Pause, Resume, Restart, Title, Controls, Mine, WorldList, LetterUp, LetterDown, Send, Skip }

        readonly struct Button
        {
            public readonly Action Action;
            public readonly Rectangle Place;
            public readonly string Text;  // empty for the arrows of the name entry
            public readonly int Index;    // which letter an arrow turns
            public readonly float Size;   // of the text; 0 for the usual size
            public Button(Action action, Rectangle place, string text, int index = 0, float size = 0)
            {
                Action = action; Place = place; Text = text; Index = index; Size = size;
            }
        }

        float Density => _screen?.Density ?? 1;

        // Whole pixels. On small windows large enough to read, but the name and the buttons must fit side by side.
        float Unit(Viewport view)
        {
            double large = Math.Floor(Math.Min(view.Width, view.Height) / 220f), fits = Math.Floor(view.Width / 137f);
            return (float)Math.Max(1, Math.Max(large, Math.Min(Math.Ceiling(2 * Density), fits)));
        }

        /// <summary>The whole height, but not the far ends of a very wide screen. The board size comes from this.</summary>
        static Rectangle FullArea(Viewport view)
        {
            int width = Math.Min(view.Width, (int)(view.Height * 2.1f));
            return new Rectangle((view.Width - width) / 2, 0, width, view.Height);
        }

        /// <summary>
        /// Where text and buttons go. On a tall screen (a phone upright) they move in from the top and bottom edges,
        /// to a band just large enough for them above and below the board and what is drawn around it.
        /// </summary>
        Rectangle Area(Viewport view)
        {
            Rectangle full = FullArea(view);
            if (_radius <= 0) return full;
            float u = _unit, around = _title ? 1.75f : 1 + RingGlow.Reach; // the tallest towers, or the glow
            int buttons = !_title && World.Phase == Phase.GameOver ? 3 : 2;
            float blocks = Math.Max(35, Math.Max(Help.Length * 8, buttons * ButtonHeight(13, u) + (buttons - 1) * 3));
            float half = _radius * around + 4 * u + 4 * u + blocks * u; // board, a gap, the edge margin, the tallest corner block
            int top = (int)Math.Max(0, _center.Y - half), bottom = (int)Math.Min(view.Height, _center.Y + half);
            return new Rectangle(full.X, top, full.Width, bottom - top);
        }

        /// <summary>Height of a button in units, never less than a fingertip on touch screens.</summary>
        int ButtonHeight(int units, float unit) =>
            _input.Touch ? Math.Max(units, (int)Math.Ceiling(44 * Density / unit)) : units;

        /// <summary>The size of one font pixel with which a text of this width and height (in font pixels) fits into the view.</summary>
        static float Fit(Viewport view, float pixel, float width, float height)
        {
            float fits = Math.Min(view.Width / width, view.Height / height);
            if (fits >= pixel) return pixel;
            return fits >= 2 ? (float)Math.Floor(fits) : fits;
        }

        /// <summary>The largest radius around the center that stays clear of a block in a corner of the area.</summary>
        static float Clear(Rectangle area, float width, float height) =>
            new Vector2(Math.Max(0, area.Width / 2f - width), Math.Max(0, area.Height / 2f - height)).Length();

        (string Name, string How)[] Help => _input.Touch ? TouchHelp : _controls == ControlMode.Point ? PointHelp : KeyHelp;

        // Where the second column of the help starts, and how wide the help is.
        float HelpColumn(float u)
        {
            float column = 0;
            foreach (var (name, _) in Help) column = Math.Max(column, ShapeBatch.TextWidth(name, u));
            return column + 4 * u;
        }

        float HelpWidth(float u)
        {
            float how = 0;
            foreach (var (_, text) in Help) how = Math.Max(how, ShapeBatch.TextWidth(text, u));
            return HelpColumn(u) + how;
        }

        float Radius(Viewport view)
        {
            float side = Math.Min(view.Width, view.Height), u = _unit, m = 4 * u;
            Rectangle area = FullArea(view);
            float wide = m + ButtonWidth * u, two = m + (2 * ButtonHeight(13, u) + 3) * u;
            if (_title)
            {
                float clear = Math.Min(Clear(area, m + HelpWidth(u), m + Help.Length * 8 * u), Clear(area, wide, two));
                return Math.Max(side * 0.2f, Math.Min(side * 0.265f, clear / 1.75f)); // 1.75: the tallest towers
            }
            float free = Math.Min(Clear(area, wide, two), Clear(area, m + 36 * u, m + 35 * u));
            return Math.Max(side * 0.3f, Math.Min(side * 0.434f, free / 1.02f));
        }

        const int ButtonWidth = 52; // in units

        /// <summary>The buttons of the current screen. Drawing and pressing use the same places.</summary>
        List<Button> Buttons()
        {
            Viewport view = GraphicsDevice.Viewport;
            int u = (int)Unit(view), edge = 4 * u, gap = 3 * u;
            Rectangle area = Area(view);
            string sound = _muted ? "SOUND OFF" : "SOUND ON";
            var list = new List<Button>();
            // A column with its first button at the top, or its last one at the bottom.
            void Column(int x, int y, int w, int h, params (Action Action, string Text)[] items)
            {
                foreach ((Action action, string text) in items)
                {
                    list.Add(new Button(action, new Rectangle(x, y, w, h), text));
                    y += h + gap;
                }
            }
            const int W = ButtonWidth;
            int H = ButtonHeight(13, u);
            int right = area.Right - edge - W * u;
            int Bottom(int n) => area.Bottom - edge - n * H * u - (n - 1) * gap;

            if (_showScores)
            {
                if (!_world.Enabled) return list;
                ScoresPlace sp = ScoresLayout(view);
                float su = sp.U;
                int tw = (int)((Math.Max(ShapeBatch.TextWidth("MINE", 1), ShapeBatch.TextWidth("WORLD", 1)) + 16) * su);
                int th = (int)(sp.Tabs * su), tgap = (int)(4 * su), tx = (view.Width - 2 * tw - tgap) / 2, ty = (int)(sp.Top + 14 * su);
                list.Add(new Button(Action.Mine, new Rectangle(tx, ty, tw, th), "MINE", size: su));
                list.Add(new Button(Action.WorldList, new Rectangle(tx + tw + tgap, ty, tw, th), "WORLD", size: su));
                return list;
            }
            if (_naming)
            {
                NamingPlace np = NamingLayout(view);
                float nu = np.U;
                for (int i = 0; i < 3; i++)
                {
                    int bx = (int)(np.Left + i * (NameBox + NameGap) * nu), bw = (int)(NameBox * nu), ah = (int)(np.Arrow * nu);
                    list.Add(new Button(Action.LetterUp, new Rectangle(bx, (int)np.Up, bw, ah), "", i));
                    list.Add(new Button(Action.LetterDown, new Rectangle(bx, (int)np.Down, bw, ah), "", i));
                }
                int sw = (int)(NameButton * nu), sh = (int)(np.ButtonHeight * nu), sx = (int)np.Left;
                list.Add(new Button(Action.Send, new Rectangle(sx, (int)np.Buttons, sw, sh), "SEND", size: nu));
                list.Add(new Button(Action.Skip, new Rectangle(sx + (int)((NameBox * 3 + NameGap * 2) * nu) - sw, (int)np.Buttons, sw, sh), "SKIP", size: nu));
                return list;
            }
            if (_paused)
            {
                int w = 84 * u, h = ButtonHeight(17, u) * u, tall = 5 * h + 4 * gap;
                int top = Math.Min((view.Height - tall) / 2 + 12 * u, view.Height - tall - 2 * u);
                Column((view.Width - w) / 2, top, w, h,
                    (Action.Resume, "RESUME"), (Action.Restart, "RESTART"), (Action.Sound, sound), (Action.Title, "BACK TO TITLE"),
                    (Action.Controls, $"KEYS: {ControlNames[(int)_controls]}"));
            }
            else if (_title) Column(right, area.Y + edge, W * u, H * u, (Action.Scores, "TOP SCORES"), (Action.Sound, sound));
            else if (World.Phase == Phase.GameOver)
                Column(right, Bottom(3), W * u, H * u, (Action.Scores, "TOP SCORES"), (Action.Sound, sound), (Action.Title, "TITLE"));
            else Column(right, Bottom(2), W * u, H * u, (Action.Pause, "PAUSE"), (Action.Sound, sound));
            return list;
        }

        void DrawButtons()
        {
            Color gold = new Color(255, 205, 96);
            List<Button> buttons = Buttons();
            for (int i = 0; i < buttons.Count; i++)
            {
                Rectangle b = buttons[i].Place;
                Action action = buttons[i].Action;
                bool selected = _paused && i == _selected || action == Action.Mine && !_showWorld || action == Action.WorldList && _showWorld;
                // Red only when the player turned the sound off: the game opens silent without it.
                Color frame = selected ? new Color(242, 193, 78)
                    : buttons[i].Action == Action.Sound && _muted && !_inviteSound ? new Color(229, 95, 95) : new Color(70, 84, 125);
                Color fill = selected ? new Color(46, 44, 50) : Background, text = TextColor;
                float lift = 0;

                // Until the sound button is used, it breathes in gold and hops twice at each peak; after a while it fades out.
                float invite = MathHelper.Clamp(1 - (_time - InviteTime) / InviteFade, 0, 1);
                if (_inviteSound && invite > 0 && buttons[i].Action == Action.Sound)
                {
                    const float Period = 2.4f, HopStart = 0.32f, Hop = 0.18f; // hop times are shares of the period
                    float q = _time % Period / Period, since = q - HopStart;
                    float breath = invite * (0.5f - 0.5f * (float)Math.Cos(q * MathHelper.TwoPi));
                    float hop = invite * (since > 0 && since < 2 * Hop ? Math.Abs((float)Math.Sin(since / Hop * Math.PI)) * (1 - since / (2 * Hop)) : 0);
                    lift = 2f * _unit * hop; // the peak of a hop is about 0.75: stays inside the gap above
                    if (!selected) frame = Color.Lerp(new Color(70, 84, 125), gold, breath);
                    frame = Color.Lerp(frame, new Color(255, 244, 214), 0.7f * hop);
                    fill = Color.Lerp(fill, new Color(52, 42, 24), breath);
                    text = Color.Lerp(text, new Color(255, 224, 150), breath);

                    // A thin second frame around it.
                    float d = 1.4f * _unit, line = Math.Max(1, _unit / 2), x = b.X - d, y = b.Y - d - lift, w = b.Width + 2 * d, h = b.Height + 2 * d;
                    Color thin = Alpha(gold, 0.55f * breath);
                    _shapes.Rect(x, y, w, line, thin);
                    _shapes.Rect(x, y + h - line, w, line, thin);
                    _shapes.Rect(x, y + line, line, h - 2 * line, thin);
                    _shapes.Rect(x + w - line, y + line, line, h - 2 * line, thin);
                }

                _shapes.Rect(b.X, b.Y - lift, b.Width, b.Height, frame);
                _shapes.Rect(b.X + 2, b.Y + 2 - lift, b.Width - 4, b.Height - 4, fill);
                if (action == Action.LetterUp || action == Action.LetterDown)
                {
                    float half = Math.Min(b.Width, b.Height) * 0.22f, cx = b.X + b.Width / 2f, cy = b.Y + b.Height / 2f, d = action == Action.LetterUp ? -1 : 1;
                    _shapes.Triangle(new Vector2(cx, cy + d * half), new Vector2(cx - 1.3f * half, cy - d * half * 0.7f), new Vector2(cx + 1.3f * half, cy - d * half * 0.7f), text, text, text);
                    continue;
                }
                float size = buttons[i].Size > 0 ? buttons[i].Size : _unit;
                _shapes.Text(buttons[i].Text, b.X + (b.Width - ShapeBatch.TextWidth(buttons[i].Text, size)) / 2, b.Y + (b.Height - ShapeBatch.CapHeight(size)) / 2 - lift, size, text);
            }
        }

        void DrawPauseMenu(Viewport view)
        {
            _shapes.Rect(0, 0, view.Width, view.Height, new Color(8, 10, 20, 200));
            float top = Buttons()[0].Place.Y, big = Math.Min(4 * _unit, top / 7), y = top - Math.Min(32 * _unit, (top + ShapeBatch.CapHeight(big)) / 2);
            _shapes.Text("PAUSED", (view.Width - ShapeBatch.TextWidth("PAUSED", big, look: true)) / 2, y, big, TextColor, look: true);
        }

        // The score table: rank, name (world list only), score, rings, date. Widths at size 1, measured with the font.
        const float ColumnGap = 7;

        static float[] Columns(bool names)
        {
            static float W(string text) => ShapeBatch.TextWidth(text, 1);
            var columns = new List<float> { W("10") };
            if (names) columns.Add(Math.Max(W("NAME"), W("WWW")));
            columns.Add(Math.Max(W("SCORE"), W("0000000")));
            columns.Add(Math.Max(W("RINGS"), W("000")));
            columns.Add(W("0000-00-00"));
            return columns.ToArray();
        }

        static float TableWidth(bool names) => Columns(names).Sum() + ColumnGap * (Columns(names).Length - 1);

        // Where the scores screen goes: its size, its top, and the height of the tabs (both in units of that size).
        readonly struct ScoresPlace
        {
            public readonly float U, Top, Tabs;
            public ScoresPlace(float u, float top, float tabs) { U = u; Top = top; Tabs = tabs; }
        }

        ScoresPlace ScoresLayout(Viewport view)
        {
            float tabs = _world.Enabled ? ButtonHeight(13, _unit) : 0, high = 150 + (tabs > 0 ? tabs + 6 : 0);
            float u = Fit(view, _unit, TableWidth(_world.Enabled) + 8, high + 8);
            return new ScoresPlace(u, (view.Height - high * u) / 2, tabs);
        }

        void DrawScores(Viewport view)
        {
            _shapes.Rect(0, 0, view.Width, view.Height, new Color(8, 10, 20, 215));
            ScoresPlace sp = ScoresLayout(view);
            float u = sp.U, row = 11 * u, y = sp.Top;
            void Centered(string text, float at, float pixel, Color color, bool look = false) =>
                _shapes.Text(text, (view.Width - ShapeBatch.TextWidth(text, pixel, look)) / 2, at, pixel, color, look);
            Color quiet = new Color(130, 145, 185), gold = new Color(242, 193, 78);
            Centered("TOP SCORES", y, 2 * u, gold, look: true); // a title: the Cyrillic look
            y += 18 * u + (sp.Tabs > 0 ? (sp.Tabs + 6) * u : 0);

            bool world = _world.Enabled && _showWorld;
            float[] widths = Columns(world);
            var left = new float[widths.Length];
            left[0] = (view.Width - TableWidth(world) * u) / 2;
            for (int c = 1; c < widths.Length; c++) left[c] = left[c - 1] + (widths[c - 1] + ColumnGap) * u;
            // Numbers line up on the right; names start on the left.
            void Cell(int column, string text, float at, Color color)
            {
                bool name = world && column == 1;
                float x = name ? left[column] : left[column] + widths[column] * u - ShapeBatch.TextWidth(text, u);
                _shapes.Text(text, x, at, u, color);
            }
            string[] heads = world ? new[] { "", "NAME", "SCORE", "RINGS", "DATE" } : new[] { "", "SCORE", "RINGS", "DATE" };
            for (int c = 1; c < heads.Length; c++)
            {
                if (world && c == 1) _shapes.Text(heads[c], left[c], y, u, quiet);
                else Cell(c, heads[c], y, quiet);
            }
            int first = world ? 2 : 1; // the score column
            for (int i = 0; i < TopScores.Count; i++)
            {
                y += row;
                Cell(0, (i + 1).ToString(), y, quiet);
                if (world)
                {
                    IReadOnlyList<WorldScores.Entry> list = _world.Scores;
                    bool mine = _world.SendState == WorldScores.Sent.Done && i + 1 == _world.Place;
                    if (i >= list.Count) { Cell(first, "-", y, quiet); continue; }
                    Color color = mine ? gold : TextColor;
                    Cell(1, list[i].Name, y, color);
                    Cell(2, list[i].Score.ToString(), y, color);
                    Cell(3, list[i].Rings.ToString(), y, color);
                    Cell(4, list[i].Date, y, color);
                }
                else
                {
                    if (i >= _scores.Entries.Count) { Cell(first, "-", y, quiet); continue; }
                    Color color = i + 1 == _place ? gold : TextColor;
                    TopScores.Entry e = _scores.Entries[i];
                    Cell(1, e.Score.ToString(), y, color);
                    Cell(2, e.Rings.ToString(), y, color);
                    Cell(3, e.Date.ToString("yyyy-MM-dd"), y, color);
                }
            }
            if (world && _world.Scores.Count == 0 && _world.Status != WorldScores.State.Ready)
            {
                string note = _world.Status == WorldScores.State.Loading ? "LOADING" : "NO CONNECTION";
                float middle = y - 5.5f * row, w = ShapeBatch.TextWidth(note, 1.5f * u) + 12 * u;
                _shapes.Rect((view.Width - w) / 2, middle - 5 * u, w, 16 * u, new Color(8, 10, 20));
                Centered(note, middle, 1.5f * u, TextColor);
            }
            string hint = _world.Enabled ? (_input.Touch ? "TAP OUTSIDE TO CLOSE" : "ARROWS: TABS   SPACE: CLOSE") : "SPACE OR TAP TO CLOSE";
            Centered(hint, y + 18 * u, u, quiet);
        }

        // The name entry: three letters with arrows above and below, then SEND and SKIP. Sizes in units.
        const float NameBox = 22, NameGap = 6, NameButton = 36;

        readonly struct NamingPlace
        {
            public readonly float U, Top, Left, Arrow, ButtonHeight, Up, Box, Down, Buttons;
            public NamingPlace(float u, float top, float left, float arrow, float button)
            {
                U = u; Top = top; Left = left; Arrow = arrow; ButtonHeight = button;
                Up = top + 28 * u;
                Box = Up + (arrow + 2) * u;
                Down = Box + 30 * u;
                Buttons = Down + (arrow + 10) * u;
            }
        }

        NamingPlace NamingLayout(Viewport view)
        {
            float arrow = ButtonHeight(12, _unit), button = ButtonHeight(13, _unit);
            float high = 28 + arrow + 2 + 30 + arrow + 10 + button + (_input.Touch ? 0 : 14);
            float u = Fit(view, _unit, 3 * NameBox + 2 * NameGap + 12, high + 8);
            return new NamingPlace(u, (view.Height - high * u) / 2, (view.Width - (3 * NameBox + 2 * NameGap) * u) / 2, arrow, button);
        }

        void DrawNaming(Viewport view)
        {
            _shapes.Rect(0, 0, view.Width, view.Height, new Color(8, 10, 20, 215));
            NamingPlace np = NamingLayout(view);
            float u = np.U;
            void Centered(string text, float at, float pixel, Color color, bool look = false) =>
                _shapes.Text(text, (view.Width - ShapeBatch.TextWidth(text, pixel, look)) / 2, at, pixel, color, look);
            Color quiet = new Color(130, 145, 185), gold = new Color(242, 193, 78);
            Centered("WORLD TOP 10", np.Top, 2 * u, gold, look: true); // a title: the Cyrillic look
            Centered("YOUR NAME", np.Top + 14 * u, u, quiet);
            for (int i = 0; i < 3; i++)
            {
                float x = np.Left + i * (NameBox + NameGap) * u, w = NameBox * u, h = 28 * u;
                bool here = i == _cursor && _time % 1f < 0.75f;
                _shapes.Rect(x, np.Box, w, h, here ? gold : new Color(70, 84, 125));
                _shapes.Rect(x + 2, np.Box + 2, w - 4, h - 4, here ? new Color(46, 44, 50) : Background);
                string letter = _name[i].ToString();
                float size = 4 * u;
                _shapes.Text(letter, x + (w - ShapeBatch.TextWidth(letter, size)) / 2, np.Box + (h - ShapeBatch.CapHeight(size)) / 2, size, TextColor);
            }
            if (!_input.Touch) Centered("TYPE A NAME, ENTER TO SEND", np.Buttons + (np.ButtonHeight + 10) * u, u, quiet);
        }

        protected override void LoadContent()
        {
            _shapes = new ShapeBatch(GraphicsDevice);
            _landscape = new RingLandscape(GraphicsDevice);
            _sounds = new GameSounds();
            SoundEffect.MasterVolume = _muted ? 0 : 1;
            _levels = new MusicLevels();
        }

        protected override void Update(GameTime gameTime)
        {
            double dt = Math.Min(gameTime.ElapsedGameTime.TotalSeconds, 0.1); // a hidden browser tab makes long pauses
            if (dt > 0)
            {
                List<Button> buttons = Buttons();
                bool playing = !_title && !_paused && !_showScores && World.Phase != Phase.GameOver;
                _input.Mode = _controls;
                float? piece = playing && World.Phase == Phase.Falling ? SlotAngle(World.Slot + World.Current.Width / 2.0) : null;
                _input.Update(dt, GraphicsDevice.Viewport, Density, buttons.ConvertAll(b => b.Place), playing, _center, _radius, piece);
                Action pressed = _input.Button >= 0 ? buttons[_input.Button].Action : Action.None;
                int index = _input.Button >= 0 ? buttons[_input.Button].Index : 0;
                if (_paused && _input.Confirm) pressed = buttons[_selected].Action;
                bool typing = _naming && !_showScores; // T and M are letters there
                bool scores = _input.Scores && !typing || pressed == Action.Scores;
                if (_input.Mute && !typing || pressed == Action.Sound)
                {
                    _muted = !_muted;
                    _inviteSound = false;
                    SoundEffect.MasterVolume = _muted ? 0 : 1;
                    if (!_muted) _music?.Rewind(); // sound on: the music starts from its beginning
                }

                if (_showScores)
                {
                    if (pressed == Action.Mine) _showWorld = false;
                    else if (pressed == Action.WorldList) _showWorld = true;
                    else if (_world.Enabled && (_input.ArrowLeft || _input.ArrowRight || _input.Typed == 'A' || _input.Typed == 'D'))
                        _showWorld = !_showWorld;
                    else if (scores || _input.Close || _input.Start) _showScores = false;
                    if (_title) UpdateDemo(dt);
                }
                else if (_title)
                {
                    if (scores) OpenScores();
                    else if (_input.Start)
                    {
                        _title = false;
                        StartGame();
                    }
                    else UpdateDemo(dt);
                }
                else if (_naming) UpdateNaming(dt, pressed, index);
                else if (World.Phase == Phase.GameOver)
                {
                    _paused = false;
                    _restartDelay += dt;
                    if (scores) OpenScores();
                    else if (_restartDelay > 0.6 && _input.Start) StartGame();
                    else if (_input.Close || pressed == Action.Title) ShowTitle();
                }
                else
                {
                    _restartDelay = 0; // so a late key press does not skip the game over screen
                    if (_paused) UpdatePauseMenu(pressed, buttons.Count);
                    else if (_input.Pause || _input.Close || pressed == Action.Pause)
                    {
                        _paused = true;
                        _selected = 0;
                    }
                    else
                    {
                        World.Update(dt, _input.Controls);
                        if (World.Phase == Phase.GameOver)
                        {
                            EndGame();
                            if (_world.Qualifies(World.Score))
                            {
                                _naming = true;
                                _namingDelay = 0;
                                _cursor = 0;
                            }
                        }
                    }
                }

                // The answer for a sent game: a place on the world list opens it.
                if (_waitWorld && _world.SendState == WorldScores.Sent.Done)
                {
                    _waitWorld = false;
                    if (_world.Place > 0 && !_title && World.Phase == Phase.GameOver && !_naming)
                    {
                        _showScores = true;
                        _showWorld = true;
                    }
                }

                if (_paused || _muted) _music?.Pause(); else _music?.Play();
                if (_title) _sky.Update((float)dt, _levels, _music?.Position);
                else _glow.Update((float)dt, World.Board, PieceColors, _levels, _music?.Position);
            }
            base.Update(gameTime);
        }

        // Board layout, recomputed each frame so a window resize just works.
        Vector2 _center;
        float _radius, _unit;

        float RingRadius(double ring) => _radius * (float)World.Board.Size.Radius(ring);

        float SlotAngle(double slot) => (float)(slot / World.Board.Size.Slots * Math.PI * 2 - Math.PI / 2);


        void DrawCell(double slot, double ring, Color color)
        {
            // The gap is the same share of the cell in both directions: about 1 pixel, less for tiny cells.
            float width = RingRadius(ring) * MathHelper.TwoPi / World.Board.Size.Slots;
            float gap = Math.Min(1f / width, 0.08f);
            _shapes.Arc(_center, RingRadius(ring + 1 - gap), RingRadius(ring + gap),
                SlotAngle(slot + gap), SlotAngle(slot + 1 - gap), color);
        }

        /// <summary>One gradient over the whole board: light at the hub, dark at the wall.</summary>
        Color Shade(Color color, double ring)
        {
            float depth = MathHelper.Clamp(1 - (float)ring / World.Board.Size.Rings, 0, 1);
            return Color.Lerp(Color.Lerp(color, Color.White, 0.3f), Color.Lerp(Color.Black, color, 0.8f), depth);
        }

        static Color Alpha(Color color, float alpha) => new Color(color.R, color.G, color.B, (byte)(alpha * 255));

        void DrawBrick(double slot, double ring, int kind, float alpha = 1)
        {
            Color color = PieceColors[kind];
            float width = RingRadius(ring) * MathHelper.TwoPi / World.Board.Size.Slots;
            float gap = Math.Min(1f / width, 0.08f);
            _shapes.Arc(_center, RingRadius(ring + 1 - gap), RingRadius(ring + gap), SlotAngle(slot + gap), SlotAngle(slot + 1 - gap),
                Alpha(Shade(color, ring + 1), alpha), Alpha(Shade(color, ring), alpha));
            if (width < 14) return; // the inner line would be thinner than a pixel

            // A thin light line inside the brick, curved like the ring.
            Color line = Alpha(Color.Lerp(color, Color.White, 0.6f), 0.4f * alpha);
            float size = 1 - 2 * gap, a = gap + 0.05f * size, b = gap + 0.09f * size;
            void Strip(float s0, float s1, float r0, float r1) =>
                _shapes.Arc(_center, RingRadius(ring + r1), RingRadius(ring + r0), SlotAngle(slot + s0), SlotAngle(slot + s1), line);
            Strip(a, 1 - a, a, b);
            Strip(a, 1 - a, 1 - b, 1 - a);
            Strip(a, b, b, 1 - b);
            Strip(1 - b, 1 - a, b, 1 - b);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(Background);
            _time = (float)gameTime.TotalGameTime.TotalSeconds;
            Viewport view = GraphicsDevice.Viewport;
            _unit = Unit(view);
            _center = new Vector2(view.Width / 2f, view.Height / 2f);
            _radius = Radius(view);

            if (_title)
            {
                DrawTitle(gameTime, view);
                base.Draw(gameTime);
                return;
            }

            DrawBoard();
            if (World.Phase == Phase.Falling) DrawPiece();
            DrawHud(view);
            if (_paused) DrawPauseMenu(view);
            if (_naming) DrawNaming(view);
            if (_showScores) DrawScores(view);
            DrawButtons(); // the buttons of the screen on top
            _shapes.Flush();
            base.Draw(gameTime);
        }

        void DrawTitle(GameTime gameTime, Viewport view)
        {
            float time = (float)gameTime.TotalGameTime.TotalSeconds;
            _sky.Draw(_shapes, _center, _radius, time * 0.04f);
            _shapes.Flush(); // the landscape has its own buffer
            _landscape.Draw(_shapes, _sky, _center, _radius, time * 0.04f, time);

            // The demo game, inside the ring. The disk hides the landscape below the board gaps.
            _shapes.Arc(_center, 0, _radius + 1, 0, MathHelper.TwoPi, Background);
            DrawBoard();
            if (World.Phase == Phase.Falling) DrawPiece();

            // Snow falls from the sky to the ring.
            for (int i = 0; i < 110; i++)
            {
                float fall = (time * (0.04f + i % 7 * 0.007f) + i * 0.618f) % 1;
                float radius = _radius * (float)Math.Pow(RingLandscape.Reach, 1 - fall);
                Vector2 p = _center + ShapeBatch.Polar(radius, i * 2.4f + 0.1f * (float)Math.Sin(time + i));
                float size = Math.Max(1, radius * 0.008f);
                _shapes.Rect(p.X, p.Y, size, size, new Color(255, 255, 255, 170));
            }

            float edge = 4 * _unit;
            Rectangle area = Area(view);
            _shapes.Text("CYCLIS", area.X + edge, area.Y + edge, 3 * _unit, new Color(229, 56, 59), look: true);
            Color blink = time % 1.2f < 0.8f ? TextColor : new Color(130, 145, 185);
            void Prompt(string text, float y) =>
                _shapes.Text(text, area.Right - edge - ShapeBatch.TextWidth(text, 1.5f * _unit), y, 1.5f * _unit, blink);
            Prompt("SPACE", area.Bottom - edge - 19 * _unit);
            Prompt("OR TAP", area.Bottom - edge - 8 * _unit);

            // Controls in the free corners.
            float m = 4 * _unit;
            Color quiet = new Color(130, 145, 185);
            var help = Help;
            float column = HelpColumn(_unit);
            for (int i = 0; i < help.Length; i++)
            {
                float y = area.Bottom - m - (help.Length - i) * 8 * _unit;
                _shapes.Text(help[i].Name, area.X + m, y, _unit, quiet);
                _shapes.Text(help[i].How, area.X + m + column, y, _unit, quiet);
            }
            if (_showScores) DrawScores(view);
            DrawButtons();
            _shapes.Flush();
        }

        void DrawBoard()
        {
            if (_title) _shapes.Arc(_center, _radius + 1, _radius + 2 * _unit, 0, MathHelper.TwoPi, new Color(70, 84, 125));
            else _glow.Draw(_shapes, _center, _radius + 1);
            float flash = (float)World.ClearProgress;
            for (int r = 0; r < World.Board.Size.Rings; r++)
            {
                bool clearing = false;
                foreach (int full in World.ClearingRings) clearing |= full == r;
                for (int s = 0; s < World.Board.Size.Slots; s++)
                {
                    int value = World.Board[s, r];
                    if (clearing) DrawCell(s, r, flash < 0.4f ? Color.White : Color.Lerp(Color.White, Empty, (flash - 0.4f) / 0.6f));
                    else if (value == 0) DrawCell(s, r, Empty);
                    else DrawBrick(s, r, value - 1);
                }
            }
        }

        void DrawPiece()
        {
            Piece piece = World.Current;
            int ghost = World.GhostRing;
            foreach (Cell c in piece.Cells)
                DrawBrick(World.Slot + c.X, ghost + c.Y, piece.Kind, 0.35f);
            foreach (Cell c in piece.Cells)
                DrawBrick(World.Slot + c.X, World.Ring + c.Y, piece.Kind);
        }

        void DrawHud(Viewport view)
        {
            float m = 4 * _unit;
            Rectangle area = Area(view);
            void Label(string name, int value, float y)
            {
                _shapes.Text(name, area.X + m, y, _unit, new Color(130, 145, 185));
                _shapes.Text(value.ToString(), area.X + m, y + 7 * _unit, 1.5f * _unit, TextColor);
            }
            float top = area.Y + m;
            Label("SCORE", World.Score, top);
            Label("LEVEL", World.Level, top + 20 * _unit);
            // Corners only: the board circle leaves them free.
            Label("RINGS", World.RingsCleared, area.Bottom - m - 35 * _unit);
            Label("BEST", Math.Max(_scores.Best, World.Score), area.Bottom - m - 15 * _unit);

            float nextX = area.Right - m - 24 * _unit;
            _shapes.Text("NEXT", nextX, top, _unit, new Color(130, 145, 185));
            foreach (Cell c in World.Next.Cells)
                _shapes.Rect(nextX + c.X * 6 * _unit, top + (8 + c.Y * 6) * _unit, 6 * _unit - 1, 6 * _unit - 1, PieceColors[World.Next.Kind]);

            if (World.Phase == Phase.GameOver && !_naming && !_showScores) // its place follows the buttons, which those screens change
            {
                string world = _world.SendState switch
                {
                    WorldScores.Sent.Sending => "SENDING TO THE WORLD LIST",
                    WorldScores.Sent.Done when _world.Place > 0 => "WORLD TOP 10: #" + _world.Place,
                    WorldScores.Sent.Done when _world.Place == 0 => "JUST MISSED THE WORLD TOP 10",
                    WorldScores.Sent.Done => "NOT SENT: " + _world.Error,
                    _ => null,
                };
                Banner(view, _place > 0 ? "TOP SCORE " + _place : "GAME OVER", "SPACE OR TAP", world);
            }
        }

        void Banner(Viewport view, string title, string hint, string extra = null)
        {
            float big = Math.Min(4 * _unit, Fit(view, 4 * _unit, ShapeBatch.TextWidth(title, 1, look: true) + 8, 1)), small = 2 * _unit;
            // Above the buttons in the corner when the window is low.
            float y = Math.Max(10 * _unit, Math.Min(_center.Y - 20 * _unit, Buttons()[0].Place.Y - 40 * _unit));
            _shapes.Rect(0, y - 8 * _unit, view.Width, (extra == null ? 54 : 64) * _unit, new Color(8, 10, 20, 225));
            _shapes.Text(title, _center.X - ShapeBatch.TextWidth(title, big, look: true) / 2, y, big, TextColor, look: true); // a title: the Cyrillic look
            _shapes.Text(hint, _center.X - ShapeBatch.TextWidth(hint, small) / 2, y + 28 * _unit, small, TextColor);
            if (extra != null) _shapes.Text(extra, _center.X - ShapeBatch.TextWidth(extra, _unit) / 2, y + 44 * _unit, _unit, new Color(242, 193, 78));
        }
    }
}
