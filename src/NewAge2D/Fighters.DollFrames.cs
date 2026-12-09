using System.Reflection;
using HarmonyLib;
using Model.Combat.Animation;
using UnityEngine;

namespace NewAge2D;

internal sealed partial class FighterDoll
{
    private Vector3 Steady(Camera eye, Vector3 at)
    {
        if (eye == null || !eye.orthographic || Screen.height <= 0) return at;
        if (_gliding || (_owner != null && _owner.Initialized && _owner.MoverState != MoverState.Idle)) return at;
        float unit = eye.orthographicSize * 2f / Screen.height;
        if (unit <= 0.0000001f) return at;
        var eyeAt = eye.transform.position;
        var right = eye.transform.right;
        var up = eye.transform.up;
        var forward = eye.transform.forward;
        var local = at - eyeAt;
        float x = Mathf.Round(Vector3.Dot(local, right) / unit) * unit;
        float y = Mathf.Round(Vector3.Dot(local, up) / unit) * unit;
        float z = Vector3.Dot(local, forward);
        return eyeAt + right * x + up * y + forward * z;
    }

    private void Place(Camera eye)
    {
        bool right = Facing(eye);
        _view.flipX = right != Plugin.CfgCombatFlip.Value;
        Face(!_view.flipX);
        var feet = Glide(_container.transform.position);
        Fighters.TowardEye(eye, feet, 1f, out var shift, out float near);
        var facing = eye.transform.rotation;
        float fit = Field.DollSize;
        _view.sortingOrder = Fighters.Layer(eye, feet, _owner != null ? _owner.HexGridPosition : null);
        if (_shade != null) _shade.sortingOrder = _view.sortingOrder - 2;
        transform.rotation = facing;
        transform.localScale = new Vector3(near, near, near) * fit;
        transform.position = Steady(eye, feet + shift);
        Ground(feet, shift);
        Remember();
        FitCapsule(eye);
    }

    private void Remember()
    {
        _worldPosition = transform.position;
        _worldRotation = transform.rotation;
        _worldKnown = true;
    }

    private void BeforeCull(Camera camera)
    {
        if (!_worldKnown || this == null || camera == null) return;
        float angle = Quaternion.Angle(transform.rotation, _worldRotation);
        float shift = Vector3.Distance(transform.position, _worldPosition);
        if (angle < 0.1f && shift < 0.001f)
        {
            if (_shade != null && Vector3.Distance(_shade.transform.position, _shadeAt) > 0.001f)
                _shade.transform.SetPositionAndRotation(_shadeAt, Flat);
            return;
        }
        if (Trace.On && Time.unscaledTime >= _skewLoggedAt && Mine)
        {
            _skewLoggedAt = Time.unscaledTime + 0.2f;
            Trace.Write($"'{Who}' DIAG before frame the doll was knocked by Unity model turn: {angle:0} deg, shift {shift:0.00}, put back");
        }
        transform.SetPositionAndRotation(_worldPosition, _worldRotation);
        if (_shade != null) _shade.transform.SetPositionAndRotation(_shadeAt, Flat);
    }

    private void Prewarm()
    {
        string main = _player != null ? Fighters.WeaponLabel(_player, null) : "fight_right";
        string spare = _player != null ? (Fighters.BothHands(_player) ? Fighters.WeaponLabel(_player, "_left") : null) : "fight_left";
        string weapon = main + "|" + spare;
        if (weapon == _warmedWeapon) return;
        _warmedWeapon = weapon;
        _warmedOnce = true;
        _warm.Clear();
        if (Trace.On) Trace.Write($"'{Who}' warming look {Trace.Look(_look)} and {Trace.Look(_otherLook)}: strike {main}{(spare != null ? ", second hand " + spare : "")}");
        string strike = Keyed(main, out _);
        string second = spare != null ? Keyed(spare, out _) : null;
        if (_labels != null && _labels.ContainsKey("move")) Need("move", false, false, true);
        if (strike != null) Need(strike, false);
        if (second != null) Need(second, false);
        foreach (string label in new[] { "cast", "healing" })
            if (_labels.ContainsKey(label)) Need(label, false);
        Need("stop" + Fighters.Living, false);
        if (_labels.ContainsKey("die")) Need("die", false, false, false, true);
        Need("stop", false, true);
        if (_labels.ContainsKey("move")) Need("move", false, true, !Fighters.Crowd, Fighters.Crowd);
        if (strike != null) Need(strike, false, true, Mine, !Mine);
        if (second != null) Need(second, false, true, Mine, !Mine);
    }

    internal bool Warm
    {
        get
        {
            if (_broken) return true;
            if (!HasPicture || _warmedWeapon == null) return false;
            foreach (string sequence in _warm)
                if (!FrameCache.HasSequence(sequence) && FrameCache.IsPending(sequence)) return false;
            return true;
        }
    }

