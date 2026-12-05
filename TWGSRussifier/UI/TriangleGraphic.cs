using UnityEngine;
using UnityEngine.UI;

namespace TWGSRussifier.UI
{
    /// <summary>A filled triangle pointing right, drawn in its rect (the arrow of the mod's menu button; rotated by
    /// -90 degrees it points down).</summary>
    internal sealed class TriangleGraphic : Graphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();

            Rect r = rectTransform.rect;
            Vector2 center = r.center;

            UIVertex vert = UIVertex.simpleVert;
            vert.color = color;

            vert.position = new Vector3(center.x + r.width / 2f, center.y, 0f);
            vh.AddVert(vert);
            vert.position = new Vector3(center.x - r.width / 2f, center.y + r.height / 2f, 0f);
            vh.AddVert(vert);
            vert.position = new Vector3(center.x - r.width / 2f, center.y - r.height / 2f, 0f);
            vh.AddVert(vert);

            vh.AddTriangle(0, 1, 2);
        }
    }
}
