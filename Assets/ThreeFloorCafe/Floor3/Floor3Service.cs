using UnityEngine;
#if !CAFE_VR_ONLY
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;
using Machine = Floor3Coffee.Machine;
using Tool = Floor3Workshop.Tool;
using Incident = Floor3Workshop.Incident;

// The third-floor module owns its interactions, without changing the shared player.
public sealed class Floor3Service : MonoBehaviour
{
    public Floor3SlidingDoor entrance, booth;
    public Transform machine, collection, cupReturn, plateReturn;
    public GameObject emptyCup, espresso, usedCup, usedPlate;
    public Text machineDisplay;

    public Floor3Desk desk;
    public Floor3Workshop workshop;
    public Floor3Customers customers;
    enum Action { None, Entrance, Booth, Coffee, Cups, Plates, Library, Tools }
    Machine nearbyMachine;
#if !CAFE_VR_ONLY
    Transform visitor;
#endif
    GameObject carried;
    Text status, hint;
    bool onFloor;
    int sorted;
    string message, prompt;
    float until;

    void SetOnFloor(bool inside)
    {
        if (!inside && desk.IsOpen) desk.Close();
        if (onFloor == inside && customers.gameObject.activeSelf == inside) return;
        onFloor = inside;
        // Keep the order and held items here while the player serves another floor.
        customers.gameObject.SetActive(inside);
        if (carried) carried.SetActive(inside);
        workshop.SetToolVisible(inside);
    }

    void Update()
    {
        bool xr = CafeRig.VR;
        Transform actor = CafeRig.Tracking && Camera.main ? Camera.main.transform : null;
        bool use = CafeRig.Use;
        bool collect = CafeRig.Grip;
#if !CAFE_VR_ONLY
        if (DiningPresentation.Guided)
        {
            SetOnFloor(false);
            return;
        }
        if (!xr)
        {
            if (!visitor)
            {
                var player = GameObject.Find("Third Person Visitor");
                if (player) visitor = player.transform;
            }
            actor = visitor;
            use = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            collect = Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame;
        }
#endif
        if (!actor) { SetOnFloor(false); return; }
        Vector3 position = actor.position;
        Vector3 room = transform.InverseTransformPoint(position);
        SetOnFloor(room.y > -.28f && room.y < 2.45f && Mathf.Abs(room.x) < 4.95f && Mathf.Abs(room.z) < 3);
        entrance.Advance(position, Time.deltaTime);
        booth.Advance(position, Time.deltaTime);
        if (!onFloor) return;
        customers.Tick(Time.deltaTime);
        Action action = Nearby(position);
        if (workshop.Tick(actor, action == Action.Coffee && nearbyMachine == workshop.FailedMachine))
            Notify("Service complete. Tool returned. Resume here.");
        workshop.UpdateIndicators(desk.Order);
        if (desk.IsOpen)
        {
            desk.HandleInput(use, collect);
            return;
        }
        if (workshop.Working) return;
        if (customers.Carrying)
        {
            customers.Hold(actor);
            var guest = customers.Nearby(position);
            if (guest && !(collect && action == Action.Coffee))
            {
                prompt = (xr ? "Trigger" : "[E]") + "   Serve " + guest.Number + "   /   " + guest.Ticket;
                if (use) Notify(customers.Serve(guest));
                return;
            }
            if (action == Action.Coffee)
            {
                prompt = xr ? "Grip   Change tray" : "[F]   Change tray";
                if (collect)
                {
                    customers.tray.gameObject.SetActive(false);
                    SetCoffee(true,"READY");
                    desk.Replate(actor);
                }
                return;
            }
        }
        prompt = action == Action.None ? "" : (xr ? "Trigger  " : "[E]  ") + Hint(action);
        if (action == Action.Coffee && nearbyMachine == Machine.Espresso && espresso.activeSelf && !carried && workshop.Equipped == Tool.None)
        {
            prompt += xr ? "    Grip  Take cup" : "    [F]  Take cup";
            if (collect) { desk.Replate(actor); return; }
        }
        if (action == Action.Tools)
        {
            prompt += xr ? "    Grip  Extinguisher" : "    [F]  Extinguisher";
            if (use || collect)
                Notify(carried || customers.Carrying ? "Empty your hands first" : workshop.Take(collect ? Tool.Extinguisher : Tool.Hammer));
        }
        if (action == Action.Library)
        {
            prompt += xr ? "     Grip  Guide" : "     [F]  Guide";
            if (use || collect) desk.ReadBook(actor, collect);
        }
        // The table and the inside door handle are within reach at the same time.
        Vector3 local = booth.transform.InverseTransformPoint(position);
        if (!carried && !customers.Carrying && local.x < -.25f && local.y > -.28f && local.y < 2.45f && Distance(collection, position) < .92f)
        {
            prompt += (xr ? "    Grip  " : "    [F]  ") + (sorted == 2 ? "Reset table 301" : sorted == 0 ? "Collect cup" : "Collect plate");
            if (collect)
            {
                if (workshop.Equipped == Tool.None) Collect();
                else Notify("Return your tool to the window rack first");
            }
        }
        if (use) Interact(action, actor);
        if (carried)
        {
            carried.transform.position = xr ? CafeRig.CarryPoint(actor) : actor.TransformPoint(.29f,1,.27f);
        }
    }

