using System;
using Microsoft.Xna.Framework;

namespace Cyclis.Game
{
    /// <summary>
    /// The sunset glow and the stars behind the landscape. With the music the glow sways in colored curtains,
    /// and every star dances to a frequency band of its own.
    /// </summary>
    public sealed class TitleSky
    {
        const int Columns = 72, Rows = 10, StarCount = 200;
        const float Around = 96, Top = 10.5f, GridTop = 13.5f;
        static readonly Vector3[] Stops = // from the ring outward
        {
            Rgb(0xFFB26B), Rgb(0xF2766B), Rgb(0xA9497F), Rgb(0x57367F), Rgb(0x252A5E), Rgb(0x0E1220),
        };

        struct Star { public float X, Y, Size, Phase, Band; }

        readonly Star[] _stars = new Star[StarCount];
        readonly float[] _bands = new float[16], _now = new float[16]; // eased, and as they are
        readonly Vector2[] _direction = new Vector2[Columns];
        readonly Color[] _colors = new Color[Columns * (Rows + 1)];
        float _bass, _mid, _time;

        public TitleSky()
        {
            var random = new Random(1984);
            for (int i = 0; i < StarCount; i++)
                _stars[i] = new Star
                {
                    X = (float)random.NextDouble() * Around,
                    Y = 4.6f + (float)random.NextDouble() * 6.4f,
                    Size = 0.04f + (float)random.NextDouble() * 0.07f,
                    Phase = (float)random.NextDouble() * MathHelper.TwoPi,
                    Band = (float)random.NextDouble() * 15,
                };
        }

        static Vector3 Rgb(int v) => new Vector3(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);

        public void Update(float dt, MusicLevels levels, double? position)
        {
            _time += dt;
            for (int b = 0; b < _bands.Length; b++)
            {
                float target = position == null ? 0 : levels.At(position.Value, b);
                _now[b] = target;
                _bands[b] += (target - _bands[b]) * (1 - (float)Math.Exp(-(target > _bands[b] ? 26 : 7) * dt));
            }
            _bass = Mean(0, 3);
            _mid = Mean(5, 9);
        }

        float Mean(int from, int to)
        {
            float sum = 0;
            for (int b = from; b <= to; b++) sum += _bands[b];
            return sum / (to - from + 1);
        }

        float Band(float b) => Between(_bands, b);

        /// <summary>How loud a band (0 to 15) is at this moment; 0 without music.</summary>
        public float Now(float b) => Between(_now, b);

        static float Between(float[] bands, float b)
        {
            int i = Math.Min((int)b, bands.Length - 2);
            return MathHelper.Lerp(bands[i], bands[i + 1], b - i);
        }

        static Vector3 Sky(float y)
        {
            float t = MathHelper.Clamp(y / Top, 0, 1) * (Stops.Length - 1);
            int i = Math.Min((int)t, Stops.Length - 2);
            return Vector3.Lerp(Stops[i], Stops[i + 1], t - i);
        }

        public void Draw(ShapeBatch shapes, Vector2 center, float radius, float turn)
        {
            for (int c = 0; c < Columns; c++) _direction[c] = ShapeBatch.Polar(1, c * MathHelper.TwoPi / Columns);
            for (int c = 0; c < Columns; c++)
                for (int r = 0; r <= Rows; r++)
                    _colors[c * (Rows + 1) + r] = Shade(c * MathHelper.TwoPi / Columns, r * GridTop / Rows);

            for (int r = 0; r < Rows; r++)
            {
                float r0 = radius * Reach(r * GridTop / Rows), r1 = radius * Reach((r + 1) * GridTop / Rows);
                for (int c = 0; c < Columns; c++)
                {
                    int d = (c + 1) % Columns, i = c * (Rows + 1) + r, j = d * (Rows + 1) + r;
                    shapes.Quad(center + _direction[c] * r0, center + _direction[c] * r1, center + _direction[d] * r1, center + _direction[d] * r0,
                        _colors[i], _colors[i + 1], _colors[j + 1], _colors[j]);
                }
            }
            for (int i = 0; i < StarCount; i++) DrawStar(shapes, center, radius, turn, _stars[i]);
        }

        static float Reach(float y) => (float)Math.Exp(y * MathHelper.TwoPi / Around);

        Color Shade(float angle, float y)
        {
            float sway = (float)(Math.Sin(angle * 5 + _time * 0.7) + 0.6 * Math.Sin(angle * 9 - _time * 1.1) + 0.4 * Math.Sin(angle * 14 + _time * 1.7)) / 2;
            float stretch = 0.84f + 0.10f * sway + (0.16f + 0.24f * Math.Abs(sway)) * _mid * 1.4f;
            float hue = 0.5f + 0.5f * (float)Math.Sin(angle * 2 + _time * 0.35f);
            Vector3 tint = Vector3.Lerp(new Vector3(0.45f, 1.15f, 0.95f), new Vector3(0.85f, 0.75f, 1.35f), hue); // green to violet
            tint = Vector3.Lerp(Vector3.One, tint, Math.Min(1, 0.25f + 0.75f * _mid));
            float light = 0.14f * _bass;
            Vector3 c = Sky(y / stretch), night = Stops[Stops.Length - 1];
            c = night + (c - night) * tint; // the far sky stays dark
            c = Vector3.Lerp(c, new Vector3(1, 0.86f, 0.72f), light * MathHelper.Clamp(1.2f - y / Top, 0, 1));
            return new Color(MathHelper.Clamp(c.X, 0, 1), MathHelper.Clamp(c.Y, 0, 1), MathHelper.Clamp(c.Z, 0, 1));
        }

        void DrawStar(ShapeBatch shapes, Vector2 center, float radius, float turn, Star star)
        {
            float mine = Band(star.Band);
            float angle = star.X / Around * MathHelper.TwoPi - MathHelper.PiOver2 + turn + 0.035f * mine * (float)Math.Sin(_time * 1.3f + star.Phase);
            float y = star.Y + 0.5f * mine * (float)Math.Cos(_time * 1.7f + star.Phase);
            float bright = 0.35f + 0.65f * mine, size = star.Size * (0.8f + 0.9f * mine);
            float r = radius * Reach(y), half = r * size * MathHelper.TwoPi / Around;
            Vector2 p = center + ShapeBatch.Polar(r, angle), out1 = ShapeBatch.Polar(half, angle), side = new Vector2(-out1.Y, out1.X);
            shapes.Quad(p - out1 - side, p + out1 - side, p + out1 + side, p - out1 + side, new Color(255, 244, 220, (int)(255 * MathHelper.Clamp(bright, 0, 1))));
        }
    }
}
