using System;
using System.Collections.Generic;
using UnityEngine;

namespace NewAgeQoL
{
    internal sealed class GifMovie
    {
        private const int Biggest = 1280;
        private const int MostFrames = 900;

        private sealed class Frame
        {
            internal int Left, Top, W, H;
            internal byte[] Codes;
            internal Color32[] Table;
            internal int Clear = -1;
            internal int Dispose;
            internal float Delay;
        }

        internal int Width { get; private set; }
        internal int Height { get; private set; }
        internal int Count => _frames.Count;

        private readonly List<Frame> _frames = new List<Frame>();
        private Color32[] _canvas;
        private Color32[] _saved;
        private int _at = -1;

        internal static GifMovie Read(byte[] data)
        {
            if (data == null || data.Length < 13 || data[0] != 'G' || data[1] != 'I' || data[2] != 'F') return null;
            var movie = new GifMovie { Width = Gif.Word(data, 6), Height = Gif.Word(data, 8) };
            if (movie.Width <= 0 || movie.Height <= 0 || movie.Width > Biggest || movie.Height > Biggest) return null;
            int flags = data[10];
            int at = 13;
            Color32[] global = null;
            if ((flags & 0x80) != 0)
            {
                int size = 2 << (flags & 7);
                global = Gif.Palette(data, at, size);
                at += size * 3;
            }
            int clear = -1, dispose = 0;
            float delay = 0.1f;
            while (at < data.Length && movie._frames.Count < MostFrames)
            {
                int kind = data[at++];
                if (kind == 0x3B) break;
                if (kind == 0x21)
                {
                    if (at >= data.Length) break;
                    int label = data[at++];
                    if (label == 0xF9 && at + 4 < data.Length)
                    {
                        int packedExt = data[at + 1];
                        dispose = (packedExt >> 2) & 7;
                        clear = (packedExt & 1) != 0 ? data[at + 4] : -1;
                        int hundredths = Gif.Word(data, at + 2);
                        delay = hundredths <= 1 ? 0.1f : hundredths / 100f;
                    }
                    at = Gif.Skip(data, at);
                    continue;
                }
                if (kind != 0x2C || at + 9 > data.Length) break;
                var frame = new Frame
                {
                    Left = Gif.Word(data, at),
                    Top = Gif.Word(data, at + 2),
                    W = Gif.Word(data, at + 4),
                    H = Gif.Word(data, at + 6),
                    Clear = clear,
                    Dispose = dispose,
                    Delay = delay,
                };
                int packed = data[at + 8];
                at += 9;
                frame.Table = global;
                if ((packed & 0x80) != 0)
                {
                    int size = 2 << (packed & 7);
                    frame.Table = Gif.Palette(data, at, size);
                    at += size * 3;
                }
                if (frame.Table == null || frame.W <= 0 || frame.H <= 0 || at >= data.Length) break;
                int least = data[at++];
                if (least < 2 || least > 11) break;
                var codes = Gif.Lzw(Gif.Gather(data, ref at), least, frame.W * frame.H);
                if ((packed & 0x40) != 0)
                {
                    int[] rows = Gif.Rows(frame.H, true);
                    var ordered = new byte[codes.Length];
                    for (int r = 0; r < frame.H; r++)
                        Buffer.BlockCopy(codes, r * frame.W, ordered, rows[r] * frame.W, frame.W);
                    codes = ordered;
                }
                frame.Codes = codes;
                movie._frames.Add(frame);
                clear = -1;
                dispose = 0;
                delay = 0.1f;
            }
            if (movie._frames.Count == 0) return null;
            movie._canvas = new Color32[movie.Width * movie.Height];
            return movie;
        }

        internal Texture2D MakeTexture()
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            _at = -1;
            Array.Clear(_canvas, 0, _canvas.Length);
            Next(texture);
            return texture;
        }

        internal float Next(Texture2D texture)
        {
            if (_at >= 0)
            {
                var was = _frames[_at];
                if (was.Dispose == 2) Wipe(was);
                else if (was.Dispose == 3 && _saved != null) Array.Copy(_saved, _canvas, _canvas.Length);
            }
            _at = (_at + 1) % _frames.Count;
            if (_at == 0 && _frames.Count > 1) Array.Clear(_canvas, 0, _canvas.Length);
            var frame = _frames[_at];
            if (frame.Dispose == 3)
            {
                if (_saved == null) _saved = new Color32[_canvas.Length];
                Array.Copy(_canvas, _saved, _canvas.Length);
            }
            Paint(frame);
            texture.SetPixels32(_canvas);
            texture.Apply(false);
            return frame.Delay;
        }

        private void Paint(Frame frame)
        {
            var table = frame.Table;
            for (int y = 0; y < frame.H; y++)
            {
                int cy = frame.Top + y;
                if (cy >= Height) break;
                int row = (Height - 1 - cy) * Width;
                int from = y * frame.W;
                for (int x = 0; x < frame.W; x++)
                {
                    int cx = frame.Left + x;
                    if (cx >= Width) break;
                    int index = frame.Codes[from + x];
                    if (index == frame.Clear || index >= table.Length) continue;
                    _canvas[row + cx] = table[index];
                }
            }
        }

        private void Wipe(Frame frame)
        {
            for (int y = 0; y < frame.H; y++)
            {
                int cy = frame.Top + y;
                if (cy >= Height) break;
                int row = (Height - 1 - cy) * Width;
                for (int x = 0; x < frame.W; x++)
                {
                    int cx = frame.Left + x;
                    if (cx >= Width) break;
                    _canvas[row + cx] = default(Color32);
                }
            }
        }
    }
}
