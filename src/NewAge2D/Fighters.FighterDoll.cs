using System.Reflection;
using HarmonyLib;
using Model.Combat.Animation;
using UnityEngine;

namespace NewAge2D;

internal sealed partial class FighterDoll : MonoBehaviour
{
    private AbstractCharacter _owner;
    private PlayerCharacter _player;
    private string _clip;
    private bool _appear;
    private bool _fade;
    private float _fadeFrom = -1f;

    internal float TeleportAlpha = 1f;

    internal Vector3? Hold;

    internal bool Appearing => _appear || _playing == "prizuv";
    private GameObject _container;
    private SpriteRenderer _view;
    private Material _skin;
    private readonly List<Renderer> _hidden = new();
    private readonly HashSet<int> _needs = new();
    private readonly HashSet<string> _files = new(StringComparer.OrdinalIgnoreCase);
    private Action<string> _arrived;
    private readonly List<string> _older = new();
    private bool _warmedOnce;
    private float _lastRequested = -1f;
    private float _lastBegan = -1f;
    private float _queuedAt = -1f;

    private string _look;
    private float _worldHeight = 1.8f;
    private double _rate = 20.0;
    private Dictionary<string, LabelRange> _labels;
    private string _shownKey;
    private bool _broken;
    private bool _shown;
    private string _warmedWeapon;
    private float _retryAt;
    private float _askAt;

    private string _playing;
    private float _playStart;
    private float _playRequested;
    private float _ownerCheckAt;
    private float _orphanedAt;
    private int _playCount;
    private bool _hold;
    private bool _deathShown;
    private bool _sawAlive;

    internal bool CameDead => !_sawAlive;
    private bool _moving;
    private float _moveStart;
    private string _pending;
    private int _smooth = 1;
    private SpriteRenderer _shade;
    private bool _capsuleTouched;
    private float _crown;

    private bool _wasVisible;
    private string _lastLabel;
    private MoverState _lastMover = MoverState.Idle;
    private bool _lastGliding;
    private float _missSince;
    private bool _missLogged;
    private string _missWhat;

    internal AbstractCharacter Owner => _owner;

    private string Who => _owner != null ? _owner.Login : "?";

    internal bool Acting => (_playing != null && _playing != "die") || _queue.Count > 0;

    internal Vector3 Feet => _feet;

    internal int SortingOrder => _view != null ? _view.sortingOrder : 0;

    internal SpriteRenderer View => _view;

    private Rebirth _rebirth;

    private float _bornAt;
    private bool _modelHidden;

    private const float LookSettle = 0.3f;
    private string _nextLook;
    private float _nextLookAt;

    private int _requestCounter;
    private int _finishedRequest;
    private int _playingRequest;
    private int _pendingRequest;

    private readonly Queue<(string Wanted, string Reason, int Serial, int Request)> _queue = new();
    private int _serialRequested;
    private int _playingSerial;
    private int _landedSerial;
    private int _pendingSerial;

    private float _playScale = 1f;
    private bool _measuring;
    private float _measureUntil;
    private int _idleHash;

    private static readonly Dictionary<ESlots.SlotType, Transport.Messages.Common.User.Wear.InventorySlotMessage> NoWear = new();

    private bool _failed;
    private float _failedAt = -1f;

    private static readonly (float X, float Y, float A)[] Ring = BuildRing();
    private SpriteRenderer[] _halo;
    private Material _haloSkin;

    private bool _hover;
    private bool _threat;
    private bool _chosen;
    private Color _chosenPaint;

    private float _lookSince;
    private string _viewLook;
    private string _otherLook;
    private bool _left = true;

    private bool _diagWalking;
    private float _diagWalkAt;
    private bool _diagReady;
    private bool _diagFlip;
    private int _diagOrder;
    private Vector3 _diagFeet;
    private bool _diagTurned;
    private bool _diagSprite;
    private float _diagRendererAt;
    private bool _lastTurned;

    private bool _gliding;
    private bool _placed;
    private Vector3 _feet;
    private const float StepGrace = 1f;
    private float _stepWait = -1f;

    private bool _facingRight;
    private bool _facingKnown;
    private bool _walked;
    private bool _turnPending;

    private Vector3 _facingAxis;

    private static readonly Quaternion Flat = Quaternion.Euler(90f, 0f, 0f);
    private Vector3 _shadeAt;

    private Vector3 _worldPosition;
    private Quaternion _worldRotation;
    private bool _worldKnown;
    private float _skewLoggedAt;

    private readonly List<string> _warm = new();

    private bool _fallbackLogged;
    private bool _onSpare;
    private string _shownLabel;
    private int _shownFrame = -1;
    private bool _glideNoted;
    private string _shownLook;
}

internal sealed class RingMaterials : MonoBehaviour
{
    internal readonly List<Material> Owned = new();

    private void OnDestroy()
    {
        foreach (var material in Owned)
            if (material != null) Destroy(material);
        Owned.Clear();
    }
}
