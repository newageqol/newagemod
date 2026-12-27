using UnityEngine;
using UnityEngine.UI;

namespace NewAgeQoL
{
    internal sealed class GlassPane : MaskableGraphic
    {
        private const int Arc = 6;
        private const float Feather = 0.5f;

        internal float Radius;

        private readonly Vector3[] _corners = new Vector3[4];
        private Vector3 _low, _high;
        private Rect _view;
        private Texture _picture;

        public override Texture mainTexture => Glass.Picture != null ? Glass.Picture : s_WhiteTexture;

        internal void Follow()
        {
            if (!isActiveAndEnabled) return;
            if (!ReferenceEquals(_picture, Glass.Picture))
            {
                _picture = Glass.Picture;
                SetMaterialDirty();
            }
            rectTransform.GetWorldCorners(_corners);
            if (_corners[0] == _low && _corners[2] == _high && _view == Glass.View) return;
            _low = _corners[0];
            _high = _corners[2];
            _view = Glass.View;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = GetPixelAdjustedRect();
            var view = Glass.View;
            if (rect.width < 1f || rect.height < 1f || view.width < 1f || Mathf.Abs(view.height) < 1f) return;
            var root = canvas != null ? canvas.rootCanvas : null;
            var eye = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            float round = Mathf.Min(Radius, rect.width * 0.5f, rect.height * 0.5f);
            Color32 solid = color;
            Color32 clear = solid;
            clear.a = 0;

            Add(mesh, rect.center, solid, view, eye);
            int ring = 4 * (Arc + 1);
            for (int corner = 0; corner < 4; corner++)
            {
                bool right = corner == 0 || corner == 3;
                bool top = corner < 2;
                var middle = new Vector2(right ? rect.xMax - round : rect.xMin + round, top ? rect.yMax - round : rect.yMin + round);
                for (int i = 0; i <= Arc; i++)
                {
                    float angle = (corner + (float)i / Arc) * Mathf.PI * 0.5f;
                    var out1 = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Add(mesh, middle + out1 * (round - Feather), solid, view, eye);
                    Add(mesh, middle + out1 * (round + Feather), clear, view, eye);
                }
            }
            for (int i = 0; i < ring; i++)
            {
                int here = 1 + i * 2, next = 1 + (i + 1) % ring * 2;
                mesh.AddTriangle(0, next, here);
                mesh.AddTriangle(here, next, next + 1);
                mesh.AddTriangle(here, next + 1, here + 1);
            }
        }

        private void Add(VertexHelper mesh, Vector2 at, Color32 paint, Rect view, Camera eye)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(eye, rectTransform.TransformPoint(at));
            mesh.AddVert(at, paint, new Vector2((screen.x - view.x) / view.width, (screen.y - view.y) / view.height));
        }
    }
}
