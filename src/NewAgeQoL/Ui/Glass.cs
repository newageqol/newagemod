using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal static class Glass
    {
        private const float Every = 1f / 40f;
        private const float Grace = 1.5f;
        private const int Lowest = 72;
        private const int Kept = 2;
        private const int Most = 9;
        private const CameraEvent When = CameraEvent.AfterEverything;
        private const RenderTextureFormat Format = RenderTextureFormat.RGB111110Float;

        internal static readonly Color Tone = new Color32(90, 95, 106, 255);

        private sealed class Thin
        {
            internal Image Art;
            internal Color Solid;
            internal float Alpha;
        }

        private static readonly List<GlassPane> Panes = new List<GlassPane>();
        private static readonly List<Thin> Thins = new List<Thin>();
        private static readonly int[] Steps = Names();
        private static CommandBuffer _order;
        private static Camera _on;
        private static Camera _ground;
        private static RenderTexture _soft;
        private static int _wide, _tall;
        private static bool _ready;
        private static float _next;
        private static float _held = -10f;
        private static bool _broken;
        private static bool _watching;

        internal static Texture Picture => _soft;

        internal static Rect View { get; private set; }

        internal static bool Live { get; private set; }

        internal static void Under(GameObject plate, float radius)
        {
            if (plate == null) return;
            var go = new GameObject("glass", typeof(RectTransform), typeof(CanvasRenderer), typeof(GlassPane), typeof(LayoutElement));
            go.layer = plate.layer;
            go.transform.SetParent(plate.transform, false);
            go.transform.SetAsFirstSibling();
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            Ui.Place((RectTransform)go.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var pane = go.GetComponent<GlassPane>();
            pane.Radius = radius;
            pane.color = Tone;
            pane.raycastTarget = false;
            pane.enabled = Live;
            Panes.RemoveAll(one => one == null);
            Panes.Add(pane);
        }

        internal static void Veil(Image art, float alpha)
        {
            if (art == null) return;
            var thin = new Thin { Art = art, Solid = art.color, Alpha = alpha };
            Thins.RemoveAll(one => one.Art == null);
            Thins.Add(thin);
            if (Live) Paint(thin);
        }

        internal static void Tick()
        {
            bool want = !_broken && GameState.InCombat();
            try { if (want) Look(); else Drop(); }
            catch (Exception e)
            {
                _broken = true;
                want = false;
                Journal.Caught("[glass] picture: " + e.Message);
                Drop();
            }
            float now = Time.unscaledTime;
            if (_ready && _ground != null) _held = now;
            bool live = want && _soft != null && now - _held < Grace;
            if (live != Live)
            {
                Live = live;
                Turn();
            }
            if (!Live) return;
            foreach (var pane in Panes)
                if (pane != null) pane.Follow();
        }

        private static void Turn()
        {
            Panes.RemoveAll(one => one == null);
            Thins.RemoveAll(one => one.Art == null);
            foreach (var pane in Panes) pane.enabled = Live;
            foreach (var thin in Thins) Paint(thin);
            Journal.Seldom("[glass] panels are " + (Live ? "glass, picture " + _soft.width + "x" + _soft.height : "solid"));
        }

        private static void Paint(Thin thin)
        {
            var color = thin.Solid;
            if (Live) color.a *= thin.Alpha;
            thin.Art.color = color;
        }

        private static void Look()
        {
            if (_on != null)
            {
                _on.RemoveCommandBuffer(When, _order);
                _ready = true;
                _on = null;
            }
            if (Time.unscaledTime < _next) return;
            Camera ground = null, top = null;
            foreach (var camera in Camera.allCameras)
            {
                if (camera == Backdrop.Cam || camera.targetTexture != null || !camera.isActiveAndEnabled) continue;
                if (Clears(camera) && (ground == null || camera.depth > ground.depth)) ground = camera;
                if (top == null || camera.depth > top.depth) top = camera;
            }
            if (ground == null) return;
            if (ground != _ground)
            {
                _ground = ground;
                _ready = false;
            }
            if (!Fit()) return;
            _next = Time.unscaledTime + Every;
            if (!_watching)
            {
                _watching = true;
                Camera.onPreCull += Aside;
            }
            top.AddCommandBuffer(When, _order);
            _on = top;
        }

        private static void Aside(Camera camera)
        {
            if (_on == null || camera != _on || camera.targetTexture == null) return;
            _on.RemoveCommandBuffer(When, _order);
            _on = null;
        }

        private static bool Clears(Camera camera)
        {
            if (camera.clearFlags != CameraClearFlags.Skybox && camera.clearFlags != CameraClearFlags.SolidColor) return false;
            var part = camera.rect;
            return part.width > 0.99f && part.height > 0.99f;
        }

        private static bool Fit()
        {
            int wide = Screen.width, tall = Screen.height;
            if (_soft != null && _wide == wide && _tall == tall) return true;
            if (wide < 64 || tall < 64) return false;
            if (!SystemInfo.SupportsRenderTextureFormat(Format))
            {
                _broken = true;
                Journal.Warn("[glass] the video card has no format for the blurred picture, panels stay solid");
                return false;
            }
            Free();
            _wide = wide;
            _tall = tall;
            View = SystemInfo.graphicsUVStartsAtTop ? new Rect(0f, tall, wide, -tall) : new Rect(0f, 0f, wide, tall);
            int div = 1 << Kept;
            _soft = new RenderTexture(Mathf.Max(1, wide / div), Mathf.Max(1, tall / div), 0, Format)
            {
                name = "QoLGlass",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _order = Order(wide, tall);
            return true;
        }

        private static CommandBuffer Order(int wide, int tall)
        {
            var order = new CommandBuffer { name = "QoLGlass" };
            int count = 0;
            RenderTargetIdentifier from = BuiltinRenderTextureType.CurrentActive;
            while (count < Most && (tall > Lowest || count <= Kept + 1))
            {
                order.GetTemporaryRT(Steps[count], wide, tall, 0, FilterMode.Bilinear, Format);
                order.Blit(from, Steps[count]);
                from = Steps[count++];
                wide = Mathf.Max(1, wide / 2);
                tall = Mathf.Max(1, tall / 2);
            }
            for (int i = count - 1; i > Kept + 1; i--) order.Blit(Steps[i], Steps[i - 1]);
            order.Blit(Steps[Kept + 1], _soft);
            for (int i = 0; i < count; i++) order.ReleaseTemporaryRT(Steps[i]);
            order.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
            return order;
        }

        private static int[] Names()
        {
            var made = new int[Most];
            for (int i = 0; i < Most; i++) made[i] = Shader.PropertyToID("_QoLGlass" + i);
            return made;
        }

        private static void Drop()
        {
            if (_on != null) _on.RemoveCommandBuffer(When, _order);
            _on = null;
            _ground = null;
            _ready = false;
            _next = 0f;
            _held = -10f;
            Free();
        }

        private static void Free()
        {
            _order?.Release();
            _order = null;
            _ready = false;
            if (_soft == null) return;
            _soft.Release();
            UnityEngine.Object.Destroy(_soft);
            _soft = null;
        }
    }
}
