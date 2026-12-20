using System.Collections;
using UnityEngine;

// Koks ar durvīm: durvis var atvērt ar E tikai tad, ja enerģija ir 100 %. Atvērtas durvis = uzvara.
public class DoorSystem : MonoBehaviour
{
    GameManager gm;
    Bounds bounds;
    float radius;
    Light glow;
    bool opening;

    public void Init(GameManager manager)
    {
        gm = manager;
        bounds = GameManager.GetBounds(gameObject);
        radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 2.5f;

        GameObject light = new GameObject("DoorGlow");
        light.transform.position = bounds.center + Vector3.up * 0.5f;
        glow = light.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.82f, 0.4f);
        glow.range = 9f;
        glow.intensity = 0f;
    }

    void Update()
    {
        if (gm == null) return;
        bool full = gm.Hunger.IsFull;
        float targetIntensity = full || opening ? 3f + Mathf.Sin(Time.time * 3f) : 0f;
        glow.intensity = Mathf.MoveTowards(glow.intensity, targetIntensity, Time.deltaTime * 6f);

        if (opening || !gm.IsPlaying) return;
        if (GameManager.FlatDistance(gm.Player.position, bounds.center) > radius) return;

        if (full)
        {
            gm.UI.SetHint("Atvērt durvis [E]");
            if (Input.GetKeyDown(KeyCode.E)) StartCoroutine(Open());
        }
        else
        {
            gm.UI.SetHint("Nepieciešami 100% enerģijas (tev ir " + gm.UI.EnergyPercent + "%)");
        }
    }

    IEnumerator Open()
    {
        opening = true;
        gm.Win("Lapsa atvēra durvis un izkļuva no meža!");
        Vector3 hinge = FindHinge();
        float turned = 0f;
        while (turned < 100f)
        {
            float step = Mathf.Min(100f - turned, 70f * Time.deltaTime);
            transform.RotateAround(hinge, Vector3.up, -step);
            turned += step;
            yield return null;
        }
    }

    // Eņģes punkts: durvju platākās horizontālās malas gals
    Vector3 FindHinge()
    {
        MeshFilter mf = GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return bounds.center;
        Bounds lb = mf.sharedMesh.bounds;
        Transform t = mf.transform;
        Vector3[] axes =
        {
            t.TransformVector(new Vector3(lb.size.x, 0f, 0f)),
            t.TransformVector(new Vector3(0f, lb.size.y, 0f)),
            t.TransformVector(new Vector3(0f, 0f, lb.size.z))
        };
        int vertical = 0;
        for (int i = 1; i < 3; i++)
            if (Mathf.Abs(axes[i].y) > Mathf.Abs(axes[vertical].y)) vertical = i;
        int width = -1;
        float best = -1f;
        for (int i = 0; i < 3; i++)
        {
            if (i == vertical) continue;
            Vector3 h = axes[i];
            h.y = 0f;
            if (h.magnitude > best) { best = h.magnitude; width = i; }
        }
        Vector3 c = t.TransformPoint(lb.center);
        Vector3 w = axes[width];
        w.y = 0f;
        return c - w * 0.5f;
    }
}
