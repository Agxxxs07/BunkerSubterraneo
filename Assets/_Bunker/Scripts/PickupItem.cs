using UnityEngine;

public enum ItemKind { Linterna, Herramienta, Suministro }
public enum ItemId { Ninguno, Linterna, LlaveInglesa, CajaHerramientas, Spray, Filtro, Botiquin, Lata, Agua }

/// <summary>Objeto que se recoge con E y pasa al inventario del jugador.</summary>
public class PickupItem : Interactable
{
    [SerializeField] private string itemName = "Objeto";
    [SerializeField] private ItemKind kind = ItemKind.Herramienta;
    [SerializeField] private ItemId id = ItemId.Ninguno;
    [SerializeField] private float heldScale = 1f;
    private bool available = true;

    public string ItemName => itemName;
    public ItemKind Kind => kind;
    public ItemId Id => id;
    public float HeldScale => heldScale;
    public override string Prompt => "E · Recoger " + itemName.ToLower();
    public override bool CanInteract => available;
    public override InteractAnim Anim => InteractAnim.Recoger;

    public void SetAvailable(bool value)
    {
        available = value;
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = value;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (player.Inventory == null || !player.Inventory.Add(this)) return;
        SetAvailable(false);
        gameObject.SetActive(false);
    }
}
