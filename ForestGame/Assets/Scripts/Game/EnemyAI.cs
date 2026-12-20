using System.Collections;
using UnityEngine;

public enum EnemyKind { Rabbit, Hedgehog, Wolf, Bear }

// Dzīvnieku (NPC) uzvedība: klaiņošana, bēgšana (zaķis), tuvošanās un uzbrukums (vilks, lācis).
public class EnemyAI : MonoBehaviour
{
    enum Mode { Idle, Wander, Flee, Chase, Attack, Retreat, ReturnToSleep, Dead }

    static readonly string[] IdleAnim = { "Idle_New", "Idle", "Combat Idle", "idle" };
    static readonly string[] WalkAnim = { "Walking_New", "Walk Forward", "WalkForward", "Walk" };
    static readonly string[] RunAnim = { "Running_New", "RunForward", "Run Forward", "Run" };
    static readonly string[] AttackAnim = { "AttackR", "AttackL", "Attack1", "Attack" };
    static readonly string[] SleepAnim = { "Sleep" };
    static readonly string[] CombatIdleAnim = { "Combat Idle" };
    const float BearProximityWakeRadius = 10f;
    static readonly string[] DeathAnim = { "dead", "Death", "Dead", "die" };
    static readonly float[] SteerAngles = { 40f, -40f, 80f, -80f, 125f, -125f };

    public EnemyKind Kind { get; private set; }
    public bool IsDead { get { return mode == Mode.Dead; } }
    public float Radius { get; private set; }

    GameManager gm;
    SimpleAnimPlayer anim;
    Mode mode = Mode.Idle;
    Vector3 home, wanderTarget;
    float groundOffset, yawOffset;
    Quaternion tilt = Quaternion.identity;
    float walkSpeed, runSpeed, detectRadius, loseRadius, wanderRadius, damage, attackCooldown;
    int health;
    float modeTimer, nextAttackTime, rageUntil;
    bool bearAwake;
    bool bearEnraged;
    Vector3 lastSafePosition;
    readonly RaycastHit[] castHits = new RaycastHit[8];

