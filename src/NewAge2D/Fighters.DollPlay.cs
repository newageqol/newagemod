using System.Reflection;
using HarmonyLib;
using Model.Combat.Animation;
using UnityEngine;

namespace NewAge2D;

internal sealed partial class FighterDoll
{
    internal SoulLeaves Passing { get; private set; }

    internal Vector3 HeadShift(Camera eye)
    {
        if (eye == null || _view == null || _view.sprite == null || _viewLook == null) return Vector3.zero;
        float units = FrameCache.HeadPixels(_viewLook) / _view.sprite.pixelsPerUnit * transform.localScale.x;
        return eye.transform.right * (_view.flipX ? -units : units);
    }

    internal void Swap(Sprite old, Sprite fresh)
    {
        if (_view != null && _view.sprite == old) _view.sprite = fresh;
    }

    internal void Jump(string why)
    {
        _placed = false;
        _gliding = false;
        if (Trace.On) Trace.Write($"'{Who}' {why}: doll moved at once, without glide");
    }

    internal bool Placed => _placed;

    internal bool Gliding => _gliding;


    internal bool Shows(UnityEngine.Object item) => _view != null && ReferenceEquals(_view.sprite, item);

    public void Init(AbstractCharacter owner, GameObject container, string clip)
    {
        _owner = owner;
        _player = owner as PlayerCharacter;
        _clip = clip;
        _appear = clip != null && Fighters.IsSummoned(owner);
        _container = container;
        _view = gameObject.AddComponent<SpriteRenderer>();
        var shader = Shader.Find("Sprites/Default") ?? Shader.Find("UI/Default");
        if (shader != null)
        {
            _skin = new Material(shader);
            _view.sharedMaterial = _skin;
        }
        {
            var shade = new GameObject("NewAge2D.Shade");
            shade.transform.SetParent(container.transform, false);
            shade.layer = container.layer;
            shade.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shade.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            _shade = shade.AddComponent<SpriteRenderer>();
            if (_skin != null) _shade.sharedMaterial = _skin;
            _shade.sprite = Fighters.ShadeSprite;
            _shade.color = new Color(0f, 0f, 0f, 0.55f);
            if (Trace.On) Trace.Write($"'{Who}' shadow under feet placed");
        }
        ThingImages.Learned += OnLearned;
        _arrived = file => MainThread.Post(() => OnArrived(file));
        if (Plugin.Store != null) Plugin.Store.Arrived += _arrived;
        Camera.onPreCull += BeforeCull;
        string hands = _player != null ? $"right {Fighters.Describe(_player.RightHandWeapon)}, left {Fighters.Describe(_player.LeftHandWeapon)}" : "Flash clip " + clip;
        if (Trace.On) Trace.Write($"'{Who}' doll created (id {owner.UserId}, race {owner.Race}, gender {(int)owner.Gender}, {hands})");
    }

    private void OnDestroy()
    {
        if (Trace.On) Trace.Write($"'{Who}' doll REMOVED");
        ThingImages.Learned -= OnLearned;
        if (Plugin.Store != null && _arrived != null) Plugin.Store.Arrived -= _arrived;
        Camera.onPreCull -= BeforeCull;
        Unpass();
        Unborn();
        try { RestoreModel(); } catch { }
        try { if (_owner != null && _capsuleTouched) _owner.RecalculateCapsuleHeight(); } catch { }
        if (_skin != null) Destroy(_skin);
        if (_shade != null) Destroy(_shade.gameObject);
        DropHalo();
        Fighters.Forget(this);
    }

    private void OnLearned(int thingId)
    {
        if (!_needs.Contains(thingId)) return;
        if (Trace.On) Trace.Write($"'{Who}' item image arrived {thingId}");
        Refresh();
    }

    private void OnArrived(string file)
    {
        if (this == null || !_files.Contains(file)) return;
        string failure = Plugin.Store?.Failure(file);
        if (Trace.On) Trace.Write(failure == null ? $"'{Who}' item clip {file} ready" : $"'{Who}' item clip {file} NOT RECEIVED, item not drawn: {failure}");
        Refresh();
    }

