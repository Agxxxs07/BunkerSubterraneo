using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Programa las emergencias del Acto 2: desde el día 2, una por día (dos en los últimos días),
/// a una hora al azar que no choque con las transmisiones de la radio.
/// Cada evento define su propio límite de apariciones y los días en que puede ocurrir.
/// </summary>
public class BunkerEventDirector : MonoBehaviour
{
    public static BunkerEventDirector Instance { get; private set; }
    public static bool AnyActive => Instance != null && Instance.ActiveCount > 0;

    [SerializeField] private BunkerEvent[] events;
    [SerializeField] private float earliestHour = 8f, latestHour = 21f;
    [SerializeField, Range(0f, 1f)] private float doubleEventChanceLateDays = 0.5f;

    private readonly List<float> schedule = new List<float>();
    private BunkerEvent lastEvent;
    private int forcedIndex;

    public int ActiveCount { get; private set; }

    public string ActiveObjectives()
    {
        var parts = new List<string>();
        foreach (var e in events) if (e != null && e.Active) parts.Add(e.Objective);
        return string.Join("  ·  ", parts);
    }

    private void Awake() { Instance = this; }

    private void OnEnable() { if (SurvivalClock.Instance != null) SurvivalClock.Instance.NewDay += PlanDay; }
    private void Start() { if (SurvivalClock.Instance != null) { SurvivalClock.Instance.NewDay -= PlanDay; SurvivalClock.Instance.NewDay += PlanDay; } }
    private void OnDisable() { if (SurvivalClock.Instance != null) SurvivalClock.Instance.NewDay -= PlanDay; }

    private void PlanDay(int day)
    {
        var clock = SurvivalClock.Instance;
        schedule.Clear();
        if (day < 2 || day >= clock.TotalDays) return;

        int count = 1;
        if (!clock.DemoMode && day >= clock.TotalDays - 4 && Random.value < doubleEventChanceLateDays) count = 2;
        if (clock.DemoMode) count = 3;

        float radio = RadioStation.Instance != null ? RadioStation.Instance.NextBroadcast : -1f;
        float baseHours = (day - 1) * 24f;
        for (int i = 0; i < count; i++)
        {
            float span = (latestHour - earliestHour) / count;
            float h = earliestHour + span * i + Random.Range(0f, span - 1f);
            float abs = baseHours + h;
            if (radio >= 0f && Mathf.Abs(abs - radio) < 2.5f) abs = Mathf.Min(baseHours + latestHour, radio + 3f);
            schedule.Add(abs);
        }
    }

    private void Update()
    {
        var clock = SurvivalClock.Instance;
        if (clock == null || !clock.Running) return;
        ActiveCount = 0;
        foreach (var e in events) if (e != null && e.Active) ActiveCount++;

        for (int i = schedule.Count - 1; i >= 0; i--)
        {
            if (clock.AbsoluteHours < schedule[i]) continue;
            schedule.RemoveAt(i);
            var e = Pick(clock.Day, clock.TotalDays);
            if (e != null) Launch(e);
        }
    }

    private BunkerEvent Pick(int day, int totalDays)
    {
        var options = new List<BunkerEvent>();
        float total = 0f;
        foreach (var e in events)
        {
            if (e == null || e.Active || !e.CanOccur(day, totalDays)) continue;
            if (e.MustOccurNow(day, totalDays)) return e;
            if (e == lastEvent && events.Length > 1) continue;
            options.Add(e); total += e.Weight(day);
        }
        float r = Random.value * total;
        foreach (var e in options) { r -= e.Weight(day); if (r <= 0f) return e; }
        return options.Count > 0 ? options[options.Count - 1] : null;
    }

    private void Launch(BunkerEvent e)
    {
        lastEvent = e;
        e.Trigger();
        SurvivalDirector.Instance?.Bed?.Wake("Te despierta una emergencia: " + e.Title.ToLower());
    }

    /// <summary>Modo demo (F7): lanza los eventos en orden, uno por pulsación.</summary>
    public void ForceNextEvent()
    {
        for (int i = 0; i < events.Length; i++)
        {
            var e = events[(forcedIndex + i) % events.Length];
            if (e == null || e.Active) continue;
            forcedIndex = (forcedIndex + i + 1) % events.Length;
            Launch(e);
            return;
        }
    }
}
