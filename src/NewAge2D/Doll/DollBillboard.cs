using UnityEngine;

namespace NewAge2D;

internal sealed class DollBillboard : MonoBehaviour
{
    private const string Alive = "window";
    private const float AskAgain = 5f;
    private const float Rate = (float)Doll.StageRate;

    private static string _hot;
    private static float _hotAt;

    public Camera Eye;
    public Transform Body;
    public DollStage Stage;
    public Material Skin;

    private SpriteRenderer _view;
    private Sprite _still;
    private DollSpan _span;
    private float _size = 1f;
    private bool _baseKnown;
    private bool _baseFront;

    private DollRequest _request;
    private string _look;
    private volatile string _sequence;
    private float _askAt;
    private float _began;
    private int _frame = -1;

    internal static void AddHot(HashSet<string> hot)
    {
        if (_hot != null && Time.unscaledTime - _hotAt < 1f) hot.Add(_hot);
    }

    private void Awake()
    {
        _view = GetComponent<SpriteRenderer>();
    }

    private void OnDestroy()
    {
        Discard(_still);
        if (Skin != null) Destroy(Skin);
    }

    private static void Discard(Sprite sprite)
    {
        if (sprite == null) return;
        if (sprite.texture != null) Destroy(sprite.texture);
        Destroy(sprite);
    }

    internal void Dress(Sprite still, DollRequest request, DollSpan span, float size)
    {
        var old = _still;
        _still = still;
        _span = span;
        _size = size;
        _request = request;
        _look = request.Look;
        _sequence = FrameCache.SequenceKey(_look, Alive);
        _askAt = 0f;
        Rest();
        Discard(old);
    }

    private void Rest()
    {
        _view.sprite = _still;
        _frame = -1;
    }

    private void LateUpdate()
    {
        if (Eye == null || _view == null) return;
        Play();
        transform.rotation = Eye.transform.rotation;
        if (Body == null) return;
        bool front = Vector3.Dot(Body.forward, Eye.transform.forward) < 0f;
        if (!_baseKnown)
        {
            _baseKnown = true;
            _baseFront = front;
        }
        _view.flipX = front != _baseFront;
        Fit();
    }

    private void Play()
    {
        if (_view.sprite == null) Rest();
        string sequence = _sequence;
        if (sequence == null) return;
        float now = Time.unscaledTime;
        _hot = sequence;
        _hotAt = now;
        bool whole = FrameCache.HasSequence(sequence);
        if (!whole) Ask(sequence, now);
        int count = whole ? FrameCache.CountOf(sequence) : FrameCache.Grown(sequence);
        if (count < 2)
        {
            if (_frame >= 0) Rest();
            return;
        }
        if (_frame < 0) _began = now;
        int step = (int)((now - _began) * Rate);
        if (whole) step %= count;
        else if (step >= count)
        {
            step = count - 1;
            _began = now - step / Rate;
        }
        int frame = FrameCache.Source(sequence, step);
        if (frame == _frame || !FrameCache.TryGet(FrameCache.FrameKey(_look, Alive, frame), out var sprite)) return;
        _view.sprite = sprite;
        _frame = frame;
    }

    private void Ask(string sequence, float now)
    {
        if (now < _askAt || !FrameCache.BeginSequence(sequence)) return;
        _askAt = now + AskAgain;
        var request = _request;
        string look = _look;
        int generation = FrameCache.Generation;
        DollPicture last = null;
        DollWorker.Run(
            () => Doll.RenderSequence(request, DollWorker.Store, "stop", 0, true, (index, picture) =>
            {
                if (_sequence != sequence) throw new OperationCanceledException();
                bool again = ReferenceEquals(picture, last);
                last = picture;
                MainThread.Post(() =>
                {
                    if (FrameCache.Generation == generation) FrameCache.Append(look, Alive, sequence, index, again, picture, WindowDoll.PixelsPerUnit);
                });
            }),
            result => MainThread.Post(() =>
            {
                if (FrameCache.Generation != generation) return;
                if (result is DollSequence { Error: null } live)
                {
                    Plugin.Say($"[doll] window loop ready: {live.Frames.Count} frames");
                    FrameCache.Seal(sequence);
                    return;
                }
                FrameCache.EndSequence(sequence, false);
                if (result is OperationCanceledException) return;
                if (_sequence == sequence) _sequence = null;
                Plugin.Log.LogWarning("[doll] window loop not drawn, the doll stays still: " + ((result as DollSequence)?.Error ?? result?.ToString()));
            }), 1);
    }

    private void Fit()
    {
        var self = transform;
        self.localScale = new Vector3(_size, _size, 1f);
        self.localPosition = Vector3.zero;
        var span = _view.flipX ? _span.Mirrored : _span;
        if (span.Empty) return;
        const float unit = WindowDoll.PixelsPerUnit;
        Vector3 worldLow = self.TransformPoint(new Vector3(span.Left / unit, span.Low / unit, 0f));
        Vector3 worldHigh = self.TransformPoint(new Vector3(span.Right / unit, span.High / unit, 0f));
        Vector3 low = Eye.WorldToViewportPoint(worldLow);
        Vector3 high = Eye.WorldToViewportPoint(worldHigh);
        Vector3 pivot = Eye.WorldToViewportPoint(self.position);
        float wide = high.x - low.x;
        float tall = high.y - low.y;
        if (low.z <= 0f || high.z <= 0f || wide <= 1e-4f || tall <= 1e-4f) return;
        span.Fit(wide / (span.Right - span.Left), tall / (span.High - span.Low), Stage != null ? Stage.Room(Eye) : DollRoom.Whole, out float shrink, out float x, out float y);
        self.localScale = new Vector3(_size * shrink, _size * shrink, 1f);
        var eye = Eye.transform;
        Vector3 across = worldHigh - worldLow;
        self.position += eye.right * ((x - pivot.x) * Vector3.Dot(across, eye.right) / wide) + eye.up * ((y - pivot.y) * Vector3.Dot(across, eye.up) / tall);
    }
}
