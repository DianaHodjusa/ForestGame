using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { Playing, Won, Lost }

// Spēles stāvokļi (spēle, uzvara, zaudējums) un scēnas sagatavošana.
// Tiek izveidots automātiski, kad ielādējas ForestGameScene (sk. GameBootstrap).
public class GameManager : MonoBehaviour
{
    public const string GameSceneName = "ForestGameScene";
    public const string MenuSceneName = "MainMenu";

    public static GameManager Instance { get; private set; }

    public GameState State { get; private set; }
    public bool IsPlaying { get { return State == GameState.Playing; } }
    public float ElapsedTime { get; private set; }

    public ForestGameConfig Config { get; private set; }
    public Transform Player { get; private set; }
    public PlayerMovement PlayerMovement { get; private set; }
    public float PlayerRadius { get { return PlayerMovement != null ? PlayerMovement.Radius : 0.4f; } }
    public HungerSystem Hunger { get; private set; }
    public UIManager UI { get; private set; }
    public EnemySpawner Spawner { get; private set; }
    public DoorSystem Door { get; private set; }
    public Bounds WorldBounds { get; private set; }

    readonly HashSet<Collider> groundColliders = new HashSet<Collider>();
    readonly RaycastHit[] rayHits = new RaycastHit[32];
    readonly Collider[] overlap = new Collider[16];
    bool ready;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        State = GameState.Playing;
        Config = Resources.Load<ForestGameConfig>("ForestGameConfig");
        if (Config == null) Config = ScriptableObject.CreateInstance<ForestGameConfig>();
        Setup();
    }

    void Setup()
    {
        Scene scene = gameObject.scene;
        CollectGround(scene);
        CreateWorldBoundaries();

        GameObject fox = null, door = null;
        List<GameObject> rabbits = new List<GameObject>(), hedgehogs = new List<GameObject>(),
            wolves = new List<GameObject>(), bears = new List<GameObject>(), apples = new List<GameObject>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root == gameObject || !root.activeInHierarchy) continue;
            string n = root.name.ToLowerInvariant();
            if (n.StartsWith("fox") || n.Contains("lapsa")) { if (fox == null) fox = root; }
            else if (n.Contains("rabbit") || n.Contains("zaķis")) rabbits.Add(root);
            else if (n.Contains("hedgehog") || n.Contains("ezis") || n.StartsWith("tripo_convert")) hedgehogs.Add(root);
            else if (n.Contains("wolf") || n.Contains("vilks")) wolves.Add(root);
            else if (n.Contains("bear") || n.Contains("lācis")) bears.Add(root);
            else if (n.Contains("bascket") || n.Contains("basket") || n.Contains("apple")) apples.Add(root);
            else if (n.Contains("door") || n.Contains("durvis")) { if (door == null) door = root; }
        }

        if (fox == null) fox = GameObject.Find("Fox");
        if (fox == null)
        {
            Debug.LogError("[ForestGame] Scēnā nav atrasta lapsa (objekts 'Fox').");
            enabled = false;
            return;
        }

        // Spawner un veidnes jāizveido pirms objektiem tiek pievienoti AI komponenti
        Spawner = gameObject.AddComponent<EnemySpawner>();
        Spawner.Init(this);
        if (rabbits.Count > 0) Spawner.SetTemplate(EnemyKind.Rabbit, rabbits[0], GroundOffset(rabbits[0]));
        if (hedgehogs.Count > 0) Spawner.SetTemplate(EnemyKind.Hedgehog, hedgehogs[0], GroundOffset(hedgehogs[0]));
        if (wolves.Count > 0) { Spawner.SetTemplate(EnemyKind.Wolf, wolves[0], GroundOffset(wolves[0])); Spawner.SetWolfZone(wolves[0].transform.position); }
        if (apples.Count > 0) Spawner.SetAppleTemplate(apples[0], GroundOffset(apples[0]));

        Hunger = gameObject.AddComponent<HungerSystem>();
        Hunger.Init(Config);
        Hunger.Depleted += OnEnergyDepleted;

        // Lapsa
        Player = fox.transform;
        Camera cam = SetupCamera();
        PlayerMovement = fox.AddComponent<PlayerMovement>();
        PlayerMovement.Init(this, cam.transform);
        fox.AddComponent<PlayerAttack>().Init(this);
        ThirdPersonCamera follow = cam.gameObject.AddComponent<ThirdPersonCamera>();
        follow.Init(this, Player, PlayerMovement.Size, PlayerMovement.Forward);

        UI = gameObject.AddComponent<UIManager>();
        UI.Init(this);

        foreach (GameObject r in rabbits) AddEnemy(r, EnemyKind.Rabbit);
        foreach (GameObject h in hedgehogs) AddEnemy(h, EnemyKind.Hedgehog);
        foreach (GameObject w in wolves) AddEnemy(w, EnemyKind.Wolf);
        foreach (GameObject b in bears) AddEnemy(b, EnemyKind.Bear);
        foreach (GameObject a in apples)
        {
            AppleCollect apple = a.AddComponent<AppleCollect>();
            apple.Init(this, GroundOffset(a));
            Spawner.Register(apple);
        }

        if (door != null)
        {
            Door = door.AddComponent<DoorSystem>();
            Door.Init(this);
        }
        else Debug.LogWarning("[ForestGame] Scēnā nav atrastas durvis (objekts ar 'Door' nosaukumā).");

        ready = true;
        UI.Toast("Sasniedz 100% enerģijas un atrodi koku ar durvīm!", UIManager.Neutral, 4f);
    }

    void AddEnemy(GameObject go, EnemyKind kind)
    {
        EnemyAI ai = go.AddComponent<EnemyAI>();
        ai.Init(kind, this, GroundOffset(go));
        Spawner.Register(ai);
    }

    Camera SetupCamera()
    {
        Camera[] all = FindObjectsOfType<Camera>();
        Camera cam = Camera.main;
        if (cam == null && all.Length > 0) cam = all[0];
        if (cam == null)
        {
            GameObject go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
        }
        foreach (Camera c in all)
        {
            if (c == cam) continue;
            c.enabled = false;
            AudioListener l = c.GetComponent<AudioListener>();
            if (l != null) l.enabled = false;
        }
        cam.enabled = true;
        if (cam.GetComponent<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
        else cam.GetComponent<AudioListener>().enabled = true;
        cam.nearClipPlane = 0.05f;
        return cam;
    }

    void Update()
    {
        if (ready && IsPlaying) ElapsedTime += Time.deltaTime;
    }

    // ---------------- Uzvara / zaudējums ----------------

    void OnEnergyDepleted()
    {
        Lose(string.IsNullOrEmpty(Hunger.LastDamageSource) ? "Lapsai beidzās enerģija — tā bija pārāk izsalkusi." : Hunger.LastDamageSource);
    }

    public void Win(string message)
    {
        if (!IsPlaying) return;
        State = GameState.Won;
        PlayerMovement.OnGameEnd(true);
        StartCoroutine(ShowEndLater(true, message + "\nLaiks: " + FormatTime(ElapsedTime), 2f));
    }

    public void Lose(string reason)
    {
        if (!IsPlaying) return;
        State = GameState.Lost;
        PlayerMovement.OnGameEnd(false);
        StartCoroutine(ShowEndLater(false, reason + "\nIzturēji: " + FormatTime(ElapsedTime), 1.2f));
    }

    IEnumerator ShowEndLater(bool won, string body, float delay)
    {
        UI.DisablePause();
        Time.timeScale = 1f;
        yield return new WaitForSeconds(delay);
        UI.ShowEnd(won, body);
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(gameObject.scene.name);
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(MenuSceneName);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public static string FormatTime(float seconds)
    {
        int s = Mathf.FloorToInt(seconds);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    // ---------------- Zeme un pozīcijas ----------------

    void CollectGround(Scene scene)
    {
        bool hasBounds = false;
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        foreach (Collider c in FindObjectsOfType<Collider>())
        {
            if (c.isTrigger || c.gameObject.scene != scene) continue;
            if (!c.gameObject.name.StartsWith("Ground") && !IsUnderGround(c.transform)) continue;
            groundColliders.Add(c);
            if (!hasBounds) { b = c.bounds; hasBounds = true; }
            else b.Encapsulate(c.bounds);
        }
        if (!hasBounds)
        {
            // Rezerves variants: lieli, plakani koliders tiek uzskatīti par zemi
            foreach (Collider c in FindObjectsOfType<Collider>())
            {
                Bounds cb = c.bounds;
                if (c.isTrigger || cb.size.y > 3f || cb.size.x < 5f || cb.size.z < 5f) continue;
                groundColliders.Add(c);
                if (!hasBounds) { b = cb; hasBounds = true; }
                else b.Encapsulate(cb);
            }
        }
        if (!hasBounds) b = new Bounds(Vector3.zero, new Vector3(100f, 1f, 100f));
        WorldBounds = b;
    }

    static bool IsUnderGround(Transform t)
    {
        for (Transform p = t.parent; p != null; p = p.parent)
            if (p.name.StartsWith("Ground")) return true;
        return false;
    }

    public bool IsGround(Collider c) { return groundColliders.Contains(c); }

    public bool TryGetGroundHeight(Vector3 p, out float height)
    {
        Vector3 origin = new Vector3(p.x, WorldBounds.max.y + 30f, p.z);
        int n = Physics.RaycastNonAlloc(origin, Vector3.down, rayHits, WorldBounds.size.y + 80f, ~0, QueryTriggerInteraction.Ignore);
        bool found = false;
        height = groundColliders.Count == 0 ? 0f : WorldBounds.max.y;
        float best = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
        {
            if (!groundColliders.Contains(rayHits[i].collider)) continue;
            if (rayHits[i].point.y > best) { best = rayHits[i].point.y; found = true; }
        }
        if (found) height = best;
        return found;
    }

    public float GroundOffset(GameObject go)
    {
        float y;
        if (!TryGetGroundHeight(go.transform.position, out y)) return 0f;
        return Mathf.Clamp(go.transform.position.y - y, -0.5f, 1.5f);
    }

    public Vector3 ClampToWorld(Vector3 p, float margin)
    {
        Bounds b = WorldBounds;
        p.x = Mathf.Clamp(p.x, b.min.x + margin, b.max.x - margin);
        p.z = Mathf.Clamp(p.z, b.min.z + margin, b.max.z - margin);
        return p;
    }

    void CreateWorldBoundaries()
    {
        // Physical walls keep the player and other characters on the playable ground.
        const float thickness = 2f;
        const float height = 30f;
        float bottom = WorldBounds.min.y - 5f;
        float centerY = bottom + height * 0.5f;
        float width = WorldBounds.size.x;
        float depth = WorldBounds.size.z;

        AddBoundary("North Boundary", new Vector3(WorldBounds.center.x, centerY, WorldBounds.max.z + thickness * 0.5f),
            new Vector3(width + thickness * 2f, height, thickness));
        AddBoundary("South Boundary", new Vector3(WorldBounds.center.x, centerY, WorldBounds.min.z - thickness * 0.5f),
            new Vector3(width + thickness * 2f, height, thickness));
        AddBoundary("East Boundary", new Vector3(WorldBounds.max.x + thickness * 0.5f, centerY, WorldBounds.center.z),
            new Vector3(thickness, height, depth));
        AddBoundary("West Boundary", new Vector3(WorldBounds.min.x - thickness * 0.5f, centerY, WorldBounds.center.z),
            new Vector3(thickness, height, depth));
    }

    void AddBoundary(string boundaryName, Vector3 position, Vector3 size)
    {
        GameObject wall = new GameObject(boundaryName, typeof(BoxCollider));
        wall.transform.SetParent(transform, false);
        wall.transform.position = position;
        wall.GetComponent<BoxCollider>().size = size;
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return Vector3.Distance(a, b);
    }

    // Atrod brīvu vietu uz zemes (radius <= 0 nozīmē jebkur mežā)
    public bool TryFindSpawnPoint(Vector3 center, float radius, float minPlayerDistance, out Vector3 point)
    {
        for (int i = 0; i < 30; i++)
        {
            Vector3 c;
            if (radius <= 0f)
                c = new Vector3(Random.Range(WorldBounds.min.x, WorldBounds.max.x), 0f, Random.Range(WorldBounds.min.z, WorldBounds.max.z));
            else
            {
                Vector2 r = Random.insideUnitCircle * radius;
                c = center + new Vector3(r.x, 0f, r.y);
            }
            c = ClampToWorld(c, 3f);
            if (Player != null && FlatDistance(c, Player.position) < minPlayerDistance) continue;
            float y;
            if (!TryGetGroundHeight(c, out y)) continue;
            c.y = y;
            if (IsSpotBlocked(c)) continue;
            point = c;
            return true;
        }
        point = center;
        return false;
    }

    bool IsSpotBlocked(Vector3 p)
    {
        int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * 1f, 0.8f, overlap, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (!groundColliders.Contains(overlap[i])) return true;
        return false;
    }

    public static Bounds GetBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.5f);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
