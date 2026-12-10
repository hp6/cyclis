using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Cyclis.Game
{
    /// <summary>
    /// Collects colored triangles and text in screen pixels and draws them in one call. No content files needed:
    /// plain shapes sample the covered corner of the letter sheet, text samples its letters.
    /// </summary>
    public sealed class ShapeBatch
    {
        readonly GraphicsDevice _device;
        readonly BasicEffect _effect;
        readonly Texture2D _sheet;
        readonly Vector2 _white;
        VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[6000];
        int _count;

        static LetterSheet Letters => LetterSheet.Font;

        public ShapeBatch(GraphicsDevice device)
        {
            _device = device;
            _sheet = MakeSheet(device, Letters);
            _white = new Vector2(LetterSheet.White / 2f / Letters.Width, LetterSheet.White / 2f / Letters.Height);
            _effect = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = true, Texture = _sheet };
        }

        // White letters on a see-through sheet, with smaller copies so small text stays smooth.
        static Texture2D MakeSheet(GraphicsDevice device, LetterSheet letters)
        {
            int w = letters.Width, h = letters.Height;
            var texture = new Texture2D(device, w, h, true, SurfaceFormat.Color);
            byte[] level = letters.Coverage;
            for (int i = 0; i < texture.LevelCount; i++)
            {
                var pixels = new Color[w * h];
                for (int p = 0; p < pixels.Length; p++) pixels[p] = new Color((byte)255, (byte)255, (byte)255, level[p]);
                texture.SetData(i, null, pixels, 0, pixels.Length);
                if (w == 1 && h == 1) break;
                int nw = Math.Max(1, w / 2), nh = Math.Max(1, h / 2);
                var next = new byte[nw * nh];
                for (int y = 0; y < nh; y++)
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = Math.Min(2 * x, w - 1), x1 = Math.Min(2 * x + 1, w - 1), y0 = Math.Min(2 * y, h - 1), y1 = Math.Min(2 * y + 1, h - 1);
                        next[y * nw + x] = (byte)((level[y0 * w + x0] + level[y0 * w + x1] + level[y1 * w + x0] + level[y1 * w + x1] + 2) / 4);
                    }
                level = next; w = nw; h = nh;
            }
            return texture;
        }

        void Add(Vector2 p, Color c) => Add(p, c, _white);

        void Add(Vector2 p, Color c, Vector2 uv)
        {
            if (_count == _vertices.Length) Array.Resize(ref _vertices, _count * 2);
            _vertices[_count++] = new VertexPositionColorTexture(new Vector3(p, 0), c, uv);
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            Add(a, ca); Add(b, cb); Add(c, cc);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            Add(a, color); Add(b, color); Add(c, color);
            Add(a, color); Add(c, color); Add(d, color);
        }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
        {
            Add(a, ca); Add(b, cb); Add(c, cc);
            Add(a, ca); Add(c, cc); Add(d, cd);
        }

        public void Rect(float x, float y, float w, float h, Color color) =>
            Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), color);

        public void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Vector2 n = Vector2.Normalize(new Vector2(a.Y - b.Y, b.X - a.X)) * (width / 2);
            Quad(a + n, b + n, b - n, a - n, color);
        }

        public static Vector2 Polar(float radius, float angle) =>
            new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * radius;

        public void Arc(Vector2 center, float r0, float r1, float a0, float a1, Color color) =>
            Arc(center, r0, r1, a0, a1, color, color);

        /// <summary>An arc that fades from the inner radius r0 to the outer radius r1.</summary>
        public void Arc(Vector2 center, float r0, float r1, float a0, float a1, Color inner, Color outer)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(Math.Abs(a1 - a0) / 0.06f));
            for (int i = 0; i < steps; i++)
            {
                float u = a0 + (a1 - a0) * i / steps, v = a0 + (a1 - a0) * (i + 1) / steps;
                Vector2 a = center + Polar(r0, u), b = center + Polar(r1, u), c = center + Polar(r1, v), d = center + Polar(r0, v);
                Add(a, inner); Add(b, outer); Add(c, outer);
                Add(a, inner); Add(c, outer); Add(d, inner);
            }
        }

        /// <summary>Height of the capitals in units of size. Days One is wide, so a little lower than the old 3×5 pixel letters.</summary>
        public const float CapUnits = 4;

        public static float CapHeight(float size) => CapUnits * size;

        /// <summary>Width of text drawn with <see cref="Text"/> at this size.</summary>
        public static float TextWidth(string text, float size, bool look = false) =>
            Letters.Measure(look ? LetterSheet.CyrillicLook(text) : text) * CapHeight(size) / Letters.Cap;

        /// <summary>
        /// Draws text with its capitals <see cref="CapHeight"/> high, the top of the capitals at y. With look, some letters
        /// are swapped for Cyrillic ones that look alike (Я for R, И for N): only for big titles, since plain letters read faster when small.
        /// </summary>
        public void Text(string text, float x, float y, float size, Color color, bool look = false)
        {
            if (look) text = LetterSheet.CyrillicLook(text);
            float k = CapHeight(size) / Letters.Cap, pen = (float)Math.Round(x), baseline = (float)Math.Round(y + CapHeight(size));
            float sw = Letters.Width, sh = Letters.Height;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (i > 0) pen += Letters.Kerning(text[i - 1], c) * k;
                if (Letters.TryGet(c, out LetterSheet.Glyph g) && g.Width > 0)
                {
                    float left = pen + g.Left * k, top = baseline + g.Top * k, right = left + g.Width * k, bottom = top + g.Height * k;
                    float u0 = g.X / sw, v0 = g.Y / sh, u1 = (g.X + g.Width) / sw, v1 = (g.Y + g.Height) / sh;
                    Add(new Vector2(left, top), color, new Vector2(u0, v0));
                    Add(new Vector2(right, top), color, new Vector2(u1, v0));
                    Add(new Vector2(right, bottom), color, new Vector2(u1, v1));
                    Add(new Vector2(left, top), color, new Vector2(u0, v0));
                    Add(new Vector2(right, bottom), color, new Vector2(u1, v1));
                    Add(new Vector2(left, bottom), color, new Vector2(u0, v1));
                }
                pen += Letters.Advance(c) * k;
            }
        }

        public void Flush()
        {
            if (_count == 0) return;
            Viewport v = _device.Viewport;
            _effect.Projection = Matrix.CreateOrthographicOffCenter(0, v.Width, v.Height, 0, -1, 1);
            _device.BlendState = BlendState.NonPremultiplied;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.DepthStencilState = DepthStencilState.None;
            _device.SamplerStates[0] = SamplerState.LinearClamp;
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, _vertices, 0, _count / 3);
            }
            _count = 0;
        }
    }
}
