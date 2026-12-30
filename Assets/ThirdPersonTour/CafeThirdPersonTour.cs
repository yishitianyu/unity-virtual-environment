#if !CAFE_VR_ONLY
using UnityEngine;
using UnityEngine.InputSystem;

// Runtime-only visitor: leaves the modelling scene and prefabs unchanged.
[DefaultExecutionOrder(-10)]
public class CafeThirdPersonTour : MonoBehaviour
{
    CharacterController controller;
    Camera view;
    Renderer silhouette;
    float yaw, pitch = 18, gravity;
    Vector3 spawn;
    bool showHelp = true;
    public float TourYaw { get; set; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (CafeRig.VR || FindAnyObjectByType<CafeThirdPersonTour>()) return;
        var floor = GameObject.Find("Floor3");
        // Each floor's work scene also supports the tour on its own.
        if (!floor) floor = GameObject.Find("Floor2");
        if (!floor) floor = GameObject.Find("Floor1");
        if (!floor) return;
        var visitor = new GameObject("Third Person Visitor");
        visitor.transform.position = floor.transform.TransformPoint(new Vector3(0, .1f, -1.8f));
        visitor.AddComponent<CafeThirdPersonTour>();
    }
    void Start()
    {
        spawn = transform.position;
        controller = gameObject.AddComponent<CharacterController>();
        controller.height = 1.75f; controller.radius = .25f;
        controller.center = Vector3.up * .875f; controller.stepOffset = .22f;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Visitor silhouette (1.75 m)";
        body.transform.SetParent(transform, false);
        body.transform.localPosition = Vector3.up * .875f;
        body.transform.localScale = new Vector3(.48f, .875f, .48f);
        Destroy(body.GetComponent<Collider>());
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = new Color(.15f,.4f,.8f);
        silhouette = body.GetComponent<Renderer>();
        silhouette.material = mat;
        view = Camera.main;
        if (!view) view = new GameObject("Tour Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        view.fieldOfView = 65;
        if (!FindAnyObjectByType<AudioListener>()) view.gameObject.AddComponent<AudioListener>();
        var dining = FindAnyObjectByType<Floor2DiningService>();
        if (dining) gameObject.AddComponent<DiningPresentation>().Room = dining;
    }
    public void ReturnToStart(Vector3 position)
    {
        spawn = position;
        controller.enabled = false;
        transform.SetPositionAndRotation(spawn, Quaternion.identity);
        controller.enabled = true;
        gravity = yaw = TourYaw = 0;
        pitch = 18;
    }
    void Update()
    {
        // The desk disables this component while a panel owns Escape.
        // Read the key before the desk can close and re-enable the visitor.
        var keys = Keyboard.current;
        if (!Application.isEditor && keys != null && keys.escapeKey.wasPressedThisFrame)
        {
            Application.Quit();
            return;
        }
        if (DiningPresentation.Guided)
        {
            yaw = Mathf.MoveTowardsAngle(yaw, TourYaw, 76f * Time.deltaTime);
            return;
        }
        var mouse = Mouse.current;
        if (keys == null) return;
        if (keys.hKey.wasPressedThisFrame) showHelp = !showHelp;
        if (keys.rKey.wasPressedThisFrame || transform.position.y < spawn.y - 12)
            ReturnToStart(spawn);
        if (mouse != null && mouse.rightButton.isPressed)
        { var delta = mouse.delta.ReadValue(); yaw += delta.x * .15f; pitch = Mathf.Clamp(pitch - delta.y * .15f,-15,65); }
        Vector2 axis = new Vector2((keys.dKey.isPressed?1:0)-(keys.aKey.isPressed?1:0), (keys.wKey.isPressed?1:0)-(keys.sKey.isPressed?1:0));
        Vector3 move = Quaternion.Euler(0,yaw,0) * new Vector3(axis.x,0,axis.y).normalized;
        if (move.sqrMagnitude > .01f) transform.rotation = Quaternion.LookRotation(move);
        if(controller.isGrounded && gravity<0) gravity=-2;
        if(controller.isGrounded && keys.spaceKey.wasPressedThisFrame) gravity=4;
        gravity += Physics.gravity.y * Time.deltaTime;
        controller.Move((move * (keys.leftShiftKey.isPressed?2.6f:1.5f) + Vector3.up*gravity)*Time.deltaTime);
    }
    void LateUpdate()
    {
        if (!view) return;
        var target = transform.position + Vector3.up * 1.35f;
        var offset = Quaternion.Euler(pitch,yaw,0) * Vector3.back;
        float distance=2.3f;
        foreach (var hit in Physics.SphereCastAll(target,.12f,offset,distance,~0,QueryTriggerInteraction.Ignore))
            if (!hit.transform.IsChildOf(transform)) distance = Mathf.Min(distance, Mathf.Max(.35f,hit.distance-.12f));
        // Keep the room visible when a wall pushes the camera into the player.
        silhouette.forceRenderingOff = DiningPresentation.Guided || distance < 1.65f;
        view.transform.position=target+offset*distance;
        view.transform.LookAt(target);
    }
    void OnGUI()
    {
        if (!showHelp || DiningPresentation.Guided) return;
        GUI.Box(new Rect(12, Screen.height * .5f - 41, 174, 81), "WASD move   /   RMB look\nE interact   /   F switch\nR reset   /   H hide help\nShift run   /   Space jump");
    }
}
#endif
