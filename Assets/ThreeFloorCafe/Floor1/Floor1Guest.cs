using UnityEngine;
using UnityEngine.UI;

// Floor 1 guest. Walk cycle and sit pose follow the third-floor customers.
public sealed class Floor1Guest : MonoBehaviour
{
    public enum Phase { Away, Queue, Entering, Seated, Leaving }

    public Phase State { get; private set; }
    public int Seat { get; private set; } = -1;
    public string Drink { get; private set; }
    public float Remaining { get; private set; }
    public bool WaitingForOrder => State == Phase.Seated;
    public bool WaitingAtDoor { get; private set; }
    public bool DoorOpen;

    Transform bubble;
    Text heading;
    Text request;
    Image meter;
    Image card;
    float patience;
    Vector3[] path;
    int step;
    int waitStep = -1;
    float sit;
    float seatYaw;
    bool moving;
    Transform body;
    Transform head;
    Transform[] legs;
    Transform[] knees;
    Transform[] arms;
    Transform[] brows;

    public void BindPose(Floor3Guest source)
    {
        if (!source) return;
        body = source.body;
        head = source.head;
        legs = source.legs;
        knees = source.knees;
        arms = source.arms;
        brows = source.brows;
        source.enabled = false;
    }

    public void Spawn(Vector3 outside)
    {
        Seat = -1;
        Drink = "";
        State = Phase.Queue;
        path = null;
        step = 0;
        waitStep = -1;
        sit = 0f;
        moving = false;
        WaitingAtDoor = false;
        transform.localPosition = outside;
        transform.localRotation = Quaternion.identity;
        gameObject.SetActive(true);
        if (bubble) bubble.gameObject.SetActive(false);
    }

    public void HoldQueue(Vector3 slot)
    {
        if (State != Phase.Queue) return;
        moving = Walk(slot, Time.deltaTime);
        if (!moving) Face(Vector3.forward, Time.deltaTime);
    }

    public void Enter(int seat, string drink, Vector3[] route, float patience, float yaw)
    {
        Seat = seat;
        Drink = drink;
        seatYaw = yaw;
        Remaining = patience;
        this.patience = patience;
        State = Phase.Entering;
        path = route;
        step = 0;
        waitStep = -1;
        if (bubble) bubble.gameObject.SetActive(false);
    }

    public void Leave(Vector3[] route, int doorStep)
    {
        State = Phase.Leaving;
        path = route;
        step = 0;
        waitStep = doorStep;
        Seat = -1;
        WaitingAtDoor = false;
        if (bubble) bubble.gameObject.SetActive(false);
    }

    public void BindBubble(Transform bubbleRoot, Text title, Text line, Image bar, Image face)
    {
        bubble = bubbleRoot;
        heading = title;
        request = line;
        meter = bar;
        card = face;
        if (bubble) bubble.gameObject.SetActive(false);
    }

    public bool Tick(float dt)
    {
        moving = false;
        WaitingAtDoor = false;
        switch (State)
        {
            case Phase.Entering:
                if (Follow(dt))
                {
                    State = Phase.Seated;
                    transform.localRotation = Quaternion.Euler(0f, seatYaw, 0f);
                }
                break;
            case Phase.Seated:
                Remaining -= dt;
                ShowOrder();
                if (Remaining <= 0f) return true;
                break;
            case Phase.Leaving:
                if (Follow(dt))
                {
                    State = Phase.Away;
                    gameObject.SetActive(false);
                }
                break;
        }

        Pose(dt);
        FaceBubble();
        return false;
    }

    bool Follow(float dt)
    {
        if (path == null || step >= path.Length) return true;
        if (State == Phase.Leaving && step == waitStep && !DoorOpen && Reached(path[step]))
        {
            WaitingAtDoor = true;
            Face(Vector3.right, dt);
            return false;
        }
        if (Walk(path[step], dt)) step++;
        else moving = true;
        return step >= path.Length;
    }

    bool Walk(Vector3 point, float dt)
    {
        Vector3 delta = point - transform.localPosition;
        delta.y = 0f;
        if (delta.sqrMagnitude > 0.0001f)
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.LookRotation(delta), dt * 520f);
        transform.localPosition = Vector3.MoveTowards(transform.localPosition, new Vector3(point.x, transform.localPosition.y, point.z), dt * 1.35f);
        bool arrived = (transform.localPosition - new Vector3(point.x, transform.localPosition.y, point.z)).sqrMagnitude < 0.0004f;
        moving = !arrived;
        return arrived;
    }

    bool Reached(Vector3 point)
    {
        Vector3 delta = point - transform.localPosition;
        delta.y = 0f;
        return delta.sqrMagnitude < 0.0004f;
    }

    void Face(Vector3 direction, float dt)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.LookRotation(direction), dt * 360f);
    }

    void Pose(float dt)
    {
        bool seated = State == Phase.Seated;
        sit = Mathf.MoveTowards(sit, seated ? 1f : 0f, dt * 3.5f);
        if (seated)
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.Euler(0f, seatYaw, 0f), dt * 500f);

        float swing = seated || !moving ? 0f : Mathf.Sin(Time.time * 10f);
        if (body) body.localPosition = Vector3.up * (0.73f - 0.135f * sit + 0.024f * Mathf.Abs(swing));
        if (head) head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 2f) * 3f, 0f, 0f);
        if (legs == null || knees == null || arms == null) return;
        for (int i = 0; i < 2 && i < legs.Length; i++)
        {
            float sign = i == 0 ? -1f : 1f;
            if (legs[i]) legs[i].localRotation = Quaternion.Euler(sign * swing * 23f - 88f * sit, 0f, 0f);
            if (i < knees.Length && knees[i]) knees[i].localRotation = Quaternion.Euler(88f * sit + Mathf.Max(0f, sign * swing * 18f), 0f, 0f);
            if (i < arms.Length && arms[i]) arms[i].localRotation = Quaternion.Euler(-sign * swing * 22f - 40f * sit, 0f, sign * 7f);
            if (brows != null && i < brows.Length && brows[i]) brows[i].localRotation = Quaternion.Euler(0f, 0f, sign * -5f);
        }
    }

    void ShowOrder()
    {
        if (!bubble) return;
        bubble.gameObject.SetActive(true);
        float fraction = patience <= 0f ? 0f : Mathf.Clamp01(Remaining / patience);
        bool hurry = fraction <= 0.25f;
        int seconds = Mathf.CeilToInt(Remaining);
        if (heading) heading.text = "A" + (Seat + 1) + (hurry ? "    /    HURRY!    " : "    /    ") + seconds + "s";
        if (request) request.text = Drink;
        if (card) card.color = hurry ? new Color32(163, 49, 31, 255) : new Color32(18, 61, 53, 255);
        if (meter)
        {
            meter.color = hurry ? new Color(1f, 0.59f, 0.28f) : new Color(0.53f, 0.91f, 0.73f);
            meter.transform.localScale = new Vector3(fraction, 1f, 1f);
        }
    }

    void FaceBubble()
    {
        if (!bubble || !bubble.gameObject.activeSelf || !Camera.main) return;
        bubble.rotation = Camera.main.transform.rotation;
        float distance = Vector3.Distance(Camera.main.transform.position, bubble.position);
        bubble.localScale = Vector3.one * Mathf.Min(0.0021f, distance * 0.00092f);
    }
}
