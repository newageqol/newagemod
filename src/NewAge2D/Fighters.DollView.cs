using System.Reflection;
using HarmonyLib;
using Model.Combat.Animation;
using UnityEngine;

namespace NewAge2D;

internal sealed partial class FighterDoll
{
    private void LateUpdate()
    {
        if (_failedAt >= 0f && Time.unscaledTime - _failedAt < 1f) return;
        try
        {
            Tick();
            Watch();
            _failedAt = -1f;
        }
        catch (Exception ex)
        {
            _failedAt = Time.unscaledTime;
            if (_failed) return;
            _failed = true;
            Plugin.Log.LogError($"[combat] '{_owner?.Login}': doll broke: {ex}");
            if (Trace.On) Trace.Write($"'{Who}' doll BROKE: {ex.GetType().Name} {ex.Message}");
        }
    }

    private void Watch()
    {
        if (!Trace.On) return;
        bool visible = _view != null && _view.sprite != null && _view.enabled && gameObject.activeInHierarchy;
        if (visible != _wasVisible)
        {
            _wasVisible = visible;
            Trace.Write($"'{Who}' doll {(visible ? "appeared" : "VANISHED")}: label {_lastLabel ?? "-"}, look on screen {Trace.Look(_viewLook)}, wanted look {Trace.Look(_look)}, 3D {(_modelHidden ? "hidden" : "not hidden")}");
        }
        if (_owner == null || !_owner.Initialized) return;
        var mover = _owner.MoverState;
        if (mover != _lastMover || _gliding != _lastGliding)
        {
            Trace.Write($"'{Who}' movement {_lastMover}{(_lastGliding ? "+glide" : "")} → {mover}{(_gliding ? "+glide" : "")}, move frames {FrameCache.StateOf(FrameCache.SequenceKey(_look, "move"))}");
            _lastMover = mover;
            _lastGliding = _gliding;
        }
    }

    private static (float X, float Y, float A)[] BuildRing()
    {
        float[] radii = { 2f, 4f, 6f };
        float[] alphas = { 0.5f, 0.3f, 0.15f };
        const int around = 8;
        var ring = new (float X, float Y, float A)[radii.Length * around];
        for (int r = 0; r < radii.Length; r++)
            for (int i = 0; i < around; i++)
            {
                float angle = (i + r * 0.5f) * Mathf.PI * 2f / around;
                ring[r * around + i] = (Mathf.Cos(angle) * radii[r], Mathf.Sin(angle) * radii[r], alphas[r]);
            }
        return ring;
    }

    internal void Glow(bool on)
    {
        _hover = on;
        Halo();
    }

    internal void Threat(bool on)
    {
        if (_threat == on) return;
        _threat = on;
        Halo();
    }

    internal void Chosen(bool on, Color paint)
    {
        _chosenPaint = paint;
        if (_chosen == on) return;
        _chosen = on;
        Halo();
    }

    private void Halo()
    {
        if (!_hover && !_threat && !_chosen)
        {
            DropHalo();
            return;
        }
        if (_halo != null) return;
        var shader = Shader.Find("UI/Default");
        if (shader == null) return;
        _haloSkin = new Material(shader);
        _haloSkin.SetColor("_TextureSampleAdd", new Color(1f, 1f, 1f, 0f));
        _halo = new SpriteRenderer[Ring.Length];
        for (int i = 0; i < Ring.Length; i++)
        {
            var go = new GameObject("NewAge2D.Glow");
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = _haloSkin;
            _halo[i] = renderer;
        }
        SyncHalo();
    }

    private void SyncHalo()
    {
        if (_halo == null || _view == null) return;
        var sprite = _view.sprite;
        bool shown = sprite != null && _view.enabled;
        float unit = sprite != null && sprite.pixelsPerUnit > 0f ? 1f / sprite.pixelsPerUnit : 0.01f;
        float alpha = _view.color.a;
        for (int i = 0; i < _halo.Length; i++)
        {
            var renderer = _halo[i];
            if (renderer == null) continue;
            if (renderer.enabled != shown) renderer.enabled = shown;
            if (!shown) continue;
            if (renderer.sprite != sprite) renderer.sprite = sprite;
            if (renderer.flipX != _view.flipX) renderer.flipX = _view.flipX;
            if (renderer.sortingLayerID != _view.sortingLayerID) renderer.sortingLayerID = _view.sortingLayerID;
            int order = _view.sortingOrder - 1;
            if (renderer.sortingOrder != order) renderer.sortingOrder = order;
            var at = new Vector3(Ring[i].X * unit, Ring[i].Y * unit, 0f);
            if (renderer.transform.localPosition != at) renderer.transform.localPosition = at;
            var paint = _hover ? NewAge2D.Glow.Paint : _chosen ? _chosenPaint : NewAge2D.Glow.Reach;
            var tint = new Color(paint.r, paint.g, paint.b, Ring[i].A * alpha * (_hover || _chosen ? 1f : NewAge2D.Glow.Pulse));
            if (renderer.color != tint) renderer.color = tint;
        }
    }

