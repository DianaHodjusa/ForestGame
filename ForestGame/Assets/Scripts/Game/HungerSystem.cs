using System;
using UnityEngine;

// Enerģijas (izsalkuma) līmenis 0–100 %. Samazinās laika gaitā, skrienot un cīņās;
// atjaunojas, ēdot ābolus un zaķus.
public class HungerSystem : MonoBehaviour
{
    public const float Max = 100f;

    public float Energy { get; private set; }
    public bool IsFull { get { return Energy >= Max - 0.001f; } }
    public string LastDamageSource { get; private set; }

    public event Action Depleted;
    public event Action<float> Modified; // vienreizējas izmaiņas (ābols, kodiens...)

    ForestGameConfig config;
    bool depleted;

    public void Init(ForestGameConfig cfg)
    {
        config = cfg;
        Energy = Mathf.Clamp(cfg.startEnergy, 1f, Max);
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.IsPlaying || IsFull || depleted) return;

        // Paēdusi lapsa (100 %) nekļūst izsalkusi, kamēr nav cīnījusies
        float rate = config.decayPerSecond;
        if (gm.PlayerMovement != null && gm.PlayerMovement.IsRunning) rate += config.runDecayPerSecond;
        float delta = rate * Time.deltaTime;
        if (Energy - delta <= 0f) LastDamageSource = null;
        Change(-delta);
    }

    public void Add(float amount, string damageSource = null)
    {
        if (depleted) return;
        if (amount < 0f && !string.IsNullOrEmpty(damageSource)) LastDamageSource = damageSource;
        Change(amount);
        if (Modified != null) Modified(amount);
    }

    void Change(float delta)
    {
        if (depleted) return;
        Energy = Mathf.Clamp(Energy + delta, 0f, Max);
        if (Energy <= 0f)
        {
            depleted = true;
            if (Depleted != null) Depleted();
        }
    }
}
