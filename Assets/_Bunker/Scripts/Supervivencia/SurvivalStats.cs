using UnityEngine;

/// <summary>
/// Salud, hambre, sed, energía y radiación del jugador (0 a 100).
/// Las tasas están en puntos por hora de juego; correr gasta energía por segundo real.
/// </summary>
public class SurvivalStats : MonoBehaviour
{
    [Header("Consumo por hora de juego")]
    [SerializeField] private float hungerPerHour = 2.1f;
    [SerializeField] private float thirstPerHour = 2.8f;
    [SerializeField] private float energyPerHourAwake = 5f;
    [SerializeField] private float energyPerHourAsleep = 14f;
    [SerializeField] private float sprintEnergyPerSecond = 1.6f;
    [SerializeField] private float restEnergyPerHour = 3f;

    [Header("Daño y recuperación de salud por hora")]
    [SerializeField] private float starvingDamage = 3f;
    [SerializeField] private float dehydratedDamage = 5f;
    [SerializeField] private float radiationSafeLevel = 25f;
    [SerializeField] private float radiationDamageFactor = 0.12f;
    [SerializeField] private float radiationDecayPerHour = 1.5f;
    [SerializeField] private float naturalHealPerHour = 0.5f;

    [Header("Cansancio")]
    [SerializeField] private float noSprintBelow = 15f;
    [SerializeField] private float tiredSpeedMultiplier = 0.8f;

    public float Health { get; private set; } = 100f;
    public float Hunger { get; private set; } = 85f;
    public float Thirst { get; private set; } = 85f;
    public float Energy { get; private set; } = 70f;
    public float Radiation { get; private set; }
    public bool Active { get; set; }
    public bool Asleep { get; set; }
    /// <summary>Sentado en la silla: la energía sube despacio en vez de bajar.</summary>
    public bool Resting { get; set; }
    public bool Dead => Health <= 0f;
    public int RadiationSources { get; set; }

    private FirstPersonController controller;

    private void Awake() { controller = GetComponent<FirstPersonController>(); }

    private void Update()
    {
        var clock = SurvivalClock.Instance;
        if (!Active || Dead || clock == null || !clock.Running) return;
        float dh = clock.DeltaHours;
        float needFactor = Asleep ? 0.5f : 1f;

        Hunger = Mathf.Clamp(Hunger - hungerPerHour * needFactor * dh, 0f, 100f);
        Thirst = Mathf.Clamp(Thirst - thirstPerHour * needFactor * dh, 0f, 100f);
        Energy += (Asleep ? energyPerHourAsleep : Resting ? restEnergyPerHour : -energyPerHourAwake) * dh;
        if (controller != null && controller.IsSprinting) Energy -= sprintEnergyPerSecond * Time.deltaTime;
        Energy = Mathf.Clamp(Energy, 0f, 100f);

        if (RadiationSources == 0) Radiation = Mathf.Max(0f, Radiation - radiationDecayPerHour * dh);

        float damage = 0f;
        if (Hunger <= 0f) damage += starvingDamage;
        if (Thirst <= 0f) damage += dehydratedDamage;
        if (Radiation > radiationSafeLevel) damage += (Radiation - radiationSafeLevel) * radiationDamageFactor;
        if (damage > 0f) Health -= damage * dh;
        else if (Hunger > 50f && Thirst > 50f) Health += naturalHealPerHour * dh;
        Health = Mathf.Clamp(Health, 0f, 100f);

        if (controller != null)
        {
            controller.SprintAllowed = Energy > noSprintBelow;
            controller.SpeedMultiplier = Energy > noSprintBelow ? 1f : tiredSpeedMultiplier;
        }
    }

    public void Eat(float amount) { Hunger = Mathf.Min(100f, Hunger + amount); }
    public void Drink(float amount) { Thirst = Mathf.Min(100f, Thirst + amount); }
    public void Heal(float amount) { Health = Mathf.Min(100f, Health + amount); }
    public void AddRadiation(float amount) { Radiation = Mathf.Clamp(Radiation + amount, 0f, 100f); }
    public void AddEnergy(float amount) { Energy = Mathf.Clamp(Energy + amount, 0f, 100f); }
    public void Damage(float amount) { Health = Mathf.Max(0f, Health - amount); }
}
