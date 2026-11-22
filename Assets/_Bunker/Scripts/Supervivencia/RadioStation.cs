using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Radio de la Cámara B: hilo principal del Acto 2.
/// Hito 1: escuchar la señal de emergencia (da la frecuencia). Hito 2: responder sintonizando el dial.
/// Hito 3: escuchar la confirmación del rescate el penúltimo día. Cada transmisión dura 2 horas de juego.
/// </summary>
public class RadioStation : Interactable
{
    public static RadioStation Instance { get; private set; }

    [SerializeField] private AudioSource staticSource;
    [SerializeField] private Light signalLight;
    [SerializeField] private Transform standPoint;
    [SerializeField] private float windowHours = 2f;
    [SerializeField] private float rescueHour = 10f;
    [SerializeField] private float dialMin = 88f, dialMax = 108f;
    [SerializeField] private float dialSpeed = 4f;
    [SerializeField] private float dialTolerance = 0.15f;

    public int Milestone { get; private set; }
    public bool Broadcasting { get; private set; }
    public float NextBroadcast => nextBroadcast;

    private float frequency;
    private float nextBroadcast = -1f;
    private float windowEnd;
    private bool busy;
    private bool endingStarted;

    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => !busy && SurvivalClock.Instance != null && SurvivalClock.Instance.Running;

    public override string Prompt
    {
        get
        {
            if (Broadcasting) return "E · Escuchar la transmisión";
            if (Milestone == 1) return "E · Sintonizar " + frequency.ToString("0.0") + " MHz y responder";
            return "Radio · solo estática";
        }
    }

    private void Awake()
    {
        Instance = this;
        frequency = Mathf.Round(Random.Range(dialMin + 2f, dialMax - 2f) * 10f) / 10f;
    }

    private void Start()
    {
        if (staticSource != null)
        {
            if (staticSource.clip == null) staticSource.clip = ProceduralAudio.Static();
            staticSource.loop = true; staticSource.volume = 0.04f; staticSource.spatialBlend = 1f; staticSource.Play();
        }
    }

    private SurvivalClock Clock => SurvivalClock.Instance;

    private void ScheduleFirst()
    {
        int lastDay = Mathf.Max(2, Clock.TotalDays - 2);
        int day = Clock.DemoMode ? 2 : Mathf.Clamp(Random.Range(2, 5), 2, lastDay);
        nextBroadcast = (day - 1) * 24f + Random.Range(8, 20);
    }

    private void ScheduleConfirmation()
    {
        float earliest = Clock.AbsoluteHours + 3f;
        float planned = (Clock.TotalDays - 2) * 24f + Random.Range(8, 19);
        nextBroadcast = Mathf.Max(earliest, planned);
    }

    public void ForceBroadcast()
    {
        if (!Broadcasting && Milestone != 1) nextBroadcast = Clock.AbsoluteHours;
    }

    private void Update()
    {
        var clock = Clock;
        if (clock == null || !clock.Running) return;
        if (nextBroadcast < 0f && Milestone == 0) ScheduleFirst();

        float now = clock.AbsoluteHours;
        if (!Broadcasting && nextBroadcast >= 0f && now >= nextBroadcast) StartBroadcast();
        if (Broadcasting && now >= windowEnd && !busy) MissBroadcast();

        if (signalLight != null) signalLight.enabled = Broadcasting && Mathf.Repeat(Time.time, 0.8f) < 0.4f;

        float rescueAt = (clock.TotalDays - 1) * 24f + rescueHour;
        if (!endingStarted && now >= rescueAt && !busy)
        {
            if (Milestone >= 3) { endingStarted = true; StartCoroutine(SurvivalDirector.Instance.EndRescued()); }
            else if (now >= rescueAt + 2f || Milestone < 2) { endingStarted = true; StartCoroutine(SurvivalDirector.Instance.EndForgotten()); }
        }
    }

    private void StartBroadcast()
    {
        Broadcasting = true;
        windowEnd = Clock.AbsoluteHours + windowHours;
        nextBroadcast = -1f;
        if (staticSource != null) staticSource.volume = 0.35f;
        BunkerStateManager.Instance?.Notify("La radio está recibiendo una señal", 5f);
        SurvivalDirector.Instance?.Bed?.Wake("Te despierta la radio: está recibiendo una señal");
    }

    private void MissBroadcast()
    {
        Broadcasting = false;
        if (staticSource != null) staticSource.volume = 0.04f;
        BunkerStateManager.Instance?.Notify("Se perdió la señal de la radio", 4f);
        float tomorrow = (Clock.Day) * 24f + Random.Range(8, 20);
        if (Milestone >= 2 && Clock.Day >= Clock.TotalDays - 1)
            tomorrow = Mathf.Min(tomorrow, (Clock.TotalDays - 1) * 24f + Random.Range(6f, 8f));
        nextBroadcast = tomorrow;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (busy) return;
        if (Broadcasting) StartCoroutine(Listen(player));
        else if (Milestone == 1) StartCoroutine(Reply(player));
        else BunkerStateManager.Instance?.Notify("Solo se oye estática");
    }

