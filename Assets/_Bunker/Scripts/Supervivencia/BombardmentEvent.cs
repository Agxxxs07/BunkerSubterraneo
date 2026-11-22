using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bombardeo cercano (solo días 2 a 5): sacudidas fuertes y puede dañar el filtro de aire.</summary>
public class BombardmentEvent : BunkerEvent
{
    [SerializeField] private ImpactShaker shaker;
    [SerializeField] private AirFilterEvent filterEvent;
    [SerializeField, Range(0f, 1f)] private float filterDamageChance = 0.5f;
    [SerializeField] private int impacts = 5;

    public override string Title => "Bombardeo cercano";

    protected override void OnBegin() { StartCoroutine(Shake()); }

    private IEnumerator Shake()
    {
        for (int i = 0; i < impacts; i++)
        {
            if (shaker != null) shaker.Impact(Random.Range(0.6f, 1f));
            yield return new WaitForSeconds(Random.Range(2f, 4f));
        }
        Resolve(true);
        if (filterEvent != null && !filterEvent.Active && filterEvent.CanOccur(SurvivalClock.Instance.Day, SurvivalClock.Instance.TotalDays) && Random.value < filterDamageChance)
        {
            yield return new WaitForSeconds(2f);
            filterEvent.Trigger();
        }
    }
}
