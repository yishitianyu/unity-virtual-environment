using System;
using UnityEngine;
#if !CAFE_VR_ONLY
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

// Local service tickets are independent of the third-floor coffee workshop.
[DefaultExecutionOrder(50)]
public sealed class Floor2DiningService : MonoBehaviour
{
    public enum Stage { Waiting, Calling, Ordered, OnTray, Dining, Clear, Collected, Done }

    [Serializable]
    public class Table
    {
        public string number;
        public string drink;
        public Transform place;
        public Transform arm;
        public GameObject cup;
        [NonSerialized] public Stage stage;
        [NonSerialized] public float diningLeft;
        [NonSerialized] public Text sign;
    }

    public Table[] tables;
    public Transform counter;
    public Transform tray;
    public enum RoundState { Ready, Playing, Won, TimedOut }
    public RoundState State { get; private set; }
    public int Level { get; private set; }
    public float Remaining { get; private set; }
    public int TotalStars { get; private set; }

    static readonly string[] LevelNames = { "Morning service", "Lunch for two", "Afternoon rush" };
    static readonly int[] Limits = { 60, 80, 90 };
    const int MistakeCost = 5;
    int Limit => Limits[Level - 1];
    bool Final => Level == Limits.Length;
    bool Finished => State == RoundState.Won || State == RoundState.TimedOut;
    Floor2Hud hud;
    int mistakes;
#if !CAFE_VR_ONLY
    Transform visitor;
    internal bool tourUse, tourSwitch;
    internal void RestartService()
    {
        tourUse = tourSwitch = false;
        BeginLevel(1);
    }
#endif
    Camera view;
    Text counterSign;
    int selected = -1;
    int cleared;
    string notice;
    float noticeUntil;
    static readonly Color Pine = new Color32(23, 69, 59, 255);
    static readonly Color Copper = new Color32(150, 63, 29, 255);

    void Start()
    {
        view = Camera.main;
        foreach (var table in tables)
            table.sign = MakeSign(table.place, new Vector3(0, .95f, 0), 360, 86, .00235f);
        counterSign = MakeSign(counter, new Vector3(0, .85f, 0), 400, 86, .0026f);
        hud = new Floor2Hud(transform);
        BeginLevel(1);
    }

    // World-space signs remain visible to both eyes without a screen-space overlay.
    static Text MakeSign(Transform parent, Vector3 offset, float width, float height, float scale)
    {
        var canvas = new GameObject("Service sign", typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)canvas.transform;
        rect.SetParent(parent, false);
        rect.localPosition = offset;
        rect.localScale = Vector3.one * scale;
        rect.sizeDelta = new Vector2(width, height);
        canvas.gameObject.AddComponent<Image>().color = Pine;
        var text = new GameObject("Label", typeof(Text)).GetComponent<Text>();
        text.transform.SetParent(rect, false);
        text.rectTransform.sizeDelta = rect.sizeDelta - new Vector2(14, 6);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = width > 500 ? 32 : 30;
        text.fontStyle = FontStyle.Bold;
        text.color = new Color32(255, 242, 211, 255);
        text.raycastTarget = false;
        return text;
    }

    void BeginLevel(int level)
    {
        Level = level;
        if (level == 1) TotalStars = 0;
        Remaining = Limit;
        State = RoundState.Ready;
        selected = -1;
        cleared = mistakes = 0;
        noticeUntil = 0;
        tray.gameObject.SetActive(false);
        for (int i = 0; i < tables.Length; i++)
        {
            var table = tables[i];
            table.cup.SetActive(false);
            table.cup.transform.SetParent(table.place, false);
            table.cup.transform.localPosition = Vector3.zero;
            table.diningLeft = 0;
            table.stage = i < Mathf.Min(Level, 2) ? Stage.Calling : Stage.Waiting;
            table.sign.transform.parent.gameObject.SetActive(i < Level);
        }
        counterSign.transform.parent.gameObject.SetActive(true);
        hud.Begin(Level, LevelNames[level - 1]);
    }

    void AdvanceClock(float seconds)
    {
        Remaining = Mathf.Max(0, Remaining - seconds);
        if (Remaining <= 0) EndLevel(false);
    }

    void EndLevel(bool won)
    {
        State = won ? RoundState.Won : RoundState.TimedOut;
        int stars = !won ? 0 : mistakes > 0 ? 1 : Remaining >= Limit / 3f ? 3 : 2;
        TotalStars += stars;
        tray.gameObject.SetActive(false);
        counterSign.transform.parent.gameObject.SetActive(false);
        foreach (var table in tables)
        {
            table.sign.transform.parent.gameObject.SetActive(false);
            table.arm.localRotation = Quaternion.Euler(-40, 0, -7);
        }
        hud.Result(won, Final, stars, TotalStars, mistakes, cleared, Level, Remaining);
    }

