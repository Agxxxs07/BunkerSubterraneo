using System;
using UnityEngine;

/// <summary>
/// Reloj del Acto 2: días de duración fija en segundos reales y 24 horas de juego por día.
/// El total de días es aleatorio (10 a 15) y el jugador no lo conoce.
/// Mientras el jugador duerme el tiempo corre más rápido.
/// </summary>
public class SurvivalClock : MonoBehaviour
{
    public static SurvivalClock Instance { get; private set; }

    [Header("Partida normal")]
    [SerializeField] private float dayLengthSeconds = 480f;
    [SerializeField] private int minDays = 10;
    [SerializeField] private int maxDays = 15;

    [Header("Modo demo (presentación)")]
    [SerializeField] private float demoDayLengthSeconds = 180f;
    [SerializeField] private int demoDays = 3;

    [Header("Inicio")]
    [SerializeField] private float startHour = 16f;
    [SerializeField] private float sleepSpeed = 40f;

    public bool Running { get; private set; }
    public bool DemoMode { get; private set; }
    public int Day { get; private set; } = 1;
    public float Hour { get; private set; }
    public int TotalDays { get; private set; }
    public bool FastForward { get; set; }
    public float AbsoluteHours => (Day - 1) * 24f + Hour;
    public float HoursPerSecond => 24f / (DemoMode ? demoDayLengthSeconds : dayLengthSeconds);

    /// <summary>Horas de juego que pasaron en este cuadro (ya incluye el avance rápido al dormir).</summary>
    public float DeltaHours { get; private set; }

    public event Action<int> NewDay;
    public event Action<int> HourChanged;

    private void Awake() { Instance = this; }

    public void SetDemoMode(bool demo) { if (!Running) DemoMode = demo; }

    public void Begin()
    {
        TotalDays = DemoMode ? demoDays : UnityEngine.Random.Range(minDays, maxDays + 1);
        Day = 1;
        Hour = startHour;
        Running = true;
        NewDay?.Invoke(Day);
    }

    public void Stop() { Running = false; FastForward = false; }

    public void AdvanceHours(float hours)
    {
        if (!Running || hours <= 0f) return;
        Step(hours);
    }

    private void Update()
    {
        DeltaHours = 0f;
        if (!Running) return;
        float dh = Time.deltaTime * HoursPerSecond * (FastForward ? sleepSpeed : 1f);
        Step(dh);
    }

    private void Step(float dh)
    {
        DeltaHours += dh;
        int prevHour = Mathf.FloorToInt(Hour);
        Hour += dh;
        while (Hour >= 24f)
        {
            Hour -= 24f;
            Day++;
            NewDay?.Invoke(Day);
        }
        int h = Mathf.FloorToInt(Hour);
        if (h != prevHour) HourChanged?.Invoke(h);
    }

    public string Label => "DÍA " + Day + " · " + Mathf.FloorToInt(Hour).ToString("00") + ":" + Mathf.FloorToInt((Hour % 1f) * 60f).ToString("00");
}
