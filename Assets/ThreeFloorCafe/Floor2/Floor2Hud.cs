using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

// One camera-facing canvas, scaled to the smaller viewport dimension for narrow Game views.
internal sealed class Floor2Hud
{
    static readonly Color Pine = new Color32(15, 53, 46, 252);
    static readonly Color Cream = new Color32(255, 246, 221, 255);
    static readonly Color Gold = new Color32(255, 198, 100, 255);
    static readonly Color Mint = new Color32(165, 220, 193, 255);
    static readonly Color Alert = new Color32(255, 125, 96, 255);
    readonly RectTransform root, header, prompt, result;
    readonly Text levelName, levelTag, clock, clean, goal, task, outcome, summary, advance, detail;
    readonly Image progress;
    readonly Floor2Stars stars;
    readonly Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    public bool Visible { set => root.gameObject.SetActive(value); }

    public Floor2Hud(Transform parent)
    {
        root = Box(parent, "Dining HUD", 0, 0, 1000, 1000);
        root.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        Visible = false;

        header = Panel(root, "Level", 0, 0, 876, 114, Pine).rectTransform;
        levelTag = Label(header, "Level number", -260, 25, 320, 20, Mint);
        levelName = Label(header, "Shift", -260, -11, 320, 31, Cream);
        Panel(header, "Divider", -83, 4, 2, 64, Mint);
        clock = Label(header, "Clock", 34, 4, 218, 56, Gold);
        Panel(header, "Divider", 151, 4, 2, 64, Mint);
        Label(header, "Goal", 294, 25, 252, 20, Mint).text = "TABLES CLEAN";
        clean = Label(header, "Progress", 294, -11, 252, 34, Cream);
        var track = Panel(header, "Time budget", 0, -53, 876, 8, new Color32(63, 94, 83, 255));
        progress = Panel(track.transform, "Remaining", 0, 0, 876, 8, Gold);
        progress.rectTransform.pivot = new Vector2(0, .5f);
        progress.rectTransform.anchoredPosition = new Vector2(-438, 0);

        prompt = Panel(root, "Service", 0, 0, 960, 112, Pine).rectTransform;
        goal = Label(prompt, "Current order", 0, 22, 928, 26, Mint);
        task = Label(prompt, "Action", 0, -18, 928, 33, Cream);

        result = Panel(root, "Results", 0, 0, 858, 414, Pine).rectTransform;
        Panel(result, "Trim", 0, 203, 858, 8, Gold);
        outcome = Label(result, "Result", 0, 144, 820, 48, Cream);
        stars = Box(result, "Stars", 0, 65, 252, 68).gameObject.AddComponent<Floor2Stars>();
        summary = Label(result, "Summary", 0, -13, 830, 29, Cream);
        detail = Label(result, "Rating", 0, -62, 830, 25, Mint);
        var button = Panel(result, "Continue", 0, -143, 690, 72, Gold);
        advance = Label(button.transform, "Action", 0, 0, 670, 31, Pine);
    }

    static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(x, y);
        return rt;
    }

    static Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    Text Label(Transform parent, string name, float x, float y, float w, int size, Color color)
    {
        var label = Box(parent, name, x, y, w, size * 1.35f).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = label.resizeTextMaxSize = size;
        label.resizeTextMinSize = 14;
        label.resizeTextForBestFit = true;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.alignment = TextAnchor.MiddleCenter;
        label.fontStyle = FontStyle.Bold;
        label.color = color;
        label.raycastTarget = false;
        return label;
    }

    public void Begin(int level, string name)
    {
        header.gameObject.SetActive(true);
        levelTag.text = $"FLOOR 2     /     LEVEL {level} OF 3";
        levelName.text = name;
        result.gameObject.SetActive(false);
        prompt.gameObject.SetActive(true);
    }

    static string ClockText(float seconds)
    {
        int s = Mathf.CeilToInt(seconds);
        return $"{s / 60:00}:{s % 60:00}";
    }

    public void Show(float seconds, int limit, int count, int target, bool ready, string objective, string action)
    {
        clock.text = ClockText(seconds);
        clock.color = progress.color = seconds <= 10 ? Alert : ready ? Mint : Gold;
        progress.rectTransform.localScale = new Vector3(seconds / limit, 1, 1);
        clean.text = $"{count} / {target}";
        goal.text = objective;
        task.text = action;
    }

    public void Result(bool won, bool final, int rating, int total, int errors, int count, int target, float seconds)
    {
        prompt.gameObject.SetActive(false);
        result.gameObject.SetActive(true);
        header.gameObject.SetActive(false);
        outcome.text = !won ? "Time's up" : final ? "Shift complete!" : "Level complete!";
        outcome.color = won ? Cream : Alert;
        stars.Display(rating, Gold);
        summary.text = $"{count}/{target} clean      {ClockText(seconds)} left      Mistakes: {errors}";
        detail.text = !won ? "Retry this level. Earlier stars are safe."
            : final ? $"Floor 2 total     {total} / 9 stars"
            : $"Stars earned     {rating} / 3      |      Total     {total} / 9";
        string key = XRSettings.isDeviceActive ? "Trigger" : "[E]";
        advance.text = key + "    " + (!won ? "Retry level " + target : final ? "Play again" : "Start level " + (target + 1));
    }

    public void Follow(Camera camera)
    {
        if (!root.gameObject.activeSelf) return;
        bool xr = XRSettings.isDeviceActive;
        float depth = Mathf.Max(.65f, camera.nearClipPlane + .08f);
        float half = depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
        float scale = half * Mathf.Min(xr ? .00125f : .002f, camera.aspect * .00191f);
        root.position = camera.transform.position + camera.transform.forward * depth;
        root.rotation = camera.transform.rotation;
        root.localScale = Vector3.one * scale;
        float offset = half / scale * (xr ? .52f : .82f);
        header.anchoredPosition = Vector2.up * offset;
        prompt.anchoredPosition = Vector2.down * offset;
    }
}
