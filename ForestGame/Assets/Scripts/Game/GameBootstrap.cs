using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Automātiski pievieno spēles loģiku, kad ielādējas ForestGameScene,
// un vadības aprakstu Controls scēnā. Scēnas failos nekas nav jāmaina.
public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == GameManager.GameSceneName)
        {
            if (Object.FindObjectOfType<GameManager>() != null) return;
            GameObject go = new GameObject("GameManager");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<GameManager>();
        }
        else if (scene.name == "Controls")
        {
            AddControlsText();
        }
    }

    static void AddControlsText()
    {
        Canvas canvas = Object.FindObjectOfType<Canvas>();
        if (canvas == null || canvas.transform.Find("ControlsDescription") != null) return;

        GameObject go = new GameObject("ControlsDescription", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(canvas.transform, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = new Vector2(0f, -150f);
        r.sizeDelta = new Vector2(700f, 230f);
        TMP_Text t = go.GetComponent<TMP_Text>();
        TMP_Text existing = canvas.GetComponentInChildren<TMP_Text>();
        if (existing != null) t.font = existing.font;
        t.text = "W A S D — lapsas kustība,  Shift — skriet\n" +
                 "Pele — kameras virziens\n" +
                 "Kreisā peles poga — uzbrukt / apēst\n" +
                 "E — atvērt durvis (tikai pie 100% enerģijas)\n" +
                 "Esc — pauze\n\n" +
                 "Āboli un zaķi dod enerģiju. Eži, vilki un lācis to atņem.";
        t.fontSize = 19f;
        t.alignment = TextAlignmentOptions.Center;
        t.color = new Color(1f, 0.98f, 0.83f);
        t.raycastTarget = false;
    }
}
