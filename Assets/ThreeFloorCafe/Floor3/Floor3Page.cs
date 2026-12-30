using System;
using System.Collections.Generic;
using UnityEngine;
#if !CAFE_VR_ONLY
using UnityEngine.InputSystem;
#endif
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;

// Local canvas and hit testing keep the shared scene's input setup intact.
public sealed class Floor3Page
{
    static readonly Color Ink = C(0x143F37), Paper = C(0xFCF6E9), Tan = C(0xEDE1CC),
        Gold = C(0xF1BC62), Rust = C(0xAA452A), Green = C(0x247860), Muted = C(0x53635C);
    static Color C(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    readonly List<(Image image, Action click)> buttons = new List<(Image, Action)>();
    readonly Transform owner;
    Canvas canvas;
    RectTransform panel;
    Text clock, status, tickets;
    RectTransform needle, progress;
    int focus;

    public Floor3Page(Transform parent) { owner = parent; }

    public void Hide()
    {
        if (!canvas) return;
        canvas.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(canvas.gameObject);
        buttons.Clear();
    }

    public void Begin(Camera camera, string section)
    {
        Hide();
        focus = 0;
        canvas = new GameObject("Floor 3 desk", typeof(Canvas)).GetComponent<Canvas>();
        canvas.sortingOrder = 100;
        bool vr = CafeRig.VR;
        if (vr)
        {
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.transform.SetParent(camera.transform, false);
            canvas.transform.localPosition = Vector3.forward * .72f;
            canvas.transform.localScale = Vector3.one * .0008f;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1040, 640);
        }
        else
        {
            canvas.transform.SetParent(owner, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scale = canvas.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution = new Vector2(1040, 640);
            scale.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
        panel = (RectTransform)canvas.transform;
        var shade = Rect("Shade",0,0,0,0).gameObject.AddComponent<Image>();
        shade.color = new Color(.025f,.07f,.06f,.68f);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        var frame = Rect(section,0,0,940,560);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f,.5f);
        frame.anchoredPosition = Vector2.zero;
        panel = frame;
        Box(0,0,940,560,Paper);
        Box(0,0,940,65,Ink);
        Box(32,22,6,22,Gold);
        Label("COZY CAFE     /     03",52,12,245,42,19,Paper,true);
        Label(section,300,12,340,42,17,Gold,true,TextAnchor.MiddleCenter);
        Box(32,502,876,1,Tan);
        Label(vr ? "Right stick to select     /     Trigger to confirm     /     Grip to close" :
            "Click or use arrow keys     /     E to confirm     /     Esc to close",34,511,868,34,16,Muted,false,TextAnchor.MiddleCenter);
    }

    RectTransform Rect(string name,float x,float y,float w,float h)
    {
        var t = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        t.SetParent(panel,false);
        t.anchorMin = t.anchorMax = t.pivot = new Vector2(0,1);
        t.anchoredPosition = new Vector2(x,-y);
        t.sizeDelta = new Vector2(w,h);
        return t;
    }

    Image Box(float x,float y,float w,float h,Color color)
    {
        var image = Rect("Shape",x,y,w,h).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    Text Label(string value,float x,float y,float w,float h,int size,Color color,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
    {
        var t = Rect(value,x,y,w,h).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        t.alignment = align;
        t.color = color;
        t.text = value;
        return t;
    }

    public void Button(int x,int y,int width,string title,Action onClick)
    {
        var bg = Box(x,y,width,54,Ink);
        buttons.Add((bg,onClick));
        Label(title,x+4,y,width-8,54,20,Paper,true,TextAnchor.MiddleCenter);
    }

    public void End(Action close)
    {
        buttons.Add((Box(795,11,120,43,Ink),close));
        Label("Close   x",795,11,120,43,17,Paper,true,TextAnchor.MiddleCenter);
        Highlight();
        if (CafeRig.VR) CafeRig.DrawPanel(canvas.transform);
    }

    void Highlight()
    {
        for(int i=0;i<buttons.Count;i++) buttons[i].image.color = i == focus ? Green : Ink;
    }

    public void Input(int direction,bool confirm)
    {
        if (direction != 0) focus = (focus + direction + buttons.Count) % buttons.Count;
#if !CAFE_VR_ONLY
        var mouse = CafeRig.VR ? null : Mouse.current;
        if (mouse != null &&
            (mouse.delta.ReadValue().sqrMagnitude > 0 || mouse.leftButton.wasPressedThisFrame))
        {
            for(int i=0;i<buttons.Count;i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(buttons[i].image.rectTransform, mouse.position.ReadValue(),canvas.worldCamera)) continue;
                focus = i;
                confirm |= mouse.leftButton.wasPressedThisFrame;
                break;
            }
        }
#endif
        Highlight();
        if (confirm) buttons[focus].click();
    }

    void Book(string number,string title,string subtitle)
    {
        Box(32,91,308,398,Tan);
        Box(32,91,7,398,Gold);
        Label("VOL.   "+number,55,114,258,34,18,Muted,true);
        Label(title,54,161,274,100,38,Ink,true);
        Label(subtitle,55,275,250,123,20,Muted,false,TextAnchor.UpperLeft);
    }

    public void Tasks(bool booth,int returned,bool[] done)
    {
        int count=(booth?1:0)+returned;
        foreach (bool ready in done) if(ready) count++;
        Book("01","Shift tasks",count == 6 ? "Shift complete. All six tasks are done." : count+" of 6 complete\n\nEarn a five-star review for each drink.");
        string[] titles={"Open booth 301","Brew an espresso","Make an Americano","Prepare a latte","Return the cup","Return the plate"};
        bool[] flags={booth,done[0],done[1],done[2],returned>=1,returned==2};
        for (int i=0;i<6;i++)
        {
            int y=102+i*63;
            Label((i+1).ToString("00"),379,y,50,48,17,Muted,true);
            Label(titles[i],431,y,344,48,22,Ink,true);
            Label(flags[i]?"DONE":"OPEN",775,y,110,48,16,flags[i]?Green:Muted,true,TextAnchor.MiddleRight);
            Box(379,y+55,507,1,Tan);
        }
    }

    public void Guide()
    {
        bool vr=CafeRig.VR;
        string use=vr?"Trigger":"E", take=vr?"Grip":"F";
        Book("02","Field guide","Match the bubble. Take a tray after brewing. "+use+" serves it. "+take+" at a machine changes it. Fast, accurate orders earn more.");
        string[] headings={"01    Doors and books","02    Coffee bar","03    Table service","04    Tool rack by the window"};
        string[] lines={
            "Use "+use+" at either door. At the shelf, "+use+" opens tasks and "+take+" opens this guide.",
            "Choose a drink. Follow NEXT and press "+use+". Stop extraction in the green zone. Red bubbles mean guests may leave soon.",
            "Inside 301, use "+take+" for the cup, then the plate. Use "+use+" at each matching tray. Wrong tray? Try again.",
            use+" takes the hammer for jams. "+take+" takes the extinguisher for fires. Return to the machine and press "+use+" to fix it."};
        for(int i=0;i<4;i++)
        {
            int y=92+i*100;
            Label(headings[i],374,y,536,30,21,Ink,true);
            Label(lines[i],374,y+33,529,65,18,Muted,false,TextAnchor.UpperLeft);
        }
    }

    // Layered cross-section of the selected drink.
    void Cup(int x,int y,int index)
    {
        int height = index == 0 ? 57 : 88;
        int top = y + 99 - height;
        Box(x-78,y+99,156,7,Ink);
        Box(x+43,top+9,35,height*.61f,Ink);
        Box(x+44,top+16,26,height*.61f-14,Tan);
        Box(x-55,top,110,height,Ink);
        Box(x-48,top+6,96,height-12,Paper);
        Box(x-44,y+63,88,24,C(0x613722));
        if(index==0) Box(x-44,y+56,88,7,Gold);
        else
        {
            Box(x-44,top+15,88,37,index==1?C(0xA86738):C(0xE0AB6B));
            Box(x-44,top+11,88,9,index==1?Gold:Color.white);
        }
    }

    public void UpdateTickets(string text) => tickets.text = text;

    public void Menu(bool[] done,Action<int> begin)
    {
        Label("Choose a drink",34,78,650,64,34,Ink,true);
        tickets=Label("",340,81,563,60,17,Green,true,TextAnchor.MiddleRight);
        string[] profiles={"01 Grinder  /  02 Espresso","01 + 02  /  03 Hot water","01 + 02  /  04 Frother"};
        for(int i=0;i<3;i++)
        {
            int index=i, x=34+295*i;
            var drink=Floor3Coffee.Menu[i];
            Box(x,151,281,330,Tan);
            Label("0"+(i+1),x+17,160,45,31,17,Muted,true);
            if(done[i]) Label("COMPLETED",x+85,160,175,31,15,Green,true,TextAnchor.MiddleRight);
            Cup(x+140,182,i);
            Label(drink.Name,x,295,281,43,26,Ink,true,TextAnchor.MiddleCenter);
            Label(profiles[i],x,337,281,32,18,Muted,false,TextAnchor.MiddleCenter);
            Label("Target  "+drink.Min+" - "+drink.Max+" s",x,370,281,32,18,Ink,true,TextAnchor.MiddleCenter);
            Button(x+14,414,253,"Make "+drink.Name,()=>begin(index));
        }
    }

    void Profile(Floor3Coffee order)
    {
        Box(32,91,299,398,Tan);
        Label("RECIPE    0"+(order.Selection+1),55,114,256,34,17,Muted,true);
        Cup(178,187,order.Selection);
        Label(order.Drink.Name,32,307,299,55,31,Ink,true,TextAnchor.MiddleCenter);
        Label("Target  "+order.Drink.Min+" - "+order.Drink.Max+" s",32,366,299,42,20,Muted,true,TextAnchor.MiddleCenter);
    }

    public void Recipe(Floor3Coffee order,Action step)
    {
        Profile(order);
        var drink=order.Drink;
        Label(Floor3Coffee.Stations[(int)order.Required].ToUpperInvariant()+"      /      STEP   "+(order.Step+1)+"  /  "+drink.Steps.Length,370,99,540,36,17,Muted,true);
        if (order.Running)
        {
            clock=Label("",370,136,530,96,68,Ink,true);
            float limit=drink.Max+2;
            Box(370,257,508,24,Gold);
            Box(370+508*drink.Min/limit,257,508*(drink.Max-drink.Min)/limit,24,Green);
            Box(370+508*drink.Max/limit,257,508*2/limit,24,Rust);
            needle=Box(370,248,5,42,Ink).rectTransform;
            Label("WEAK",370,293,150,28,15,Muted,true);
            Label(drink.Min+" - "+drink.Max+" s",370+508*(drink.Min+1)/limit-38,293,76,28,15,Green,true,TextAnchor.MiddleCenter);
            Label("BURNT",805,293,75,28,15,Rust,true,TextAnchor.MiddleRight);
            status=Label("",370,342,530,45,22,Ink,true);
            UpdateTimer(order);
            Button(370,418,508,"Stop extraction",step);
            return;
        }
        for(int i=0;i<drink.Steps.Length;i++)
        {
            int y=149+i*41;
            if(i==order.Step) Box(370,y,508,39,Tan);
            Label(i<order.Step?"DONE":(i+1).ToString("00"),386,y,72,38,15,i<order.Step?Green:Muted,true);
            Label(drink.Steps[i],466,y,410,38,21,i==order.Step?Ink:Muted,i==order.Step);
        }
        Button(370,418,508,drink.Steps[order.Step],step);
    }

    public void UpdateTimer(Floor3Coffee order)
    {
        clock.text=order.Elapsed.ToString("0.00")+" s";
        needle.anchoredPosition=new Vector2(368+508*order.Elapsed/(order.Drink.Max+2),-248);
        bool ready=order.Elapsed>=order.Drink.Min;
        status.color=ready?Green:Muted;
        status.text=ready?"Stop now for a balanced cup.":"Wait for the green zone.";
    }

    public void Score(Floor3Coffee order,Action<int> take)
    {
        Profile(order);
        bool burnt=order.Rating==Floor3Coffee.Result.Burnt, weak=order.Rating==Floor3Coffee.Result.Weak;
        int stars=burnt?1:weak?2:5;
        tickets=Label("",370,99,536,48,16,Green,true);
        Label(burnt?"Burnt coffee":weak?"Too weak":"Perfectly balanced",370,151,530,53,34,stars==5?Green:Rust,true);
        string time = burnt ? "over "+order.Drink.Max : order.Elapsed.ToString("0.00");
        Label(stars+" / 5 stars     "+time+" s",370,209,510,44,23,Ink,true);
        Label(burnt?"This cup cannot be served. Try again.":weak?"Weak coffee earns a bronze tip at best.":"Take a tray and serve the matching guest.",370,258,510,59,20,Muted);
        if (!burnt)
        {
            Button(370,334,160,"Cup only",()=>take(0));
            Button(541,334,160,"+ Donut",()=>take(1));
            Button(712,334,160,"+ Cake",()=>take(2));
        }
    }

    public void Maintenance(string name,bool fixing,bool fixedUp)
    {
        Box(32,91,299,398,Tan);
        Label("SERVICE    /    03",55,113,260,38,18,Muted,true);
        Label(fixedUp?"Ready":fixing?"Repairing":"Fault",55,200,262,70,40,fixedUp?Green:Rust,true);
        Label(name,55,290,254,94,24,Ink,true);
        Label(fixedUp?"Check passed":"Track jammed",370,139,523,64,35,Ink,true);
        Label(fixedUp?"The door is working again. Resume when ready.":"The door is stuck on its rail. Clear the track and reset the motor to restore movement.",370,228,498,116,22,Muted,false,TextAnchor.UpperLeft);
        if (fixing)
        {
            Box(370,400,510,16,Tan);
            progress=Box(370,400,0,16,Green).rectTransform;
        }
    }

    public void SetProgress(float amount) => progress.sizeDelta = new Vector2(510*amount,16);
}