    public void Init(EnemyKind kind, GameManager manager, float offsetFromGround)
    {
        Kind = kind;
        gm = manager;
        groundOffset = offsetFromGround;
        ForestGameConfig cfg = gm.Config;
        yawOffset = cfg.YawOffset(kind);
        tilt = Quaternion.Euler(0f, -transform.eulerAngles.y, 0f) * transform.rotation;

        switch (kind)
        {
            case EnemyKind.Rabbit:
                walkSpeed = 1.2f; runSpeed = 5.2f; detectRadius = 6f; loseRadius = 12f; wanderRadius = 10f; health = 1;
                break;
            case EnemyKind.Hedgehog:
                walkSpeed = 0.6f; runSpeed = 0.6f; detectRadius = 0f; wanderRadius = 5f; health = 1;
                break;
            case EnemyKind.Wolf:
                walkSpeed = 2f; runSpeed = 5.6f; detectRadius = 11f; loseRadius = 18f; wanderRadius = 12f;
                damage = cfg.wolfDamage; attackCooldown = 2.5f; health = 3;
                break;
            case EnemyKind.Bear:
                walkSpeed = 1.5f; runSpeed = 4.8f; detectRadius = 8f; loseRadius = 14f; wanderRadius = 8f;
                damage = cfg.bearDamage; attackCooldown = 3f; health = int.MaxValue;
                transform.localScale *= 1.2f;
                break;
        }

        Bounds b = GameManager.GetBounds(gameObject);
        Radius = Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z) * 0.6f, 0.15f, 2f);

        SnapToGround();

        Animator animator = GetComponentInChildren<Animator>();
        AnimationClip[] clips = SimpleAnimPlayer.ClipsOf(animator);
        if (clips.Length == 0 && kind == EnemyKind.Rabbit && cfg.rabbitAnimations != null)
            clips = cfg.rabbitAnimations.animationClips;
        if (animator != null && clips.Length > 0)
        {
            anim = gameObject.AddComponent<SimpleAnimPlayer>();
            anim.Init(animator, clips);
            anim.Play(IdleAnim);
        }

        mode = Mode.Idle;
        modeTimer = Random.Range(0.5f, 2.5f);
        if (kind == EnemyKind.Bear) PlayAnim(SleepAnim);
        KeepInsideWorld();
        home = lastSafePosition;
    }

    // A close fox wakes the bear into its normal, slower behavior.
    public bool WakeUp()
    {
        if (Kind != EnemyKind.Bear || bearAwake) return false;
        bearAwake = true;
        wanderRadius = 18f;
        detectRadius = 11f;
        loseRadius = 18f;
        mode = Mode.Idle;
        PlayAnim(IdleAnim);
        return true;
    }

    // The three-minute timer upgrades the normal bear to its faster, relentless phase.
    public bool Enrage()
    {
        if (Kind != EnemyKind.Bear || bearEnraged) return false;
        bearAwake = true;
        bearEnraged = true;
        runSpeed = 7.4f;
        wanderRadius = 18f;
        detectRadius = float.PositiveInfinity;
        loseRadius = float.PositiveInfinity;
        mode = Mode.Chase;
        SetBearAngryAppearance();
        PlayAnim(CombatIdleAnim);
        return true;
    }

    void SetBearAngryAppearance()
    {
        // The bear's emissive texture contains its eyes, so tinting it gives the bear a clear red-eyed look.
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in renderer.materials)
            {
                if (!material.HasProperty("_EmissionMap") || material.GetTexture("_EmissionMap") == null) continue;
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(2.5f, 0.03f, 0.01f, 1f));
            }
        }
    }

    void Update()
    {
        if (gm == null || mode == Mode.Dead) return;
        if (Kind == EnemyKind.Bear && !bearAwake)
        {
            if (!gm.IsPlaying) return;
            if (GameManager.FlatDistance(transform.position, gm.Player.position) <= BearProximityWakeRadius)
            {
                WakeUp();
                gm.UI.Toast("Tu pamodināji lāci — skrien!", UIManager.Bad, 3f);
            }
            else
            {
                PlayAnim(SleepAnim);
                return;
            }
        }
        if (!gm.IsPlaying)
        {
            if (mode != Mode.Attack) PlayAnim(IdleAnim);
            return;
        }

        // WorldBounds is rectangular, while the actual ground can have an irregular edge.
        // Recover toward the playable center if this animal has stepped beyond the ground.
        float groundHeight;
        if (!gm.TryGetGroundHeight(transform.position, out groundHeight))
        {
            Vector3 recoveryTarget = Kind == EnemyKind.Bear && !bearEnraged ? home : gm.WorldBounds.center;
            Vector3 recoveryDirection = recoveryTarget - transform.position;
            recoveryDirection.y = 0f;
            if (recoveryDirection.sqrMagnitude > 0.01f)
                Move(recoveryDirection.normalized, Mathf.Max(walkSpeed, runSpeed), RunAnim, true);
            KeepInsideWorld();
            return;
        }

        modeTimer -= Time.deltaTime;
        Vector3 toPlayer = gm.Player.position - transform.position;
        toPlayer.y = 0f;
        float dist = toPlayer.magnitude;

        switch (Kind)
        {
            case EnemyKind.Rabbit: UpdateRabbit(dist, toPlayer); break;
            case EnemyKind.Hedgehog: UpdateWander(); break;
            default: UpdatePredator(dist, toPlayer); break;
        }
        KeepInsideWorld();
    }

    void UpdateRabbit(float dist, Vector3 toPlayer)
    {
        if (mode != Mode.Flee && dist < detectRadius)
            mode = Mode.Flee;

        // Keep fleeing until well clear of the player to avoid rapid run/idle toggling at the threshold.
        if (mode == Mode.Flee && dist < loseRadius)
        {
            Vector3 away = dist > 0.01f ? -toPlayer / dist : transform.forward;
            Move(away, runSpeed, RunAnim, true);
            return;
        }
        if (mode == Mode.Flee) { mode = Mode.Idle; modeTimer = 1f; home = transform.position; }
        UpdateWander();
    }

    void UpdatePredator(float dist, Vector3 toPlayer)
    {
        float reach = Radius + gm.PlayerRadius + 0.4f;
        Vector3 dir = dist > 0.01f ? toPlayer / dist : transform.forward;
        switch (mode)
        {
            case Mode.Attack:
                return;
            case Mode.Retreat:
                if (modeTimer <= 0f) { mode = Mode.Idle; modeTimer = 1f; return; }
                Move(-dir, runSpeed * 0.8f, RunAnim, false);
                return;
            case Mode.ReturnToSleep:
                if (dist < detectRadius) { mode = Mode.Chase; return; }
                Vector3 toHome = home - transform.position;
                toHome.y = 0f;
                if (toHome.magnitude <= Mathf.Max(1f, Radius))
                {
                    transform.position = home;
                    SnapToGround();
                    bearAwake = false;
                    mode = Mode.Idle;
                    PlayAnim(SleepAnim);
                    return;
                }
                Move(toHome.normalized, walkSpeed, WalkAnim, true);
                return;
            case Mode.Chase:
                if (Kind == EnemyKind.Bear && !bearEnraged && dist > loseRadius && Time.time > rageUntil)
                {
                    mode = Mode.ReturnToSleep;
                    return;
                }
                if (Kind != EnemyKind.Bear && dist > loseRadius && Time.time > rageUntil) { mode = Mode.Idle; modeTimer = 1.5f; return; }
                if (dist <= reach)
                {
                    Face(dir);
                    if (Time.time >= nextAttackTime) StartCoroutine(AttackRoutine());
                    else PlayAnim(IdleAnim);
                    return;
                }
                Move(dir, runSpeed, RunAnim, true);
                return;
            default:
                if (Kind == EnemyKind.Bear && !bearEnraged)
                {
                    if (dist < detectRadius) mode = Mode.Chase;
                    else mode = Mode.ReturnToSleep;
                    return;
                }
                if (dist < detectRadius || Time.time < rageUntil) { mode = Mode.Chase; return; }
                UpdateWander();
                return;
        }
    }

    void UpdateWander()
    {
        if (mode != Mode.Idle && mode != Mode.Wander) mode = Mode.Idle;
        if (mode == Mode.Idle)
        {
            PlayAnim(IdleAnim);
            if (modeTimer <= 0f)
            {
                Vector2 r = Random.insideUnitCircle * wanderRadius;
                wanderTarget = gm.ClampToWorld(home + new Vector3(r.x, 0f, r.y), 2f);
                mode = Mode.Wander;
                modeTimer = 8f;
            }
            return;
        }

        Vector3 to = wanderTarget - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.5f || modeTimer <= 0f)
        {
            mode = Mode.Idle;
            modeTimer = Random.Range(1f, 3.5f);
            return;
        }
        if (!Move(to.normalized, walkSpeed, WalkAnim, false))
        {
            mode = Mode.Idle;
            modeTimer = Random.Range(0.5f, 1.5f);
        }
    }

    IEnumerator AttackRoutine()
    {
        mode = Mode.Attack;
        nextAttackTime = Time.time + attackCooldown;
        if (anim != null) anim.Play(AttackAnim, false, true);
        yield return new WaitForSeconds(0.45f);

        if (mode == Mode.Attack && gm.IsPlaying)
        {
            float dist = GameManager.FlatDistance(transform.position, gm.Player.position);
            if (dist <= Radius + gm.PlayerRadius + 1f)
            {
                bool bear = Kind == EnemyKind.Bear;
                gm.Hunger.Add(-damage, bear ? "Lācis noķēra lapsu!" : "Vilks bija pārāk stiprs lapsai.");
                gm.UI.Toast("-" + damage.ToString("0") + "% " + (bear ? "Lācis uzbruka!" : "Vilks iekoda!"), UIManager.Bad);
                gm.UI.FlashDamage();
            }
        }
        yield return new WaitForSeconds(0.4f);
        if (mode == Mode.Attack)
        {
            if (bearEnraged)
                mode = Mode.Chase;
            else
            {
                mode = Mode.Retreat;
                modeTimer = Kind == EnemyKind.Wolf ? 3.5f : 2f;
            }
        }
    }

    // Lapsa uzbrūk / apēd šo dzīvnieku
    public void OnPlayerHit()
    {
        if (IsDead || gm == null) return;
        ForestGameConfig cfg = gm.Config;
        switch (Kind)
        {
            case EnemyKind.Rabbit:
                gm.Hunger.Add(cfg.rabbitEnergy);
                gm.UI.Toast("+" + cfg.rabbitEnergy.ToString("0") + "% Zaķis noķerts!", UIManager.Good);
                Die(false);
                break;
            case EnemyKind.Hedgehog:
                gm.Hunger.Add(-cfg.hedgehogPenalty, "Ezis bija pārāk dzeloņains.");
                gm.UI.Toast("-" + cfg.hedgehogPenalty.ToString("0") + "% Au! Ezis ir dzeloņains!", UIManager.Bad);
                gm.UI.FlashDamage();
                Die(false);
                break;
            case EnemyKind.Wolf:
                health--;
                gm.Hunger.Add(-cfg.fightCost, "Cīņa ar vilku atņēma visus spēkus.");
                if (health <= 0)
                {
                    gm.UI.Toast("Vilks uzvarēts!", UIManager.Good);
                    Die(true);
                }
                else
                {
                    gm.UI.Toast("Vilks atkāpjas! (" + health + ")", UIManager.Neutral);
                    StopAllCoroutines();
                    mode = Mode.Retreat;
                    modeTimer = 2.5f;
                }
                break;
            case EnemyKind.Bear:
                gm.Hunger.Add(-cfg.fightCost, "Cīņa ar lāci atņēma visus spēkus.");
                gm.UI.Toast("Lācis ir pārāk stiprs — bēdz!", UIManager.Bad);
                rageUntil = Time.time + 6f;
                if (mode != Mode.Attack) mode = Mode.Chase;
                break;
        }
    }

    void Die(bool playDeath)
    {
        StopAllCoroutines();
        mode = Mode.Dead;
        StartCoroutine(DeathRoutine(playDeath));
    }

    IEnumerator DeathRoutine(bool playDeath)
    {
        if (playDeath && anim != null && anim.Play(DeathAnim, false, true))
            yield return new WaitForSeconds(Mathf.Clamp(anim.ClipLength(DeathAnim), 0.5f, 2.5f) + 0.5f);

        Vector3 start = transform.localScale;
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            transform.localScale = Vector3.Lerp(start, Vector3.zero, t / 0.35f);
            yield return null;
        }
        Destroy(gameObject);
    }

    bool Move(Vector3 dir, float speed, string[] animKeys, bool pushThrough)
    {
        Vector3 d = dir;
        if (Blocked(d))
        {
            bool found = false;
            foreach (float a in SteerAngles)
            {
                Vector3 alt = Quaternion.Euler(0f, a, 0f) * dir;
                if (!Blocked(alt)) { d = alt; found = true; break; }
            }
            if (!found && !pushThrough)
            {
                PlayAnim(IdleAnim);
                return false;
            }
        }

        Vector3 before = transform.position;
        Vector3 p = gm.ClampToWorld(before + d * speed * Time.deltaTime, Mathf.Max(1f, Radius));
        transform.position = p;
        SnapToGround();
        Face(d);
        PlayAnim(animKeys);
        return (p - before).sqrMagnitude > 0.000001f;
    }

    void KeepInsideWorld()
    {
        if (gm == null) return;

        Vector3 position = transform.position;
        Vector3 clamped = gm.ClampToWorld(position, Mathf.Max(1f, Radius));
        bool fell = position.y < gm.WorldBounds.min.y - 10f;
        if (fell)
            clamped = lastSafePosition;

        if ((clamped - position).sqrMagnitude > 0.0001f)
        {
            transform.position = clamped;
            SnapToGround();
        }

        float groundHeight;
        if (gm.TryGetGroundHeight(transform.position, out groundHeight) &&
            transform.position.y <= groundHeight + Mathf.Max(0.75f, groundOffset + 0.25f))
            lastSafePosition = transform.position;
    }

    bool Blocked(Vector3 dir)
    {
        float r = Mathf.Clamp(Radius * 0.6f, 0.12f, 0.8f);
        Vector3 origin = transform.position + Vector3.up * (r + 0.25f);
        int n = Physics.SphereCastNonAlloc(origin, r, dir, castHits, Radius + 0.5f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance <= 0f) continue;
            Collider c = h.collider;
            if (gm.IsGround(c) || c.transform.IsChildOf(transform) || c.transform.IsChildOf(gm.Player)) continue;
            return true;
        }
        return false;
    }

    void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        Quaternion target = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, yawOffset, 0f) * tilt;
        transform.rotation = Quaternion.Slerp(transform.rotation, target, 8f * Time.deltaTime);
    }

    void SnapToGround()
    {
        float y;
        if (gm.TryGetGroundHeight(transform.position, out y))
        {
            Vector3 p = transform.position;
            p.y = y + groundOffset;
            transform.position = p;
        }
    }

    void PlayAnim(string[] keys)
    {
        if (anim != null) anim.Play(keys);
    }
}