    static float Distance(Transform target, Vector3 position)
    {
        Vector3 d = target.position - position;
        return d.x*d.x + d.z*d.z;
    }

    Action Nearby(Vector3 position)
    {
        Vector3 p = transform.InverseTransformPoint(position);
        if (p.y < -.28f || p.y > 2.45f) return Action.None;
        if (p.z > 1.25f && p.z < 2.36f && Distance(desk.shelf, position) < 1.56f) return Action.Library;
        if (p.x > .15f && p.x < 3f && p.z > -2.87f && p.z < -1.23f)
        {
            if (p.x < .93f) return Action.Tools;
            nearbyMachine = p.x < 1.62f ? Machine.Grinder : p.x < 2.28f ? Machine.Water : Machine.Frother;
            return Action.Coffee;
        }
        if (Distance(entrance.transform, position) < 1.7f) return Action.Entrance;
        if (Distance(booth.transform, position) < 1.38f) return Action.Booth;
        if (p.x > 3.91f) return Action.None;
        float coffee = Distance(machine, position), cups = Distance(cupReturn, position), plates = Distance(plateReturn, position);
        if (Mathf.Min(coffee, cups, plates) > 1.48f) return Action.None;
        if (coffee < cups && coffee < plates) { nearbyMachine = Machine.Espresso; return Action.Coffee; }
        return cups < plates ? Action.Cups : Action.Plates;
    }

    string Hint(Action action)
    {
        switch (action)
        {
            case Action.Entrance:
            case Action.Booth:
                var door = action == Action.Entrance ? entrance : booth;
                return (door.IsOpen ? "Close " : "Open ") + door.label;
            case Action.Tools: return "Hammer";
            case Action.Coffee:
                if (!desk.Order.Active) return "Choose a drink";
                if (nearbyMachine != desk.Order.Required) return "Go to " + Floor3Coffee.Stations[(int)desk.Order.Required];
                if (workshop.Problem != Incident.None)
                    return workshop.Problem == Incident.Fire ? "Use extinguisher" : "Use hammer";
                return desk.Order.Drink.Steps[desk.Order.Step];
            case Action.Library: return "Shift tasks";
            case Action.Cups: return "Cup return";
            case Action.Plates: return "Plate return";
            default: return "";
        }
    }

    void Interact(Action action, Transform actor)
    {
        switch (action)
        {
            case Action.Entrance:
            case Action.Booth:
                var door = action == Action.Entrance ? entrance : booth;
                if (!door.IsOpen && desk.CheckFault(actor, door)) break;
                if (!door.Toggle(actor.position)) Notify("Step out of the doorway first");
                else
                {
                    CafeSound.Play(CafeSound.Cue.Door, door.transform.position);
                    if (door == booth && door.IsOpen) desk.VisitedBooth = true;
                }
                break;
            case Action.Coffee:
                if (carried) { Notify("Return the tableware first"); break; }
                if (workshop.Equipped != Tool.None && workshop.Problem == Incident.None)
                { Notify("Return your tool to the window rack first"); break; }
                if (desk.Order.Active)
                {
                    if (nearbyMachine != desk.Order.Required)
                    {
                        Notify("Next station: " + Floor3Coffee.Stations[(int)desk.Order.Required]);
                        break;
                    }
                    if (workshop.Problem != Incident.None)
                    {
                        Notify(workshop.StartRepair(nearbyMachine));
                        break;
                    }
                    if (!workshop.Ready(nearbyMachine))
                    {
                        Notify("Station stopped. Get the " + workshop.Needed + " at the window rack.");
                        break;
                    }
                }
                desk.OpenStation(actor);
                break;
            case Action.Cups:
            case Action.Plates:
                if (!carried) { Notify("Collect a used item from booth 301"); break; }
                if ((action == Action.Cups) != (carried == usedCup)) { Notify("Wrong tray - try the other one"); break; }
                carried.transform.position = (action == Action.Cups ? cupReturn : plateReturn).position;
                carried = null;
                sorted++;
                desk.Returned = Mathf.Max(desk.Returned, sorted);
                Notify(sorted == 2 ? "Table 301 cleared  2/2" : "Cup returned  1/2");
                break;
        }
    }

