using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Cyclis.Game
{
    /// <summary>
    /// The title picture: a Soviet landscape that stands on the outside of the ring, like a small planet.
    /// It is log-polar like the board: x goes around (0 to 96), y goes up, away from the ring.
    /// The mesh is built once for a ring of radius 1 and only turned and scaled when drawn; the wheel and the smoke move.
    /// </summary>
    public sealed class RingLandscape
    {
        const float Around = 96;
        const float Top = 10.5f;

        /// <summary>Radius of the top of the sky, for a ring of radius 1.</summary>
        public static readonly float Reach = (float)Math.Exp(Top * MathHelper.TwoPi / Around);

        static readonly Color Brick = Rgb(0xA63A32), BrickDark = Rgb(0x7E2A2A), Gold = Rgb(0xF2C14E), White = Rgb(0xEFE6DA);
        static readonly Color Red = Rgb(0xE5383B), Green = Rgb(0x3F8F6B), Blue = Rgb(0x3E6FB0), Roof = Rgb(0x2F4858);
        static readonly Color Stone = Rgb(0xD8C3A5), StoneDark = Rgb(0xA98F74), Concrete = Rgb(0x8F97A8), ConcreteDark = Rgb(0x6C7488);
        static readonly Color Lit = Rgb(0xFFD98A), Unlit = Rgb(0x4A5268), Snow = Rgb(0xDFE8F5), SnowShade = Rgb(0xB4C4DE), Pine = Rgb(0x1F4D45);
        static readonly Color Steel = Rgb(0xC5CCD8), Wood = Rgb(0x6B4530);

        readonly GraphicsDevice _device;
        readonly BasicEffect _effect;
        readonly VertexBuffer _buffer;
        readonly List<VertexPositionColor> _mesh = new List<VertexPositionColor>();
        readonly Random _random = new Random(1984);
        readonly Vector2[] _circle = new Vector2[14];
        readonly List<Window[]> _windows = new List<Window[]>(); // the windows of one block are neighbors in the mesh
        readonly VertexPositionColor[] _vertices; // what is in the buffer
        int _front; // the mesh from here on stands in front of the wheel

        readonly List<Vector3> _chimneys = new List<Vector3>(); // x and y of the mouth, and the size of the smoke

        sealed class Window { public int Start, End; public float Band, Threshold; public bool On; }

        public RingLandscape(GraphicsDevice device)
        {
            _device = device;
            _effect = new BasicEffect(device) { VertexColorEnabled = true };
            for (int i = 0; i < _circle.Length; i++) _circle[i] = ShapeBatch.Polar(1, i * MathHelper.TwoPi / _circle.Length);
            Build();
            _vertices = _mesh.ToArray();
            _buffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, _vertices.Length, BufferUsage.WriteOnly);
            _buffer.SetData(_vertices);
        }

        /// <summary>The caller flushes the shapes; what is in them then is in front of the landscape.</summary>
        public void Draw(ShapeBatch shapes, TitleSky sky, Vector2 center, float radius, float turn, float time)
        {
            _center = center;
            _radius = radius;
            _cos = (float)Math.Cos(turn);
            _sin = (float)Math.Sin(turn);
            LightWindows(sky);
            DrawMesh(turn, 0, _front);
            Wheel(shapes, WheelX, time * 0.22f);
            shapes.Flush();
            DrawMesh(turn, _front, _buffer.VertexCount);
            DrawSmoke(shapes, time);
        }

        void DrawMesh(float turn, int from, int to)
        {
            Viewport v = _device.Viewport;
            _effect.World = Matrix.CreateRotationZ(turn) * Matrix.CreateScale(_radius, _radius, 1) * Matrix.CreateTranslation(_center.X, _center.Y, 0);
            _effect.Projection = Matrix.CreateOrthographicOffCenter(0, v.Width, v.Height, 0, -1, 1);
            _device.BlendState = BlendState.NonPremultiplied;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.DepthStencilState = DepthStencilState.None;
            _device.SetVertexBuffer(_buffer);
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawPrimitives(PrimitiveType.TriangleList, from, (to - from) / 3);
            }
            _device.SetVertexBuffer(null);
        }

        // Where the ring is on the screen now.
        Vector2 _center;
        float _radius, _cos, _sin;

        Vector2 At(float x, float y)
        {
            Vector2 p = Map(x, y);
            return _center + new Vector2(p.X * _cos - p.Y * _sin, p.X * _sin + p.Y * _cos) * _radius;
        }

        /// <summary>A disk, as large on the screen as in the landscape.</summary>
        void Spot(ShapeBatch shapes, float x, float y, float size, Color inner, Color outer)
        {
            Vector2 middle = At(x, y);
            float round = size * (middle - _center).Length() * MathHelper.TwoPi / Around;
            Vector2 last = middle + _circle[0] * round;
            for (int s = 1; s <= _circle.Length; s++)
            {
                Vector2 next = middle + _circle[s % _circle.Length] * round;
                shapes.Triangle(middle, last, next, inner, outer, outer);
                last = next;
            }
        }

        void Beam(ShapeBatch shapes, float x0, float y0, float x1, float y1, float width, Color color)
        {
            Vector2 d = new Vector2(x1 - x0, y1 - y0), n = Vector2.Normalize(new Vector2(-d.Y, d.X)) * (width / 2);
            shapes.Quad(At(x0 + n.X, y0 + n.Y), At(x1 + n.X, y1 + n.Y), At(x1 - n.X, y1 - n.Y), At(x0 - n.X, y0 - n.Y), color);
        }

        /// <summary>The windows show the music: each lights up while its band is loud enough. Without music they are dark.</summary>
        void LightWindows(TitleSky sky)
        {
            int stride = VertexPositionColor.VertexDeclaration.VertexStride;
            foreach (Window[] block in _windows)
            {
                bool changed = false;
                foreach (Window w in block)
                {
                    bool on = sky.Now(w.Band) > w.Threshold;
                    if (on == w.On) continue;
                    changed = true;
                    w.On = on;
                    for (int i = w.Start; i < w.End; i++) _vertices[i].Color = on ? Lit : Unlit;
                }
                if (!changed) continue;
                int start = block[0].Start, count = block[block.Length - 1].End - start;
                _buffer.SetData(start * stride, _vertices, start, count, stride);
            }
        }

        void Wheel(ShapeBatch shapes, float x, float turn)
        {
            const float hub = 3.1f, size = 2.4f;
            for (int i = 0; i < 12; i++)
            {
                float a = i * MathHelper.Pi / 6 + turn, b = a + MathHelper.Pi / 6;
                float px = x + size * (float)Math.Sin(a), py = hub + size * (float)Math.Cos(a);
                Beam(shapes, x, hub, px, py, 0.05f, Steel);
                Beam(shapes, px, py, x + size * (float)Math.Sin(b), hub + size * (float)Math.Cos(b), 0.1f, White);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * MathHelper.Pi / 6 + turn;
                Color color = i % 3 == 0 ? Red : i % 3 == 1 ? Gold : Blue;
                Spot(shapes, x + size * (float)Math.Sin(a), hub + size * (float)Math.Cos(a), 0.22f, color, color);
            }
            Spot(shapes, x, hub, 0.2f, Red, Red);
        }

        /// <summary>Puffs leave the chimneys, rise with the wind, grow and fade.</summary>
        void DrawSmoke(ShapeBatch shapes, float time)
        {
            const int Puffs = 8;
            const float Life = 6; // seconds
            float wind = 1.5f + 0.35f * (float)Math.Sin(time * 0.45f);
            for (int c = 0; c < _chimneys.Count; c++)
            {
                Vector3 chimney = _chimneys[c];
                for (int i = 0; i < Puffs; i++)
                {
                    float clock = time / Life + i / (float)Puffs + c * 0.37f, t = clock - (float)Math.Floor(clock);
                    float own = (float)Math.Sin((Math.Floor(clock) * 7 + i * 3 + c * 5) * 12.9898); // -1 to 1, another one for each puff
                    float x = chimney.X + chimney.Z * (wind * (float)Math.Pow(t, 1.4) + 0.12f * t * (float)Math.Sin(time * 1.3f + own * 9));
                    float y = chimney.Y + chimney.Z * (0.05f + (2.1f + 0.25f * own) * (float)Math.Pow(t, 0.85));
                    float size = chimney.Z * (0.15f + (0.46f + 0.1f * own) * t);
                    float alpha = 125 * Math.Min(1, t / 0.08f) * (float)Math.Pow(1 - t, 1.2);
                    Spot(shapes, x, y, size, new Color(230, 215, 225, (int)alpha), new Color(230, 215, 225, (int)(alpha * 0.6f)));
                }
            }
        }

        // ---- Shapes ----

        static Color Rgb(int v) => new Color((v >> 16) & 255, (v >> 8) & 255, v & 255);
        static Color Dark(Color c, float share) => Color.Lerp(c, new Color(20, 18, 40), share);

        // x = 0 is at the top of the screen and x grows clockwise.
        static Vector2 Map(float x, float y)
        {
            float angle = x / Around * MathHelper.TwoPi - MathHelper.PiOver2;
            float radius = (float)Math.Exp(y * MathHelper.TwoPi / Around);
            return new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius;
        }

        void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            _mesh.Add(new VertexPositionColor(new Vector3(a, 0), ca));
            _mesh.Add(new VertexPositionColor(new Vector3(b, 0), cb));
            _mesh.Add(new VertexPositionColor(new Vector3(c, 0), cc));
        }

        // Four corners: left and right of the lower edge, left and right of the upper edge.
        void Quad(float x0, float x1, float y0, float u0, float u1, float y1, Color low, Color high)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Max(x1 - x0, u1 - u0) / 0.5f));
            for (int i = 0; i < steps; i++)
            {
                float s = i / (float)steps, t = (i + 1) / (float)steps;
                Vector2 a = Map(MathHelper.Lerp(x0, x1, s), y0), b = Map(MathHelper.Lerp(x0, x1, t), y0);
                Vector2 c = Map(MathHelper.Lerp(u0, u1, t), y1), d = Map(MathHelper.Lerp(u0, u1, s), y1);
                Triangle(a, b, c, low, low, high);
                Triangle(a, c, d, low, high, high);
            }
        }

        void Box(float x0, float x1, float y0, float y1, Color color) => Quad(x0, x1, y0, x0, x1, y1, color, color);

        /// <summary>A symmetric block with the right side in shade.</summary>
        void Tower(float x, float w0, float w1, float y0, float y1, Color color)
        {
            Quad(x - w0 / 2, x + w0 / 2, y0, x - w1 / 2, x + w1 / 2, y1, color, color);
            Color shade = Dark(color, 0.28f);
            Quad(x + w0 * 0.12f, x + w0 / 2, y0, x + w1 * 0.12f, x + w1 / 2, y1, shade, shade);
        }

        // Each column is a band of the music and the rows light up from the ring outward, a little unevenly.
        void Windows(float x0, float x1, float y0, float y1, int columns, int rows)
        {
            var block = new List<Window>();
            float dx = (x1 - x0) / columns, dy = (y1 - y0) / rows;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int start = _mesh.Count;
                    Box(x0 + (c + 0.25f) * dx, x0 + (c + 0.75f) * dx, y0 + (r + 0.25f) * dy, y0 + (r + 0.7f) * dy,
                        Unlit);
                    float chance = (float)_random.NextDouble();
                    block.Add(new Window
                    {
                        Start = start, End = _mesh.Count,
                        Band = (c + 0.5f) / columns * 15,
                        Threshold = rows == 1 ? 0.1f + 0.4f * chance : Math.Max(0.07f, 0.75f * (r + 0.4f) / rows + 0.2f * (chance - 0.5f)),
                    });
                }
            _windows.Add(block.ToArray());
        }

        void Star(float x, float y, float size, Color color)
        {
            for (int i = 0; i < 10; i++)
            {
                float a0 = i * MathHelper.Pi / 5, a1 = (i + 1) * MathHelper.Pi / 5;
                float r0 = i % 2 == 0 ? size : size * 0.4f, r1 = i % 2 == 0 ? size * 0.4f : size;
                Triangle(Map(x, y),
                    Map(x + r0 * (float)Math.Sin(a0), y + r0 * (float)Math.Cos(a0)),
                    Map(x + r1 * (float)Math.Sin(a1), y + r1 * (float)Math.Cos(a1)), color, color, color);
            }
        }

        void Disk(float x, float y, float size, Color color, int sides = 14)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * MathHelper.TwoPi / sides, a1 = (i + 1) * MathHelper.TwoPi / sides;
                Triangle(Map(x, y), Map(x + size * (float)Math.Cos(a0), y + size * (float)Math.Sin(a0)),
                    Map(x + size * (float)Math.Cos(a1), y + size * (float)Math.Sin(a1)), color, color, color);
            }
        }

        static readonly float[] OnionAt = { 0, 0.1f, 0.25f, 0.4f, 0.55f, 0.7f, 0.85f, 1 };
        static readonly float[] OnionWidth = { 0.62f, 0.9f, 1, 0.9f, 0.6f, 0.3f, 0.12f, 0.02f };

        static float Onion(float t)
        {
            int i = 0;
            while (i < OnionAt.Length - 2 && t > OnionAt[i + 1]) i++;
            return MathHelper.Lerp(OnionWidth[i], OnionWidth[i + 1], (t - OnionAt[i]) / (OnionAt[i + 1] - OnionAt[i]));
        }

        void OnionDome(float x, float y, float w, float h, Color color, Color stripe)
        {
            const int slices = 14;
            for (int i = 0; i < slices; i++)
            {
                float t0 = i / (float)slices, t1 = (i + 1) / (float)slices;
                Tower(x, w * Onion(t0), w * Onion(t1), y + h * t0, y + h * t1, i % 4 < 2 ? color : stripe);
            }
            // Orthodox cross.
            float top = y + h;
            Box(x - 0.03f, x + 0.03f, top - 0.05f, top + 0.5f, Gold);
            Box(x - 0.14f, x + 0.14f, top + 0.28f, top + 0.34f, Gold);
            Quad(x - 0.1f, x + 0.1f, top + 0.12f, x - 0.1f, x + 0.1f, top + 0.17f, Gold, Gold);
        }

        void Drum(float x, float w, float y0, float y1, Color wall, Color dome, Color stripe)
        {
            Tower(x, w, w, y0, y1, wall);
            Box(x - w / 2, x + w / 2, y1 - 0.25f, y1 - 0.12f, White);
            Windows(x - w * 0.35f, x + w * 0.35f, y0 + (y1 - y0) * 0.45f, y1 - 0.3f, 2, 1);
            OnionDome(x, y1, w * 1.25f, w * 1.5f, dome, stripe);
        }

        void Fir(float x, float y, float h)
        {
            Box(x - h * 0.04f, x + h * 0.04f, y, y + h * 0.2f, Wood);
            for (int i = 0; i < 3; i++)
            {
                float b = y + h * (0.12f + i * 0.26f), w = h * (0.55f - i * 0.13f);
                Tower(x, w, 0.02f, b, b + h * 0.4f, Pine);
                Quad(x - w * 0.28f, x, b + h * 0.19f, x - 0.01f, x, b + h * 0.39f, Snow, Snow);
            }
        }

        void Birch(float x, float y, float h)
        {
            Disk(x - h * 0.1f, y + h * 0.72f, h * 0.2f, Rgb(0xC98B2B));
            Disk(x + h * 0.12f, y + h * 0.66f, h * 0.18f, Rgb(0xB0722A));
            Disk(x, y + h * 0.88f, h * 0.18f, Rgb(0xE0A63F));
            Box(x - h * 0.03f, x + h * 0.03f, y, y + h * 0.8f, White);
            for (int i = 1; i < 7; i++)
                Box(x - h * 0.03f, x + (i % 2 == 0 ? 0 : h * 0.02f), y + h * i * 0.1f, y + h * (i * 0.1f + 0.02f), Rgb(0x33303A));
        }

        // ---- Scene ----

        const float WheelX = 46.4f;

        void Build()
        {
            Moon();
            Skyline();
            for (float x = 0; x < Around; x += 0.5f) // snow plain behind the buildings
                Quad(x, x + 0.5f, 0, x, x + 0.5f, 0.75f + Hill(x), SnowShade, Snow);
            Cathedral(0);
            KremlinTower(7);
            PanelBlock(12.6f, 3.6f, 3.6f, 8, 5);
            PanelBlock(16.4f, 2.4f, 5.4f, 5, 9);
            TvTower(19.6f);
            Skyscraper(25.4f);
            SpaceMonument(31.2f);
            Village(34);
            FerrisWheel(WheelX);
            PanelBlock(51, 4.4f, 3, 10, 4);
            PanelBlock(55, 2.4f, 6, 5, 10);
            Factory(59.8f);
            Crane(64.2f);
            WhiteChurch(69);
            PanelBlock(74.2f, 2.8f, 4.8f, 6, 8);
            PanelBlock(78, 3.6f, 3.4f, 8, 5);
            Village(81);
            _front = _mesh.Count;
            Foreground();
        }

        static float Hill(float x) =>
            0.2f * (float)Math.Sin(x * MathHelper.TwoPi * 5 / Around) + 0.12f * (float)Math.Sin(x * MathHelper.TwoPi * 11 / Around);

        /// <summary>A full moon with its dark seas. The sky is drawn by TitleSky.</summary>
        void Moon()
        {
            const float X = 44.5f, Y = 7.6f, Size = 0.95f;
            Color sea = Rgb(0xDCCBA8);
            Disk(X, Y, Size, new Color(255, 240, 210), 48);
            void Sea(float x, float y, float size) => Disk(X + x * Size, Y + y * Size, size * Size, sea, 24);
            Sea(-0.34f, 0.36f, 0.30f);
            Sea(-0.52f, -0.02f, 0.24f);
            Sea(-0.22f, -0.12f, 0.18f);
            Sea(0.20f, 0.40f, 0.21f);
            Sea(0.46f, 0.22f, 0.19f);
            Sea(0.60f, -0.08f, 0.13f);
            Sea(0.08f, -0.58f, 0.09f);
        }

        void Skyline()
        {
            Color far = Rgb(0x8C4A7C);
            for (float x = 0; x < Around; x += 0.75f)
            {
                float h = 1.1f + (float)_random.NextDouble() * 1.5f;
                Box(x, x + 0.75f, 0, h, far);
                if (_random.NextDouble() < 0.12) Tower(x + 0.37f, 0.16f, 0.1f, h, h + 1.2f, far);
            }
        }

        void Cathedral(float x)
        {
            Tower(x, 6.2f, 6.2f, 0, 1.5f, Brick);
            for (int i = 0; i < 7; i++) // arches of the gallery
            {
                float a = x - 2.64f + i * 0.88f;
                Box(a - 0.26f, a + 0.26f, 0.5f, 1.05f, White);
                Box(a - 0.18f, a + 0.18f, 0.5f, 0.97f, BrickDark);
            }
            Box(x - 3.1f, x + 3.1f, 1.42f, 1.58f, White);
            Drum(x - 2.4f, 0.95f, 1.5f, 3.1f, Brick, Green, Gold);
            Drum(x + 2.4f, 0.95f, 1.5f, 3.1f, Brick, Blue, White);
            Drum(x - 1.3f, 1.05f, 1.5f, 4.0f, White, Red, White);
            Drum(x + 1.3f, 1.05f, 1.5f, 4.0f, White, Green, Red);
            // The tall central tent.
            Tower(x, 1.5f, 1.4f, 1.5f, 4.3f, Brick);
            Windows(x - 0.5f, x + 0.5f, 3.2f, 4.1f, 3, 1);
            Box(x - 0.8f, x + 0.8f, 4.2f, 4.4f, White);
            for (int i = 0; i < 6; i++)
            {
                float t0 = i / 6f, t1 = (i + 1) / 6f;
                Tower(x, 1.4f * (1 - t0) + 0.25f, 1.4f * (1 - t1) + 0.25f, 4.4f + 2 * t0, 4.4f + 2 * t1, i % 2 == 0 ? Brick : Gold);
            }
            OnionDome(x, 6.4f, 0.6f, 0.8f, Gold, Rgb(0xD99A2B));
        }

        void KremlinTower(float x)
        {
            Box(x - 3, x + 2.6f, 0, 1.3f, BrickDark); // the wall with its swallowtail merlons
            for (float m = x - 3; m < x + 2.5f; m += 0.4f)
            {
                Box(m, m + 0.11f, 1.3f, 1.62f, BrickDark);
                Box(m + 0.13f, m + 0.24f, 1.3f, 1.62f, BrickDark);
                Box(m, m + 0.24f, 1.3f, 1.45f, BrickDark);
            }
            Tower(x, 1.7f, 1.6f, 0, 3.2f, Brick);
            Box(x - 0.35f, x + 0.35f, 0.3f, 1.2f, Rgb(0x3A1E24));
            Box(x - 0.9f, x + 0.9f, 3.1f, 3.3f, White);
            Tower(x, 1.2f, 1.15f, 3.3f, 4.5f, Brick);
            Disk(x, 3.9f, 0.42f, Gold);
            Disk(x, 3.9f, 0.36f, Rgb(0x1B1B26));
            Box(x - 0.025f, x + 0.025f, 3.9f, 4.18f, Gold);
            Box(x, x + 0.22f, 3.88f, 3.93f, Gold);
            Box(x - 0.65f, x + 0.65f, 4.45f, 4.6f, White);
            Tower(x, 0.8f, 0.75f, 4.6f, 5.2f, Brick);
            Tower(x, 0.95f, 0.08f, 5.2f, 6.8f, Green);
            Star(x, 7.15f, 0.42f, Red);
        }

        void PanelBlock(float x, float w, float h, int columns, int rows)
        {
            Tower(x, w, w, 0, h, Concrete);
            for (int r = 1; r < rows; r++) Box(x - w / 2, x + w / 2, 0.3f + (h - 0.4f) * r / rows - 0.02f, 0.3f + (h - 0.4f) * r / rows + 0.02f, ConcreteDark);
            Windows(x - w / 2 + 0.1f, x + w / 2 - 0.1f, 0.3f, h - 0.1f, columns, rows);
            Box(x - w / 2 - 0.06f, x + w / 2 + 0.06f, h, h + 0.12f, Snow);
            Box(x - w * 0.3f, x - w * 0.28f, h, h + 0.6f, Roof); // aerial
            Box(x - w * 0.38f, x - w * 0.2f, h + 0.45f, h + 0.49f, Roof);
        }

        void TvTower(float x)
        {
            Tower(x, 1.1f, 0.42f, 0, 1.6f, Steel);
            Tower(x, 0.42f, 0.3f, 1.6f, 5.2f, Steel);
            Tower(x, 0.75f, 0.9f, 5.2f, 5.45f, ConcreteDark);
            Tower(x, 0.9f, 0.7f, 5.45f, 5.8f, Steel);
            Windows(x - 0.4f, x + 0.4f, 5.45f, 5.75f, 5, 1);
            for (int i = 0; i < 6; i++) Tower(x, 0.2f - i * 0.025f, 0.18f - i * 0.025f, 5.8f + i * 0.5f, 6.3f + i * 0.5f, i % 2 == 0 ? Red : White);
        }

        void Factory(float x)
        {
            for (int i = 0; i < 5; i++) // saw-tooth roof
            {
                float a = x - 1.9f + i * 0.8f;
                Box(a, a + 0.8f, 0, 1.4f, BrickDark);
                Quad(a, a + 0.8f, 1.4f, a, a + 0.05f, 2.0f, Roof, Roof);
            }
            Windows(x - 1.8f, x + 2, 0.6f, 1.3f, 10, 1);
            for (int c = 0; c < 3; c++)
            {
                float cx = x - 1.1f + c * 1.2f, h = 4.2f - c * 0.5f;
                Tower(cx, 0.5f, 0.32f, 1.3f, h, Brick);
                Tower(cx, 0.36f, 0.34f, h - 0.5f, h - 0.25f, White);
                _chimneys.Add(new Vector3(cx, h, 1));
            }
            Box(x - 1.7f, x - 0.3f, 2.1f, 2.5f, Red); // banner on the roof
            Star(x - 1, 2.3f, 0.15f, Gold);
        }

        void Village(float x)
        {
            for (int i = 0; i < 6; i++) Fir(x + i * 0.62f, 0.5f, 1.6f + (i * 7 % 4) * 0.4f);
            Izba(x + 4.9f);
            for (int i = 0; i < 4; i++) Birch(x + 6.7f + i * 0.7f, 0.5f, 2.4f + (i % 3) * 0.45f);
        }

        void FerrisWheel(float x) // only its legs, the rest turns
        {
            const float hub = 3.1f;
            Quad(x - 1.1f, x - 0.95f, 0, x - 0.06f, x + 0.04f, hub, Steel, Steel);
            Quad(x + 0.95f, x + 1.1f, 0, x - 0.04f, x + 0.06f, hub, ConcreteDark, ConcreteDark);
        }

        void Crane(float x)
        {
            for (int i = 0; i < 9; i++)
                Tower(x, 0.26f, 0.26f, i * 0.62f, i * 0.62f + 0.5f, Gold);
            Box(x - 0.06f, x + 0.06f, 0, 6.3f, Dark(Gold, 0.35f));
            Box(x - 1.3f, x + 2.9f, 5.6f, 5.78f, Gold);
            Box(x - 1.3f, x - 0.8f, 5.15f, 5.65f, ConcreteDark);
            Box(x + 2.3f, x + 2.33f, 3.3f, 5.6f, Steel);
            Box(x + 1.8f, x + 2.8f, 2.75f, 3.3f, Concrete); // a house panel on the hook
            Box(x + 2.1f, x + 2.5f, 2.9f, 3.15f, Unlit);
        }

        void WhiteChurch(float x)
        {
            Tower(x, 3.2f, 3.2f, 0, 2.2f, White);
            Windows(x - 1.3f, x + 1.3f, 0.7f, 1.7f, 4, 1);
            Box(x - 1.7f, x + 1.7f, 2.1f, 2.28f, Green);
            Drum(x - 1.15f, 0.6f, 2.2f, 3.1f, White, Blue, Blue);
            Drum(x + 1.15f, 0.6f, 2.2f, 3.1f, White, Blue, Blue);
            Drum(x, 0.95f, 2.2f, 3.9f, White, Gold, Gold);
        }

        void Izba(float x)
        {
            for (int i = 0; i < 6; i++) Box(x - 1, x + 1, 0.4f + i * 0.2f, 0.58f + i * 0.2f, i % 2 == 0 ? Wood : Dark(Wood, 0.2f));
            Tower(x, 2.4f, 0.05f, 1.6f, 2.7f, Snow);
            Tower(x, 1.6f, 0.05f, 1.6f, 2.35f, Dark(Wood, 0.1f));
            foreach (float w in new[] { -0.5f, 0.5f })
            {
                Box(x + w - 0.3f, x + w + 0.3f, 0.75f, 1.3f, Blue);
                int start = _mesh.Count;
                Box(x + w - 0.2f, x + w + 0.2f, 0.82f, 1.23f, Unlit);
                _windows.Add(new[] { new Window { Start = start, End = _mesh.Count, Band = 4 + 6 * w, Threshold = 0.15f } });
                Box(x + w - 0.02f, x + w + 0.02f, 0.82f, 1.23f, Blue);
            }
            Box(x + 0.55f, x + 0.8f, 2.0f, 2.9f, Brick);
            _chimneys.Add(new Vector3(x + 0.68f, 2.9f, 0.5f));
        }

        void Skyscraper(float x)
        {
            float[,] tiers = { { 5.6f, 0, 1.8f }, { 3.6f, 1.8f, 3.3f }, { 2.1f, 3.3f, 5.1f }, { 1.3f, 5.1f, 6.0f } };
            for (int i = 0; i < 4; i++)
            {
                float w = tiers[i, 0], y0 = tiers[i, 1], y1 = tiers[i, 2];
                Tower(x, w, w, y0, y1, Stone);
                Windows(x - w / 2 + 0.08f, x + w / 2 - 0.08f, y0 + 0.25f, y1 - 0.2f, (int)(w * 2.6f), (int)((y1 - y0) * 2.4f));
                Box(x - w / 2 - 0.05f, x + w / 2 + 0.05f, y1 - 0.12f, y1, StoneDark);
                foreach (int side in new[] { -1, 1 }) // pinnacles
                    Tower(x + side * (w / 2 - 0.15f), 0.24f, 0.04f, y1, y1 + 0.65f, StoneDark);
            }
            Tower(x, 0.8f, 0.5f, 6.0f, 6.5f, Stone);
            Tower(x, 0.42f, 0.06f, 6.5f, 8.0f, Gold);
            Star(x, 8.3f, 0.36f, Red);
        }

        void SpaceMonument(float x)
        {
            for (int i = 0; i < 12; i++) // the titanium trail, curved and growing thin
            {
                float t0 = i / 12f, t1 = (i + 1) / 12f;
                float c0 = x - 1.2f + 1.5f * t0 * t0, c1 = x - 1.2f + 1.5f * t1 * t1, w0 = 1.5f * (1 - t0) * (1 - t0) + 0.16f, w1 = 1.5f * (1 - t1) * (1 - t1) + 0.16f;
                Quad(c0 - w0 / 2, c0 + w0 / 2, 0.5f + 5 * t0, c1 - w1 / 2, c1 + w1 / 2, 0.5f + 5 * t1, Steel, Color.Lerp(Steel, Color.White, t1));
                Quad(c0 + w0 * 0.1f, c0 + w0 / 2, 0.5f + 5 * t0, c1 + w1 * 0.1f, c1 + w1 / 2, 0.5f + 5 * t1, ConcreteDark, Concrete);
            }
            float rx = x + 0.4f;
            Quad(rx - 0.4f, rx + 0.3f, 5.5f, rx - 0.1f, rx + 0.12f, 6.0f, Steel, Steel);
            Tower(rx, 0.32f, 0.3f, 5.6f, 6.5f, White);
            Tower(rx, 0.3f, 0.02f, 6.5f, 7.1f, Red);
        }

        void Foreground()
        {
            for (float x = 0; x < Around; x += 0.5f)
                Quad(x, x + 0.5f, 0, x, x + 0.5f, 0.28f + Hill(x + 17) * 0.45f, Snow, White);
            foreach (float x in new[] { 3.7f, 10.2f, 14.7f, 18.2f, 21.8f, 28.9f, 33.2f, 43.6f, 48.6f, 53.5f, 57, 62.4f, 66.6f, 71.4f, 72.2f, 76.1f, 80.3f, 90.4f, 91.2f, 92.1f })
                Fir(x, 0.1f, 1.1f + (float)_random.NextDouble() * 0.6f);
            foreach (float x in new[] { 9.6f, 22.5f, 44.4f, 62.9f, 89.6f }) Birch(x, 0.1f, 1.8f);
        }
    }
}
