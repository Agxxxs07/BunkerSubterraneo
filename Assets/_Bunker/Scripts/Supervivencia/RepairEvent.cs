using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Emergencia que se arregla con una escena guionizada y teclas rápidas.</summary>
public abstract class RepairEvent : BunkerEvent
{
    [SerializeField] protected Transform standPoint;
    [SerializeField] protected Transform focusPoint;
    [SerializeField] protected float qteWindow = 2.2f;

    public bool Repairing { get; private set; }
    public abstract string RepairPrompt { get; }

    protected abstract bool HasRequirements(Inventory inv, out string missing);
    protected abstract PlayerActions.QteStep[] Steps { get; }
    protected virtual bool Kneels => true;
    protected virtual void OnQteFail() { }
    protected virtual void OnRepaired(Inventory inv) { }

    public void StartRepair(PlayerInteractor player)
    {
        if (Repairing || !Active) return;
        if (!HasRequirements(player.Inventory, out string missing)) { BunkerStateManager.Instance?.Notify(missing, 4f); return; }
        StartCoroutine(RepairRoutine(player));
    }

    private IEnumerator RepairRoutine(PlayerInteractor player)
    {
        Repairing = true;
        var actions = player.GetComponent<PlayerActions>();
        Vector3 focus = focusPoint != null ? focusPoint.position : transform.position;
        yield return actions.BeginScene(focus, standPoint);
        if (Kneels)
        {
            actions.Avatar?.PlayAction(PlayerAvatar.ActArrodillarse);
            yield return new WaitForSeconds(1.4f);
            actions.Avatar?.PlayAction(PlayerAvatar.ActTrabajar);
        }
        yield return actions.RunQte(Steps, qteWindow, OnQteFail);
        OnRepaired(player.Inventory);
        if (Kneels)
        {
            actions.Avatar?.PlayAction(PlayerAvatar.ActLevantarse);
            yield return new WaitForSeconds(1.6f);
        }
        actions.EndScene();
        Repairing = false;
        Resolve(true);
    }
}
