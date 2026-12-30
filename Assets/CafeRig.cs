using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

[DefaultExecutionOrder(-200)]
public sealed class CafeRig : MonoBehaviour
{
    static CafeRig instance;
#if CAFE_VR_ONLY
    public static bool VR => true;
#else
    // Once attached, keep the rig in charge through temporary tracking loss.
    public static bool VR => instance || XRSettings.isDeviceActive;
#endif
    public static bool Tracking => instance && instance.isActiveAndEnabled && instance.tracked;

    readonly List<XRInputSubsystem> inputs = new List<XRInputSubsystem>();
    XRInputSubsystem origin;
    CharacterController body;
    Transform eyes;
    Floor3Desk desk;
    GameObject notice;
    Vector3 spawn, offset;
    float gravity;
    bool tracked, turnReady, moveReady;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (!VR || instance || !Camera.main) return;
        var floor = GameObject.Find("Floor3");
        if (!floor) floor = GameObject.Find("Floor2");
        if (!floor) floor = GameObject.Find("Floor1");
        if (!floor) return;

        var root = new GameObject("Cafe XR Rig");
        root.transform.position = floor.transform.TransformPoint(0, .1f, -1.8f);
        root.transform.rotation = Quaternion.Euler(0, 48, 0);
        root.AddComponent<CafeRig>();
    }

    void Awake()
    {
        instance = this;
        spawn = transform.position;
        body = gameObject.AddComponent<CharacterController>();
        body.radius = .25f;
        body.height = 1.75f;
        body.center = Vector3.up * .875f;
        body.stepOffset = .22f;
        body.skinWidth = .03f;
        desk = FindAnyObjectByType<Floor3Desk>();

        var camera = Camera.main;
        camera.nearClipPlane = .04f;
        if (!FindAnyObjectByType<AudioListener>()) camera.gameObject.AddComponent<AudioListener>();
        eyes = camera.transform;
        eyes.SetParent(transform, false);
        eyes.SetLocalPositionAndRotation(Vector3.up * 1.65f, Quaternion.identity);
        ShowInstructions();
    }

    // Close machinery must not cover text on head-relative panels.
    // In-room tickets and signs retain normal depth testing.
    static Material panelMaterial;
    public static void DrawPanel(Transform root)
    {
        if (!panelMaterial) panelMaterial = new Material(Resources.Load<Shader>("CafePanel"));
        foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
            graphic.material = panelMaterial;
    }

    void ShowInstructions()
    {
        notice = new GameObject("Waiting for OpenXR", typeof(Canvas), typeof(Image));
        var canvas = notice.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 300;
        var panel = (RectTransform)notice.transform;
        panel.SetParent(eyes, false);
        panel.localPosition = Vector3.forward * .95f;
        panel.localScale = Vector3.one * .001f;
        panel.sizeDelta = new Vector2(740, 130);
        notice.GetComponent<Image>().color = new Color(.05f, .2f, .17f, .96f);
        var text = new GameObject("Headset instructions", typeof(Text)).GetComponent<Text>();
        text.rectTransform.SetParent(panel, false);
        text.rectTransform.sizeDelta = panel.sizeDelta;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 24;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color(1, .96f, .83f);
        text.text = "COZY CAFE   /   Waiting for headset tracking\n" +
                    "Start your PC OpenXR runtime and put on the headset.\n" +
                    "Connect both controllers. Restart the app if needed.";
        DrawPanel(panel);
    }

    void OnEnable() => Application.onBeforeRender += BeforeRender;

    void OnDisable()
    {
        Application.onBeforeRender -= BeforeRender;
        tracked = false;
    }

    static bool Pose(XRNode node, out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        var device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid || !device.TryGetFeatureValue(CommonUsages.isTracked, out bool valid) || !valid)
            return false;
        if (node == XRNode.Head &&
            device.TryGetFeatureValue(CommonUsages.centerEyePosition, out position) &&
            device.TryGetFeatureValue(CommonUsages.centerEyeRotation, out rotation)) return true;
        return device.TryGetFeatureValue(CommonUsages.devicePosition, out position) &&
               device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
    }

    public static bool TryHand(out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        if (!Tracking || !Pose(XRNode.RightHand, out var local, out var facing)) return false;
        position = instance.transform.TransformPoint(local + instance.offset);
        rotation = instance.transform.rotation * facing;
        return true;
    }

    // Process one press per squeeze even when a controller reports both forms.
    public static bool Use { get; private set; }
    public static bool Grip { get; private set; }
    bool triggerHeld = true, gripHeld = true, resetHeld = true;

    static bool Pressed(XRNode node, InputFeatureUsage<bool> button, InputFeatureUsage<float> axis)
    {
        var hand = InputDevices.GetDeviceAtXRNode(node);
        return hand.isValid && ((hand.TryGetFeatureValue(button, out bool down) && down)
            || (hand.TryGetFeatureValue(axis, out float pressure) && pressure > .65f));
    }

    static bool Edge(InputFeatureUsage<bool> button, InputFeatureUsage<float> axis, ref bool held)
    {
        bool down = Pressed(XRNode.RightHand, button, axis) || Pressed(XRNode.LeftHand, button, axis);
        bool pressed = down && !held;
        held = down;
        return pressed;
    }

    public static Vector3 CarryPoint(Transform eyes)
    {
        return TryHand(out var p, out var q) ? p + q * Vector3.forward * .1f :
            eyes.TransformPoint(.18f,-.32f,.5f);
    }

    void BeforeRender()
    {
        if (Tracking && Pose(XRNode.Head, out var p, out var q))
            eyes.SetLocalPositionAndRotation(p + offset, q);
    }

    static Vector2 Stick(XRNode node)
    {
        return InputDevices.GetDeviceAtXRNode(node).TryGetFeatureValue(CommonUsages.primary2DAxis, out var axis)
            ? Vector2.ClampMagnitude(axis, 1) : Vector2.zero;
    }

    void Update()
    {
        if (origin == null || !origin.running)
        {
            SubsystemManager.GetSubsystems(inputs);
            origin = inputs.Find(s => s.running);
            origin?.TrySetTrackingOriginMode(TrackingOriginModeFlags.Floor);
            tracked = false;
        }

        if (origin == null || !XRSettings.isDeviceActive || !Pose(XRNode.Head, out var p, out var q))
        {
            tracked = turnReady = moveReady = false;
            Use = Grip = false;
            triggerHeld = gripHeld = resetHeld = true;
            if (!notice.activeSelf) notice.SetActive(true);
            return;
        }

        // Route room-scale displacement through the capsule. The HMD stays over
        // its centre, so a yaw rotation pivots around the player's current head.
        float eyeOffset = origin.GetTrackingOriginMode() == TrackingOriginModeFlags.Floor ? 0 : 1.65f;
        Vector3 roomStep = tracked && eyeOffset == offset.y ? Vector3.ProjectOnPlane(p + offset, Vector3.up) : Vector3.zero;
        offset = new Vector3(-p.x, eyeOffset, -p.z);
        eyes.SetLocalPositionAndRotation(p + offset, q);
        if (!tracked) notice.SetActive(false);
        tracked = true;
        Use = Edge(CommonUsages.triggerButton, CommonUsages.trigger, ref triggerHeld);
        Grip = Edge(CommonUsages.gripButton, CommonUsages.grip, ref gripHeld);

        float height = Mathf.Clamp(eyes.localPosition.y + .1f, .65f, 2.3f);
        if (Mathf.Abs(body.height - height) > .015f)
        {
            body.height = height;
            body.center = Vector3.up * (height * .5f);
        }

        Vector2 move = Stick(XRNode.LeftHand);
        float turn = Stick(XRNode.RightHand).x;
        bool modal = desk && desk.IsOpen;
        if (modal) moveReady = turnReady = false;
        else
        {
            if (move.magnitude <= .2f) moveReady = true;
            if (Mathf.Abs(turn) < .25f) turnReady = true;
            if (turnReady && Mathf.Abs(turn) > .65f)
            {
                transform.Rotate(Vector3.up, Mathf.Sign(turn) * 30f);
                turnReady = false;
            }
        }

        Vector3 delta = transform.TransformDirection(roomStep);
        if (moveReady && move.magnitude > .2f)
        {
            Vector3 forward = Vector3.ProjectOnPlane(eyes.forward, Vector3.up).normalized;
            Vector3 direction = forward * move.y + Vector3.Cross(Vector3.up, forward) * move.x;
            delta += direction.normalized * (1.5f * Mathf.InverseLerp(.2f, 1, move.magnitude) * Time.deltaTime);
        }
        gravity = body.isGrounded ? -2 : gravity + Physics.gravity.y * Time.deltaTime;
        body.Move(delta + Vector3.up * (gravity * Time.deltaTime));
        bool reset = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand)
            .TryGetFeatureValue(CommonUsages.primaryButton, out var pressed) && pressed;
        if ((reset && !resetHeld) || transform.position.y < spawn.y - 12)
        {
            if (modal) desk.Close();
            body.enabled = false;
            transform.position = spawn;
            transform.rotation = Quaternion.Euler(0, 48, 0);
            body.enabled = true;
            gravity = 0;
        }
        resetHeld = reset;
    }
}
