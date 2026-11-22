using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Flujo del Acto 2 (sobrevivir en el búnker hasta el rescate) y sus tres finales:
/// rescatado, muerte y olvidado. F10 antes de sellar el búnker activa el modo demo para la presentación.
/// </summary>
public class SurvivalDirector : MonoBehaviour
{
    public static SurvivalDirector Instance { get; private set; }

    [SerializeField] private SurvivalClock clock;
    [SerializeField] private SurvivalStats stats;
    [SerializeField] private SurvivalHUD hud;
    [SerializeField] private PlayerActions actions;
    [SerializeField] private Bed bed;
    [SerializeField] private ImpactShaker shaker;
    [SerializeField] private float bombardmentDuration = 35f;
    [SerializeField] private float yawnEverySeconds = 45f;

    public bool Act2 { get; private set; }
    public bool Ended { get; private set; }
    public int EventsResolved { get; set; }
    public int MedkitsUsed { get; set; }
    public Bed Bed => bed;
    public PlayerActions Actions => actions;

    private float nextYawn;
    private string lastObjective;

    /// <summary>Objetivo de la historia (radio) que se muestra cuando no hay emergencias.</summary>
    public string BaseObjective { get; private set; } = "OBJETIVO: Sobrevive en el búnker · Mantente atento a la radio";
    public void SetBaseObjective(string text) { BaseObjective = text; }

    private void UpdateObjective()
    {
        string emergencies = BunkerEventDirector.Instance != null ? BunkerEventDirector.Instance.ActiveObjectives() : "";
        string text = string.IsNullOrEmpty(emergencies) ? BaseObjective : "EMERGENCIA: " + emergencies;
        if (text == lastObjective) return;
        lastObjective = text;
        BunkerStateManager.Instance?.SetObjective(text);
    }

    private void Awake() { Instance = this; }

    private void OnEnable() { if (clock != null) clock.NewDay += OnNewDay; }
    private void OnDisable() { if (clock != null) clock.NewDay -= OnNewDay; }

    /// <summary>El búnker resistió el primer impacto: empieza la supervivencia.</summary>
    public void BeginAct2()
    {
        if (Act2) return;
        Act2 = true;
        StartCoroutine(Act2Intro());
    }

    private IEnumerator Act2Intro()
    {
        yield return new WaitForSeconds(bombardmentDuration);
        if (shaker != null) shaker.StopBombardment();
        clock.Begin();
        stats.Active = true;
        hud.SetVisible(true);
        hud.ShowSubtitle("El bombardeo cesó. Afuera el aire es radiactivo.\nRaciona la comida y el agua, mantén el búnker en pie y escucha la radio.", 8f);
        lastObjective = null;
    }

    private void OnNewDay(int day)
    {
        if (day > 1) BunkerStateManager.Instance?.Notify("DÍA " + day, 4f);
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (!Act2 && kb != null && kb.f10Key.wasPressedThisFrame)
        {
            clock.SetDemoMode(!clock.DemoMode);
            BunkerStateManager.Instance?.Notify(clock.DemoMode ? "MODO DEMO activado · días de 3 minutos, 3 días" : "Modo demo desactivado", 4f);
        }
        if (!Act2 || Ended) return;

        if (clock.DemoMode && kb != null)
        {
            if (kb.f6Key.wasPressedThisFrame) clock.AdvanceHours(1f);
            if (kb.f7Key.wasPressedThisFrame) BunkerEventDirector.Instance?.ForceNextEvent();
            if (kb.f8Key.wasPressedThisFrame) RadioStation.Instance?.ForceBroadcast();
        }

        if (stats.Dead) { StartCoroutine(EndDeath()); return; }
        if (clock.Running) UpdateObjective();

        if (stats.Energy < 20f && !actions.InScene && Time.time > nextYawn && !stats.Asleep)
        {
            nextYawn = Time.time + yawnEverySeconds;
            actions.Avatar?.PlayAction(PlayerAvatar.ActBostezo);
            BunkerStateManager.Instance?.Notify("Estás agotado · necesitas dormir");
        }
    }

    private string Stats()
    {
        return "Días sobrevividos: " + clock.Day + "\nEmergencias resueltas: " + EventsResolved + "\nBotiquines usados: " + MedkitsUsed;
    }

    private void Finish()
    {
        Ended = true;
        clock.Stop();
        stats.Active = false;
        if (bed != null) bed.Wake(null);
    }

    public IEnumerator EndRescued()
    {
        if (Ended) yield break;
        Finish();
        hud.ShowSubtitle("*golpes en la puerta blindada*\n«¡Equipo de rescate Faro-7! ¡Abre, vinimos por ti!»", 6f);
        yield return new WaitForSeconds(6f);
        BunkerStateManager.Instance?.ShowEndScreen("RESCATADO",
            "\nSobreviviste bajo tierra hasta que llegó el convoy.\n\n" + Stats() + "\n\nPulsa R para jugar de nuevo.", new Color(0.02f, 0.12f, 0.05f, 0.88f));
    }

    public IEnumerator EndForgotten()
    {
        if (Ended) yield break;
        Finish();
        hud.ShowSubtitle("La radio solo devuelve estática.\nNadie sabe que sigues aquí abajo.", 6f);
        yield return new WaitForSeconds(6f);
        BunkerStateManager.Instance?.ShowEndScreen("OLVIDADO",
            "\nEl convoy pasó de largo: nunca respondiste por radio.\n\n" + Stats() + "\n\nPulsa R para intentarlo de nuevo.", new Color(0.08f, 0.08f, 0.1f, 0.9f));
    }

    private IEnumerator EndDeath()
    {
        if (Ended) yield break;
        Finish();
        string cause = stats.Thirst <= 0f ? "la deshidratación" : stats.Hunger <= 0f ? "el hambre" : stats.Radiation > 25f ? "la radiación" : "tus heridas";
        if (actions.Avatar != null) { actions.Avatar.ForceVisible(true); actions.Avatar.PlayAction(PlayerAvatar.ActMuerte); }
        var fpc = actions.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.InputEnabled = false;
        yield return new WaitForSeconds(3f);
        BunkerStateManager.Instance?.ShowEndScreen("NO SOBREVIVISTE",
            "\nMoriste por " + cause + ".\n\n" + Stats() + "\n\nPulsa R para intentarlo de nuevo.", new Color(0.2f, 0.01f, 0.01f, 0.9f));
    }
}
