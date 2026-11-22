using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>El generador se apaga: solo quedan las luces de emergencia hasta arrancarlo.</summary>
public class PowerOutageEvent : RepairEvent
{
    [SerializeField] private AudioSource generatorHum;
    [SerializeField] private Light backupLamp;
    [SerializeField] private float extraEnergyPerHour = 2f;
    private readonly List<Light> switchedOff = new List<Light>();

    public override string Title => "Corte de luz";
    public override string Objective => "Arrancar el generador (linterna: F)";
    public override string RepairPrompt => "E · Arrancar el generador";
    protected override bool Kneels => false;
    protected override bool HasRequirements(Inventory inv, out string missing) { missing = null; return true; }

    protected override PlayerActions.QteStep[] Steps => new[]
    {
        new PlayerActions.QteStep("Cebar el combustible", PlayerAvatar.ActPalanca, 1.6f),
        new PlayerActions.QteStep("Tirar de la palanca de arranque", PlayerAvatar.ActPalanca, 1.6f),
        new PlayerActions.QteStep("Arrancar el motor", PlayerAvatar.ActPalanca, 1.6f)
    };

    private void Start() { StartHum(); }

    private void StartHum()
    {
        if (generatorHum == null) return;
        if (generatorHum.clip == null) generatorHum.clip = ProceduralAudio.Rumble();
        generatorHum.loop = true;
        generatorHum.Play();
    }

    protected override void OnBegin()
    {
        switchedOff.Clear();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (!l.enabled || l.type == LightType.Directional) continue;
            if (l.GetComponent<EmergencyLightTag>() != null || l.GetComponentInParent<Camera>() != null || l.GetComponentInParent<RadioStation>() != null) continue;
            l.enabled = false; switchedOff.Add(l);
        }
        foreach (var e in FindObjectsByType<EmergencyLight>(FindObjectsSortMode.None)) e.SetMode(new Color(1f, 0.05f, 0.02f), 1.2f, true);
        if (generatorHum != null) generatorHum.Stop();
        if (backupLamp != null) backupLamp.enabled = true;
    }

    private void Update()
    {
        if (!Active) return;
        var s = PlayerStats;
        if (s != null && !s.Asleep) s.AddEnergy(-extraEnergyPerHour * DeltaHours);
    }

    protected override void OnQteFail() { BunkerStateManager.Instance?.Notify("El motor tose y se apaga..."); }

    protected override void OnEnd(bool success)
    {
        foreach (var l in switchedOff) if (l != null) l.enabled = true;
        switchedOff.Clear();
        BunkerStateManager.Instance?.RefreshLights();
        StartHum();
        if (backupLamp != null) backupLamp.enabled = false;
    }
}
