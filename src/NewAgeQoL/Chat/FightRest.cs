namespace NewAgeQoL
{
    internal sealed class FightRest
    {
        internal const int Rows = 4;
        internal const float Longest = 5f;

        private readonly long[] _now = new long[Rows];
        private readonly long[] _top = new long[Rows];
        private float _till;
        private bool _inside;
        private bool _real;

        internal long Now(int row) => _now[row];

        internal long Top(int row) => _top[row];

        internal void Keep(int row, long now, long top)
        {
            _now[row] = now;
            _top[row] = top;
        }

        internal void Stay(float at)
        {
            if (!_inside)
            {
                _inside = true;
                _real = false;
            }
            _till = at + Longest;
        }

        internal void Result()
        {
            _real = false;
        }

        internal void Numbers()
        {
            _real = true;
        }

        internal bool Holds(float at)
        {
            _inside = false;
            if (!_real && at < _till) return true;
            _till = 0f;
            return false;
        }
    }
}
