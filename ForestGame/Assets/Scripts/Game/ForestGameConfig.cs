using UnityEngine;

// Spēles iestatījumi vienuviet. Vērtības var mainīt Inspector logā:
// Assets/Resources/ForestGameConfig.asset
[CreateAssetMenu(fileName = "ForestGameConfig", menuName = "Forest Game/Config")]
public class ForestGameConfig : ScriptableObject
{
    [Header("Animācijas")]
    [Tooltip("Zaķu prefabam nav kontroliera, tāpēc animācijas ņem no šī")]
    public RuntimeAnimatorController rabbitAnimations;

    [Header("Enerģija (izsalkums)")]
    public float startEnergy = 20f;
    [Tooltip("Cik % enerģijas zūd sekundē")]
    public float decayPerSecond = 0.25f;
    [Tooltip("Papildu patēriņš sekundē, skrienot (Shift)")]
    public float runDecayPerSecond = 0.35f;
    public float appleEnergy = 15f;
    public float rabbitEnergy = 20f;
    public float hedgehogPenalty = 10f;
    public float wolfDamage = 50f;
    public float bearDamage = 100f;
    [Tooltip("Enerģija, ko maksā sitiens vilkam vai lācim")]
    public float fightCost = 2f;
    public float appleRespawnSeconds = 20f;

    [Header("Lapsa")]
    public float foxWalkSpeed = 3.2f;
    public float foxRunSpeed = 6.5f;
    public float mouseSensitivity = 3f;

    [Header("Modeļu pagrieziens (ja modelis iet sāniski vai atmuguriski)")]
    public float foxModelYawOffset = 0f;
    public float rabbitModelYawOffset = 0f;
    public float hedgehogModelYawOffset = 0f;
    public float wolfModelYawOffset = 0f;
    public float bearModelYawOffset = 0f;

    public float YawOffset(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Rabbit: return rabbitModelYawOffset;
            case EnemyKind.Hedgehog: return hedgehogModelYawOffset;
            case EnemyKind.Wolf: return wolfModelYawOffset;
            default: return bearModelYawOffset;
        }
    }
}
