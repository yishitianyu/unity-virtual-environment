using UnityEngine;
#if !CAFE_VR_ONLY
using UnityEngine.InputSystem;
#endif
using UnityEngine.XR;

// One modal at a time. The regular tour resumes when the book or workstation closes.
public sealed class Floor3Desk : MonoBehaviour
{
    public Transform shelf, tasks, guide;
    [Range(0, 1)] public float faultChance = .18f;
    public bool VisitedBooth { get; set; }
    public int Returned { get; set; }
    public readonly Floor3Coffee Order = new Floor3Coffee();
    public bool IsOpen => page != Page.Closed;

    enum Page { Closed, Pull, Tasks, Guide, Menu, Brew, Score, Fault, Repair, Fixed }
    Page page;
    Floor3Service service;
    Floor3Page ui;
    Transform book;
    Vector3 rest;
    Camera view;
#if !CAFE_VR_ONLY
    Behaviour tour;
    Vector3 viewPosition;
    Quaternion viewRotation;
    Renderer avatar;
#endif
    float began;
    int device;
    readonly int[] uses = new int[2];
    readonly bool[] broken = new bool[2];
    bool stickHeld;

    void Awake() => service = GetComponent<Floor3Service>();

    void Open(Transform actor)
    {
        if (ui == null) ui = new Floor3Page(transform);
        view = Camera.main;
#if !CAFE_VR_ONLY
        if (CafeRig.VR) return;
        tour = actor.GetComponent("CafeThirdPersonTour") as Behaviour;
        if (tour && tour.enabled) tour.enabled = false;
        else tour = null;
#endif
    }

    public void ReadBook(Transform actor, bool readGuide)
    {
        Open(actor);
        book = readGuide ? guide : tasks;
        rest = book.localPosition;
#if !CAFE_VR_ONLY
        if (tour && view)
        {
            viewPosition = view.transform.position;
            viewRotation = view.transform.rotation;
            avatar = actor.GetComponentInChildren<Renderer>();
            if (avatar && avatar.enabled) avatar.enabled = false;
            else avatar = null;
            view.transform.position = shelf.TransformPoint(0, 1.47f, -.91f);
            view.transform.LookAt(shelf.TransformPoint(0, 1.43f, 0));
        }
#endif
        page = Page.Pull;
        began = Time.time;
    }

    public void OpenStation(Transform actor)
    {
        Open(actor);
        Show(Order.Active ? Page.Brew : Page.Menu);
    }

    public void Replate(Transform actor)
    {
        Open(actor);
        Show(Page.Score);
    }

    void TakeTray(int side)
    {
        service.customers.Plate(Order,side);
        service.SetCoffee(false,"02  ESPRESSO");
        Close();
    }

    // The first operation is safe. A fault can only start before a new operation.
    public bool CheckFault(Transform actor, Floor3SlidingDoor door)
    {
        device = door == service.entrance ? 0 : 1;
        if (!broken[device])
        {
            int count = ++uses[device];
            if (count == 1 || faultChance <= 0 || (count < 6 && Random.value >= faultChance)) return false;
            broken[device] = true;
        }
        Open(actor);
        CafeSound.Play(CafeSound.Cue.Fault, door.transform.position);
        Show(Page.Fault);
        return true;
    }

    public void Close() => Leave(false);

    void Leave(bool nextStation)
    {
        if (book)
        {
            book.localPosition = rest;
            book = null;
#if !CAFE_VR_ONLY
            if (tour && view) view.transform.SetPositionAndRotation(viewPosition, viewRotation);
            if (avatar) avatar.enabled = true;
#endif
        }
        if (page == Page.Brew && !nextStation)
        {
            Order.Cancel();
            service.SetCoffee(false, "ESPRESSO");
        }
#if !CAFE_VR_ONLY
        if (tour) tour.enabled = true;
        tour = null;
#endif
        ui?.Hide();
        page = Page.Closed;
    }

    void OnDisable() { if (IsOpen) Close(); }

