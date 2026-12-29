using UnityEngine;
using UnityEngine.UI;

// Draw stars directly, independent of the system font's symbol coverage.
public sealed class Floor2Stars : MaskableGraphic
{
    int earned;

    public void Display(int count, Color tint)
    {
        earned = count;
        color = tint;
        raycastTarget = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        for (int n = 0; n < 3; n++)
        {
            int first = mesh.currentVertCount;
            Vector3 center = Vector3.right * ((n - 1) * 86);
            Color32 tint = n < earned ? (Color32)color : new Color32(74, 111, 98, 255);
            mesh.AddVert(center, tint, Vector2.zero);
            for (int k = 0; k < 10; k++)
            {
                float a = k * Mathf.PI / 5;
                Vector3 direction = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
                mesh.AddVert(center + direction * (k % 2 == 0 ? 33 : 16), tint, Vector2.zero);
            }
            for (int k = 0; k < 10; k++)
                mesh.AddTriangle(first, first + 1 + k, first + 1 + (k + 1) % 10);
        }
    }
}
