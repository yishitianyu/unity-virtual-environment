using UnityEngine;

// Sliding panel used by the front entrance and the stair door.
public sealed class Floor1Door : MonoBehaviour
{
    public Transform panel;
    public float travel = 1.06f;
    public Collider block;

    float progress;
    bool latched;

    public bool IsOpen => progress > 0.85f;
    public bool Latched => latched;

    public void SetLatched(bool open)
    {
        latched = open;
    }

    public bool Toggle(Vector3 visitor)
    {
        if (latched && Occupied(visitor)) return false;
        latched = !latched;
        return true;
    }

    public void Tick(bool shouldOpen, float dt, Vector3 visitor)
    {
        if (progress > 0 && Occupied(visitor)) shouldOpen = true;
        progress = Mathf.MoveTowards(progress, shouldOpen ? 1f : 0f, dt / 0.55f);
        if (panel)
        {
            Vector3 position = panel.localPosition;
            position.z = Mathf.SmoothStep(0f, travel, progress);
            panel.localPosition = position;
        }
        if (block) block.enabled = progress < 0.2f;
    }

    bool Occupied(Vector3 visitor)
    {
        Vector3 p = transform.InverseTransformPoint(visitor);
        return Mathf.Abs(p.x) < 0.55f && Mathf.Abs(p.z) < travel * 0.5f + 0.28f && p.y > -0.3f && p.y < 2.6f;
    }
}
