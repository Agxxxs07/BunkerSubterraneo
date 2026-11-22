using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Punto del escenario donde se atiende una emergencia (rejilla, generador, tubería).</summary>
public class EventInteractable : Interactable
{
    [SerializeField] private RepairEvent owner;
    [SerializeField] private string idleText = "Funciona con normalidad";
    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => owner != null && !owner.Repairing;
    public override string Prompt => owner != null && owner.Active ? owner.RepairPrompt : idleText;
    public override void Interact(PlayerInteractor player) { if (owner != null && owner.Active) owner.StartRepair(player); }
    public void SetOwner(RepairEvent e) { owner = e; }
}