    void Notify(string text)
    {
        notice = text;
        noticeUntil = Time.time + 2;
    }

    void Update()
    {
        bool xr = CafeRig.VR;
        if (!view) view = Camera.main;
        if (!view) return;
        Transform actor = CafeRig.Tracking ? view.transform : null;
        bool use = CafeRig.Use;
        bool cycle = CafeRig.Grip;
#if !CAFE_VR_ONLY
        if (!xr)
        {
            if (!visitor)
            {
                var tour = FindAnyObjectByType<CafeThirdPersonTour>();
                if (tour) visitor = tour.transform;
            }
            actor = visitor;
            var keys = Keyboard.current;
            use = DiningPresentation.Guided ? tourUse : keys != null && keys.eKey.wasPressedThisFrame;
            cycle = DiningPresentation.Guided ? tourSwitch : keys != null && keys.fKey.wasPressedThisFrame;
            tourUse = tourSwitch = false;
        }
#endif
        Vector3 local = actor ? transform.InverseTransformPoint(actor.position) : Vector3.zero;
        bool inside = actor && local.y > -.25f && local.y < 2.6f && Mathf.Abs(local.x) < 4 && Mathf.Abs(local.z) < 3;
        hud.Visible = inside;
        tray.gameObject.SetActive(inside && !Finished && selected >= 0);
        if (!inside) return;

        if (Finished)
        {
            if (!use) return;
            BeginLevel(State == RoundState.TimedOut ? Level : Final ? 1 : Level + 1);
            use = cycle = false;
        }
        if (State == RoundState.Playing)
        {
            AdvanceClock(Time.deltaTime);
            if (Finished) return;
        }

        int nearby = -1;
        float closest = 1.39f * 1.39f;
        for (int i = 0; i < Level; i++)
        {
            Table table = tables[i];
            if (table.stage == Stage.Dining)
            {
                table.diningLeft -= Time.deltaTime;
                if (table.diningLeft <= 0) table.stage = Stage.Clear;
            }
            if (table.stage == Stage.Waiting) continue;
            float distance = DistanceSquared(actor.position, table.place.parent.position);
            if (distance < closest)
            {
                nearby = i;
                closest = distance;
            }
        }
        bool atCounter = DistanceSquared(actor.position, counter.position) < closest;
        if (cycle && selected >= 0 && tables[selected].stage == Stage.OnTray)
        {
            SelectNext();
            noticeUntil = 0;
        }
        if (use)
        {
            if (atCounter) UseCounter();
            else if (nearby >= 0) UseTable(tables[nearby]);
            else Notify("Move closer to a table or the service counter");
        }
        RefreshSigns(nearby, atCounter, xr);
        tray.gameObject.SetActive(!Finished && selected >= 0);
        if (!Finished && selected >= 0)
        {
            tray.position = xr ? CafeRig.CarryPoint(actor) : actor.TransformPoint(new Vector3(0, 1, .43f));
            tray.rotation = Quaternion.Euler(0, actor.eulerAngles.y, 0);
        }
    }

    static float DistanceSquared(Vector3 a, Vector3 b)
    {
        Vector3 d = a - b;
        return d.x * d.x + d.z * d.z;
    }

    void SelectNext()
    {
        for (int offset = 1; offset <= tables.Length; offset++)
        {
            int index = (selected + offset) % tables.Length;
            if (tables[index].stage != Stage.OnTray) continue;
            selected = index;
            return;
        }
        selected = -1;
    }

    void UseCounter()
    {
        if (selected >= 0 && tables[selected].stage == Stage.Collected)
        {
            Table dirty = tables[selected];
            dirty.cup.SetActive(false);
            dirty.stage = Stage.Done;
            selected = -1;
            cleared++;
            if (cleared == Level) EndLevel(true);
            else Notify("Returned dishes for " + dirty.number);
            return;
        }
        foreach (Table table in tables)
            if (table.stage == Stage.Ordered) table.stage = Stage.OnTray;
        SelectNext();
        if (selected < 0)
        {
            Notify("No drinks pending. Check the tables");
            return;
        }
        int total = 0;
        foreach (Table table in tables)
            if (table.stage == Stage.OnTray) total++;
        int slot = 0;
        foreach (Table table in tables)
            if (table.stage == Stage.OnTray) PlaceOnTray(table, (slot++ - (total - 1) * .5f) * .17f);
        Notify("Ready to deliver  /  " + total + " drinks");
    }

    void PlaceOnTray(Table table, float x)
    {
        table.cup.transform.SetParent(tray, false);
        table.cup.transform.localPosition = new Vector3(x, .018f, 0);
        table.cup.SetActive(true);
    }

