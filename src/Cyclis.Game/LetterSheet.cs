using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace Cyclis.Game
{
    /// <summary>
    /// The letters of the game font (Days One), drawn once by tools/make_font.py onto one sheet.
    /// Embedded, so desktop and web load it the same way.
    /// </summary>
    public sealed class LetterSheet
    {
        public struct Glyph
        {
            public float Advance, Left, Top; // in sheet pixels; Left and Top from the pen on the baseline
            public int X, Y, Width, Height;   // the place on the sheet
        }

        /// <summary>The fully covered block in the corner of the sheet, for plain shapes.</summary>
        public const int White = 8;

        readonly Dictionary<char, Glyph> _glyphs = new Dictionary<char, Glyph>();
        readonly Dictionary<int, float> _kerning = new Dictionary<int, float>();

        public int Width { get; }
        public int Height { get; }
        public float Cap { get; }           // cap height in sheet pixels
        public byte[] Coverage { get; }     // one byte per pixel, row by row

        static LetterSheet _font;
        public static LetterSheet Font => _font ??= new LetterSheet("letters.font");

        LetterSheet(string name)
        {
            using Stream stream = typeof(LetterSheet).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException("Font is not embedded: " + name);
            using var reader = new BinaryReader(stream);
            if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != "CYFT" || reader.ReadInt32() != 1)
                throw new InvalidDataException(name);
            Width = reader.ReadInt32();
            Height = reader.ReadInt32();
            Cap = reader.ReadSingle();
            for (int n = reader.ReadInt32(); n > 0; n--)
            {
                char c = (char)reader.ReadInt32();
                _glyphs[c] = new Glyph
                {
                    Advance = reader.ReadSingle(),
                    X = reader.ReadInt16(), Y = reader.ReadInt16(), Width = reader.ReadInt16(), Height = reader.ReadInt16(),
                    Left = reader.ReadSingle(), Top = reader.ReadSingle(),
                };
            }
            for (int n = reader.ReadInt32(); n > 0; n--)
            {
                int a = reader.ReadInt32(), b = reader.ReadInt32();
                _kerning[a << 16 | b] = reader.ReadSingle();
            }
            Coverage = new byte[Width * Height];
            using var unzip = new ZLibStream(stream, CompressionMode.Decompress);
            int read = 0;
            while (read < Coverage.Length)
            {
                int got = unzip.Read(Coverage, read, Coverage.Length - read);
                if (got == 0) throw new InvalidDataException(name + " is cut short");
                read += got;
            }
        }

        public bool TryGet(char c, out Glyph glyph) => _glyphs.TryGetValue(c, out glyph);

        public float Kerning(char a, char b) => _kerning.TryGetValue(a << 16 | b, out float k) ? k : 0;

        /// <summary>Width of the text in sheet pixels.</summary>
        public float Measure(string text)
        {
            float width = 0;
            for (int i = 0; i < text.Length; i++)
            {
                width += Advance(text[i]);
                if (i > 0) width += Kerning(text[i - 1], text[i]);
            }
            return width;
        }

        public float Advance(char c) => _glyphs.TryGetValue(c, out Glyph g) ? g.Advance : _glyphs[' '].Advance;

        // English words with Cyrillic letters that look alike, for the Soviet look.
        static readonly Dictionary<char, char> LookAlike = new Dictionary<char, char>
        {
            ['R'] = 'Я', ['N'] = 'И', ['A'] = 'Д', ['W'] = 'Ш', ['U'] = 'Ц',
        };

        public static string CyrillicLook(string text)
        {
            var chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (LookAlike.TryGetValue(chars[i], out char c)) chars[i] = c;
            return new string(chars);
        }
    }
}
