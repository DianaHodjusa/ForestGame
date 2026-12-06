using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class MainMenu : MonoBehaviour
{
    private void Awake()
    {
        if (gameObject.scene.name != "MainMenu") return;

        Transform titleObject = transform.Find("GameTitle");
        if (titleObject == null) return;
        TMP_Text title = titleObject.GetComponent<TMP_Text>();
        if (title == null) return;

        title.text = "Forest game";
        title.fontSize = 56;
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 2;
        title.color = Color.white;
        title.enableVertexGradient = true;
        Color cream = new Color(1f, 0.98f, 0.83f);
        Color gold = new Color(0.72f, 0.54f, 0.28f);
        title.colorGradient = new VertexGradient(cream, cream, gold, gold);
        title.outlineColor = new Color32(59, 38, 18, 255);
        title.outlineWidth = 0.18f;
        title.extraPadding = true;
    }

    public void StartGame() { SceneManager.LoadScene("ForestGameScene"); }
    public void OpenControls() { SceneManager.LoadScene("Controls"); }
    public void BackToMenu() { SceneManager.LoadScene("MainMenu"); }
    public void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