    private bool Waited()
    {
        if (_view != null && _view.sprite != null) return true;
        if (FrameCache.LabelsFor(_look) != null) return true;
        if (_bornAt <= 0f) _bornAt = Time.unscaledTime;
        if (Time.unscaledTime - _bornAt >= 0.25f) return true;
        if (_owner == null || _needs.Count > 0 || _files.Count > 0) return false;
        if (_player == null) return true;
        foreach (var pair in _player.DressedThings)
            if (pair.Value != null && Doll.IsVisualSlot((int)pair.Key)) return true;
        return false;
    }

    private static bool SameBody(string a, string b)
    {
        if (a == null || b == null) return false;
        int cutA = a.IndexOf('/', a.IndexOf('/') + 1);
        int cutB = b.IndexOf('/', b.IndexOf('/') + 1);
        return cutA > 0 && cutA == cutB && string.CompareOrdinal(a, 0, b, 0, cutA) == 0;
    }

    public void Refresh()
    {
        if (_owner == null || _container == null) return;
        HideModel(_view != null && _view.sprite != null);
        var plan = Plan();
        string look = plan.Look;
        if (look != _look && _look != null && _labels != null)
        {
            float now = Time.unscaledTime;
            if (look != _nextLook)
            {
                if (Trace.On) Trace.Write($"'{Who}' look {Trace.Look(_look)} → {Trace.Look(look)} waits {LookSettle * 1000f:0} ms for the rest of the change");
                _nextLook = look;
                _nextLookAt = now + LookSettle;
                return;
            }
            if (now < _nextLookAt) return;
        }
        _nextLook = null;
        if (look != _look)
        {
            if (Trace.On) Trace.Write($"'{Who}' look {Trace.Look(_look)} → {Trace.Look(look)}: items {plan.Wear.Count}, images pending {_needs.Count}, clips pending {_files.Count}, stop frames {FrameCache.StateOf(FrameCache.SequenceKey(look, "stop"))}");
            string was = _look;
            string wasOther = _otherLook;
            _look = look;
            _otherLook = Plan(!_left).Look;
            _lookSince = Time.unscaledTime;
            if (!SameBody(was, look))
            {
                _labels = null;
                _shown = false;
                _older.Clear();
            }
            else
            {
                Older(wasOther);
                Older(was);
            }
            _broken = false;
            _warmedWeapon = null;
            _shownKey = null;
        }
        Need("stop", true);
        if (Settled) Need("move", false, false, true);
    }

    internal int LastStartSerial { get; private set; }

    internal int LastRequest { get; private set; }

    internal bool Finished(int request) => request <= 0 || _finishedRequest >= request;

    internal bool CastWaiting(float since, out float began)
    {
        began = -1f;
        if (_playing != null && _playRequested >= since - 0.1f)
        {
            if (!Has(_playing)) return true;
            began = _playStart;
            return false;
        }
        if (_lastRequested >= since - 0.1f)
        {
            began = _lastBegan;
            return false;
        }
        return _queue.Count > 0 && _queuedAt >= since - 0.1f;
    }