    private string Keyed(string wanted, out LabelRange range)
    {
        range = default;
        string label = Resolve(wanted);
        if (label == "stop" || !_labels.TryGetValue(_left ? label : Fighters.Mirror(label), out range)) return null;
        int kick = Doll.SlotOf(wanted);
        if (_player == null) kick = 0;
        return kick == 0 ? label : label + "/" + kick;
    }

    private static void Split(string label, out string real, out int kick, out bool alive)
    {
        real = label;
        kick = 0;
        alive = false;
        if (real.EndsWith(Fighters.Living, StringComparison.Ordinal))
        {
            real = real.Substring(0, real.Length - Fighters.Living.Length);
            alive = true;
        }
        int cut = real.IndexOf('/');
        if (cut < 0) return;
        kick = int.TryParse(real.Substring(cut + 1), out int slot) ? slot : 0;
        real = real.Substring(0, cut);
    }

    private string Resolve(string wanted)
    {
        if (_labels.ContainsKey(wanted)) return wanted;
        int cut = wanted.LastIndexOf('_');
        if (cut > 0)
        {
            string spare = "fight" + wanted.Substring(cut);
            if (_labels.ContainsKey(spare)) return spare;
        }
        return "stop";
    }


    private void Decide(out string label, out int frame)
    {
        float now = Time.time;
        if (_playing == null && _queue.Count > 0)
        {
            var queued = _queue.Dequeue();
            Launch(queued.Wanted, queued.Reason, queued.Serial, queued.Request);
        }
        if (_playing != null && !Has(_playing))
        {
            string sequence = FrameCache.SequenceKey(_look, _playing);
            Need(_playing, true);
            float patience = FrameCache.IsPending(sequence) ? 3f : 1.5f;
            if (now - _playRequested <= patience) _playStart = now;
            else
            {
                if (Trace.On) Trace.Write($"'{Who}' action {_playing} DROPPED: frames of look {Trace.Look(_look)} {FrameCache.StateOf(sequence)} for {now - _playRequested:0.0} s already");
                _landedSerial = Math.Max(_landedSerial, _playingSerial);
                _finishedRequest = Math.Max(_finishedRequest, _playingRequest);
                _playing = null;
            }
        }
        if (_playing != null && Has(_playing))
        {
            Measure(now);
            _lastRequested = _playRequested;
            _lastBegan = _playStart;
            int total = FrameCache.CountOf(FrameCache.SequenceKey(PlayLook(_playing), _playing));
            if (total <= 0) total = _playCount;
            int index = (int)((now - _playStart) * _rate * _playScale);
            if (index < total)
            {
                label = _playing;
                frame = index;
                return;
            }
            if (_hold)
            {
                label = _playing;
                frame = total - 1;
                return;
            }
            _landedSerial = Math.Max(_landedSerial, _playingSerial);
            _finishedRequest = Math.Max(_finishedRequest, _playingRequest);
            _playing = null;
            if (_queue.Count > 0)
            {
                var queued = _queue.Dequeue();
                Launch(queued.Wanted, queued.Reason, queued.Serial, queued.Request);
                if (_playing != null)
                {
                    label = _playing;
                    frame = 0;
                    return;
                }
            }
        }

        if (_owner.Dead && _labels.TryGetValue("die", out var dead))
        {
            label = "die";
            frame = dead.Count * _smooth - 1;
            return;
        }

        bool moving = (_owner.Initialized && _owner.MoverState != MoverState.Idle) || _gliding;
        if (moving && _labels.TryGetValue("move", out var move))
        {
            if (!Has("move") && Has("stop"))
            {
                if (_moving || !_glideNoted)
                {
                    _glideNoted = true;
                    if (Trace.On) Trace.Write($"'{Who}' walk frames not ready, gliding in stance");
                }
                _moving = false;
                Need("move", !Fighters.Crowd, false, false, Fighters.Crowd);
                label = "stop";
                frame = 0;
                return;
            }
            _glideNoted = false;
            if (!_moving)
            {
                _moving = true;
                _moveStart = now;
            }
            float step = Fighters.StepSeconds(_owner);
            float boost = !Plugin.FlashSpeed && step > 0.05f ? Mathf.Clamp(27f / 20f / step, 0.25f, 4f) : 1f;
            int cycle = FrameCache.CountOf(FrameCache.SequenceKey(PlayLook("move"), "move"));
            if (cycle <= 0) cycle = move.Count * _smooth;
            label = "move";
            frame = (int)((now - _moveStart) * _rate * boost) % cycle;
            return;
        }
        _moving = false;
        string alive = "stop" + Fighters.Living;
        string living = PlayLook(alive);
        if (living == null || !FrameCache.HasSequence(FrameCache.SequenceKey(living, alive)))
            living = _viewLook != null && _viewLook != _look && FrameCache.HasSequence(FrameCache.SequenceKey(_viewLook, alive)) ? _viewLook : null;
        int count = living != null ? FrameCache.CountOf(FrameCache.SequenceKey(living, alive)) : 0;
        if (count > 1)
        {
            label = alive;
            frame = ((int)(now * _rate) + Mathf.Abs(_owner.UserId)) % count;
            return;
        }
        label = "stop";
        frame = 0;
    }

