using UnityEngine;
#if !CAFE_VR_ONLY
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;

// Floor 1 only takes orders. Guests queue outside, sit, then leave through the stair door.
[DefaultExecutionOrder(40)]
public sealed class Floor1Orders : MonoBehaviour
{
    const int SeatCount = 4;
    const int QueueSlots = 4;
    const int MaxCustomers = SeatCount + QueueSlots;

    static readonly string[] Drinks = { "Espresso", "Americano", "Latte" };
    static readonly Vector3[] SeatPoints =
    {
        new Vector3(0.05f, 0f, -1.28f),
        new Vector3(0.05f, 0f, 0.48f),
        new Vector3(1.40f, 0f, 0.15f),
        new Vector3(2.25f, 0f, -0.72f)
    };
    static readonly float[] SeatYaw = { 0f, 180f, 90f, 0f };
    static readonly Vector3 StairWait = new Vector3(3.15f, 0f, -2.45f);
    static readonly Vector3 StairExit = new Vector3(4.55f, 0f, -2.45f);

    readonly Floor1Guest[] guests = new Floor1Guest[MaxCustomers];
    readonly Floor1Guest[] seats = new Floor1Guest[SeatCount];
    Floor1Door door;
    Floor1Door stairDoor;
    Transform floor;
#if !CAFE_VR_ONLY
    Transform visitor;
#endif
    float spawnTimer;
    int level = 1;
    int taken;
    int missed;
    int goal = 4;
    float patience = 55f;
    float spawnEvery = 7f;
    bool levelDone;
    string note = "Take the seated guests' orders.";
    Text hudTitle;
    Text hudScore;
    Text hudNote;
    Text hudHint;
    Image hudMeter;
    RectTransform hudRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        GameObject floorObject = GameObject.Find("Floor1");
        if (!floorObject || floorObject.GetComponent<Floor1Orders>()) return;
        floorObject.AddComponent<Floor1Orders>();
    }

    void Start()
    {
        floor = transform;
        RestoreTables();
        BuildDoor();
        BuildStairDoor();
        BuildPlatform();
        UpgradeSeats();
        BuildGuests();
        BuildHud();
        spawnTimer = 1.2f;
    }

    void Update()
    {
        Transform actor = CafeRig.Tracking && Camera.main ? Camera.main.transform : null;
#if !CAFE_VR_ONLY
        if (!CafeRig.VR)
        {
            if (!visitor)
            {
                var tour = FindAnyObjectByType<CafeThirdPersonTour>();
                if (tour) visitor = tour.transform;
            }
            actor = visitor;
        }
#endif
        // Include the front platform and both handles, but not the stair flight.
        Vector3 p = actor ? floor.InverseTransformPoint(actor.position) : Vector3.zero;
        bool playerAtStair = p.x > 2.5f && p.x < 5f && Mathf.Abs(p.z + 2.45f) < .65f;
        bool inside = actor && !DiningPresentation.Guided && p.y > -.3f && p.y < 2.6f &&
            (playerAtStair || (Mathf.Abs(p.x) < 4f && Mathf.Abs(p.z) < 3f) ||
             (Mathf.Abs(p.x) < 1.3f && p.z <= -3f && p.z > -6.6f));
        if (hudRoot.gameObject.activeSelf != inside)
        {
            hudRoot.gameObject.SetActive(inside);
            foreach (var guest in guests)
                if (guest.State != Floor1Guest.Phase.Away) guest.gameObject.SetActive(inside);
        }
        if (!inside) return;

        bool use = CafeRig.Use;
#if !CAFE_VR_ONLY
        if (!CafeRig.VR) use = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#endif

        bool customerAtFront = false;
        bool customerAtStair = false;
        int active = 0;
        int occupied = OccupiedSeats();
        for (int i = 0; i < guests.Length; i++)
        {
            Floor1Guest guest = guests[i];
            if (!guest || guest.State == Floor1Guest.Phase.Away) continue;
            active++;
            Vector3 local = guest.transform.localPosition;
            if (local.z < -2.2f && local.z > -4.4f && Mathf.Abs(local.x) < 1.1f) customerAtFront = true;
            if (guest.State == Floor1Guest.Phase.Leaving && local.x > 2.4f && Mathf.Abs(local.z + 2.45f) < 0.9f)
                customerAtStair = true;
            if (stairDoor) guest.DoorOpen = stairDoor.IsOpen;
            if (guest.Tick(Time.deltaTime))
            {
                missed++;
                int seat = guest.Seat;
                FreeSeat(guest);
                Vector3[] route = ExitRoute(seat, guest.transform.localPosition);
                guest.Leave(route, route.Length - 2);
                note = "A guest left before the order was taken.";
            }
        }

        bool playerAtFront = Mathf.Abs(p.x) < 1.3f && p.z < -1.8f && p.z > -4.6f;
        if (door) door.Tick(customerAtFront || playerAtFront, Time.deltaTime, actor.position);
        if (stairDoor) stairDoor.Tick(customerAtStair || stairDoor.Latched, Time.deltaTime, actor.position);

        AdvanceQueue();
        TrySeatFrontGuest();

        if (!levelDone)
        {
            spawnTimer -= Time.deltaTime;
            if (occupied >= SeatCount)
            {
                note = "All seats full. Take an order to free a seat.";
            }
            else if (spawnTimer <= 0f && active < MaxCustomers && door)
            {
                SpawnGuest();
                spawnTimer = spawnEvery;
            }
        }

        if (use)
        {
            if (playerAtStair && stairDoor)
            {
                if (!stairDoor.Toggle(actor.position)) note = "Step out of the stair doorway first.";
                else note = stairDoor.Latched ? "Stair door opened." : "Stair door closed.";
            }
            else if (levelDone)
            {
                if (level == 1) BeginLevel(2);
                else BeginLevel(1);
            }
            else
            {
                TryTakeOrder(actor.position);
            }
        }

        if (taken >= goal) levelDone = true;
        RefreshHud(playerAtStair);
    }

    void BeginLevel(int next)
    {
        level = next;
        taken = 0;
        missed = 0;
        levelDone = false;
        goal = next == 1 ? 4 : 6;
        patience = next == 1 ? 55f : 42f;
        spawnEvery = next == 1 ? 7f : 5f;
        spawnTimer = 1f;
        note = next == 1 ? "Take the seated guests' orders." : "Level 2: guests arrive faster.";
    }

    void SpawnGuest()
    {
        for (int i = 0; i < guests.Length; i++)
        {
            if (!guests[i] || guests[i].State != Floor1Guest.Phase.Away) continue;
            guests[i].Spawn(new Vector3(0f, 0f, -6.3f));
            return;
        }
    }

    void AdvanceQueue()
    {
        int slot = 0;
        for (int i = 0; i < guests.Length; i++)
        {
            Floor1Guest guest = guests[i];
            if (!guest || guest.State != Floor1Guest.Phase.Queue) continue;
            float z = -3.75f - slot * 0.72f;
            guest.HoldQueue(new Vector3(0f, 0f, z));
            slot++;
        }
    }

    void TrySeatFrontGuest()
    {
        if (!door || !door.IsOpen) return;
        Floor1Guest front = null;
        float best = float.NegativeInfinity;
        for (int i = 0; i < guests.Length; i++)
        {
            Floor1Guest guest = guests[i];
            if (!guest || guest.State != Floor1Guest.Phase.Queue) continue;
            if (guest.transform.localPosition.z > best)
            {
                best = guest.transform.localPosition.z;
                front = guest;
            }
        }
        if (!front || front.transform.localPosition.z < -4.05f) return;

        int seat = FreeSeatIndex();
        if (seat < 0) return;
        seats[seat] = front;
        string drink = Drinks[Random.Range(0, Drinks.Length)];
        front.Enter(seat, drink, EnterRoute(seat), patience, SeatYaw[seat]);
        note = "A guest is coming in to order.";
    }

    void TryTakeOrder(Vector3 world)
    {
        Vector3 local = floor.InverseTransformPoint(world);
        for (int i = 0; i < seats.Length; i++)
        {
            Floor1Guest guest = seats[i];
            if (!guest || !guest.WaitingForOrder) continue;
            Vector3 seat = SeatPoints[i];
            if ((new Vector3(local.x, 0f, local.z) - seat).sqrMagnitude > 1.5f) continue;
            taken++;
            note = "Taken: " + guest.Drink + ".";
            FreeSeat(guest);
            Vector3[] route = ExitRoute(i, guest.transform.localPosition);
            guest.Leave(route, route.Length - 2);
            spawnTimer = Mathf.Min(spawnTimer, 1.2f);
            return;
        }
        note = "Stand next to a seated guest to take the order.";
    }

    void FreeSeat(Floor1Guest guest)
    {
        for (int i = 0; i < seats.Length; i++)
            if (seats[i] == guest) seats[i] = null;
    }

    int FreeSeatIndex()
    {
        for (int i = 0; i < seats.Length; i++)
            if (!seats[i]) return i;
        return -1;
    }

    int OccupiedSeats()
    {
        int count = 0;
        for (int i = 0; i < seats.Length; i++)
            if (seats[i]) count++;
        return count;
    }

    Vector3[] EnterRoute(int seat)
    {
        Vector3 point = SeatPoints[seat];
        if (seat == 0)
            return new[] { new Vector3(0f, 0f, -2.15f), new Vector3(0.05f, 0f, -1.9f), point };
        if (seat == 1)
            return new[]
            {
                new Vector3(0f, 0f, -2.15f),
                new Vector3(-1.05f, 0f, -1.9f),
                new Vector3(-1.05f, 0f, 1.2f),
                new Vector3(0.05f, 0f, 1.2f),
                point
            };
        if (seat == 2)
            return new[]
            {
                new Vector3(0f, 0f, -2.15f),
                new Vector3(1.05f, 0f, -1.9f),
                new Vector3(1.05f, 0f, 0.15f),
                point
            };
        return new[]
        {
            new Vector3(0f, 0f, -2.15f),
            new Vector3(2.25f, 0f, -1.9f),
            point
        };
    }

    Vector3[] ExitRoute(int seat, Vector3 from)
    {
        if (seat == 1)
            return new[]
            {
                new Vector3(0.05f, 0f, 1.2f),
                new Vector3(-1.05f, 0f, 1.2f),
                new Vector3(-1.05f, 0f, -1.9f),
                new Vector3(3.15f, 0f, -1.9f),
                StairWait,
                StairExit
            };
        if (seat == 2)
            return new[]
            {
                new Vector3(1.05f, 0f, 0.15f),
                new Vector3(1.05f, 0f, -1.9f),
                new Vector3(3.15f, 0f, -1.9f),
                StairWait,
                StairExit
            };
        return new[]
        {
            new Vector3(from.x, 0f, -1.9f),
            new Vector3(3.15f, 0f, -1.9f),
            StairWait,
            StairExit
        };
    }

    void BuildGuests()
    {
        Floor3Guest[] samples = FindObjectsByType<Floor3Guest>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < guests.Length; i++)
        {
            GameObject body;
            Floor3Guest source = null;
            if (samples != null && samples.Length > 0)
            {
                source = samples[i % samples.Length];
                body = Instantiate(source.gameObject, floor);
                body.name = "Floor1 Guest " + (i + 1);
            }
            else
            {
                body = MakeFallbackGuest();
                body.transform.SetParent(floor, false);
            }
            body.SetActive(false);
            Floor1Guest guest = body.GetComponent<Floor1Guest>();
            if (!guest) guest = body.AddComponent<Floor1Guest>();
            Floor3Guest card = body.GetComponent<Floor3Guest>();
            if (source) guest.BindPose(card);
            if (card && card.bubble) guest.BindBubble(card.bubble, card.heading, card.request, card.meter, card.card);
            else
            {
                Text title;
                Text line;
                Image meter;
                Image face;
                Transform bubble = MakeBubble(body.transform, out title, out line, out meter, out face);
                guest.BindBubble(bubble, title, line, meter, face);
            }
            guests[i] = guest;
        }
    }

    GameObject MakeFallbackGuest()
    {
        GameObject root = new GameObject("Floor1 Guest");
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Body";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.42f, 0.7f, 0.42f);
        Destroy(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.25f, 0.38f, 0.55f));
        return root;
    }

    Transform MakeBubble(Transform parent, out Text title, out Text line, out Image meter, out Image face)
    {
        GameObject canvasObject = new GameObject("Order Bubble");
        canvasObject.transform.SetParent(parent, false);
        canvasObject.transform.localPosition = new Vector3(0f, 2.05f, 0f);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        RectTransform rect = canvasObject.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(520f, 216f);
        canvasObject.transform.localScale = Vector3.one * 0.00235f;
        face = MakePanel(canvasObject.transform, "Card", Vector2.zero, new Vector2(504f, 200f), Pine);
        title = MakeLabel(face.transform, "Title", new Vector2(0f, 48f), 28, Gold);
        line = MakeLabel(face.transform, "Line", new Vector2(0f, 4f), 32, Cream);
        MakePanel(face.transform, "Track", new Vector2(0f, -58f), new Vector2(420f, 12f), new Color32(63, 94, 83, 255));
        meter = MakePanel(face.transform, "Meter", new Vector2(0f, -58f), new Vector2(420f, 12f), Mint);
        meter.rectTransform.pivot = new Vector2(0f, 0.5f);
        meter.rectTransform.anchoredPosition = new Vector2(-210f, -58f);
        canvasObject.SetActive(false);
        return canvasObject.transform;
    }

    static readonly Color32 Pine = new Color32(18, 61, 53, 255);
    static readonly Color32 Cream = new Color32(252, 246, 233, 255);
    static readonly Color32 Gold = new Color32(241, 188, 98, 255);
    static readonly Color32 Mint = new Color32(135, 232, 186, 255);

    void BuildHud()
    {
        GameObject canvasObject = new GameObject("Floor1 Order HUD");
        canvasObject.transform.SetParent(floor, false);
        Canvas canvas = canvasObject.AddComponent<Canvas>();
        canvas.sortingOrder = 40;
        hudRoot = canvasObject.GetComponent<RectTransform>();
        if (CafeRig.VR)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            hudRoot.SetParent(Camera.main.transform, false);
            hudRoot.sizeDelta = new Vector2(430f, 148f);
            hudRoot.localPosition = new Vector3(0, .3f, .9f);
            hudRoot.localScale = Vector3.one * .00125f;
        }
        else
        {
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
        }

        Image border = MakePanel(canvasObject.transform, "Border", Vector2.zero, new Vector2(430f, 148f), Cream);
        if (!CafeRig.VR)
        {
            RectTransform borderRect = border.rectTransform;
            borderRect.anchorMin = borderRect.anchorMax = borderRect.pivot = new Vector2(0f, 1f);
            borderRect.anchoredPosition = new Vector2(18f, -48f);
        }
        Image card = MakePanel(border.transform, "Card", Vector2.zero, new Vector2(418f, 136f), Pine);
        hudTitle = MakeLabel(card.transform, "Title", new Vector2(0f, 42f), 22, Gold);
        hudScore = MakeLabel(card.transform, "Score", new Vector2(0f, 12f), 18, Cream);
        hudNote = MakeLabel(card.transform, "Note", new Vector2(0f, -16f), 16, Cream);
        hudHint = MakeLabel(card.transform, "Hint", new Vector2(0f, -42f), 15, Mint);
        hudTitle.rectTransform.sizeDelta = new Vector2(390f, 28f);
        hudScore.rectTransform.sizeDelta = new Vector2(390f, 24f);
        hudNote.rectTransform.sizeDelta = new Vector2(390f, 24f);
        hudHint.rectTransform.sizeDelta = new Vector2(390f, 22f);
        MakePanel(card.transform, "Track", new Vector2(0f, -58f), new Vector2(360f, 8f), new Color32(63, 94, 83, 255));
        hudMeter = MakePanel(card.transform, "Meter", new Vector2(-180f, -58f), new Vector2(360f, 8f), Gold);
        hudMeter.rectTransform.pivot = new Vector2(0f, 0.5f);
        if (CafeRig.VR) CafeRig.DrawPanel(hudRoot);
        canvasObject.SetActive(false);
    }

    void RefreshHud(bool playerAtStair)
    {
        hudTitle.text = "FLOOR 1    /    LEVEL " + level;
        hudScore.text = "Orders  " + taken + " / " + goal + "      Missed  " + missed;
        hudNote.text = note;
        string key = CafeRig.VR ? "Trigger" : "E";
        hudHint.text = key + "    " + (playerAtStair
            ? (stairDoor.Latched ? "Close stair door" : "Open stair door")
            : levelDone ? (level == 1 ? "Start level 2" : "Restart")
            : "Take an order beside a seated guest");
        hudMeter.rectTransform.localScale = new Vector3(goal <= 0 ? 0f : Mathf.Clamp01(taken / (float)goal), 1f, 1f);
    }

    static Image MakePanel(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(parent, false);
        Image image = panel.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        RectTransform rect = image.rectTransform;
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
        return image;
    }

    static Text MakeLabel(Transform parent, string name, Vector2 pos, int size, Color color)
    {
        GameObject label = new GameObject(name);
        label.transform.SetParent(parent, false);
        Text text = label.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform rect = text.rectTransform;
        rect.sizeDelta = new Vector2(460f, 36f);
        rect.anchoredPosition = pos;
        return text;
    }

    void RestoreTables()
    {
        PlaceTable("Round_Table", "Round_Lamp", "Cafe_Table_A");
        PlaceTable("Round_Table_B", "Round_Lamp_B", "Cafe_Table_B");
    }

    void PlaceTable(string tableName, string lampName, string sourcePrefix)
    {
        Transform table = FindDeep(floor, tableName);
        if (!table || table.childCount > 0) return;
        string[] parts = { "Top", "Pedestal", "Base" };
        Vector3[] offsets =
        {
            new Vector3(0f, 0.78f, 0f),
            new Vector3(0f, 0.36f, 0f),
            new Vector3(0f, 0.05f, 0f)
        };
        for (int i = 0; i < parts.Length; i++)
        {
            Transform source = FindScene(sourcePrefix + "_" + parts[i]);
            GameObject piece;
            if (source)
            {
                piece = Instantiate(source.gameObject, table);
                piece.name = tableName + "_" + parts[i];
            }
            else
            {
                piece = GameObject.CreatePrimitive(i == 1 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                piece.name = tableName + "_" + parts[i];
                piece.transform.SetParent(table, false);
                piece.transform.localScale = i == 0 ? new Vector3(1.3f, 0.12f, 1.3f) : i == 1 ? new Vector3(0.18f, 0.36f, 0.18f) : new Vector3(0.65f, 0.1f, 0.65f);
                piece.GetComponent<Renderer>().sharedMaterial = Lit(i == 0 ? new Color(0.45f, 0.3f, 0.18f) : new Color(0.28f, 0.2f, 0.14f));
            }
            piece.transform.localPosition = offsets[i];
            piece.transform.localRotation = Quaternion.identity;
            piece.SetActive(true);
        }

        Transform lamp = FindDeep(floor, lampName);
        if (lamp) lamp.localPosition = new Vector3(lamp.localPosition.x, 0.86f, lamp.localPosition.z);
    }

    void BuildDoor()
    {
        Transform old = FindDeep(floor, "Glass_Door");
        if (old)
        {
            foreach (Renderer renderer in old.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            foreach (Collider collider in old.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }

        door = PlaceSlidingDoor("Floor1 Auto Door", new Vector3(0f, 0f, -3f), Quaternion.Euler(0f, 90f, 0f), 2.7f);
    }

    void BuildStairDoor()
    {
        stairDoor = PlaceSlidingDoor("Floor1 Stair Door", new Vector3(3.79f, 0f, -2.45f), Quaternion.identity, 0f);
    }

    Floor1Door PlaceSlidingDoor(string name, Vector3 position, Quaternion rotation, float widthScale)
    {
        Floor3SlidingDoor sample = FindStairDoor();
        GameObject root;
        if (sample)
        {
            root = Instantiate(sample.gameObject, floor);
            root.name = name;
            Floor3SlidingDoor copied = root.GetComponent<Floor3SlidingDoor>();
            if (copied) Destroy(copied);
        }
        else
        {
            root = new GameObject(name);
            root.transform.SetParent(floor, false);
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Sliding panel";
            panel.transform.SetParent(root.transform, false);
            panel.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            panel.transform.localScale = new Vector3(0.08f, 2.15f, 1.05f);
            panel.GetComponent<Renderer>().sharedMaterial = Lit(new Color(0.12f, 0.32f, 0.28f));
        }

        root.transform.SetParent(floor, false);
        root.transform.localPosition = position;
        root.transform.localRotation = rotation;
        root.transform.localScale = Vector3.one;
        root.SetActive(true);
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == "03") child.gameObject.SetActive(false);
        FitDoorWidth(root.transform, widthScale);

        Transform panelTransform = FindDeep(root.transform, "Sliding panel");
        Floor1Door sliding = root.AddComponent<Floor1Door>();
        sliding.panel = panelTransform;
        sliding.travel = widthScale > 0.1f ? 2.85f : 1.06f;
        if (panelTransform)
        {
            Collider existing = panelTransform.GetComponent<Collider>();
            if (!existing) existing = panelTransform.GetComponentInChildren<Collider>();
            if (!existing)
            {
                BoxCollider box = panelTransform.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 1.08f, 0f);
                box.size = new Vector3(0.12f, 2.16f, 1.02f);
                existing = box;
            }
            sliding.block = existing;
        }
        return sliding;
    }

    static void FitDoorWidth(Transform root, float targetWidth)
    {
        if (targetWidth <= 0.1f) return;
        Transform panel = null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == "Sliding panel") panel = child;
        if (!panel) return;
        Renderer[] renderers = panel.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            if (renderers[i].enabled) bounds.Encapsulate(renderers[i].bounds);
        float width = bounds.size.x;
        if (width < 0.2f) return;
        // The rotated entrance spans world X but slides on local Z. Keep travel in metres.
        Vector3 scale = panel.localScale;
        scale.z *= targetWidth / width;
        panel.localScale = scale;
    }

    Floor3SlidingDoor FindStairDoor()
    {
        Floor3SlidingDoor[] doors = FindObjectsByType<Floor3SlidingDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < doors.Length; i++)
            if (doors[i] && doors[i].label == "stair door" && !doors[i].transform.IsChildOf(floor)) return doors[i];
        return null;
    }

    void BuildPlatform()
    {
        Material stone = Lit(new Color(0.45f, 0.43f, 0.4f));
        MakeBox(floor, "Entrance Platform", new Vector3(0f, -0.04f, -4.7f), new Vector3(2.4f, 0.08f, 3.4f), stone);
        Material line = Lit(new Color(0.85f, 0.72f, 0.32f));
        for (int i = 0; i < QueueSlots; i++)
            MakeBox(floor, "Queue Mark " + (i + 1), new Vector3(0f, 0.01f, -3.75f - i * 0.72f), new Vector3(0.55f, 0.01f, 0.08f), line);
    }

    void UpgradeSeats()
    {
        string[] names = { "Round_Chair", "Round_Chair_N", "Round_Chair_W", "Round_Chair_S" };
        Material wood = Lit(new Color(0.42f, 0.27f, 0.16f));
        Material cushion = Lit(new Color(0.55f, 0.22f, 0.2f));
        for (int i = 0; i < names.Length; i++)
        {
            Transform chair = FindDeep(floor, names[i]);
            if (!chair) continue;
            foreach (Renderer renderer in chair.GetComponentsInChildren<Renderer>()) renderer.enabled = false;
            GameObject seat = new GameObject("Order Seat " + (i + 1));
            seat.transform.SetParent(chair, false);
            seat.transform.localRotation = Quaternion.identity;
            MakeBox(seat.transform, "Seat", new Vector3(0f, 0.42f, 0f), new Vector3(0.46f, 0.08f, 0.46f), cushion);
            MakeBox(seat.transform, "Back", new Vector3(0f, 0.72f, -0.2f), new Vector3(0.46f, 0.52f, 0.07f), wood);
            MakeBox(seat.transform, "Leg FL", new Vector3(-0.16f, 0.2f, 0.16f), new Vector3(0.05f, 0.4f, 0.05f), wood);
            MakeBox(seat.transform, "Leg FR", new Vector3(0.16f, 0.2f, 0.16f), new Vector3(0.05f, 0.4f, 0.05f), wood);
            MakeBox(seat.transform, "Leg BL", new Vector3(-0.16f, 0.2f, -0.16f), new Vector3(0.05f, 0.4f, 0.05f), wood);
            MakeBox(seat.transform, "Leg BR", new Vector3(0.16f, 0.2f, -0.16f), new Vector3(0.05f, 0.4f, 0.05f), wood);
        }
    }

    static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found) return found;
        }
        return null;
    }

    static Transform FindScene(string name)
    {
        Transform[] all = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
            if (all[i] && all[i].name == name) return all[i];
        return null;
    }

    static void MakeBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = position;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = material;
    }

    static Material Lit(Color color)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        if (color.a < 0.99f)
        {
            material.SetFloat("_Surface", 1f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = 3000;
        }
        return material;
    }
}