    private void DropHalo()
    {
        if (_halo != null)
            foreach (var renderer in _halo)
                if (renderer != null) Destroy(renderer.gameObject);
        _halo = null;
        if (_haloSkin != null) Destroy(_haloSkin);
        _haloSkin = null;
    }

    internal bool HasPicture => _view != null && _view.sprite != null;

    internal bool Covers(Camera eye, Vector2 mouse)
    {
        if (eye == null || _view == null || !_view.enabled || _view.sprite == null) return false;
        var sprite = _view.sprite;
        var place = _view.transform;
        var ray = eye.ScreenPointToRay(mouse);
        var sheet = new Plane(place.forward, place.position);
        if (!sheet.Raycast(ray, out float along)) return false;
        var local = place.InverseTransformPoint(ray.GetPoint(along));
        if (_view.flipX) local.x = -local.x;
        var box = sprite.bounds;
        if (box.size.x <= 0f || box.size.y <= 0f) return false;
        float u = (local.x - box.min.x) / box.size.x;
        float v = (local.y - box.min.y) / box.size.y;
        if (u < 0f || u > 1f || v < 0f || v > 1f) return false;
        var shape = FrameCache.ShapeOf(sprite);
        return shape == null || shape.At(u, v);
    }

    internal bool Broken => _broken;

    internal void AddHot(HashSet<string> hot)
    {
        Keep(hot, _look);
        Keep(hot, _viewLook);
        if (_playing == null) return;
        if (_look != null) hot.Add(FrameCache.SequenceKey(_look, _playing));
        if (_viewLook != null) hot.Add(FrameCache.SequenceKey(_viewLook, _playing));
    }

    private static void Keep(HashSet<string> hot, string look)
    {
        if (look == null) return;
        hot.Add(FrameCache.SequenceKey(look, "stop"));
        hot.Add(FrameCache.SequenceKey(look, "move"));
    }

    internal string ViewLook => _viewLook;

    private bool Settled => (_needs.Count == 0 && _files.Count == 0) || Time.unscaledTime - _lookSince > 2f;

    private bool Mine
    {
        get
        {
            var me = Fighters.Combat()?.MyCharacter;
            return me != null && _owner != null && me.UserId == _owner.UserId;
        }
    }

    private void Face(bool left)
    {
        if (left == _left) return;
        _left = left;
        if (_look == null) return;
        string was = _look;
        _look = _otherLook ?? Plan().Look;
        _otherLook = was;
        _warmedWeapon = null;
        if (Trace.On) Trace.Write($"'{Who}' turn {(left ? "left" : "right")}: look {Trace.Look(was)} → {Trace.Look(_look)}, stop frames {FrameCache.StateOf(FrameCache.SequenceKey(_look, "stop"))}, move {FrameCache.StateOf(FrameCache.SequenceKey(_look, "move"))}");
    }

