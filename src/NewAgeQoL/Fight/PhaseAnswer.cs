using System;

namespace NewAgeQoL
{
    internal enum PhaseStep
    {
        Wait,
        Held,
        Again
    }

    internal sealed class PhaseAnswer
    {
        internal const float Floor = 3.5f;
        internal const int MostTries = 2;
        private const float FirstWait = 1.5f;
        private const float NextWait = 4f;

        private readonly float _startAt;
        private bool _over;
        private bool _closed;
        private bool _held;
        private float _quietAt = -1f;
        private float _sentAt = -1f;
        private int _tries;

        internal PhaseAnswer(float now) { _startAt = now; }

        internal int Tries => _tries;

        internal float Age(float now) => now - _startAt;

        internal void Over() => _over = true;

        internal void Close() => _closed = true;

        internal bool Hold(float now)
        {
            if (_closed || Age(now) >= Floor) return false;
            _held = true;
            return true;
        }

        internal void Sent(float now)
        {
            _held = false;
            _sentAt = now;
        }

        internal void Repeated() => _tries++;

        internal PhaseStep Step(float now, bool playing)
        {
            if (playing)
            {
                _held = false;
                _quietAt = -1f;
                return PhaseStep.Wait;
            }
            if (_quietAt < 0f) _quietAt = now;
            if (_closed || !_over || Age(now) < Floor) return PhaseStep.Wait;
            if (_held) return PhaseStep.Held;
            if (_tries >= MostTries) return PhaseStep.Wait;
            float due = Math.Max(_quietAt, _sentAt) + (_tries == 0 ? FirstWait : NextWait);
            return now >= due ? PhaseStep.Again : PhaseStep.Wait;
        }
    }
}