    public void HandleInput(bool use, bool grip)
    {
#if !CAFE_VR_ONLY
        var keys = CafeRig.VR ? null : Keyboard.current;
        grip |= keys != null && keys.escapeKey.wasPressedThisFrame;
#endif
        if (grip) { Close(); return; }
        if (page == Page.Pull)
        {
            float fraction = Mathf.SmoothStep(0, 1, (Time.time - began) / .52f);
            book.localPosition = rest + new Vector3(0,.025f,-.22f) * fraction;
            if (fraction >= 1) Show(book == tasks ? Page.Tasks : Page.Guide);
            return;
        }
        if (page == Page.Brew && Order.Running)
        {
            Order.Tick(Time.timeAsDouble);
            if (Order.Finished) { Score(); return; }
            ui.UpdateTimer(Order);
        }
        if (page == Page.Repair)
        {
            float fraction = Mathf.Clamp01((Time.time - began) / 2);
            ui.SetProgress(fraction);
            if (fraction >= 1)
            {
                broken[device] = false;
                uses[device] = 0;
                CafeSound.Play(CafeSound.Cue.Repair, view.transform.position);
                Show(Page.Fixed);
                return;
            }
        }

        if (page == Page.Menu || page == Page.Score) ui.UpdateTickets(service.customers.Tickets);
        int motion = 0;
        if (CafeRig.VR && InputDevices.GetDeviceAtXRNode(XRNode.RightHand).TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 axis))
        {
            float direction = Mathf.Abs(axis.x) > Mathf.Abs(axis.y) ? axis.x : -axis.y;
            if (!stickHeld && Mathf.Abs(direction) > .6f) motion = direction > 0 ? 1 : -1;
            stickHeld = Mathf.Abs(direction) > .4f;
        }
#if !CAFE_VR_ONLY
        if (keys != null)
        {
            if (keys.rightArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame) motion = 1;
            if (keys.leftArrowKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame) motion = -1;
            use |= keys.enterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame;
            if (page == Page.Menu)
            {
                for (int i = 0; i < 3; i++)
                    if (keys[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame) { Begin(i); return; }
            }
        }
#endif
        ui.Input(motion, use);
    }

    void Begin(int index)
    {
        Order.StartOrder(index);
        service.workshop.NewOrder();
        service.SetCoffee(false, "02  ESPRESSO");
        Leave(true);
    }

    void Step()
    {
        var current = Order.Required;
        CafeSound.Play(current == Floor3Coffee.Machine.Grinder ? CafeSound.Cue.Grind :
            !Order.Running && Order.Drink.Steps[Order.Step] == Floor3Coffee.Extraction ?
            CafeSound.Cue.Brew : CafeSound.Cue.Confirm, service.workshop.machines[(int)current].position);
        Order.Advance(Time.timeAsDouble);
        if (Order.Finished) { Score(); return; }
        service.machineDisplay.text = Order.Running ? "BREWING" : "02  ESPRESSO";
        if (current != Order.Required) { Leave(true); return; }
        Show(Page.Brew);
    }

    void Score()
    {
        bool burnt = Order.Rating == Floor3Coffee.Result.Burnt;
        if (burnt) CafeSound.Play(CafeSound.Cue.Reject, service.machine.position);
        service.SetCoffee(!burnt, burnt ? "BURNT" : "READY");
        Show(Page.Score);
    }

    void Show(Page next)
    {
        page = next;
        bool maintenance = next == Page.Fault || next == Page.Repair || next == Page.Fixed;
        ui.Begin(view, book ? "STAFF LIBRARY" : maintenance ? "MAINTENANCE" : "COFFEE BAR");
        switch (page)
        {
            case Page.Tasks:
                ui.Tasks(VisitedBooth, Returned, Order.Completed);
                ui.Button(54, 430, 265, "Read guide", () => SwitchBook(guide));
                break;
            case Page.Guide:
                ui.Guide();
                ui.Button(54, 430, 265, "View tasks", () => SwitchBook(tasks));
                break;
            case Page.Menu:
                ui.Menu(Order.Completed, Begin);
                break;
            case Page.Brew:
                ui.Recipe(Order, Step);
                break;
            case Page.Score:
                ui.Score(Order,TakeTray);
                ui.Button(370, 418, 240, "Try again", () => Begin(Order.Selection));
                ui.Button(632, 418, 240, "All recipes", () => Show(Page.Menu));
                break;
            case Page.Fault:
            case Page.Repair:
            case Page.Fixed:
                string name = device == 0 ? "Stair door" : "Booth 301 door";
                ui.Maintenance(name, page == Page.Repair, page == Page.Fixed);
                if (page == Page.Fault) ui.Button(370, 418, 350, "Clear and reset track",
                    () => { began = Time.time; Show(Page.Repair); });
                if (page == Page.Fixed) ui.Button(370, 418, 320, "Open door", Resume);
                break;
        }
        ui.End(Close);
    }

    void SwitchBook(Transform next)
    {
        book.localPosition = rest;
        book = next;
        rest = book.localPosition;
        ui.Hide();
        page = Page.Pull;
        began = Time.time;
    }

    void Resume()
    {
        Floor3SlidingDoor door = device == 0 ? service.entrance : service.booth;
        if (!door.IsOpen) door.Toggle(door.transform.position);
        if (device == 1) VisitedBooth = true;
        Close();
    }
}
