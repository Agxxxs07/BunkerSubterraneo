using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>El filtro de la rejilla de aire se tapa y entra aire contaminado hasta cambiarlo.</summary>
public class AirFilterEvent : RepairEvent
{
    [SerializeField] private ParticleSystem leak;
    [SerializeField] private AudioSource hiss;
    [SerializeField] private float radiationPerHour = 6f;
    [SerializeField] private float failRadiation = 5f;
    [SerializeField] private float noSpareRadiation = 10f;
    private bool usedSpare;

    public override string Title => "Filtro de aire dañado";
    public override string Objective => "Cambiar el filtro de aire";
    public override string RepairPrompt => "E · Cambiar el filtro de aire";

    protected override bool HasRequirements(Inventory inv, out string missing) { missing = null; return true; }

    protected override PlayerActions.QteStep[] Steps => new[]
    {
        new PlayerActions.QteStep("Quitar la rejilla", PlayerAvatar.ActTrabajar, 1.4f),
        new PlayerActions.QteStep("Sacar el filtro contaminado", PlayerAvatar.ActTrabajar, 1.4f),
        new PlayerActions.QteStep(usedSpare ? "Colocar el filtro nuevo" : "Limpiar y recolocar el filtro viejo", PlayerAvatar.ActTrabajar, 1.4f)
    };

    protected override void OnBegin()
    {
        var s = PlayerStats; if (s != null) s.RadiationSources++;
        if (leak != null) leak.Play();
        if (hiss != null) { if (hiss.clip == null) hiss.clip = ProceduralAudio.Static(); hiss.loop = true; hiss.Play(); }
    }

    private void Update()
    {
        if (!Active) return;
        var s = PlayerStats; if (s != null) s.AddRadiation(radiationPerHour * DeltaHours);
        if (!Repairing) usedSpare = SurvivalDirector.Instance != null && SurvivalDirector.Instance.Actions.GetComponent<Inventory>().Has(ItemId.Filtro);
    }

    protected override void OnQteFail()
    {
        PlayerStats?.AddRadiation(failRadiation);
        BunkerStateManager.Instance?.Notify("¡Entra aire contaminado!");
    }

    protected override void OnRepaired(Inventory inv)
    {
        if (inv.Consume(ItemId.Filtro)) BunkerStateManager.Instance?.Notify("Filtro nuevo instalado");
        else { PlayerStats?.AddRadiation(noSpareRadiation); BunkerStateManager.Instance?.Notify("Sin repuesto: limpiaste el filtro viejo, pero entró algo de radiación", 5f); }
    }

    protected override void OnEnd(bool success)
    {
        var s = PlayerStats; if (s != null) s.RadiationSources = Mathf.Max(0, s.RadiationSources - 1);
        if (leak != null) leak.Stop();
        if (hiss != null) hiss.Stop();
    }
}
