using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// HUD (enerģijas josla, laiks, mērķis, paziņojumi), vadības info, pauzes izvēlne,
// uzvaras / zaudējuma logs. Viss tiek izveidots no koda.
public class UIManager : MonoBehaviour
{
    public static readonly Color Good = new Color(0.6f, 1f, 0.5f);
    public static readonly Color Bad = new Color(1f, 0.5f, 0.42f);
    public static readonly Color Neutral = new Color(1f, 0.98f, 0.83f);
    static readonly Color Cream = new Color(1f, 0.98f, 0.83f);
    static readonly Color Wood = new Color(0.36f, 0.29f, 0.20f);
    static readonly Color PanelColor = new Color(0.08f, 0.07f, 0.05f, 0.6f);

    GameManager gm;
    TMP_FontAsset font;
    RectTransform root;

    RectTransform energyFill;
    Image energyFillImage;
    TMP_Text energyText, goalText, timerText, hintText;
    GameObject hintBox;
    int hintFrame = -10;
    CanvasGroup controlsGroup;
    float controlsHideTime;
    RectTransform toastRoot;
    int activeToasts;
    Image flash;
    GameObject endPanel;
    TMP_Text endTitle, endBody;
    Button firstEndButton;
    PauseMenu pauseMenu;
    bool wasFull;

    public int EnergyPercent
    {
        get
        {
            if (gm == null || gm.Hunger == null) return 0;
            return gm.Hunger.IsFull ? 100 : Mathf.Clamp(Mathf.FloorToInt(gm.Hunger.Energy), 0, 99);
        }
    }

    public void Init(GameManager manager)
    {
        gm = manager;
        font = TMP_Settings.defaultFontAsset;

        if (FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        GameObject canvasGo = new GameObject("GameUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        root = canvasGo.GetComponent<RectTransform>();

        BuildHud();
        BuildEndPanel();

        // Esošā pauzes izvēlne (Esc)
        pauseMenu = canvasGo.AddComponent<PauseMenu>();
        controlsHideTime = Time.time + 15f;
    }

    // ---------------- HUD ----------------

    void BuildHud()
    {
        Vector2 topLeft = new Vector2(0f, 1f);

        Image energyPanel = Panel("EnergyPanel", root, topLeft, topLeft, new Vector2(30f, -30f), new Vector2(580f, 150f), PanelColor);
        Label(energyPanel.transform, "Enerģija (izsalkums)", 30f, TextAlignmentOptions.Left, topLeft, topLeft,
            new Vector2(24f, -12f), new Vector2(530f, 40f), Cream);

        Image barBg = Panel("EnergyBar", energyPanel.transform, topLeft, topLeft, new Vector2(24f, -58f), new Vector2(530f, 42f),
            new Color(0.15f, 0.12f, 0.09f, 0.95f));
        energyFillImage = Panel("Fill", barBg.transform, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Color.green);
        energyFill = energyFillImage.rectTransform;
        energyFill.anchorMin = Vector2.zero;
        energyFill.anchorMax = new Vector2(0.2f, 1f);
        energyFill.offsetMin = new Vector2(3f, 3f);
        energyFill.offsetMax = new Vector2(-3f, -3f);
        energyText = Label(barBg.transform, "20%", 30f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(530f, 42f), Color.white);
        energyText.fontStyle = FontStyles.Bold;

        goalText = Label(energyPanel.transform, "", 24f, TextAlignmentOptions.Left, topLeft, topLeft,
            new Vector2(24f, -108f), new Vector2(540f, 34f), Cream);

        Vector2 topRight = new Vector2(1f, 1f);
        Image timerPanel = Panel("TimerPanel", root, topRight, topRight, new Vector2(-30f, -30f), new Vector2(230f, 64f), PanelColor);
        timerText = Label(timerPanel.transform, "00:00", 38f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(230f, 64f), Cream);

        Vector2 bottom = new Vector2(0.5f, 0f);
        Image hint = Panel("HintBox", root, bottom, bottom, new Vector2(0f, 150f), new Vector2(900f, 74f), new Color(0f, 0f, 0f, 0.65f));
        hintText = Label(hint.transform, "", 36f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(880f, 74f), Cream);
        hintBox = hint.gameObject;
        hintBox.SetActive(false);

        Image controls = Panel("ControlsInfo", root, Vector2.zero, Vector2.zero, new Vector2(30f, 30f), new Vector2(520f, 290f), PanelColor);
        controlsGroup = controls.gameObject.AddComponent<CanvasGroup>();
        controlsGroup.blocksRaycasts = false;
        Label(controls.transform,
            "<b>Vadība</b>\nW A S D — kustība\nShift — skriet\nPele — kameras virziens\nKreisā peles poga — uzbrukt / ēst\nE — atvērt durvis (pie 100%)\nEsc — pauze",
            25f, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -16f), new Vector2(480f, 260f), Cream);

        GameObject toasts = new GameObject("Toasts", typeof(RectTransform));
        toastRoot = toasts.GetComponent<RectTransform>();
        toastRoot.SetParent(root, false);
        toastRoot.anchorMin = toastRoot.anchorMax = new Vector2(0.5f, 0.5f);
        toastRoot.anchoredPosition = new Vector2(0f, 170f);
        toastRoot.sizeDelta = new Vector2(1000f, 10f);

        flash = Panel("DamageFlash", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0.8f, 0f, 0f, 0f));
        Stretch(flash.rectTransform);
    }

