using UnityEngine;
using UnityEngine.UI;
using Machine = Floor3Coffee.Machine;

// One order, one active machine. Faults persist until the matching tool finishes its job.
public sealed class Floor3Workshop : MonoBehaviour
{
    public enum Incident { None, Jam, Fire }
    public enum Tool { None, Hammer, Extinguisher }
    public Transform[] machines;
    public Text[] indicators;
    public Transform hammer, extinguisher, flames, smoke, spray;
    public Light fireLight;
    [Range(0, 1)] public float fireChance = .08f;
    [Range(0, 1)] public float jamChance = .14f;

    public Incident Problem { get; private set; }
    public Tool Equipped { get; private set; }
    public bool Working => repairTime > 0;
    public Machine FailedMachine { get; private set; }
    public Tool Needed => Problem == Incident.Fire ? Tool.Extinguisher : Tool.Hammer;
    public float Progress => Mathf.Clamp01(repairTime / 2);
    Machine? checkedMachine;
    Vector3 hammerHome, extinguisherHome;
    float repairTime;
    Text selected;
    string lastStatus;
    Transform Held => Equipped == Tool.Hammer ? hammer : extinguisher;

    void Awake()
    {
        hammerHome = hammer.localPosition;
        extinguisherHome = extinguisher.localPosition;
    }

    public void NewOrder() => checkedMachine = null;

    public void SetToolVisible(bool visible)
    {
        if (Equipped != Tool.None) Held.gameObject.SetActive(visible);
    }

    public bool Ready(Machine machine)
    {
        if (Problem != Incident.None) return false;
        if (checkedMachine == machine) return true;
        checkedMachine = machine;
        float roll = Random.value;
        if (roll < fireChance) Problem = Incident.Fire;
        else if (roll < fireChance + jamChance) Problem = Incident.Jam;
        else return true;

        FailedMachine = machine;
        CafeSound.Play(CafeSound.Cue.Fault, machines[(int)machine].position);
        if (Problem == Incident.Fire)
        {
            Vector3 origin = machines[(int)machine].position;
            flames.position = origin;
            smoke.position = origin + Vector3.up * .34f;
            flames.gameObject.SetActive(true);
            smoke.gameObject.SetActive(true);
        }
        return false;
    }

    public string Take(Tool tool)
    {
        if (Equipped != Tool.None)
        {
            Held.localPosition = Equipped == Tool.Hammer ? hammerHome : extinguisherHome;
            Held.localRotation = Quaternion.identity;
        }
        Equipped = tool == Equipped ? Tool.None : tool;
        return Equipped == Tool.None ? "Tool returned" : Equipped + " equipped";
    }

    public string StartRepair(Machine machine)
    {
        if (machine != FailedMachine) return "Check " + Floor3Coffee.Stations[(int)FailedMachine];
        if (Equipped != Needed) return "Use the " + Needed + " from the window rack";
        repairTime = .001f;
        spray.gameObject.SetActive(Problem == Incident.Fire);
        return Problem == Incident.Fire ? "Extinguishing..." : "Repairing...";
    }

    public void UpdateIndicators(Floor3Coffee order)
    {
        Text next = order.Active ? indicators[(int)order.Required] : null;
        string status = Problem == Incident.Fire ? "FIRE" : Problem == Incident.Jam ? "JAMMED" : "NEXT";
        if (next == selected && status == lastStatus) return;
        if (selected) selected.text = "";
        selected = next;
        lastStatus = status;
        if (!selected) return;
        selected.text = status;
        selected.color = Problem == Incident.Fire ? new Color(1,.32f,.2f) :
            Problem == Incident.Jam ? new Color(1,.75f,.18f) : new Color(.58f,1,.74f);
    }

    public bool Tick(Transform actor, bool inRange)
    {
        if (Working && !inRange)
        {
            repairTime = 0;
            spray.gameObject.SetActive(false);
        }
        if (Problem == Incident.Fire) AnimateFire();
        if (Equipped == Tool.None) return false;
        var target = Held;
        if (!CafeRig.VR) target.SetPositionAndRotation(actor.TransformPoint(.34f,1f,.25f), actor.rotation);
        else if (CafeRig.TryHand(out var hand, out var facing)) target.SetPositionAndRotation(hand, facing);
        else target.SetPositionAndRotation(CafeRig.CarryPoint(actor), actor.rotation);
        if (!Working) return false;

        Vector3 point = machines[(int)FailedMachine].position;
        repairTime += Time.deltaTime;
        if (Problem == Incident.Jam)
        {
            float swing = Mathf.Abs(Mathf.Sin(Progress * 4 * Mathf.PI));
            Vector3 outward = machines[(int)FailedMachine].forward;
            target.position = point + outward * (.28f + .12f * swing) + Vector3.up * (.12f * swing - .08f);
            target.rotation = Quaternion.LookRotation(-outward) * Quaternion.Euler(75 - 68 * swing, 90, 0);
        }
        else
        {
            Vector3 nozzle = target.TransformPoint(0,.27f,.09f);
            Vector3 delta = point - nozzle;
            spray.position = nozzle;
            spray.rotation = Quaternion.LookRotation(delta);
            spray.localScale = new Vector3(1,1,delta.magnitude);
            for (int i=0;i<spray.childCount;i++)
            {
                float t = Mathf.Repeat(Time.time * 2.1f + i * .13f,1);
                spray.GetChild(i).localPosition = new Vector3(.06f*t*Mathf.Sin(i*4f),.06f*t*Mathf.Cos(i*4f),t);
            }
        }
        if (Progress < 1) return false;
        flames.gameObject.SetActive(false);
        smoke.gameObject.SetActive(false);
        spray.gameObject.SetActive(false);
        CafeSound.Play(CafeSound.Cue.Repair, point);
        Problem = Incident.None;
        repairTime = 0;
        Take(Equipped);
        return true;
    }

    void AnimateFire()
    {
        float time=Time.time;
        float size=1-.85f*Progress;
        flames.localScale=Vector3.one*size;
        fireLight.intensity=size*(2.1f+.6f*Mathf.Sin(time*20));
        for (int i=0;i<flames.childCount;i++)
        {
            Transform tongue=flames.GetChild(i);
            tongue.localScale=new Vector3(1,.9f+.28f*Mathf.Sin(time*12+i*2),1);
            tongue.localRotation=Quaternion.Euler(0,0,10*Mathf.Sin(time*7+i));
        }
        for (int i=0;i<smoke.childCount;i++)
        {
            Transform puff=smoke.GetChild(i);
            float t=Mathf.Repeat(time*.66f+i/(float)smoke.childCount,1);
            puff.localPosition=new Vector3(.09f*Mathf.Sin(i*2+t*4),t*.83f,.06f*Mathf.Cos(i*2+t*3));
            puff.localScale=Vector3.one*size*(.09f+.16f*Mathf.Sin(t*Mathf.PI))*(1-t*t);
        }
    }
}
