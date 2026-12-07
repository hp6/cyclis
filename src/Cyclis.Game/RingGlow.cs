using System;
using Cyclis.Core;
using Microsoft.Xna.Framework;

namespace Cyclis.Game
{
    /// <summary>
    /// The outer ring: bricks light it with their color, and the music moves the light like an equalizer,
    /// with the bass at the bottom and the high sounds at the top.
    /// </summary>
    public sealed class RingGlow
    {
        /// <summary>Largest width of the glow, as a share of the board radius.</summary>
        public const float Reach = 0.15f;

        const int PerSlot = 2, Rows = 5, Depth = 3;
        const float ColorSpeed = 7, Rise = 28, Fall = 7; // per second
        static readonly Color Neutral = new Color(96, 120, 190); // where no bricks are near

        readonly int _slots, _points;
        readonly Vector4[] _slotColor;  // color times weight, and the weight
        readonly Vector4[] _color;      // what is shown now, eased
        readonly float[] _level;

        public RingGlow(BoardSize size)
        {
            _slots = size.Slots;
            _points = _slots * PerSlot;
            _slotColor = new Vector4[_slots];
            _color = new Vector4[_points];
            _level = new float[_points];
        }

        /// <param name="position">Where the music is, in seconds, or null if it does not play.</param>
        public void Update(float dt, Board board, Color[] colors, MusicLevels levels, double? position)
        {
            for (int s = 0; s < _slots; s++)
            {
                Vector4 sum = Vector4.Zero;
                float weight = 1 / 1.6525f; // rings count 1, 0.45, 0.2025; together 1
                for (int r = 0; r < Depth; r++, weight *= 0.45f)
                {
                    int value = board[s, r];
                    if (value == 0) continue;
                    Vector3 c = colors[value - 1].ToVector3() * weight;
                    sum += new Vector4(c, weight);
                }
                _slotColor[s] = sum;
            }

            float ease = 1 - (float)Math.Exp(-ColorSpeed * dt);
            for (int i = 0; i < _points; i++)
            {
                // Blend with the neighbor slots.
                float at = (i + 0.5f) / PerSlot - 0.5f;
                int near = (int)Math.Round(at);
                Vector4 sum = Vector4.Zero;
                float total = 0;
                for (int s = near - 1; s <= near + 1; s++)
                {
                    float d = (s - at) / 1.1f, k = (float)Math.Exp(-2.2f * d * d);
                    sum += _slotColor[((s % _slots) + _slots) % _slots] * k;
                    total += k;
                }
                _color[i] = Vector4.Lerp(_color[i], sum / total, ease);

                float target = 0;
                if (position != null)
                {
                    float around = (1 - (float)Math.Sin(Angle(i + 0.5f))) / 2; // on the screen: 0 at the bottom, 1 at the top
                    target = levels.At(position.Value, around * (levels.Bands - 1));
                }
                float speed = target > _level[i] ? Rise : Fall;
                _level[i] += (target - _level[i]) * (1 - (float)Math.Exp(-speed * dt));
            }
        }

        public void Draw(ShapeBatch shapes, Vector2 center, float radius)
        {
            for (int i = 0; i < _points; i++)
            {
                int j = (i + 1) % _points;
                float a0 = Angle(i + 0.5f), a1 = Angle(i + 1.5f);
                for (int r = 0; r < Rows; r++)
                {
                    float t0 = r / (float)Rows, t1 = (r + 1) / (float)Rows;
                    shapes.Quad(
                        center + ShapeBatch.Polar(radius * (1 + Width(i) * t0), a0), center + ShapeBatch.Polar(radius * (1 + Width(i) * t1), a0),
                        center + ShapeBatch.Polar(radius * (1 + Width(j) * t1), a1), center + ShapeBatch.Polar(radius * (1 + Width(j) * t0), a1),
                        Shade(i, t0), Shade(i, t1), Shade(j, t1), Shade(j, t0));
                }
            }
        }

        float Angle(float point) => point / _points * MathHelper.TwoPi - MathHelper.PiOver2;

        float Width(int i) => Reach * (0.38f + 0.62f * _level[i]);

        Color Shade(int i, float t)
        {
            Vector4 c = _color[i];
            float w = MathHelper.Clamp(c.W, 0, 1), level = _level[i];
            Vector3 color = w > 0.001f ? Vector3.Lerp(Neutral.ToVector3(), new Vector3(c.X, c.Y, c.Z) / c.W, Math.Min(1, w * 2.5f)) : Neutral.ToVector3();
            float strength = MathHelper.Lerp(0.14f + 0.62f * level, 0.50f + 0.60f * level, w);
            float fade = (float)Math.Exp(-1.5f * t) * (1 - t * t); // ends at zero, so there is no edge
            float light = MathHelper.Clamp(strength * fade, 0, 1);
            color = Vector3.Lerp(color, Vector3.One, 0.30f * light);
            return new Color((byte)(color.X * 255), (byte)(color.Y * 255), (byte)(color.Z * 255), (byte)(light * 255));
        }
    }
}