    void BuildEndPanel()
    {
        Image overlay = Panel("EndPanel", root, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.72f));
        overlay.raycastTarget = true;
        Stretch(overlay.rectTransform);
        endPanel = overlay.gameObject;

        Vector2 c = new Vector2(0.5f, 0.5f);
        Image box = Panel("Box", overlay.transform, c, c, Vector2.zero, new Vector2(820f, 600f), new Color(0.13f, 0.1f, 0.07f, 0.96f));
        endTitle = Label(box.transform, "", 78f, TextAlignmentOptions.Center, c, c, new Vector2(0f, 205f), new Vector2(760f, 100f), Cream);
        endTitle.fontStyle = FontStyles.Bold;
        endBody = Label(box.transform, "", 32f, TextAlignmentOptions.Center, c, c, new Vector2(0f, 70f), new Vector2(740f, 160f), Cream);

        firstEndButton = MakeButton(box.transform, "Spēlēt vēlreiz", new Vector2(0f, -80f), gm.Restart);
        MakeButton(box.transform, "Galvenā izvēlne", new Vector2(0f, -165f), gm.GoToMainMenu);
        MakeButton(box.transform, "Iziet no spēles", new Vector2(0f, -250f), gm.QuitGame);
        endPanel.SetActive(false);
    }

    void Update()
    {
        if (gm == null || gm.Hunger == null) return;

        float e = gm.Hunger.Energy;
        bool full = gm.Hunger.IsFull;
        energyFill.anchorMax = new Vector2(Mathf.Clamp01(e / HungerSystem.Max), 1f);
        energyFillImage.color = e < 50f
            ? Color.Lerp(new Color(0.85f, 0.22f, 0.18f), new Color(0.95f, 0.78f, 0.22f), e / 50f)
            : Color.Lerp(new Color(0.95f, 0.78f, 0.22f), new Color(0.35f, 0.82f, 0.3f), (e - 50f) / 50f);
        energyText.text = EnergyPercent + "%";
        energyText.color = e < 15f && gm.IsPlaying ? Color.Lerp(Color.white, Bad, Mathf.PingPong(Time.time * 3f, 1f)) : Color.white;
        goalText.text = full ? "Enerģija pilna! Atrodi koku ar durvīm." : "Mērķis: sasniedz 100% enerģijas";

        if (full && !wasFull && gm.IsPlaying) Toast("100%! Ej pie koka ar durvīm un nospied E", Good, 3.5f);
        wasFull = full;

        timerText.text = GameManager.FormatTime(gm.ElapsedTime);

        if (Time.frameCount > hintFrame + 1 && hintBox.activeSelf) hintBox.SetActive(false);

        if (Time.time > controlsHideTime && controlsGroup.alpha > 0f)
            controlsGroup.alpha = Mathf.MoveTowards(controlsGroup.alpha, 0f, Time.deltaTime);

        Color fc = flash.color;
        if (fc.a > 0f)
        {
            fc.a = Mathf.MoveTowards(fc.a, 0f, Time.deltaTime * 0.8f);
            flash.color = fc;
        }
    }

    // ---------------- Publiskās metodes ----------------

    public void SetHint(string text)
    {
        hintFrame = Time.frameCount;
        hintText.text = text;
        if (!hintBox.activeSelf) hintBox.SetActive(true);
    }

    public void FlashDamage()
    {
        Color c = flash.color;
        c.a = 0.4f;
        flash.color = c;
    }

    public void Toast(string text, Color color, float duration = 2f)
    {
        if (toastRoot == null) return;
        Image bg = Panel("Toast", toastRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -activeToasts * 70f), new Vector2(940f, 62f), new Color(0f, 0f, 0f, 0.5f));
        bg.raycastTarget = false;
        TMP_Text label = Label(bg.transform, text, 38f, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(920f, 62f), color);
        label.fontStyle = FontStyles.Bold;
        StartCoroutine(ToastRoutine(bg, label, duration));
    }

    IEnumerator ToastRoutine(Image bg, TMP_Text label, float duration)
    {
        activeToasts++;
        RectTransform r = bg.rectTransform;
        Vector2 start = r.anchoredPosition;
        CanvasGroup group = bg.gameObject.AddComponent<CanvasGroup>();
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            r.anchoredPosition = start + new Vector2(0f, t * 25f);
            group.alpha = t < duration - 0.6f ? 1f : Mathf.Clamp01((duration - t) / 0.6f);
            yield return null;
        }
        activeToasts = Mathf.Max(0, activeToasts - 1);
        Destroy(bg.gameObject);
    }

    public void DisablePause()
    {
        if (pauseMenu != null) pauseMenu.enabled = false;
    }

    public void ShowEnd(bool won, string body)
    {
        DisablePause();
        hintBox.SetActive(false);
        endTitle.text = won ? "Uzvara!" : "Spēle beigusies";
        endTitle.color = won ? Good : Bad;
        endBody.text = body;
        endPanel.SetActive(true);
        endPanel.transform.SetAsLastSibling();
        if (firstEndButton != null) firstEndButton.Select();
    }

    // ---------------- Palīgmetodes ----------------

    Image Panel(string name, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    TMP_Text Label(Transform parent, string text, float size, TextAlignmentOptions align, Vector2 anchor, Vector2 pivot,
        Vector2 pos, Vector2 sizeDelta, Color color)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = sizeDelta;
        TMP_Text t = go.GetComponent<TMP_Text>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.enableWordWrapping = true;
        return t;
    }

    Button MakeButton(Transform parent, string text, Vector2 pos, UnityAction action)
    {
        Vector2 c = new Vector2(0.5f, 0.5f);
        Image img = Panel(text, parent, c, c, pos, new Vector2(400f, 68f), Wood);
        img.raycastTarget = true;
        Button b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock colors = b.colors;
        colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f);
        colors.selectedColor = new Color(1.15f, 1.1f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        b.colors = colors;
        b.onClick.AddListener(action);
        Label(img.transform, text, 32f, TextAlignmentOptions.Center, c, c, Vector2.zero, new Vector2(400f, 68f), Cream);
        return b;
    }

    static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
