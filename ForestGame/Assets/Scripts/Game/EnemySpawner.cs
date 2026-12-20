using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Pakāpeniska dzīvnieku un ābolu parādīšanās pēc spēles laika joslas:
// 0:30 zaķi un eži, no 2:00 vilki, no 3:00 lācis pamostas.
public class EnemySpawner : MonoBehaviour
{
    const float BearWakeTime = 180f;
    class Template
    {
        public GameObject prefab;
        public float offset;
    }

    GameManager gm;
    readonly Dictionary<EnemyKind, Template> templates = new Dictionary<EnemyKind, Template>();
    Template appleTemplate;
    Vector3 wolfZone;
    bool hasWolfZone, bearEnraged, wolvesAnnounced;
    float nextRabbit = 30f, nextHedgehog = 40f, nextApple = 15f, nextWolf = 120f;

    readonly List<EnemyAI> enemies = new List<EnemyAI>();
    readonly List<AppleCollect> apples = new List<AppleCollect>();

    public List<EnemyAI> Enemies { get { return enemies; } }

    public void Init(GameManager manager) { gm = manager; }

    public void SetTemplate(EnemyKind kind, GameObject source, float offset)
    {
        templates[kind] = new Template { prefab = MakeTemplate(source), offset = offset };
    }

    public void SetAppleTemplate(GameObject source, float offset)
    {
        appleTemplate = new Template { prefab = MakeTemplate(source), offset = offset };
    }

    public void SetWolfZone(Vector3 p) { wolfZone = p; hasWolfZone = true; }

    public void Register(EnemyAI e) { enemies.Add(e); }
    public void Register(AppleCollect a) { apples.Add(a); }

    static GameObject MakeTemplate(GameObject source)
    {
        GameObject t = Instantiate(source, source.transform.position, source.transform.rotation);
        t.name = source.name + " (veidne)";
        t.SetActive(false);
        return t;
    }

    void Update()
    {
        if (gm == null || !gm.IsPlaying) return;
        enemies.RemoveAll(e => e == null || e.IsDead);
        float t = gm.ElapsedTime;
        int minutes = Mathf.FloorToInt(t / 60f);

        if (t >= nextRabbit)
        {
            nextRabbit = t + 12f;
            if (Count(EnemyKind.Rabbit) < Mathf.Min(7, 3 + minutes)) Spawn(EnemyKind.Rabbit, Vector3.zero, 0f);
        }
        if (t >= nextHedgehog)
        {
            nextHedgehog = t + 16f;
            if (Count(EnemyKind.Hedgehog) < Mathf.Min(6, 2 + minutes)) Spawn(EnemyKind.Hedgehog, Vector3.zero, 0f);
        }
        if (t >= nextApple)
        {
            nextApple = t + 10f;
            if (ActiveApples() < 6) SpawnApple();
        }
        if (t >= nextWolf)
        {
            float stage = t - 120f;
            nextWolf = t + Mathf.Max(15f, 35f - stage / 10f);
            int max = Mathf.Min(6, 2 + Mathf.FloorToInt(stage / 45f));
            if (Count(EnemyKind.Wolf) < max)
            {
                EnemyAI w = Spawn(EnemyKind.Wolf, hasWolfZone ? wolfZone : Vector3.zero, hasWolfZone ? 25f : 0f);
                if (w != null && !wolvesAnnounced)
                {
                    wolvesAnnounced = true;
                    gm.UI.Toast("Dziļāk mežā parādās vilki!", UIManager.Bad, 3f);
                }
            }
        }
        if (!bearEnraged && t >= BearWakeTime)
        {
            bearEnraged = true;
            bool any = false;
            bool justEnraged = false;
            foreach (EnemyAI e in enemies)
            {
                if (e == null || e.Kind != EnemyKind.Bear) continue;
                any = true;
                if (e.Enrage()) justEnraged = true;
            }
            // If the scene did not contain a live bear, use its registered template.
            if (!any)
            {
                EnemyAI spawnedBear = Spawn(EnemyKind.Bear, gm.WorldBounds.center, 0f);
                any = spawnedBear != null;
                justEnraged = any;
            }
            if (justEnraged) gm.UI.Toast("Lācis ir saniknots — uzmanies!", UIManager.Bad, 3f);
        }
    }

    int Count(EnemyKind kind)
    {
        int c = 0;
        foreach (EnemyAI e in enemies)
            if (e != null && !e.IsDead && e.Kind == kind) c++;
        return c;
    }

    int ActiveApples()
    {
        int c = 0;
        foreach (AppleCollect a in apples)
            if (a != null && a.gameObject.activeSelf) c++;
        return c;
    }

    EnemyAI Spawn(EnemyKind kind, Vector3 center, float radius)
    {
        Template tp;
        if (!templates.TryGetValue(kind, out tp) || tp.prefab == null) return null;
        Vector3 p;
        if (!gm.TryFindSpawnPoint(center, radius, 15f, out p)) return null;

        Quaternion rot = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * tp.prefab.transform.rotation;
        GameObject go = Instantiate(tp.prefab, p + Vector3.up * tp.offset, rot);
        go.name = tp.prefab.name.Replace(" (veidne)", "") + " (jauns)";
        go.SetActive(true);
        EnemyAI ai = go.AddComponent<EnemyAI>();
        ai.Init(kind, gm, tp.offset);
        if (kind == EnemyKind.Bear && bearEnraged) ai.Enrage();
        enemies.Add(ai);
        return ai;
    }

    void SpawnApple()
    {
        if (appleTemplate == null || appleTemplate.prefab == null) return;
        Vector3 p;
        if (!gm.TryFindSpawnPoint(Vector3.zero, 0f, 8f, out p)) return;
        GameObject go = Instantiate(appleTemplate.prefab, p + Vector3.up * appleTemplate.offset, appleTemplate.prefab.transform.rotation);
        go.name = "Āboli (jauni)";
        go.SetActive(true);
        AppleCollect a = go.AddComponent<AppleCollect>();
        a.Init(gm, appleTemplate.offset);
        apples.Add(a);
    }

    public void RespawnApple(AppleCollect apple)
    {
        StartCoroutine(RespawnRoutine(apple));
    }

    IEnumerator RespawnRoutine(AppleCollect apple)
    {
        yield return new WaitForSeconds(gm.Config.appleRespawnSeconds);
        while (apple != null && gm != null && gm.IsPlaying)
        {
            Vector3 p;
            if (gm.TryFindSpawnPoint(Vector3.zero, 0f, 8f, out p))
            {
                apple.Place(p);
                apple.gameObject.SetActive(true);
                yield break;
            }
            yield return new WaitForSeconds(2f);
        }
    }
}
