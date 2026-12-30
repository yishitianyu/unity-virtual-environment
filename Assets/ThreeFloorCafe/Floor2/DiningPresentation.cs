#if CAFE_VR_ONLY
public static class DiningPresentation
{
    public static bool Guided => false;
}
#else
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// The tour walks the existing visitor and sends actions through the normal service rules.
[DefaultExecutionOrder(80)]
public sealed class DiningPresentation : MonoBehaviour
{
    internal Floor2DiningService Room { get; set; }
    const int Counter = 3;
    static readonly float[] Stations = { -1.47f, -.66f, -.85f, 2.23f };
    static DiningPresentation active;
    public static bool Guided => active && active.loop != null;
    Coroutine loop;
    CafeThirdPersonTour actor;
    CharacterController motor;

    void Start()
    {
        active = this;
        actor = GetComponent<CafeThirdPersonTour>();
        motor = GetComponent<CharacterController>();
        if (!Application.isEditor)
            Mode(!System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-play"));
    }

    void Mode(bool auto)
    {
        if (loop != null) StopCoroutine(loop);
        actor.ReturnToStart(Room.transform.TransformPoint(0, .1f, -1.8f));
        Room.RestartService();
        loop = auto ? StartCoroutine(Tour()) : null;
        Debug.Log(auto ? "Dining: tour start" : "Dining: manual mode");
    }

    void Update()
    {
        var keys = Keyboard.current;
        if (!actor.enabled || keys == null) return;
        if (keys.pKey.wasPressedThisFrame) Mode(!Guided);
    }

    void OnGUI()
    {
        if (!actor || !actor.enabled) return;
        GUI.Box(new Rect(Screen.width - 185, 12, 174, 28), Guided ? "AUTO TOUR   |   P   Play" : "P   /   Floor 2 tour");
    }

    // Follow the clear central aisle before turning into each table bay.
    IEnumerator Walk(bool sideways, float destination)
    {
        float deadline = Time.time + 7;
        while (Time.time < deadline)
        {
            Vector3 local = Room.transform.InverseTransformPoint(transform.position);
            float distance = destination - (sideways ? local.x : local.z);
            if (Mathf.Abs(distance) < .018f) yield break;
            Vector3 axis = sideways ? Room.transform.right : Room.transform.forward;
            float step = 1.5f * Mathf.Min(Time.deltaTime, .1f);
            motor.Move(axis * Mathf.Clamp(distance, -step, step) + Vector3.down * step);
            yield return null;
        }
        Debug.LogError("Dining: route blocked at " + transform.position);
        Mode(false);
    }

    IEnumerator Visit(int station)
    {
        actor.TourYaw = station == 2 ? -126 : station == Counter ? 56 : 0;
        yield return Walk(false, .25f);
        yield return Walk(true, Stations[station]);
        if (station != Counter) yield return Walk(false, station == 2 ? -1.68f : 1.47f);
        yield return new WaitForSeconds(.4f);
        while (station != Counter && Room.tables[station].stage == Floor2DiningService.Stage.Dining
               && Room.State == Floor2DiningService.RoundState.Playing)
            yield return null;
        Room.tourUse = true;
        yield return new WaitForSeconds(.86f);
    }

    IEnumerator Tour()
    {
        yield return new WaitForSeconds(2.8f);
        while (true)
        {
            int level = Room.Level;
            yield return Visit(0);
            if (level > 1) yield return Visit(1);
            yield return Visit(Counter);
            if (level == 2)
            {
                Room.tourSwitch = true;
                yield return new WaitForSeconds(1);
                yield return Visit(1);
            }
            yield return Visit(0);
            if (level == 3)
            {
                yield return Visit(1);
                yield return Visit(2);
                yield return Visit(Counter);
                yield return Visit(2);
            }
            for (int i = 0; i < level; i++)
            {
                yield return Visit(i);
                yield return Visit(Counter);
            }
            if (Room.State != Floor2DiningService.RoundState.Won)
            {
                Debug.LogError("Dining: incomplete round " + level);
                Mode(false);
                yield break;
            }
            Debug.Log($"Dining: cleared {level}, stars {Room.TotalStars}, left {Room.Remaining:F1}");
            yield return new WaitForSeconds(level == 3 ? 4f : 2.4f);
            Room.tourUse = true;
            yield return new WaitForSeconds(1.65f);
        }
    }
}
#endif
