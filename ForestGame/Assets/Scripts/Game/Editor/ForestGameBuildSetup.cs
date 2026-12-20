using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Nodrošina, ka ForestGameScene ir Build Settings sarakstā (vajadzīgs SceneManager.LoadScene).
[InitializeOnLoad]
static class ForestGameBuildSetup
{
    const string ScenePath = "Assets/Scenes/ForestGameScene.unity";

    static ForestGameBuildSetup()
    {
        EditorApplication.delayCall += EnsureSceneInBuild;
    }

    static void EnsureSceneInBuild()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) return;
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (EditorBuildSettingsScene s in scenes)
        {
            if (s.path == ScenePath)
            {
                if (!s.enabled) { s.enabled = true; EditorBuildSettings.scenes = scenes.ToArray(); }
                return;
            }
        }
        scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log("[ForestGame] ForestGameScene pievienota Build Settings.");
    }
}
