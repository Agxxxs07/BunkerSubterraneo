using UnityEngine;

public enum SupplyType { Comida, Agua }

/// <summary>
/// Despensa (latas) o reserva de agua con una cantidad limitada para toda la partida.
/// E toma una unidad y la guarda en el inventario; se consume con Q. Las ratas y la fuga
/// de la tubería solo pueden quitar lo que sigue guardado aquí.
/// </summary>
public class SupplyStation : Interactable
{
    [SerializeField] private SupplyType type = SupplyType.Comida;
    [SerializeField] private int units = 18;
    [SerializeField] private PickupItem unitPrefab;
    [SerializeField] private GameObject[] unitVisuals;

    private int initialUnits;

    public SupplyType Type => type;
    public int Units => units;
    public override InteractAnim Anim => InteractAnim.Recoger;
    public override bool CanInteract => units > 0;

    public override string Prompt
    {
        get
        {
            if (units <= 0) return type == SupplyType.Comida ? "La despensa está vacía" : "No queda agua";
            return (type == SupplyType.Comida ? "E · Tomar una lata" : "E · Tomar una botella de agua") + "  (quedan " + units + ")";
        }
    }

    private void Awake() { initialUnits = units; }
    private void Start() { RefreshVisuals(); }

    public override void Interact(PlayerInteractor player)
    {
        if (units <= 0 || unitPrefab == null || player.Inventory == null) return;
        var item = Instantiate(unitPrefab, transform.position, transform.rotation);
        item.gameObject.SetActive(false);
        if (!player.Inventory.Add(item)) { Destroy(item.gameObject); return; }
        units--;
        RefreshVisuals();
    }

    /// <summary>Quita unidades por un evento (ratas, fuga). Devuelve cuántas se perdieron.</summary>
    public int Lose(int amount)
    {
        int lost = Mathf.Min(amount, units);
        units -= lost;
        RefreshVisuals();
        return lost;
    }

    private void RefreshVisuals()
    {
        if (unitVisuals == null || unitVisuals.Length == 0) return;
        int shown = Mathf.CeilToInt(unitVisuals.Length * Mathf.Clamp01(units / (float)Mathf.Max(1, initialUnits)));
        for (int i = 0; i < unitVisuals.Length; i++) if (unitVisuals[i] != null) unitVisuals[i].SetActive(i < shown);
    }
}