    private IEnumerator BeginRadioScene(PlayerInteractor player)
    {
        busy = true;
        var actions = player.GetComponent<PlayerActions>();
        yield return actions.BeginScene(transform.position + Vector3.up * 0.3f, standPoint, -1f);
        actions.Avatar?.PlayAction(PlayerAvatar.ActRadio);
    }

    private IEnumerator Listen(PlayerInteractor player)
    {
        yield return BeginRadioScene(player);
        var hud = SurvivalHUD.Instance;
        string[] lines;
        if (Milestone == 0)
        {
            lines = new[]
            {
                "«...aquí estación de rescate Faro-7... a todo sobreviviente en la zona...»",
                "«...reporte su posición en la frecuencia " + frequency.ToString("0.0") + " megahercios...»",
                "«Repetimos: " + frequency.ToString("0.0") + ". Faro-7 fuera.»"
            };
        }
        else
        {
            lines = new[]
            {
                "«Faro-7 a sobreviviente del búnker. El bombardeo cesó en su sector.»",
                "«El convoy sale esta noche. Llegamos mañana a las " + rescueHour.ToString("00") + ":00.»",
                "«Aguanta un día más. Faro-7 fuera.»"
            };
        }
        foreach (var l in lines) { hud?.ShowSubtitle(l, 3.4f); yield return new WaitForSeconds(3.4f); }

        Broadcasting = false;
        if (staticSource != null) staticSource.volume = 0.04f;
        if (Milestone == 0)
        {
            Milestone = 1;
            SurvivalDirector.Instance?.SetBaseObjective("OBJETIVO: Responde por radio en " + frequency.ToString("0.0") + " MHz");
        }
        else if (Milestone == 2)
        {
            Milestone = 3;
            SurvivalDirector.Instance?.SetBaseObjective("OBJETIVO: Sobrevive hasta mañana a las " + rescueHour.ToString("00") + ":00 · llega el rescate");
        }
        EndScene(player);
    }

    private IEnumerator Reply(PlayerInteractor player)
    {
        yield return BeginRadioScene(player);
        var hud = SurvivalHUD.Instance;
        float value = Mathf.Round(Random.Range(dialMin, dialMax) * 10f) / 10f;
        if (Mathf.Abs(value - frequency) < 3f) value = frequency > 98f ? dialMin + 1f : dialMax - 1f;
        hud?.ShowDial(true);
        bool sent = false, cancelled = false;
        while (!sent && !cancelled)
        {
            var kb = Keyboard.current;
            float dir = 0f;
            if (kb != null)
            {
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += 1f;
                if (kb.escapeKey.wasPressedThisFrame) cancelled = true;
            }
            value = Mathf.Clamp(value + dir * dialSpeed * Time.deltaTime, dialMin, dialMax);
            bool locked = Mathf.Abs(value - frequency) <= dialTolerance;
            if (staticSource != null) staticSource.volume = Mathf.Lerp(0.3f, 0.05f, Mathf.InverseLerp(3f, 0f, Mathf.Abs(value - frequency)));
            hud?.SetDial(value, frequency, dialMin, dialMax, locked);
            if (kb != null && kb.eKey.wasPressedThisFrame && locked) sent = true;
#if UNITY_EDITOR
            if (PlayerActions.DebugAutoQte) { value = Mathf.MoveTowards(value, frequency, dialSpeed * Time.deltaTime); if (locked) sent = true; }
#endif
            yield return null;
        }
        hud?.ShowDial(false);
        if (staticSource != null) staticSource.volume = 0.04f;
        if (sent)
        {
            hud?.ShowSubtitle("«Aquí sobreviviente del búnker de la zona norte. ¿Alguien me escucha?»", 3.4f);
            yield return new WaitForSeconds(3.4f);
            hud?.ShowSubtitle("«Faro-7, te escuchamos. Quedas registrado. Aguanta hasta que cese el bombardeo.»", 4f);
            yield return new WaitForSeconds(4f);
            Milestone = 2;
            ScheduleConfirmation();
            SurvivalDirector.Instance?.SetBaseObjective("OBJETIVO: Sobrevive y espera la confirmación del rescate por radio");
        }
        EndScene(player);
    }

    private void EndScene(PlayerInteractor player)
    {
        player.GetComponent<PlayerActions>().EndScene();
        busy = false;
    }
}
