using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using BepInEx.Logging;

namespace NewAgeShared
{
    internal sealed class Tape : IDisposable
    {
        private struct Line
        {
            internal DateTime At;
            internal LogLevel Level;
            internal string Text;
        }

        private const int NapMs = 250;
        private const int Crowd = 256;
        private const int Most = 50000;

        private readonly object _queue = new object();
        private readonly object _disk = new object();
        private readonly AutoResetEvent _bell = new AutoResetEvent(false);
        private readonly string _path;
        private readonly string _old;
        private readonly long _limit;
        private readonly Action<string> _blame;

        private List<Line> _fresh = new List<Line>(Crowd);
        private List<Line> _taken = new List<Line>(Crowd);
        private StreamWriter _writer;
        private bool _stuck;
        private bool _blamed;
        private int _lost;
        private volatile bool _done;

        internal Tape(string path, string old, long limit, string first, Action<string> blame)
        {
            _path = path;
            _old = old;
            _limit = limit;
            _blame = blame;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var info = new FileInfo(path);
            if (info.Exists && info.Length > limit) Rotate();
            Open();
            _writer.WriteLine(first);
            _writer.Flush();
            new Thread(Spin) { IsBackground = true, Name = "New Age journal" }.Start();
        }

        internal static bool Important(LogLevel level) => (level & (LogLevel.Warning | LogLevel.Error | LogLevel.Fatal)) != 0;

        internal void Add(LogLevel level, string text)
        {
            bool ring;
            lock (_queue)
            {
                if (_done) return;
                if (_fresh.Count >= Most) { _lost++; return; }
                _fresh.Add(new Line { At = DateTime.UtcNow, Level = level, Text = text });
                ring = _fresh.Count == Crowd || Important(level);
            }
            if (ring) _bell.Set();
        }

        internal void Nudge() => _bell.Set();

        internal void Flush()
        {
            string trouble = null;
            lock (_disk)
            {
                int lost;
                lock (_queue)
                {
                    var spare = _taken;
                    _taken = _fresh;
                    _fresh = spare;
                    lost = _lost;
                    _lost = 0;
                }
                if (_taken.Count == 0) return;
                try { if (_writer != null) Write(lost, ref trouble); }
                catch (Exception e) { trouble = "log write failed: " + e.Message; }
                _taken.Clear();
            }
            if (trouble == null || _blamed) return;
            _blamed = true;
            _blame(trouble);
        }

        public void Dispose()
        {
            lock (_queue) _done = true;
            _bell.Set();
            Flush();
            lock (_disk)
            {
                try { _writer?.Dispose(); }
                catch (IOException) { }
                _writer = null;
            }
        }

        private void Spin()
        {
            while (!_done)
            {
                _bell.WaitOne(NapMs);
                Flush();
            }
        }

        private void Write(int lost, ref string trouble)
        {
            foreach (var line in _taken)
            {
                _writer.Write(line.At.ToLocalTime().ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture));
                _writer.Write(" [");
                _writer.Write(line.Level);
                _writer.Write("] ");
                _writer.WriteLine(line.Text);
            }
            if (lost > 0) _writer.WriteLine("===== " + lost + " lines lost, the disk could not keep up =====");
            _writer.Flush();
            if (_stuck || _writer.BaseStream.Length <= _limit) return;
            _writer.Dispose();
            _writer = null;
            try { Rotate(); }
            catch (Exception e)
            {
                _stuck = true;
                trouble = "old log was not renamed (" + e.Message + "), writing on to the same file";
            }
            Open();
        }

        private void Open() => _writer = new StreamWriter(_path, true, new UTF8Encoding(false));

        private void Rotate()
        {
            if (File.Exists(_old)) File.Delete(_old);
            File.Move(_path, _old);
        }
    }
}
