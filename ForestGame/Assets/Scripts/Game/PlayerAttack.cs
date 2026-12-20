using System.Collections;
using UnityEngine;

// Uzbrukums ar kreiso peles pogu tuvākajam dzīvniekam lapsas priekšā.
public class PlayerAttack : MonoBehaviour
{
    public float cooldown = 0.7f;
    public float angle = 80f;

    GameManager gm;
    PlayerMovement movement;
    float nextAttack;

    public void Init(GameManager manager)
    {
        gm = manager;
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (gm == null || !gm.IsPlaying || Time.timeScale <= 0f) return;
        if (Input.GetMouseButtonDown(0) && Time.time >= nextAttack)
        {
            nextAttack = Time.time + cooldown;
            StartCoroutine(Attack());
        }
    }

    IEnumerator Attack()
    {
        movement.LockForAttack(0.55f);
        if (movement.Anim != null) movement.Anim.Play(PlayerMovement.AttackAnim, false, true, 1.3f);
        yield return new WaitForSeconds(0.2f);
        if (!gm.IsPlaying) yield break;

        EnemyAI target = FindTarget();
        if (target != null) target.OnPlayerHit();
    }

    EnemyAI FindTarget()
    {
        float reach = Mathf.Max(1.2f, movement.Size * 0.7f) + 0.6f;
        Vector3 forward = movement.Forward;
        forward.y = 0f;
        forward.Normalize();

        EnemyAI best = null;
        float bestDist = float.MaxValue;
        foreach (EnemyAI e in gm.Spawner.Enemies)
        {
            if (e == null || e.IsDead) continue;
            Vector3 to = e.transform.position - transform.position;
            to.y = 0f;
            float dist = to.magnitude - e.Radius;
            if (dist > reach) continue;
            if (to.sqrMagnitude > 0.01f && Vector3.Angle(forward, to) > angle && dist > 0.3f) continue;
            if (dist < bestDist) { bestDist = dist; best = e; }
        }
        return best;
    }
}
