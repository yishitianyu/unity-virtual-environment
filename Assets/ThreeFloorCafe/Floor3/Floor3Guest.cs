using UnityEngine;
using UnityEngine.UI;

// One place at the entrance, two chairs at the shared table. The booth stays private.
public sealed class Floor3Guest : MonoBehaviour
{
    public enum Phase { Away, Arriving, Waiting, Walking, Ordering, Reacting, Leaving }
    public Transform body, head, bubble;
    public Transform[] legs, knees, arms, brows;
    public Text heading, request;
    public Image meter, card;
    public Phase State { get; private set; }
    public int Seat { get; private set; }
    public int Drink { get; private set; }
    public int Side { get; private set; }
    public float Remaining { get; private set; }
    public bool Seated => State == Phase.Ordering || State == Phase.Reacting && Seat >= 0;
    public string Ticket { get; private set; }
    public string Number => Seat < 0 ? "LINE" : "B" + (Seat+1);

    static readonly Vector3 Landing = new Vector3(3.43f,0,-2.37f);
    static readonly Vector3 Line = new Vector3(3.43f,0,-1.25f);
    static readonly Color Pine = new Color32(18,61,53,255), Red = new Color32(163,49,31,255);
    int waypoint;
    int shownSeconds;
    bool angry;
    float sit;
    GameObject meal;

    public void Arrive()
    {
        Seat = -1;
        shownSeconds = -1;
        sit = 0;
        angry = false;
        State = Phase.Arriving;
        transform.localPosition = Landing;
        bubble.gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    public void Assign(int seat, int drink, int side)
    {
        Seat = seat;
        Drink = drink;
        Side = side;
        Ticket = Floor3Coffee.Menu[drink].Name + Floor3Customers.Sides[side];
        shownSeconds = -1;
        State = Phase.Walking;
        waypoint = 0;
        bubble.gameObject.SetActive(false);
    }

    // Follow the clear aisle, approaching each chair from the side.
    Vector3 Point(int index)
    {
        float z = Seat == 0 ? -.4f : 1.8f;
        switch (index)
        {
            case 0: return State == Phase.Leaving ? new Vector3(2.83f,0,-1.63f) : new Vector3(2.15f,0,-1.06f);
            case 1: return new Vector3(State == Phase.Leaving ? 2.83f : 2.15f,0,z);
            case 2: return new Vector3(1.2f,0,z);
            default: return new Vector3(3.1f,0,-1.97f);
        }
    }

    bool Walk(Vector3 point, float dt)
    {
        var delta = point - transform.localPosition;
        if (delta.sqrMagnitude > .0001f)
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.LookRotation(delta), dt*520);
        transform.localPosition = Vector3.MoveTowards(transform.localPosition, point, dt*1.35f);
        return transform.localPosition == point;
    }

    public void Reject() => Remaining = Mathf.Max(0, Remaining-12);

    public void React(string title, string response, GameObject tray)
    {
        State = Phase.Reacting;
        meal = tray;
        angry = !meal;
        Remaining = angry ? 2.6f : 6;
        heading.text = title;
        request.text = response;
        card.color = angry ? Red : Pine;
        meter.transform.localScale = Vector3.one;
        meter.color = angry ? new Color(1,.54f,.3f) : new Color(1,.79f,.37f);
    }

    public void Advance(Floor3Customers room, float dt)
    {
        switch (State)
        {
            case Phase.Away: return;
            case Phase.Arriving:
                if (Walk(Line,dt)) { State = Phase.Waiting; Remaining = room.queueSeconds; }
                break;
            case Phase.Walking:
                if (Walk(Point(waypoint),dt) && ++waypoint == 3)
                {
                    State = Phase.Ordering;
                    Remaining = room.orderSeconds;
                }
                break;
            case Phase.Waiting:
            case Phase.Ordering:
                Remaining -= dt;
                if (Remaining <= 0)
                {
                    room.Missed++;
                    React(Number+"   /   ANGRY", "Too long!", null);
                }
                break;
            case Phase.Reacting:
                Remaining -= dt;
                if (Remaining <= 0)
                {
                    if (meal) { meal.SetActive(false); Destroy(meal); }
                    State = Phase.Leaving;
                    waypoint = Seat < 0 ? -1 : 1;
                    bubble.gameObject.SetActive(false);
                }
                break;
            case Phase.Leaving:
                if (Walk(waypoint < -1 ? Landing : Point(waypoint),dt) && --waypoint < -2)
                {
                    State = Phase.Away;
                    gameObject.SetActive(false);
                    return;
                }
                break;
        }
        if (State == Phase.Waiting || State == Phase.Ordering)
        {
            float fraction = Remaining / (Seat < 0 ? room.queueSeconds : room.orderSeconds);
            int seconds = Mathf.CeilToInt(Remaining);
            if (seconds != shownSeconds || angry != (fraction <= .25f))
            {
                shownSeconds = seconds;
                if (!angry && fraction <= .25f) CafeSound.Play(CafeSound.Cue.Warning, transform.position);
                angry = fraction <= .25f;
                bubble.gameObject.SetActive(true);
                heading.text = Number + (angry ? "   /   HURRY!   " : "    /    ") + seconds+"s";
                request.text = Seat < 0 ? "A seat, please" : Ticket;
                card.color = angry ? Red : Pine;
                meter.color = angry ? new Color(1,.59f,.28f) : new Color(.53f,.91f,.73f);
            }
            meter.transform.localScale = new Vector3(Mathf.Clamp01(fraction),1,1);
        }
        Pose(dt);
    }

    void Pose(float dt)
    {
        bool still = Seated || State == Phase.Waiting || State == Phase.Reacting;
        if (still)
        {
            float yaw = Seat < 0 ? -70 : Seat == 0 ? 0 : 180;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, Quaternion.Euler(0,yaw,0), dt*500);
        }
        sit = Mathf.MoveTowards(sit, Seated ? 1 : 0, dt*3.5f);
        float swing = still ? 0 : Mathf.Sin(Time.time*10);
        body.localPosition = Vector3.up*(.73f-.135f*sit+.024f*Mathf.Abs(swing));
        head.localRotation = Quaternion.Euler(angry ? 9 : Mathf.Sin(Time.time*2)*3, angry ? Mathf.Sin(Time.time*10)*10 : 0,0);
        for (int i=0;i<2;i++)
        {
            float sign = i==0 ? -1 : 1;
            legs[i].localRotation = Quaternion.Euler(sign*swing*23 - 88*sit,0,0);
            knees[i].localRotation = Quaternion.Euler(88*sit+Mathf.Max(0,sign*swing*18),0,0);
            arms[i].localRotation = Quaternion.Euler(-sign*swing*22 - 40*sit - (angry ? 24 : 0),0,sign*7);
            brows[i].localRotation = Quaternion.Euler(0,0,sign*(angry ? 27 : -5));
        }
    }

    void LateUpdate()
    {
        if (!bubble.gameObject.activeSelf) return;
        var camera = Camera.main;
        if (!camera) return;
        bubble.rotation = camera.transform.rotation;
        // Limit the angular size near the player so a close bubble won't fill the view.
        float distance = Vector3.Distance(camera.transform.position,bubble.position);
        bubble.localScale = Vector3.one * Mathf.Min(.0021f, distance*.00092f);
    }
}
