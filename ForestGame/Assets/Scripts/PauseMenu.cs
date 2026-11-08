using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    private GameObject overlay;
    private Button resumeButton;
    private TMP_FontAsset font;
    private bool paused;
    private float previousTimeScale;
    private bool previousAudioPause;

    private void Awake()
    {
        font = GetComponentInChildren<TMP_Text>().font;
        if (EventSystem.current == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        GameObject layer = new GameObject("PauseCanvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        layer.transform.SetParent(transform, false);
        // Stretch the nested canvas so the overlay fills the parent game canvas.
        RectTransform layerRect = layer.GetComponent<RectTransform>();
        layerRect.anchorMin = Vector2.zero;
        layerRect.anchorMax = Vector2.one;
        layerRect.offsetMin = Vector2.zero;
        layerRect.offsetMax = Vector2.zero;
        Canvas canvas = layer.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = layer.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800, 450);
        scaler.matchWidthOrHeight = 0.5f;

        overlay = new GameObject("PauseOverlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(layer.transform, false);
        RectTransform rect = overlay.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        overlay.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.07f, 0.94f);

        CreateLabel(overlay.transform, "Pauze", new Vector2(0, 90), 42);
        resumeButton = CreateButton("Turpināt", new Vector2(0, 10));
        resumeButton.onClick.AddListener(Resume);
        CreateButton("Galvenā izvēlne", new Vector2(0, -55)).onClick.AddListener(ReturnToMenu);
        CreateLabel(overlay.transform, "Esc — turpināt", new Vector2(0, -120), 18);
        overlay.SetActive(false);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (paused) Resume();
            else Pause();
        }
    }

    private void Pause()
    {
        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        overlay.SetActive(true);
        resumeButton.Select();
    }

    public void Resume()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        overlay.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void ReturnToMenu()
    {
        Resume();
        SceneManager.LoadScene("MainMenu");
    }

    private void OnDisable()
    {
        Resume();
    }

    private TMP_Text CreateLabel(Transform parent, string text, Vector2 position, float size)
    {
        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(parent, false);
        RectTransform rect = label.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(360, 60);
        rect.anchoredPosition = position;
        TMP_Text caption = label.GetComponent<TMP_Text>();
        caption.font = font;
        caption.text = text;
        caption.fontSize = size;
        caption.alignment = TextAlignmentOptions.Center;
        caption.color = new Color(1f, 0.98f, 0.83f);
        caption.raycastTarget = false;
        return caption;
    }

    private Button CreateButton(string text, Vector2 position)
    {
        GameObject item = new GameObject(text, typeof(RectTransform), typeof(Image), typeof(Button));
        item.transform.SetParent(overlay.transform, false);
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(280, 50);
        rect.anchoredPosition = position;
        Image image = item.GetComponent<Image>();
        image.color = new Color(0.36f, 0.29f, 0.20f);
        Button button = item.GetComponent<Button>();
        button.targetGraphic = image;
        TMP_Text caption = CreateLabel(item.transform, text, Vector2.zero, 26);
        caption.rectTransform.sizeDelta = rect.sizeDelta;
        return button;
    }
}
