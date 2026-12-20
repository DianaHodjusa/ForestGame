using UnityEngine;

// Ābolu grozs: pieskaroties lapsa to savāc un enerģija pieaug.
public class AppleCollect : MonoBehaviour
{
    GameManager gm;
    float radius;
    float groundOffset;

    public void Init(GameManager manager, float offsetFromGround)
    {
        gm = manager;
        groundOffset = offsetFromGround;
        Bounds b = GameManager.GetBounds(gameObject);
        radius = Mathf.Max(0.4f, Mathf.Max(b.extents.x, b.extents.z));
        transform.position = gm.ClampToWorld(transform.position, Mathf.Max(1f, radius));
    }

    public void Place(Vector3 groundPoint)
    {
        groundPoint = gm != null ? gm.ClampToWorld(groundPoint, Mathf.Max(1f, radius)) : groundPoint;
        transform.position = groundPoint + Vector3.up * groundOffset;
    }

    void Update()
    {
        transform.Rotate(0f, 35f * Time.deltaTime, 0f, Space.World);
        if (gm == null || !gm.IsPlaying) return;

        Vector3 d = gm.Player.position - transform.position;
        float dy = Mathf.Abs(d.y);
        d.y = 0f;
        if (d.magnitude <= radius + gm.PlayerRadius + 0.2f && dy < 2.5f) Collect();
    }

    void Collect()
    {
        float amount = gm.Config.appleEnergy;
        gm.Hunger.Add(amount);
        gm.UI.Toast("+" + amount.ToString("0") + "% Āboli!", UIManager.Good);
        gm.Spawner.RespawnApple(this);
        gameObject.SetActive(false);
    }
}
