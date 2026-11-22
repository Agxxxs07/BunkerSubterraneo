using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ratas en la despensa: aparecen de 3 a 5 y hay que ahuyentarlas con el spray.
/// Mientras sigan ahí, cada hora de juego se comen una lata y pueden roer una botella de agua;
/// a las 3 horas se van solas con lo que ya se llevaron.
/// </summary>
public class RatsEvent : BunkerEvent
{
    [SerializeField] private GameObject ratPrefab;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private SupplyStation pantry;
    [SerializeField] private SupplyStation water;
    [SerializeField] private Vector2Int ratCount = new Vector2Int(3, 5);
    [SerializeField] private float leaveAfterHours = 3f;
    [SerializeField, Range(0f, 1f)] private float bottleChancePerHour = 0.4f;

    private readonly List<Rat> rats = new List<Rat>();
    private float startHours, nextBite;
    private int cansEaten, bottlesGnawed;

    public override string Title => "Ratas en la despensa";
    public override string Objective => "Ahuyentar ratas con spray (" + rats.Count + ")";

    protected override void OnBegin()
    {
        rats.Clear();
        cansEaten = bottlesGnawed = 0;
        int n = Random.Range(ratCount.x, ratCount.y + 1);
        for (int i = 0; i < n; i++)
        {
            var p = spawnPoints[Random.Range(0, spawnPoints.Length)];
            var go = Instantiate(ratPrefab, p.position + new Vector3(Random.Range(-0.3f, 0.3f), 0f, Random.Range(-0.3f, 0.3f)), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.SetActive(true);
            if (!go.TryGetComponent(out Rat rat)) rat = go.AddComponent<Rat>();
            rat.Init(this, spawnPoints);
            rats.Add(rat);
        }
        startHours = SurvivalClock.Instance.AbsoluteHours;
        nextBite = startHours + 1f;
    }

    private static string Plural(int n, string word) => n + " " + word + (n == 1 ? "" : "s");

    public void OnRatGone(Rat rat)
    {
        rats.Remove(rat);
        if (Active && rats.Count == 0) Resolve(true);
    }

    private void Update()
    {
        var clock = SurvivalClock.Instance;
        if (!Active || clock == null) return;

        if (clock.AbsoluteHours >= nextBite)
        {
            nextBite += 1f;
            int can = pantry != null ? pantry.Lose(1) : 0;
            int bottle = water != null && Random.value < bottleChancePerHour ? water.Lose(1) : 0;
            cansEaten += can; bottlesGnawed += bottle;
            if (can > 0 && bottle > 0) BunkerStateManager.Instance?.Notify("Las ratas se comieron una lata y royeron una botella de agua", 4f);
            else if (can > 0) BunkerStateManager.Instance?.Notify("Las ratas se comieron una lata", 4f);
            else if (bottle > 0) BunkerStateManager.Instance?.Notify("Las ratas royeron una botella de agua", 4f);
        }

        if (clock.AbsoluteHours - startHours < leaveAfterHours) return;
        string loot = cansEaten + bottlesGnawed == 0 ? "no encontraron nada que llevarse"
            : "se llevaron " + (cansEaten > 0 ? Plural(cansEaten, "lata") : "") + (cansEaten > 0 && bottlesGnawed > 0 ? " y " : "") + (bottlesGnawed > 0 ? Plural(bottlesGnawed, "botella") : "");
        BunkerStateManager.Instance?.Notify("Las ratas se fueron: " + loot, 5f);
        foreach (var r in rats.ToArray()) if (r != null) Destroy(r.gameObject);
        rats.Clear();
        Resolve(false);
    }
}
