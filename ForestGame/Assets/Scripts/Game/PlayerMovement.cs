using UnityEngine;

// Lapsas kustība ar WASD (Shift — skriet) no trešās personas skata.
public class PlayerMovement : MonoBehaviour
{
    public static readonly string[] IdleAnim = { "Fox_Idle", "Idle" };
    public static readonly string[] WalkAnim = { "Fox_Walk_InPlace", "Fox_Walk", "Walk" };
    public static readonly string[] RunAnim = { "Fox_Run_InPlace", "Fox_Run", "Run" };
    public static readonly string[] AttackAnim = { "Fox_Attack_Paws", "Fox_Attack_Tail", "Attack" };
    static readonly string[] WinAnim = { "Fox_Sit_Yes", "Fox_Sit1", "Fox_Idle" };
    static readonly string[] LoseAnim = { "Fox_Falling", "Fox_Falling_Left", "Fox_Idle" };

    public bool IsRunning { get; private set; }
    public bool IsMoving { get; private set; }
    public float Size { get; private set; }
    public float Radius { get; private set; }
    public SimpleAnimPlayer Anim { get; private set; }

    // Virziens, uz kuru lapsa "skatās" (ņemot vērā modeļa pagrieziena labojumu)
    public Vector3 Forward
    {
        get { return Quaternion.Euler(0f, -yawOffset, 0f) * transform.forward; }
    }

    GameManager gm;
    Transform cam;
    CharacterController cc;
    float verticalSpeed;
    float lockedUntil;
    float yawOffset;
    float walkSpeed, runSpeed;
    Vector3 lastSafePosition;
    Quaternion tilt = Quaternion.identity;

    public void Init(GameManager manager, Transform cameraTransform)
    {
        gm = manager;
        cam = cameraTransform;
        yawOffset = gm.Config.foxModelYawOffset;
        walkSpeed = gm.Config.foxWalkSpeed;
        runSpeed = gm.Config.foxRunSpeed;
        tilt = Quaternion.Euler(0f, -transform.eulerAngles.y, 0f) * transform.rotation;

        Bounds b = GameManager.GetBounds(gameObject);
        Size = Mathf.Max(0.3f, Mathf.Max(b.size.x, b.size.z));
        float height = Mathf.Max(0.3f, b.size.y);
        Radius = Mathf.Clamp(Mathf.Min(b.extents.x, b.extents.z), 0.15f, height * 0.5f);

        float scale = Mathf.Max(0.0001f, transform.lossyScale.y);
        cc = GetComponent<CharacterController>();
        if (cc == null) cc = gameObject.AddComponent<CharacterController>();
        cc.height = height / scale;
        cc.radius = Radius / scale;
        float centerY = (b.center.y - transform.position.y) / scale;
        cc.center = new Vector3(0f, Mathf.Max(centerY, cc.height * 0.5f), 0f);
        cc.stepOffset = Mathf.Min(0.3f / scale, cc.height * 0.4f);
        cc.slopeLimit = 55f;
        cc.skinWidth = Mathf.Max(0.005f, 0.02f / scale);
        cc.minMoveDistance = 0f;

        // Novieto lapsu uz zemes
        float y;
        if (gm.TryGetGroundHeight(transform.position, out y) && transform.position.y < y + 0.05f)
        {
            cc.enabled = false;
            transform.position = new Vector3(transform.position.x, y + 0.05f, transform.position.z);
            cc.enabled = true;
        }
        lastSafePosition = transform.position;

        Animator animator = GetComponentInChildren<Animator>();
        Anim = gameObject.AddComponent<SimpleAnimPlayer>();
        Anim.Init(animator, SimpleAnimPlayer.ClipsOf(animator));
        Anim.Play(IdleAnim);
    }

    public void LockForAttack(float seconds)
    {
        lockedUntil = Time.time + seconds;
    }

    public void OnGameEnd(bool won)
    {
        IsMoving = false;
        IsRunning = false;
        if (Anim != null) Anim.Play(won ? WinAnim : LoseAnim, false, true);
    }

    void Update()
    {
        if (gm == null || cc == null) return;
        bool control = gm.IsPlaying && Time.timeScale > 0f;
        float dt = Time.deltaTime;

        Vector3 move = Vector3.zero;
        if (control)
        {
            float h = 0f, v = 0f;
            if (Input.GetKey(KeyCode.A)) h -= 1f;
            if (Input.GetKey(KeyCode.D)) h += 1f;
            if (Input.GetKey(KeyCode.S)) v -= 1f;
            if (Input.GetKey(KeyCode.W)) v += 1f;

            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            move = fwd * v + right * h;
            if (move.sqrMagnitude > 1f) move.Normalize();

            // If the fox leaves the walkable grass, take control until it reaches ground again.
            float groundHeight;
            if (!gm.TryGetGroundHeight(transform.position, out groundHeight))
            {
                Vector3 toCenter = gm.WorldBounds.center - transform.position;
                toCenter.y = 0f;
                move = toCenter.sqrMagnitude > 0.01f ? toCenter.normalized : Vector3.zero;
            }
        }

        IsMoving = move.sqrMagnitude > 0.01f;
        IsRunning = IsMoving && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        bool attacking = Time.time < lockedUntil;

        float speed = IsRunning ? runSpeed : walkSpeed;
        if (attacking) speed *= 0.3f;

        if (IsMoving)
        {
            Quaternion target = Quaternion.LookRotation(move) * Quaternion.Euler(0f, yawOffset, 0f) * tilt;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 600f * dt);
        }

        if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
        verticalSpeed += -20f * dt;
        if (cc.enabled) cc.Move((move * speed + Vector3.up * verticalSpeed) * dt);

        KeepInsideWorld();

        if (control && !attacking && Anim != null)
        {
            if (!IsMoving) Anim.Play(IdleAnim);
            else if (IsRunning) Anim.Play(RunAnim, true, false, 1f);
            else Anim.Play(WalkAnim, true, false, 1f);
        }
    }

    void KeepInsideWorld()
    {
        Vector3 p = transform.position;
        Vector3 clamped = gm.ClampToWorld(p, Mathf.Max(1f, Radius));
        bool fell = p.y < gm.WorldBounds.min.y - 10f;
        if (fell) clamped = lastSafePosition;
        if ((clamped - p).sqrMagnitude > 0.0001f)
        {
            cc.enabled = false;
            transform.position = fell ? clamped : new Vector3(clamped.x, p.y, clamped.z);
            cc.enabled = true;
            verticalSpeed = 0f;
        }
        else if (cc.isGrounded) lastSafePosition = p;
    }
}
