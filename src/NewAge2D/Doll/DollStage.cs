using UnityEngine;
using UnityEngine.UI;

namespace NewAge2D;

public readonly struct DollRoom
{
    public const float Edge = 0.03f;
    public const float Gap = 0.01f;
    public const float Least = 0.2f;

    public static readonly DollRoom Whole = new(Edge, 1f - Edge, Edge, 1f - Edge);

    public readonly float Left;
    public readonly float Right;
    public readonly float Low;
    public readonly float High;

    public DollRoom(float left, float right, float low, float high)
    {
        Left = left;
        Right = right;
        Low = low;
        High = high;
    }

    public static DollRoom Between(float left, float right, float low, float high)
    {
        left = Math.Max(Edge, left + Gap);
        right = Math.Min(1f - Edge, right - Gap);
        low = Math.Max(Edge, low + Gap);
        high = Math.Min(1f - Edge, high - Gap);
        bool wide = right - left >= Least;
        bool tall = high - low >= Least;
        return new DollRoom(wide ? left : Whole.Left, wide ? right : Whole.Right, tall ? low : Whole.Low, tall ? high : Whole.High);
    }
}

internal sealed class DollStage : MonoBehaviour
{
    private static readonly Vector3[] Corners = new Vector3[4];

    public UserMenuCharacterSlotsPanelContent Slots;

    private RawImage _picture;
    private bool _sought;

    internal DollRoom Room(Camera eye)
    {
        if (Slots == null) return DollRoom.Whole;
        if (!_sought)
        {
            _sought = true;
            _picture = Picture(eye);
        }
        if (_picture == null) return DollRoom.Whole;
        var frame = _picture.rectTransform;
        if (frame.rect.width < 1f || frame.rect.height < 1f) return DollRoom.Whole;

        float left = 0f, right = 1f, low = 0f, high = 1f;
        foreach (var box in Cells(frame, Slots.LeftColumnGroup)) left = Math.Max(left, box.xMax);
        foreach (var box in Cells(frame, Slots.RightColumnGroup)) right = Math.Min(right, box.xMin);
        foreach (var box in Cells(frame, Slots.WeaponGroup)) low = Math.Max(low, box.yMax);
        foreach (var box in Cells(frame, Slots.RelicGroup)) high = Math.Min(high, box.yMin);
        if (Seen(Slots.BtnAdditionalWeaponSlots)) low = Math.Max(low, Box(frame, Slots.BtnAdditionalWeaponSlots.transform).yMax);
        if (Seen(Slots.BtnAdditionalReliquaieSlots)) high = Math.Min(high, Box(frame, Slots.BtnAdditionalReliquaieSlots.transform).yMin);
        return DollRoom.Between(left, right, low, high);
    }

    private RawImage Picture(Camera eye)
    {
        foreach (var image in Slots.GetComponentsInChildren<RawImage>(true))
            if (image.texture != null && image.texture == eye.targetTexture) return image;
        return null;
    }

    private static bool Seen(Component part) => part != null && part.gameObject.activeSelf;

    private static IEnumerable<Rect> Cells(RectTransform frame, Component group)
    {
        if (group == null) yield break;
        var list = group.transform;
        for (int i = 0; i < list.childCount; i++)
        {
            var cell = list.GetChild(i);
            if (cell.gameObject.activeSelf) yield return Box(frame, cell);
        }
    }

    private static Rect Box(RectTransform frame, Transform part)
    {
        ((RectTransform)part).GetWorldCorners(Corners);
        var whole = frame.rect;
        Vector2 a = frame.InverseTransformPoint(Corners[0]);
        Vector2 b = frame.InverseTransformPoint(Corners[2]);
        return Rect.MinMaxRect((a.x - whole.xMin) / whole.width, (a.y - whole.yMin) / whole.height,
            (b.x - whole.xMin) / whole.width, (b.y - whole.yMin) / whole.height);
    }
}
