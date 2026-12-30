using UnityEngine;
using Phase = Floor3Guest.Phase;
using Result = Floor3Coffee.Result;

public sealed class Floor3Customers : MonoBehaviour
{
    public Floor3Guest[] guests;
    public Transform tray;
    public GameObject donut, cake;
    [Min(1)] public float queueSeconds = 45, orderSeconds = 100, arrivalSeconds = 14;
    public static readonly string[] Sides = { "", " + Donut", " + Cake" };
    public int Tips { get; private set; }
    public int Served { get; private set; }
    public int Missed { get; set; }
    public bool Carrying => tray.gameObject.activeSelf;
    public string Plated => Floor3Coffee.Menu[drink].Name + Sides[side];
    readonly Floor3Guest[] seats = new Floor3Guest[2];
    float arrival;
    int drink, side;
    Result quality;

    public string Tickets
    {
        get
        {
            string text = "";
            foreach (var guest in seats)
                if (guest && guest.State == Phase.Ordering)
                    text += (text.Length == 0 ? "" : "     /     ") + guest.Number + "   " + guest.Ticket;
            return text.Length == 0 ? "No open orders" : text;
        }
    }

    public void Tick(float dt)
    {
        Floor3Guest waiting = null, free = null;
        bool entryBusy = false;
        foreach (var guest in guests)
        {
            guest.Advance(this,dt);
            if (guest.State == Phase.Away) free = guest;
            else if (guest.Seat < 0) entryBusy = true;
            if (guest.State == Phase.Waiting) waiting = guest;
        }
        for (int i=0;i<seats.Length;i++)
        {
            var guest = seats[i];
            if (guest && (guest.State == Phase.Leaving || guest.State == Phase.Away)) seats[i] = null;
            if (seats[i] || !waiting) continue;
            int choice = Random.Range(0,Floor3Coffee.Menu.Length);
            var other = seats[1-i];
            if (other && other.Drink == choice) choice = (choice+1)%Floor3Coffee.Menu.Length;
            waiting.Assign(i,choice,Random.Range(0,Sides.Length));
            seats[i] = waiting;
            waiting = null;
        }
        arrival -= dt;
        if (!entryBusy && free && arrival <= 0)
        {
            free.Arrive();
            arrival = arrivalSeconds;
        }
    }

    public Floor3Guest Nearby(Vector3 position)
    {
        Vector3 p = transform.InverseTransformPoint(position);
        if (p.y < -.28f || p.y > 2.45f) return null;
        p.y = 0;
        foreach (var guest in seats)
            if (guest && guest.State == Phase.Ordering && (guest.transform.localPosition - p).sqrMagnitude < 1.12f)
                return guest;
        return null;
    }

    public void Plate(Floor3Coffee order,int dessert)
    {
        drink = order.Selection;
        quality = order.Rating;
        side = dessert;
        donut.SetActive(side == 1);
        cake.SetActive(side == 2);
        tray.gameObject.SetActive(true);
    }

    public void Hold(Transform actor)
    {
        var point = CafeRig.VR ? CafeRig.CarryPoint(actor) : actor.TransformPoint(.29f,1,.38f);
        tray.SetPositionAndRotation(point, Quaternion.Euler(0,actor.eulerAngles.y,0));
    }

    public string Serve(Floor3Guest guest)
    {
        if (!Carrying || guest.State != Phase.Ordering) return "No delivery pending";
        if (guest.Drink != drink)
        {
            CafeSound.Play(CafeSound.Cue.Reject, guest.transform.position);
            guest.Reject();
            return "Wrong drink! " + guest.Number + " wants " + guest.Ticket + "  (-12s)";
        }
        bool exact = guest.Side == side;
        bool good = quality == Result.Balanced;
        bool fast = guest.Remaining >= orderSeconds*.5f;
        int tier = !exact || !good || guest.Remaining <= orderSeconds*.25f ? 1 : fast ? 3 : 2;
        int amount = tier == 1 ? 1 : tier + drink + side;
        string medal = tier == 3 ? "GOLD" : tier == 2 ? "SILVER" : "BRONZE";
        string reply = !exact ? "Wrong side" : !good ? "Too weak" :
            tier == 3 ? "Perfect!" : tier == 2 ? "Thank you!" : "At last!";
        var meal = Instantiate(tray,transform);
        meal.localPosition = guest.Seat == 0 ? new Vector3(1.52f,.843f,.25f) : new Vector3(1.15f,.843f,1.12f);
        meal.localRotation = Quaternion.Euler(0,180*guest.Seat,0);
        tray.gameObject.SetActive(false);
        guest.React(guest.Number+"   /   "+medal+"   +$"+amount, reply, meal.gameObject);
        CafeSound.Play(CafeSound.Cue.Serve, guest.transform.position);
        Tips += amount;
        Served++;
        return reply + "    " + medal + "   +$" + amount;
    }
}
