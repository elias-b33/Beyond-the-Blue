using UnityEngine;
using UnityEngine.UI;

namespace BeyondTheBlue.UI
{
    /// <summary>
    /// Lightweight Honkai: Star Rail parallelogram slant mesh modifier.
    /// Shears UI Graphic vertices horizontally around the RectTransform's vertical center
    /// so cards, badges, buttons, and bars gain crisp slanted silhouettes without altering anchor layout.
    /// </summary>
    [AddComponentMenu("UI/Effects/BeyondTheBlue Slant Effect")]
    public class UiSlantEffect : BaseMeshEffect
    {
        [Tooltip("Horizontal shear factor per vertical unit (positive leans top edge right).")]
        public float shearX = 0.11f;

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh == null || vh.currentVertCount == 0)
                return;

            if (Mathf.Approximately(shearX, 0f))
                return;

            float centerY = 0f;
            RectTransform rt = graphic != null ? graphic.rectTransform : transform as RectTransform;
            if (rt != null)
                centerY = rt.rect.center.y;

            UIVertex vertex = default;
            int count = vh.currentVertCount;
            for (int i = 0; i < count; i++)
            {
                vh.PopulateUIVertex(ref vertex, i);
                vertex.position.x += (vertex.position.y - centerY) * shearX;
                vh.SetUIVertex(vertex, i);
            }
        }
    }
}