    Vector3 cupStart, plateStart;
    void Collect()
    {
        if (sorted < 2) { carried = sorted == 0 ? usedCup : usedPlate; return; }
        sorted = 0;
        usedCup.transform.localPosition = cupStart;
        usedPlate.transform.localPosition = plateStart;
        Notify("Table 301 reset");
    }

    void Awake()
    {
        cupStart = usedCup.transform.localPosition;
        plateStart = usedPlate.transform.localPosition;
    }

    public void SetCoffee(bool ready, string display)
    {
        espresso.SetActive(ready);
        emptyCup.SetActive(!ready);
        machineDisplay.text = display;
    }

    void Notify(string text) { message = text; until = Time.time + 1.6f; }

    string Stats => "Tips  $" + customers.Tips + "     /     Served  " + customers.Served + "     /     Left  " + customers.Missed;

    string CurrentTask()
    {
        if (customers.Carrying) return "Tray   /   " + customers.Plated + "     -     Serve at the shared table";
        var order = desk.Order;
        if (!order.Active && workshop.Equipped == Tool.None) return "";
        string task = order.Active ? order.Drink.Name + "   /   " + Floor3Coffee.Stations[(int)order.Required] : "Window rack";
        if (workshop.Problem != Incident.None) task += "   /   " + (workshop.Problem == Incident.Fire ? "FIRE" : "JAM") + " - " + workshop.Needed;
        if (workshop.Equipped != Tool.None) task += "   /   Holding: " + workshop.Equipped;
        return task;
    }

    string Instruction()
    {
        string line = prompt;
        if (carried) line += carried == usedCup ? "    Carrying cup" : "    Carrying plate";
        if (Time.time < until) line = message;
        if (workshop.Working)
            line = (workshop.Problem == Incident.Fire ? "Extinguishing " : "Repairing ") + Mathf.RoundToInt(100*workshop.Progress) + "%";
        return line;
    }

#if !CAFE_VR_ONLY
    void OnGUI()
    {
        if (CafeRig.VR || DiningPresentation.Guided || !onFloor || desk.IsOpen) return;
        GUI.Box(new Rect(15,Screen.height-47,300,31), Stats);
        string task = CurrentTask();
        if (task.Length > 0) GUI.Box(new Rect(Screen.width/2f - 245, 46, 490, 30), task);
        string line = Instruction();
        if (!string.IsNullOrWhiteSpace(line)) GUI.Box(new Rect(Screen.width / 2f - 230, Screen.height - 78, 460, 34), line);
    }
#endif

    static Text Label(Transform view, float y)
    {
        var panel = new GameObject("Floor 3 prompt", typeof(Canvas), typeof(Image));
        panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        var rect = (RectTransform)panel.transform;
        rect.SetParent(view, false);
        rect.localPosition = new Vector3(0, y, .78f);
        rect.localScale = Vector3.one * .00077f;
        rect.sizeDelta = new Vector2(860, 76);
        panel.GetComponent<Image>().color = new Color(.045f,.18f,.15f,.94f);
        var text = new GameObject("Instructions", typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(rect, false);
        text.rectTransform.sizeDelta = new Vector2(842, 74);
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 25;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1, .96f, .83f);
        CafeRig.DrawPanel(rect);
        return text;
    }

    void LateUpdate()
    {
        bool show = CafeRig.Tracking && onFloor && !desk.IsOpen;
        if (!status && !show) return;
        if (!status)
        {
            status = Label(Camera.main.transform, .29f);
            hint = Label(Camera.main.transform, -.29f);
        }
        status.transform.parent.gameObject.SetActive(show);
        hint.transform.parent.gameObject.SetActive(show);
        if (!show) return;
        string task = CurrentTask();
        status.text = task.Length == 0 ? Stats : Stats + "\n" + task;
        string line = Instruction();
        hint.text = string.IsNullOrWhiteSpace(line) ? "Visit the bookshelf for tasks and controls" : line;
    }
}
