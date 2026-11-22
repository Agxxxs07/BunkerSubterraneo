using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Una unión de la tubería revienta: se pierde agua cada hora hasta repararla con llave y teflón.</summary>
public class PipeLeakEvent : RepairEvent
{
    [SerializeField] private ParticleSystem water;
    [SerializeField] private AudioSource spray;
    [SerializeField] private Transform puddle;
    [SerializeField] private SupplyStation waterSupply;
    [SerializeField] private float unitsLostPerHour = 1f;
    private float lossAccum;

    public override string Title => "Tubería rota";
    public override string Objective => "Reparar la tubería (llave + caja)";
    public override string RepairPrompt => "E · Reparar la tubería";

    protected override bool HasRequirements(Inventory inv, out string missing)
    {
        bool wrench = inv.Has(ItemId.LlaveInglesa), box = inv.Has(ItemId.CajaHerramientas);
        missing = !wrench && !box ? "Necesitas la llave inglesa y la caja de herramientas (teflón)"
                : !wrench ? "Necesitas la llave inglesa" : !box ? "Necesitas la caja de herramientas (teflón y cinta)" : null;
        return wrench && box;
    }

    protected override PlayerActions.QteStep[] Steps => new[]
    {
        new PlayerActions.QteStep("Aflojar la tuerca con la llave", PlayerAvatar.ActTrabajar, 1.6f),
        new PlayerActions.QteStep("Envolver la rosca con teflón", PlayerAvatar.ActTrabajar, 1.6f),
        new PlayerActions.QteStep("Apretar la unión", PlayerAvatar.ActTrabajar, 1.6f)
    };

    protected override void OnBegin()
    {
        lossAccum = 0f;
        if (water != null) water.Play();
        if (spray != null) { if (spray.clip == null) spray.clip = ProceduralAudio.Static(); spray.loop = true; spray.Play(); }
        if (puddle != null) { puddle.gameObject.SetActive(true); puddle.localScale = new Vector3(0.2f, 1f, 0.2f); }
    }

    private void Update()
    {
        if (!Active) return;
        lossAccum += unitsLostPerHour * DeltaHours;
        if (lossAccum >= 1f && waterSupply != null)
        {
            lossAccum -= 1f;
            if (waterSupply.Lose(1) > 0) BunkerStateManager.Instance?.Notify("La fuga se llevó una reserva de agua");
        }
        if (puddle != null) puddle.localScale = Vector3.MoveTowards(puddle.localScale, new Vector3(1.4f, 1f, 1.4f), 0.05f * Time.deltaTime);
    }

    protected override void OnQteFail() { BunkerStateManager.Instance?.Notify("¡La unión se suelta y salpica agua!"); }

    protected override void OnEnd(bool success)
    {
        if (water != null) water.Stop();
        if (spray != null) spray.Stop();
        if (puddle != null) puddle.gameObject.SetActive(false);
    }
}
