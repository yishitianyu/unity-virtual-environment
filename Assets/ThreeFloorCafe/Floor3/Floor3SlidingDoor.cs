using UnityEngine;

public sealed class Floor3SlidingDoor : MonoBehaviour
{
    public Transform panel;
    public float travel;
    public string label;

    float progress;
    public bool IsOpen { get; private set; }

    // Both rails run along the local Z axis. Allow room for a visitor's shoulders.
    bool Occupied(Vector3 visitor)
    {
        Vector3 p = transform.InverseTransformPoint(visitor);
        return Mathf.Abs(p.x) < .43f && Mathf.Abs(p.z) < travel * .5f + .24f
            && p.y > -.3f && p.y < 2.25f;
    }

    public bool Toggle(Vector3 visitor)
    {
        if (IsOpen && Occupied(visitor)) return false;
        IsOpen = !IsOpen;
        return true;
    }

    public void Advance(Vector3 visitor, float seconds)
    {
        if (!IsOpen && progress > 0 && Occupied(visitor)) IsOpen = true;
        progress = Mathf.MoveTowards(progress, IsOpen ? 1 : 0, seconds / .75f);
        panel.localPosition = Vector3.forward * Mathf.SmoothStep(0, travel, progress);
    }
}
