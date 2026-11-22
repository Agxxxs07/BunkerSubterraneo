using System.Collections;
using UnityEngine;

public enum SupplyType { Comida, Agua }

/// <summary>
/// Despensa (latas) o reserva de agua con una cantidad limitada para toda la partida.
/// Las ratas y las fugas de la tubería pueden quitar unidades.
/// </summary>
public class SupplyStation : Interactable
{
    [SerializeField] private SupplyType type = SupplyType.Comida;
    [SerializeField] private int units = 18;
    [SerializeField] private float amountPerUnit = 35f;
    [SerializeField] private float actionTime = 2.2f;
    [SerializeField] private GameObject[] unitVisuals;

    private bool busy;

    public SupplyType Type => type;
    public int Units => units;
    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => !busy;

    public override string Prompt
    {
        get
        {
            if (units <= 0) return type == SupplyType.Comida ? "La despensa está vacía" : "No queda agua";
            return (type == SupplyType.Comida ? "E · Comer una lata" : "E · Beber agua") + "  (quedan " + units + ")";
        }
    }

    public override void Interact(PlayerInteractor player)
    {
        if (busy || units <= 0) return;
        var stats = player.GetComponent<SurvivalStats>();
        if (stats != null && ((type == SupplyType.Comida && stats.Hunger > 90f) || (type == SupplyType.Agua && stats.Thirst > 90f)))
        {
            BunkerStateManager.Instance?.Notify(type == SupplyType.Comida ? "No tienes hambre ahora" : "No tienes sed ahora");
            return;
        }
        StartCoroutine(Consume(player, stats));
    }

    private IEnumerator Consume(PlayerInteractor player, SurvivalStats stats)
    {
        busy = true;
        var actions = player.GetComponent<PlayerActions>();
        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.InputEnabled = false;
        if (actions != null)
        {
            yield return actions.FaceTowards(transform.position);
            actions.Avatar?.PlayAction(PlayerAvatar.ActBeber);
        }
        yield return new WaitForSeconds(actionTime);
        units--;
        if (stats != null)
        {
            if (type == SupplyType.Comida) stats.Eat(amountPerUnit); else stats.Drink(amountPerUnit);
        }
        RefreshVisuals();
        if (fpc != null) fpc.InputEnabled = true;
        busy = false;
    }

    /// <summary>Quita unidades por un evento (ratas, fuga). Devuelve cuántas se perdieron.</summary>
    public int Lose(int amount)
    {
        int lost = Mathf.Min(amount, units);
        units -= lost;
        RefreshVisuals();
        return lost;
    }

    private void Start() { RefreshVisuals(); }

    private void RefreshVisuals()
    {
        if (unitVisuals == null || unitVisuals.Length == 0) return;
        int shown = Mathf.CeilToInt(unitVisuals.Length * Mathf.Clamp01(units / (float)Mathf.Max(1, initialUnits)));
        for (int i = 0; i < unitVisuals.Length; i++) if (unitVisuals[i] != null) unitVisuals[i].SetActive(i < shown);
    }

    private int initialUnits;
    private void Awake() { initialUnits = units; }
}
