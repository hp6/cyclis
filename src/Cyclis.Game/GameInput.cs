using System;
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
        readonly RingDrag _drag = new RingDrag(Tuning.Board.Slots);
        readonly Steering _steering = new Steering();
        readonly Pointing _pointing = new Pointing();
        int _finger; // the touch that drags
        Point _aim;         // the last pointed direction of the keys (x, y: -1, 0 or 1)
        bool _mouseAims;    // Point mode: the mouse moved since the last direction key, so it aims

        /// <summary>How keys and the mouse move a piece. Touch always follows the finger.</summary>
        public ControlMode Mode { get; set; }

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
        /// <param name="piece">Where the falling piece is on the screen (the angle of its middle), or null when none falls.</param>
        public void Update(double dt, Viewport view, float density, IReadOnlyList<Rectangle> buttons, bool playing, Vector2 center, float radius, float? piece = null)
        {
            bool point = Mode == ControlMode.Point;
            KeyboardState keys = Keyboard.GetState();
            MouseState mouse = Mouse.GetState();
            bool Pressed(Keys k) => keys.IsKeyDown(k) && !_keys.IsKeyDown(k);

            var controls = new Controls
            {
                // In Point mode the arrows and W A S D only point, so rotate and fall faster have keys of their own.
                Rotate = point ? Pressed(Keys.Space) : Pressed(Keys.Up) || Pressed(Keys.W) || Pressed(Keys.X),
                SoftDrop = point ? keys.IsKeyDown(Keys.Z) || keys.IsKeyDown(Keys.J) : keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S),
                HardDrop = point ? Pressed(Keys.LeftShift) || Pressed(Keys.RightShift) : Pressed(Keys.Space),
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
            bool up = keys.IsKeyDown(Keys.Up) || keys.IsKeyDown(Keys.W);
            bool down = keys.IsKeyDown(Keys.Down) || keys.IsKeyDown(Keys.S);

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

            // Classic: screen zones of the mouse: left third, right third, and the middle (top: rotate, bottom: drop).
            // Point: the mouse aims (below); a click rotates, a right click drops.
            void Pointer(Vector2 p, bool started)
            {
                p *= density;
                if (OnButton(p, started)) return;
                if (point) { if (started) controls.Rotate = true; }
                else if (p.X < view.Width / 3f) left = true;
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
                bool rightClick = mouse.RightButton == ButtonState.Pressed && _mouse.RightButton == ButtonState.Released;
                if (point) controls.HardDrop |= rightClick; else controls.Rotate |= rightClick;
            }

            if (point)
            {
                // A direction on the screen: from the keys (two keys give a diagonal), or else from the mouse.
                var aim = new Point((right ? 1 : 0) - (left ? 1 : 0), (down ? 1 : 0) - (up ? 1 : 0));
                bool fresh = aim != Point.Zero && aim != _aim;
                if (aim != Point.Zero) _mouseAims = false;
                else if (_ignoreMouse <= 0 && playing && Vector2.Distance(new Vector2(mouse.X, mouse.Y), new Vector2(_mouse.X, _mouse.Y)) > 2) _mouseAims = true;
                _aim = aim;
                float? target = aim != Point.Zero ? (float)Math.Atan2(aim.Y, aim.X)
                    : _mouseAims ? (float)Math.Atan2(mouse.Y * density - center.Y, mouse.X * density - center.X) : null;
                double? offset = null;
                if (target != null && piece != null)
                {
                    double turn = MathHelper.WrapAngle(target.Value - piece.Value); // the short way, -pi to pi
                    offset = turn / MathHelper.TwoPi * Tuning.Board.Slots;
                }
                controls.Move += _pointing.Update(dt, offset, fresh);
            }
            else controls.Move += _steering.Update(dt, left, right);

            Controls = controls;
            _keys = keys;
            _mouse = mouse;
        }
    }
}
