using UnityEngine;

// Trešās personas kamera, kas seko lapsai; virzienu maina ar peli.
public class ThirdPersonCamera : MonoBehaviour
{
    GameManager gm;
    Transform target;
    float distance, height, yaw, pitch = 18f;
    readonly RaycastHit[] hits = new RaycastHit[16];

    public void Init(GameManager manager, Transform followTarget, float targetSize, Vector3 targetForward)
    {
        gm = manager;
        target = followTarget;
        distance = Mathf.Clamp(targetSize * 4f, 3f, 7f);
        height = Mathf.Clamp(targetSize * 0.8f, 0.6f, 2f);
        yaw = Quaternion.LookRotation(targetForward).eulerAngles.y;
        transform.SetParent(null, true);
        LateUpdate();
    }

    void LateUpdate()
    {
        if (target == null || gm == null) return;

        bool control = gm.IsPlaying && Time.timeScale > 0f;
        if (control)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            float s = gm.Config.mouseSensitivity;
            yaw += Input.GetAxis("Mouse X") * s;
            pitch -= Input.GetAxis("Mouse Y") * s;
            pitch = Mathf.Clamp(pitch, -5f, 60f);
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        Vector3 focus = target.position + Vector3.up * height;
        Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 dir = rot * Vector3.back;
        float dist = distance;

        int n = Physics.SphereCastNonAlloc(focus, 0.2f, dir, hits, distance, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (hits[i].collider.transform.IsChildOf(target)) continue;
            if (hits[i].distance <= 0f) continue;
            dist = Mathf.Min(dist, Mathf.Max(0.6f, hits[i].distance - 0.1f));
        }

        transform.position = focus + dir * dist;
        transform.rotation = Quaternion.LookRotation(focus - transform.position);
    }
}