    private void Need(string label, bool urgent, bool other = false, bool soon = false, bool late = false)
    {
        if (!Waited()) return;
        if (_clip != null && Plugin.Store != null && !Plugin.Store.Ready(_clip))
        {
            if (_files.Add(_clip)) Plugin.Store.Prefetch(new[] { _clip });
            return;
        }
        string look = other ? _otherLook : _look;
        if (look == null) return;
        string sequence = FrameCache.SequenceKey(look, label);
        if (FrameCache.HasSequence(sequence)) return;
        if (!other && Spare(label) != null)
        {
            if (!Settled) return;
            if (label != "stop" && !label.EndsWith(Fighters.Living, StringComparison.Ordinal))
            {
                urgent = false;
                soon = false;
            }
        }
        if (!urgent && !_warm.Contains(sequence)) _warm.Add(sequence);
        if (!FrameCache.BeginSequence(sequence))
        {
            if (urgent && (DollWorker.Promote(sequence) || FrameCache.Hurry(sequence)) && Trace.On) Trace.Write($"'{Who}' order {label} look {Trace.Look(look)} raised to urgent queue");
            return;
        }

        var request = Plan(other ? !_left : _left);
        if (request.Look != look)
        {
            FrameCache.EndSequence(sequence, false);
            if (Trace.On) Trace.Write($"'{Who}' order {label} of look {Trace.Look(look)} recalculated: look is now {Trace.Look(request.Look)}");
            if (other)
            {
                _otherLook = request.Look;
                Need(label, urgent, true, soon, late);
            }
            else Refresh();
            return;
        }
        float ppu = Field.PxPerUnit * request.Scale;
        int generation = FrameCache.Generation;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Split(label, out string real, out int kick, out bool alive);
        if (!request.Left) real = Fighters.Mirror(real);
        int priority = urgent ? 0 : soon ? (Mine ? 0 : 1) : late ? 3 : 2;
        string who = Who;
        if (Trace.On) Trace.Write($"'{who}' order {label}{(real != label.Split('/')[0].TrimEnd('~') ? " (body " + real + ")" : "")} look {Trace.Look(look)}, queue {(priority == 0 ? "urgent" : priority == 1 ? "soon" : priority == 2 ? "background" : "last")}");
        DollWorker.EnqueueSequence(request, real, kick, alive, result => MainThread.Post(() =>
        {
            if (FrameCache.Generation != generation) return;
            bool ok = result.Error == null && result.Frames.Count > 0;
            if (!ok)
            {
                FrameCache.EndSequence(sequence, false);
                if (Trace.On) Trace.Write($"'{who}' {label} look {Trace.Look(look)} NOT DRAWN: {result.Error ?? "no frames"}");
                if (this == null) return;
                if (label == "stop" && look == _look)
                {
                    _broken = true;
                    RestoreModel();
                    Plugin.Log.LogWarning($"[combat] '{_owner?.Login}': {result.Error ?? "no frames"} - keeping 3D");
                }
                else Plugin.Say($"[combat] '{_owner?.Login}': {label}: {result.Error ?? "no frames"}");
                return;
            }
            FrameCache.Remember(look, result.Labels, result.FrameRate);
            FrameCache.SetHit(sequence, result.HitShare);
            if (Trace.On && !float.IsNaN(result.HitShare)) Trace.Write($"'{who}' weapon contact in {label} of look {Trace.Look(look)}: {result.HitShare * 100f:0}% of animation");
            if (label == "stop" || label == "stop" + Fighters.Living)
            {
                var idle = result.Frames[0];
                FrameCache.SetStop(look, float.IsNaN(result.BarY) ? idle.Height * (1f - idle.PivotY) : result.BarY);
                FrameCache.SetHead(look, result.HeadX);
            }
            FrameCache.Store(look, label, sequence, result.Frames, ppu, () =>
            {
                if (this == null || look != _look) return;
                if (_labels == null)
                {
                    _labels = result.Labels;
                    _rate = FrameCache.RateFor(look);
                    if (Plugin.CfgVerbose.Value)
                        foreach (string note in result.Notes) Plugin.Say($"[combat] '{_owner?.Login}': {note}");
                }
                if (!_shown)
                {
                    _shown = true;
                    var first = result.Frames[0];
                    Plugin.Say($"[combat] '{_owner?.Login}': doll shown, {first.Width}x{first.Height}, {ppu:0} px per unit");
                    if (_view == null || _view.sprite == null) Show("stop", 0);
                }
                else if (Plugin.CfgVerbose.Value)
                    Plugin.Say($"[combat] '{_owner?.Login}': {label} ready, frames {result.Frames.Count}");
            }, urgent || soon || (this != null && look == _look && _playing == label));
        }), priority, who, sequence);
    }