    private void Tick()
    {
        if (_owner == null || _container == null)
        {
            Destroy(gameObject);
            return;
        }
        if (Time.unscaledTime >= _ownerCheckAt)
        {
            _ownerCheckAt = Time.unscaledTime + 0.5f;
            var combat = Fighters.Combat();
            if (combat != null && (!combat.Characters.TryGetValue(_owner.UserId, out var current) || !ReferenceEquals(current, _owner)))
            {
                if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] '{_owner.Login}': character replaced or removed, doll taken off");
                if (Trace.On) Trace.Write($"'{Who}' character replaced or removed from fight, doll taken off");
                Destroy(gameObject);
                return;
            }
            if (!_owner.Initialized)
            {
                if (_orphanedAt <= 0f) _orphanedAt = Time.unscaledTime;
                else if (Time.unscaledTime - _orphanedAt > 1.5f)
                {
                    if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] '{_owner.Login}': model removed by game, doll taken off");
                    if (Trace.On) Trace.Write($"'{Who}' model removed by game 1.5 s ago, doll taken off");
                    Destroy(gameObject);
                    return;
                }
            }
            else _orphanedAt = 0f;
        }
        if (_owner.Initialized && !_owner.Dead) _sawAlive = true;
        if (_broken)
        {
            FreeCapsule();
            return;
        }
        var view = CombatView.Get();
        var eye = view != null ? view.CombatCamera : Camera.main;
        if (eye != null) Place(eye);
        if (_nextLook != null && Time.unscaledTime >= _nextLookAt) Refresh();
        if (_needs.Count > 0 && Time.unscaledTime >= _askAt)
        {
            _askAt = Time.unscaledTime + 10f;
            foreach (int thingId in _needs) ThingImages.Ask(thingId);
        }
        if (_labels == null)
        {
            _labels = FrameCache.LabelsFor(_look);
            if (_labels == null)
            {
                if (Time.unscaledTime >= _retryAt)
                {
                    _retryAt = Time.unscaledTime + 0.5f;
                    Need("stop", true);
                }
                return;
            }
            _rate = FrameCache.RateFor(_look);
            Appear();
            if (_pending != null)
            {
                string pending = _pending;
                _pending = null;
                Launch(pending, "deferred", _pendingSerial, _pendingRequest);
            }
        }
        Appear();
        if (_shown && (Settled || !_warmedOnce) && Time.unscaledTime - _lookSince >= 0.2f && !(_playing == "prizuv" && !Has("prizuv"))) Prewarm();
        Decide(out string label, out int frame);
        if (label != _lastLabel)
        {
            if (Trace.On) Trace.Write($"'{Who}' label {_lastLabel ?? "-"} → {label}, frames {FrameCache.StateOf(FrameCache.SequenceKey(_look, label))}, look {Trace.Look(_look)}");
            _lastLabel = label;
        }
        Need(label, true);
        if (label != "stop" && Settled) Need("stop", true);
        if (label == "stop") Need("stop" + Fighters.Living, !Fighters.Crowd, false, false, Fighters.Crowd);
        Show(label, frame);
        float alpha = _appear || (_playing == "prizuv" && !Has("prizuv")) ? 0f : 1f;
        if (_fade && HasPicture)
        {
            if (_fadeFrom < 0f) _fadeFrom = Time.time;
            alpha = Mathf.Clamp01((Time.time - _fadeFrom) / 0.5f);
            if (alpha >= 1f) _fade = false;
        }
        alpha *= TeleportAlpha;
        var tint = Field.DayTint;
        var paint = new Color(tint.r, tint.g, tint.b, alpha);
        if (_view.color != paint) _view.color = paint;
        if (_skin != null)
        {
            float lift = Arena3D.Any ? 1f / Mathf.Max(0.3f, ArenaPost.Gain) : 1f;
            var boost = new Color(lift, lift, lift, 1f);
            if (_skin.color != boost) _skin.color = boost;
        }
        SyncHalo();
        if (Passing != null)
        {
            try { Passing.Sync(); }
            catch (Exception ex) { Plugin.Log.LogWarning("[death fx] frame: " + ex.Message); Unpass(); }
        }
        if (_rebirth != null)
        {
            try
            {
                _rebirth.Sync();
                if (_rebirth.Done) Unborn();
            }
            catch (Exception ex) { Plugin.Log.LogWarning("[death fx] rebirth frame: " + ex.Message); Unborn(); }
        }
        Diagnose(label, frame);
    }

    private void Diagnose(string label, int frame)
    {
        if (!Trace.On || _view == null || !Mine) return;
        bool flip = _view.flipX;
        int order = _view.sortingOrder;
        bool sprite = _view.sprite != null;
        bool moving = _owner.Initialized && (_owner.MoverState != MoverState.Idle || _gliding);
        if (_diagReady && (moving || _moving))
        {
            string at = $"{label}:{frame}, look {Trace.Look(_look)}, move {_owner.MoverState}{(_gliding ? "+glide" : "")}";
            if (flip != _diagFlip) Trace.Write($"'{Who}' DIAG doll mirroring changed to {(flip ? "flipX" : "no flipX")} ({at})");
            if (Mathf.Abs(order - _diagOrder) > 128) Trace.Write($"'{Who}' DIAG draw order {_diagOrder} → {order} ({at})");
            float jump = Vector3.Distance(_feet, _diagFeet);
            if (jump > 0.15f) Trace.Write($"'{Who}' DIAG feet jumped by {jump:0.00} ({at})");
            if (_lastTurned != _diagTurned) Trace.Write($"'{Who}' DIAG Unity model turn while moving → {(_lastTurned ? "right" : "left")}, doll faces {(_facingRight ? "right" : "left")} ({at})");
            if (sprite != _diagSprite) Trace.Write($"'{Who}' DIAG sprite {(sprite ? "appeared" : "VANISHED")} ({at})");
            if (Time.unscaledTime >= _diagRendererAt)
            {
                foreach (var renderer in _hidden)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    _diagRendererAt = Time.unscaledTime + 1f;
                    Trace.Write($"'{Who}' DIAG renderer of hidden 3D model '{renderer.name}' enabled again ({at})");
                    break;
                }
            }
        }
        if (moving || _moving)
        {
            if (!_diagWalking)
            {
                _diagWalking = true;
                _diagWalkAt = Time.time;
            }
            string shown = "-";
            if (_shownKey != null)
            {
                int cut = _shownKey.IndexOf('#');
                shown = cut > 0 ? Trace.Look(_shownKey.Substring(0, cut)) + " " + _shownKey.Substring(cut + 1) : _shownKey;
            }
            int visible3d = 0;
            var model = Fighters.Model(_owner);
            if (model != null)
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled) visible3d++;
            var place = transform.position;
            Trace.Write($"'{Who}' FRAME +{Time.time - _diagWalkAt:0.000} {label}:{frame} shown {shown} flip {(flip ? 1 : 0)} order {order} feet {_feet.x:0.00},{_feet.z:0.00} doll {place.x:0.00},{place.y:0.00},{place.z:0.00} scale {transform.localScale.x:0.000} visible {(_view.enabled && gameObject.activeInHierarchy ? 1 : 0)} 3D {visible3d} turn {(_lastTurned ? "R" : "L")} move {_owner.MoverState}{(_gliding ? "+glide" : "")}");
        }
        else _diagWalking = false;
        _diagReady = true;
        _diagFlip = flip;
        _diagOrder = order;
        _diagFeet = _feet;
        _diagTurned = _lastTurned;
        _diagSprite = sprite;
    }

    private bool Late(string label) => !_broken && label != null && _look != null && _labels != null && _labels.ContainsKey(label) && !Has(label);

    private Vector3 Glide(Vector3 target)
    {
        if (Hold.HasValue && _placed)
        {
            _feet = Hold.Value;
            _gliding = false;
            return _feet;
        }
        if (!_placed || !Plugin.FlashSpeed || _owner.Dead)
        {
            _placed = true;
            _feet = target;
            _gliding = false;
            return target;
        }
        float gap = Vector3.Distance(_feet, target);
        if (gap > 6f || gap < 0.01f)
        {
            if (gap > 6f && Trace.On) Trace.Write($"'{Who}' moved by {gap:0.0} without glide");
            _feet = target;
            _gliding = false;
            return target;
        }
        float speed = MathConsts.Sqrt3 * MathConsts.HEX_SIZE / Mathf.Clamp(Plugin.CfgHexSeconds.Value, 0.2f, 5f);
        bool walking = _owner.MoverState != MoverState.Idle;
        if (Late("move"))
        {
            if (_stepWait < 0f)
            {
                _stepWait = Time.time;
                if (Trace.On) Trace.Write($"'{Who}' walk of look {Trace.Look(_look)} still drawing, feet wait up to {StepGrace:0.0} s");
            }
            if (Time.time - _stepWait < StepGrace)
            {
                _gliding = false;
                return _feet;
            }
        }
        else _stepWait = -1f;
        _feet = Vector3.MoveTowards(_feet, target, (walking ? speed * 1.5f : speed) * Time.deltaTime);
        _gliding = !walking && Vector3.Distance(_feet, target) > 0.01f;
        return _feet;
    }

    internal void GameTurned() => _turnPending = true;

    private bool Facing(Camera eye)
    {
        bool before = _facingRight;
        bool facing = FacingKept(eye);
        if (_facingAxis == Vector3.zero || facing != before) _facingAxis = eye.transform.right;
        return facing;
    }

    private bool FacingKept(Camera eye)
    {
        if (_facingKnown && _facingAxis != Vector3.zero && Vector3.Dot(_facingAxis, eye.transform.right) < 0f)
        {
            _facingRight = !_facingRight;
            _facingAxis = eye.transform.right;
        }
        bool turned = Vector3.Dot(_container.transform.forward, eye.transform.right) > 0f;
        _lastTurned = turned;
        if (_turnPending || !_facingKnown)
        {
            _turnPending = false;
            _walked = false;
            _facingKnown = true;
            _facingRight = turned;
            return turned;
        }
        bool walking = _owner.Initialized && _owner.MoverState != MoverState.Idle;
        if (!walking)
        {
            if (_gliding || _walked) return _facingRight;
            _facingRight = turned;
            return turned;
        }
        _walked = true;
        float across = Vector3.Dot(_container.transform.forward, eye.transform.right);
        if (turned == _facingRight || Mathf.Abs(across) < 0.05f) return _facingRight;
        if (Trace.On) Trace.Write($"'{Who}' step {(turned ? "right" : "left")}: turn by step, as in Flash");
        _facingRight = turned;
        return _facingRight;
    }

    private void Ground(Vector3 feet, Vector3 shift)
    {
        if (_shade == null) return;
        _shadeAt = feet + shift;
        _shade.transform.SetPositionAndRotation(_shadeAt, Flat);
    }
}