    public void Play(string animation, string hand)
    {
        LastStartSerial = 0;
        LastRequest = 0;
        string wanted = Fighters.LabelFor(animation, _owner, hand, out bool loop, out int rank);
        if (Trace.On)
        {
            string side = hand ?? "-";
            Weapon weapon = null;
            if (_player != null) weapon = Fighters.WeaponOf(_player, hand, out side);
            Trace.Write($"'{Who}' Unity: action '{animation}', hand {hand ?? "-"} ({side}), weapon {Fighters.Describe(weapon)} → {wanted}");
        }
        if (loop || rank < 4)
        {
            if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] '{_owner.Login}': action '{animation}' has no Flash animation");
            return;
        }
        Launch(wanted, animation);
    }

    public void Die()
    {
        if (_deathShown) return;
        _deathShown = true;
        if (!_sawAlive)
        {
            _queue.Clear();
            _playing = null;
            if (Trace.On) Trace.Write($"'{Who}' was dead before first seen: lies down at once, death clip not played");
            Pass(true);
            return;
        }
        Launch("die", "death");
        Pass(false);
    }

    private void Pass(bool instant)
    {
        if (Passing != null || _view == null || !DeathFx.On) return;
        Unborn();
        try
        {
            Passing = new SoulLeaves(this, instant);
            if (Trace.On) Trace.Write($"'{Who}' death look: {(instant ? "already grey" : "soul leaves the body")}");
        }
        catch (Exception ex)
        {
            Passing = null;
            Plugin.Log.LogWarning("[death fx] " + ex.Message);
        }
    }

    private void Reborn()
    {
        bool had = Passing != null;
        Unpass();
        if (!had || _view == null || !DeathFx.On) return;
        try
        {
            _rebirth = new Rebirth(this);
            if (Trace.On) Trace.Write($"'{Who}' rebirth look: soul returns to the body");
        }
        catch (Exception ex)
        {
            _rebirth = null;
            Plugin.Log.LogWarning("[death fx] rebirth: " + ex.Message);
        }
    }

    private void Unborn()
    {
        if (_rebirth == null) return;
        try { _rebirth.Stop(_skin); }
        catch (Exception ex) { Plugin.Log.LogWarning("[death fx] rebirth stop: " + ex.Message); }
        _rebirth = null;
    }

    private void Unpass()
    {
        if (Passing == null) return;
        try { Passing.Stop(_skin); }
        catch (Exception ex) { Plugin.Log.LogWarning("[death fx] stop: " + ex.Message); }
        Passing = null;
    }

    public void Rise()
    {
        _deathShown = false;
        _queue.Clear();
        _finishedRequest = _requestCounter;
        if (_playing == "die") _playing = null;
        Reborn();
        if (Trace.On) Trace.Write($"'{Who}' raised");
    }

    private void Appear()
    {
        if (!_appear || _labels == null) return;
        _appear = false;
        if (_labels.ContainsKey("prizuv")) Launch("prizuv", "appearance");
        else _fade = true;
    }

    private void Launch(string wanted, string reason, int serial = -1, int request = 0)
    {
        bool fresh = serial < 0;
        if (fresh)
        {
            serial = wanted == "die" || wanted == "cast" || wanted == "healing" || wanted == "prizuv" ? 0 : ++_serialRequested;
            LastStartSerial = serial;
            request = ++_requestCounter;
            LastRequest = request;
        }
        if (wanted != "die" && wanted != "prizuv") Appear();
        if (wanted == "die")
        {
            _queue.Clear();
            _finishedRequest = Math.Max(_finishedRequest, request);
        }
        else if ((fresh || reason == "deferred") && Acting)
        {
            _queue.Enqueue((wanted, reason, serial, request));
            _queuedAt = Time.time;
            if (Trace.On) Trace.Write($"'{Who}' action '{reason}' → {wanted} queued behind {_playing ?? "queue"} (strike #{serial})");
            return;
        }
        if (_labels == null)
        {
            if (Trace.On) Trace.Write($"'{Who}' action '{reason}' → {wanted} DEFERRED: look {Trace.Look(_look)} has no labels yet (first frames not ready)");
            _pending = wanted;
            _pendingSerial = serial;
            _pendingRequest = request;
            return;
        }
        string label = Keyed(wanted, out var range);
        if (label == null)
        {
            if (Trace.On) Trace.Write($"'{Who}' action '{reason}' → {wanted}: body has no such label");
            _landedSerial = Math.Max(_landedSerial, serial);
            _finishedRequest = Math.Max(_finishedRequest, request);
            return;
        }
        _playing = label;
        _playingSerial = serial;
        _playingRequest = request;
        _playStart = Time.time;
        _playRequested = Time.time;
        _playCount = range.Count * _smooth;
        _hold = label == "die";
        _playScale = 1f;
        _measuring = !Plugin.FlashSpeed;
        _measureUntil = Time.time + 1f;
        _idleHash = StateHash();
        if (Plugin.CfgVerbose.Value) Plugin.Log.LogInfo($"[combat] '{_owner.Login}': '{reason}' → {label}{(_left ? "" : " (body " + Fighters.Mirror(label) + ")")}, frames {range.Count}");
        if (Trace.On) Trace.Write($"'{Who}' action '{reason}' → {label}{(_left ? "" : " (body " + Fighters.Mirror(label) + ")")}, frames {range.Count}, look {Trace.Look(_look)}, frames {FrameCache.StateOf(FrameCache.SequenceKey(_look, label))}");
        Need(label, true);
    }

    private Animator LiveAnimator()
    {
        var animator = _owner != null && _owner.Initialized ? _owner.CharacterAnimator : null;
        return animator != null && animator.isActiveAndEnabled && animator.layerCount > 0 ? animator : null;
    }

    private int StateHash()
    {
        var animator = LiveAnimator();
        return animator != null ? animator.GetCurrentAnimatorStateInfo(0).fullPathHash : 0;
    }

    private void Measure(float now)
    {
        if (!_measuring || _playing == null) return;
        if (now > _measureUntil)
        {
            _measuring = false;
            return;
        }
        var animator = LiveAnimator();
        if (animator == null) return;
        var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (state.fullPathHash == _idleHash || state.loop || state.length < 0.2f) return;
        float unity = state.length / Mathf.Max(0.05f, Mathf.Abs(state.speed * state.speedMultiplier));
        float flash = _playCount / (float)_rate;
        float scale = Mathf.Clamp(flash / unity, 0.4f, 3f);
        _playStart = now - (now - _playStart) * _playScale / scale;
        _playScale = scale;
        _measuring = false;
        if (Plugin.CfgVerbose.Value)
            Plugin.Log.LogInfo($"[combat] '{_owner.Login}': {_playing} Flash {flash:0.00} s, Unity {unity:0.00} s → speed ×{scale:0.00}");
    }

    private void FreeCapsule()
    {
        if (!_capsuleTouched || _owner == null) return;
        _capsuleTouched = false;
        try { _owner.RecalculateCapsuleHeight(); }
        catch (Exception ex) { Plugin.Log.LogError("[combat] capsule: " + ex); }
    }

    internal float FitHeight { get; private set; }

    internal float Tall => _crown > 0f ? _crown * transform.localScale.y : _view != null ? _view.bounds.size.y : 0f;

    private void FitCapsule(Camera eye)
    {
        if (!Plugin.CfgFitCapsule.Value || _owner == null || !_owner.Initialized || _owner.Dead) return;
        var collider = _owner.CharacterCollider;
        if (collider == null || collider.direction != 1) return;
        var sprite = _view.sprite;
        if (sprite == null || sprite.pixelsPerUnit <= 0f) return;
        float stop = FrameCache.StopPixels(_viewLook);
        if (stop > 0f) _crown = stop / sprite.pixelsPerUnit;
        if (_crown <= 0f) return;
        float tall = _crown * transform.localScale.y;
        var feet = transform.position;
        float feetY = eye.WorldToScreenPoint(feet).y;
        float unit = eye.WorldToScreenPoint(feet + Vector3.up).y - feetY;
        if (Mathf.Abs(unit) < 0.01f) return;
        float crown = eye.WorldToScreenPoint(feet + transform.up * tall).y;
        float lift = Mathf.Clamp(Plugin.CfgBarsLift.Value, 0.5f, 2f);
        float over = (crown - Fighters.Caption - feetY) / unit * lift;
        float height = Mathf.Clamp(over, 0.1f, _worldHeight * 4f);
        FitHeight = height;
        if (Mathf.Abs(collider.height - height) < 0.001f) return;
        collider.height = height;
        var center = collider.center;
        center.y = height / 2f;
        collider.center = center;
        _capsuleTouched = true;
    }

    private void HideModel(bool hide = true)
    {
        var model = Fighters.Model(_owner);
        if (model == null) return;
        bool any = false;
        var bounds = new Bounds();
        int own = 0;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.enabled)
            {
                if (!any) { bounds = renderer.bounds; any = true; }
                else bounds.Encapsulate(renderer.bounds);
                if (hide)
                {
                    _hidden.Add(renderer);
                    own++;
                }
            }
            if (hide) renderer.enabled = false;
        }
        if (hide)
        {
            var veiled = Fighters.TakeVeil(_owner);
            if (veiled != null) _hidden.AddRange(veiled);
            if (Trace.On && (!_modelHidden || own > 0)) Trace.Write($"'{Who}' 3D model hidden by doll: visible were {own}, from veil {veiled?.Count ?? 0}");
            _modelHidden = true;
        }
        float box = any ? bounds.size.y : 0f;
        float body = 0f;
        var holder = _owner.CharacterMeshRendererHolder;
        if (holder != null && holder.MainRenderer != null) body = holder.MainRenderer.bounds.size.y;
        float capsule = 0f;
        var collider = _owner.CharacterCollider;
        if (collider != null && Fighters.CapsuleHeightField != null && Fighters.CapsuleHeightField.GetValue(_owner) is float original && original > 0.05f)
            capsule = original * collider.transform.lossyScale.y;
        float height = body > 0.05f ? body : capsule > 0.05f ? capsule : box;
        if (height > 0.05f) _worldHeight = height * Mathf.Clamp(Plugin.CfgHeight.Value, 0.3f, 3f);
        _hidden.RemoveAll(r => r == null);
        if (_shade != null)
        {
            float width = _worldHeight * 0.55f;
            _shade.transform.localScale = new Vector3(width, width * 0.24f, 1f);
        }
    }

    private void RestoreModel()
    {
        int shown = 0;
        foreach (var renderer in _hidden)
            if (renderer != null)
            {
                renderer.enabled = true;
                shown++;
            }
        _hidden.Clear();
        var veiled = Fighters.TakeVeil(_owner);
        if (veiled != null)
            foreach (var renderer in veiled)
                if (renderer != null)
                {
                    renderer.enabled = true;
                    shown++;
                }
        if (Trace.On && shown > 0) Trace.Write($"'{Who}' 3D model RESTORED by doll: renderers {shown}{(_broken ? ", doll broken" : "")}");
        _modelHidden = false;
        if (_view != null) _view.sprite = null;
    }

    private DollRequest Plan(bool? left = null)
    {
        var request = new DollRequest
        {
            Race = _owner.Race,
            Gender = (int)_owner.Gender,
            Clip = _clip,
            Scale = Plugin.CombatScale,
            Smooth = Plugin.Smooth,
            Left = left ?? _left,
        };
        _smooth = request.Smooth;
        _needs.Clear();
        _files.Clear();
        if (_clip != null && Plugin.Store != null && !Plugin.Store.Ready(_clip)) _files.Add(_clip);
        foreach (var pair in _player != null ? _player.DressedThings : NoWear)
        {
            int slot = (int)pair.Key;
            var item = pair.Value;
            if (item == null || !Doll.IsVisualSlot(slot)) continue;
            string image = ThingImages.Get(item.ThingId);
            if (image == null)
            {
                _needs.Add(item.ThingId);
                ThingImages.Ask(item.ThingId);
                continue;
            }
            string file = Doll.WearFile(image);
            if (file != null && Plugin.Store != null && !Plugin.Store.Ready(file))
            {
                _files.Add(file);
                continue;
            }
            request.Wear.Add(new DollWear { Slot = slot, ThingId = item.ThingId, Image = image });
        }
        if (_files.Count > 0) Plugin.Store.Prefetch(_files.ToArray());
        return request;
    }
}