    private void Show(string label, int frame)
    {
        string key = FrameCache.FrameKey(_look, label, FrameCache.Source(FrameCache.SequenceKey(_look, label), frame));
        if (key == _shownKey && _view.sprite != null)
        {
            Settle();
            return;
        }
        if (!Waited()) return;
        if (FrameCache.TryGet(key, out var sprite))
        {
            Settle();
            Jumped(label, frame);
            _view.sprite = sprite;
            _viewLook = _look;
            _onSpare = false;
            _shownKey = key;
            if (!_modelHidden) HideModel();
            return;
        }
        Miss(label, frame);
        if (!_onSpare && _viewLook == _look && _view.sprite != null) return;
        string spare = Spare(label) ?? _viewLook;
        if (spare == null || spare == _look) return;
        string stale = FrameCache.FrameKey(spare, label, FrameCache.Source(FrameCache.SequenceKey(spare, label), frame));
        if (stale != _shownKey && FrameCache.TryGet(stale, out var old))
        {
            if (!_fallbackLogged && Trace.On)
            {
                _fallbackLogged = true;
                Trace.Write($"'{Who}' frame {label}:{frame} of look {Trace.Look(_look)} not ready, showing frame of look {Trace.Look(spare)}");
            }
            _view.sprite = old;
            _onSpare = true;
            _shownKey = stale;
        }
    }

    private void Older(string look)
    {
        if (look == null || look == _look || look == _otherLook) return;
        _older.Remove(look);
        _older.Insert(0, look);
        if (_older.Count > 4) _older.RemoveAt(_older.Count - 1);
    }

    private string Spare(string label)
    {
        if (_look == null || label == null) return null;
        bool left = Fighters.FacesLeft(_look);
        if (_viewLook != null && _viewLook != _look && Fighters.FacesLeft(_viewLook) == left && FrameCache.HasSequence(FrameCache.SequenceKey(_viewLook, label))) return _viewLook;
        foreach (string look in _older)
            if (Fighters.FacesLeft(look) == left && FrameCache.HasSequence(FrameCache.SequenceKey(look, label))) return look;
        return null;
    }

    private string PlayLook(string label)
    {
        if (label == null || _look == null || FrameCache.HasSequence(FrameCache.SequenceKey(_look, label))) return _look;
        return Spare(label) ?? _look;
    }

    private bool Has(string label) => label != null && _look != null && FrameCache.HasSequence(FrameCache.SequenceKey(PlayLook(label), label));

    private void Jumped(string label, int frame)
    {
        _fallbackLogged = false;
        if (Trace.On && _shownLabel == label)
        {
            if (_shownLook != _look)
                Trace.Write($"'{Who}' frame {label}:{frame} changed look {Trace.Look(_shownLook)} → {Trace.Look(_look)}");
            else if (label == "move")
            {
                int cycle = Math.Max(1, FrameCache.CountOf(FrameCache.SequenceKey(_look, label)));
                int step = ((frame - _shownFrame) % cycle + cycle) % cycle;
                if (step > 3) Trace.Write($"'{Who}' walk skipped {_shownFrame} → {frame} ({step} frames)");
            }
        }
        _shownLabel = label;
        _shownFrame = frame;
        _shownLook = _look;
    }

    private void Miss(string label, int frame)
    {
        float now = Time.unscaledTime;
        if (_missSince <= 0f)
        {
            _missSince = now;
            _missLogged = false;
            _missWhat = $"{label}:{frame} look {Trace.Look(_look)}";
            return;
        }
        if (_missLogged || now - _missSince < 1f || !Trace.On) return;
        _missLogged = true;
        Trace.Write($"'{Who}' frame {_missWhat} NOT READY for 1 s, on screen {(_view.sprite != null ? "old frame of look " + Trace.Look(_viewLook) : "nothing")}, sequence {FrameCache.StateOf(FrameCache.SequenceKey(_look, label))}");
    }

    private void Settle()
    {
        if (_missSince <= 0f) return;
        float waited = Time.unscaledTime - _missSince;
        _missSince = 0f;
        if (waited >= 0.15f && Trace.On) Trace.Write($"'{Who}' frame {_missWhat} arrived after {waited * 1000f:0} ms");
    }
}