    void UseTable(Table table)
    {
        switch (table.stage)
        {
            case Stage.Calling:
                State = RoundState.Playing;
                CafeSound.Play(CafeSound.Cue.Confirm, table.place.position);
                table.stage = Stage.Ordered;
                Notify("Order taken  /  " + table.number + "  " + table.drink);
                return;
            case Stage.OnTray:
                if (tables[selected] != table)
                {
                    CafeSound.Play(CafeSound.Cue.Reject, table.place.position);
                    mistakes++;
                    AdvanceClock(MistakeCost);
                    Notify($"Wrong table   -{MistakeCost}s    /    Drink for {tables[selected].number}");
                    return;
                }
                table.cup.transform.SetParent(table.place, false);
                table.cup.transform.localPosition = Vector3.zero;
                CafeSound.Play(CafeSound.Cue.Serve, table.place.position);
                table.stage = Stage.Dining;
                table.diningLeft = 6;
                SelectNext();
                var next = Final ? Array.Find(tables, t => t.stage == Stage.Waiting) : null;
                if (next != null) next.stage = Stage.Calling;
                Notify("Served " + table.number + (next != null ? "  /  New call at " + next.number : ""));
                return;
            case Stage.Clear:
                if (selected >= 0) { Notify("Empty your tray first"); return; }
                table.stage = Stage.Collected;
                selected = Array.IndexOf(tables, table);
                PlaceOnTray(table, 0);
                Notify("Return the used dishes to the counter");
                return;
            default:
                Notify(table.number + "  /  " + TableStatus(table));
                return;
        }
    }

    static string TableStatus(Table table)
    {
        switch (table.stage)
        {
            case Stage.Calling: return "Take order";
            case Stage.Ordered: return "Pick up at counter";
            case Stage.OnTray: return "Serve " + table.drink;
            case Stage.Dining: return "Dining   " + Mathf.CeilToInt(table.diningLeft) + "s";
            case Stage.Clear: return "Clear table";
            case Stage.Collected: return "Return dishes";
            case Stage.Done: return "Clean";
            default: return "Seated";
        }
    }

    void RefreshSigns(int nearby, bool atCounter, bool xr)
    {
        if (Finished) return;
        string action = xr ? "Trigger" : "[E]";
        string change = xr ? "Grip" : "[F]";
        bool dirty = selected >= 0 && tables[selected].stage == Stage.Collected;
        string desk = dirty ? "Return dishes" : "Pick up orders";
        counterSign.text = "SERVICE\n" + desk;
        counterSign.transform.parent.rotation = view.transform.rotation;
        int drinks = 0;
        foreach (var table in tables)
        {
            bool calling = table.stage == Stage.Calling;
            bool clear = table.stage == Stage.Clear;
            if (table.stage == Stage.OnTray) drinks++;
            table.arm.localRotation = Quaternion.Euler(calling ? -145 + Mathf.Sin(Time.time * 4) * 10 : -40, 0, -7);
            table.sign.text = table.number + (calling ? "   CALL" : "") + "\n" + TableStatus(table);
            var panel = table.sign.transform.parent;
            panel.rotation = view.transform.rotation;
            panel.GetComponent<Image>().color = calling || clear ? Copper : Pine;
        }
        string goal;
        if (dirty) goal = "Return dishes to the counter";
        else if (selected >= 0)
        {
            Table order = tables[selected];
            goal = $"Tray    {order.number}   /   {order.drink}" + (drinks > 1 ? $"      {change} Switch" : "");
        }
        else if (State == RoundState.Ready) goal = "First order starts the clock    /    Wrong table -5s";
        else goal = "Serve every guest and return the dishes";

        string task = NextAction();
        if (atCounter && (dirty || Array.Exists(tables, t => t.stage == Stage.Ordered)))
            task = action + "  " + desk;
        else if (nearby >= 0)
        {
            Table table = tables[nearby];
            if (table.stage == Stage.Calling || table.stage == Stage.OnTray || table.stage == Stage.Clear)
                task = action + "  " + table.number + "  /  " + TableStatus(table);
        }
        hud.Show(Remaining, Limit, cleared, Level, State == RoundState.Ready, goal,
            Time.time < noticeUntil ? notice : task);
    }

    string NextAction()
    {
        if (selected >= 0) return tables[selected].stage == Stage.Collected
            ? "Walk to PICK UP" : "Deliver to table " + tables[selected].number;
        var call = Array.Find(tables, t => t.stage == Stage.Calling);
        if (call != null) return "Take order at table " + call.number;
        if (Array.Exists(tables, t => t.stage == Stage.Ordered)) return "Collect drinks at PICK UP";
        var clear = Array.Find(tables, t => t.stage == Stage.Clear);
        if (clear != null) return "Clear table " + clear.number;
        return "Wait for the guests to finish";
    }

    void LateUpdate()
    {
        if (view && hud != null) hud.Follow(view);
    }
}
