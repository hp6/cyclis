using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Input.Touch;
using Cyclis.Core;

namespace Cyclis.Game
{
    /// <summary>Turns keyboard, mouse and touch into game controls.</summary>
    public sealed class GameInput
    {
        KeyboardState _keys;
        MouseState _mouse;
        double _ignoreMouse; // browsers send fake mouse clicks after a touch
        readonly Steering _steering = new Steering();
        readonly RingDrag _drag = new RingDrag(Tuning.Board.Slots);
        int _finger; // the touch that drags

        public Controls Controls { get; private set; }
        public bool Start { get; private set; }
        public bool Pause { get; private set; }
        public bool Mute { get; private set; }
        public bool Scores { get; private set; }
        public bool Close { get; private set; }
        public bool Confirm { get; private set; }
        public bool Up { get; private set; }
        public bool Down { get; private set; }

        // Typing a name: arrows only, since W, A, S and D are letters there.
        /// <summary>A letter or digit typed now, or '\0'.</summary>
        public char Typed { get; private set; }
        public bool Erase { get; private set; }
        public bool Enter { get; private set; }
        public bool ArrowLeft { get; private set; }
        public bool ArrowRight { get; private set; }
        public bool ArrowUp { get; private set; }
        public bool ArrowDown { get; private set; }
        /// <summary>The number of the button that was pressed now, or -1.</summary>
        public int Button { get; private set; }

        /// <summary>The player used a finger last, not a key.</summary>
        public bool Touch { get; private set; }

        public GameInput(bool touch) => Touch = touch;

        /// <param name="playing">A game runs, so fingers play. Otherwise they only press buttons.</param>
        public void Update(double dt, Viewport view, float density, IReadOnlyList<Rectangle> buttons, bool playing, Vector2 center, float radius)
        {
            KeyboardState keys = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            bool Pressed(Keys k) => keys.IsKeyDown(k) && !_keys.IsKeyDown(k);

            var controls = new Controls
            {
                Rotate = Pressed(Keys.Up) || Pressed(Keys.W) || Pressed(Keys.X),
                SoftDrop = keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S),
                HardDrop = Pressed(Keys.Space),
            };
            if (keys.GetPressedKeyCount() > 0) Touch = false;
            Start = Pressed(Keys.Space) || Pressed(Keys.Enter);
            Pause = Pressed(Keys.P);
            Mute = Pressed(Keys.M);
            Scores = Pressed(Keys.T);
            Close = Pressed(Keys.Escape);
            Confirm = Pressed(Keys.Space) || Pressed(Keys.Enter);
            Up = Pressed(Keys.Up) || Pressed(Keys.W);
            Down = Pressed(Keys.Down) || Pressed(Keys.S);
            Erase = Pressed(Keys.Back) || Pressed(Keys.Delete);
            Enter = Pressed(Keys.Enter);
            ArrowLeft = Pressed(Keys.Left);
            ArrowRight = Pressed(Keys.Right);
            ArrowUp = Pressed(Keys.Up);
            ArrowDown = Pressed(Keys.Down);
            Typed = '\0';
            foreach (Keys k in keys.GetPressedKeys())
            {
                if (_keys.IsKeyDown(k)) continue;
                if (k >= Keys.A && k <= Keys.Z) Typed = (char)('A' + (k - Keys.A));
                else if (k >= Keys.D0 && k <= Keys.D9) Typed = (char)('0' + (k - Keys.D0));
                else if (k >= Keys.NumPad0 && k <= Keys.NumPad9) Typed = (char)('0' + (k - Keys.NumPad0));
            }
            Button = -1;

            bool left = keys.IsKeyDown(Keys.Left) || keys.IsKeyDown(Keys.A);
            bool right = keys.IsKeyDown(Keys.Right) || keys.IsKeyDown(Keys.D);

            // A press on a button never moves a piece.
            bool OnButton(Vector2 p, bool started)
            {
                for (int i = 0; i < buttons.Count; i++)
                    if (buttons[i].Contains((int)p.X, (int)p.Y))
                    {
                        if (started) Button = i;
                        return true;
                    }
                if (started) Start = true;
                return false;
            }

            // Screen zones of the mouse: left third, right third, and the middle (top: rotate, bottom: drop).
            void Pointer(Vector2 p, bool started)
            {
                p *= density;
                if (OnButton(p, started)) return;
                if (p.X < view.Width / 3f) left = true;
                else if (p.X > view.Width * 2 / 3f) right = true;
                else if (started && p.Y < view.Height / 2f) controls.Rotate = true;
                else if (started) controls.HardDrop = true;
            }

            void Finger(TouchLocation t)
            {
                Vector2 p = t.Position * density, q = p - center;
                float slop = 10 * density;
                if (t.State == TouchLocationState.Pressed)
                {
                    if (OnButton(p, true) || !playing) return;
                    if (_drag.Active) { controls.Rotate = true; return; } // a second finger
                    _finger = t.Id;
                    _drag.Press(q.X, q.Y);
                }
                else if (t.Id == _finger && t.State == TouchLocationState.Moved) _drag.Move(q.X, q.Y, dt, radius, slop, ref controls);
                else if (t.Id == _finger)
                {
                    if (t.State == TouchLocationState.Released)
                    {
                        _drag.Move(q.X, q.Y, dt, radius, slop, ref controls);
                        _drag.Release(slop, ref controls);
                    }
                    else _drag.Cancel();
                }
            }

            _ignoreMouse -= dt;
            foreach (TouchLocation t in TouchPanel.GetState())
            {
                _ignoreMouse = 0.7;
                Touch = true;
                Finger(t);
            }
            if (!playing) _drag.Cancel();
            if (_ignoreMouse <= 0)
            {
                if (mouse.LeftButton == ButtonState.Pressed)
                    Pointer(new Vector2(mouse.X, mouse.Y), _mouse.LeftButton == ButtonState.Released);
                controls.Rotate |= mouse.RightButton == ButtonState.Pressed && _mouse.RightButton == ButtonState.Released;
            }

            controls.Move += _steering.Update(dt, left, right);

            Controls = controls;
            _keys = keys;
            _mouse = mouse;
        }
    }
}
