using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Catre. E para sentarse y acostarse (escena en tercera persona) y E otra vez para levantarse.
/// En el Acto 2 dormir acelera el reloj hasta las 07:00 del día siguiente; un evento o la radio despiertan al jugador.
/// </summary>
public class Bed : Interactable
{
    [SerializeField] private Transform standPoint;     // junto al catre, mirando hacia afuera
    [SerializeField] private Transform bodyPoint;      // origen del modelo durante la animación de acostarse
    [SerializeField] private Transform overheadPoint;  // cámara de la escena
    [SerializeField] private InputActionReference interactAction;
    [SerializeField] private CanvasGroup sleepOverlay;
    [SerializeField] private Text sleepText;
    [SerializeField] private float lieDownTime = 3.2f;
    [SerializeField] private float getUpTime = 2.6f;
    [SerializeField] private float sleepDarkness = 0.88f;
    [SerializeField] private int wakeHour = 7;
    [SerializeField] private float minSleepHours = 4f;

    private bool occupied, busy;
    private PlayerActions actions;
    private PlayerAvatar avatar;
    private SurvivalStats stats;
    private float sleepStartHours;

    public bool Occupied => occupied;
    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => !occupied && !busy && !BunkerEventDirector.AnyActive;
    public override string Prompt => BunkerEventDirector.AnyActive ? "No puedes dormir con una emergencia activa" : "E · Acostarse a dormir";

    public override void Interact(PlayerInteractor player)
    {
        if (occupied || busy || BunkerEventDirector.AnyActive) return;
        actions = player.GetComponent<PlayerActions>();
        avatar = player.GetComponent<PlayerAvatar>();
        stats = player.GetComponent<SurvivalStats>();
        StartCoroutine(LieDown());
    }

    private IEnumerator LieDown()
    {
        busy = true;
        yield return actions.BeginScene(bodyPoint.position + Vector3.up * 0.6f, standPoint);
        if (avatar != null) avatar.SetLying(true, bodyPoint);
        StartCoroutine(actions.MoveCamera(overheadPoint.position, overheadPoint.rotation, 1.4f));
        yield return new WaitForSeconds(lieDownTime);

        occupied = true; busy = false;
        var clock = SurvivalClock.Instance;
        bool canSleep = clock != null && clock.Running;
        if (canSleep) { clock.FastForward = true; sleepStartHours = clock.AbsoluteHours; if (stats != null) stats.Asleep = true; }
        if (sleepText != null) sleepText.text = canSleep ? "Durmiendo...\nE para levantarte" : "Descansando...\nE para levantarte";
        float a = 0f;
        while (occupied)
        {
            a = Mathf.MoveTowards(a, sleepDarkness, Time.deltaTime / 2.5f);
            if (sleepOverlay != null) sleepOverlay.alpha = a;
            if (canSleep && clock.AbsoluteHours - sleepStartHours >= minSleepHours && Mathf.FloorToInt(clock.Hour) == wakeHour)
            {
                Wake("Amanece en el búnker");
                break;
            }
            yield return null;
        }
    }

    private void Update()
    {
        if (occupied && !busy && interactAction != null && interactAction.action.WasPressedThisFrame())
            Wake(null);
    }

    /// <summary>Despierta al jugador (por E, por la mañana, por un evento o por la radio).</summary>
    public void Wake(string reason)
    {
        if (!occupied || busy) return;
        StartCoroutine(GetUp(reason));
    }

    private IEnumerator GetUp(string reason)
    {
        busy = true; occupied = false;
        var clock = SurvivalClock.Instance;
        if (clock != null) clock.FastForward = false;
        if (stats != null) stats.Asleep = false;
        if (!string.IsNullOrEmpty(reason)) BunkerStateManager.Instance?.Notify(reason, 4f);

        float a0 = sleepOverlay != null ? sleepOverlay.alpha : 0f;
        if (avatar != null) avatar.PlayGetUp();
        actions.SceneShot(actions.transform.position + Vector3.up * 1.1f + actions.transform.forward * 0.5f, 1f, out Vector3 camPos, out Quaternion camRot);
        StartCoroutine(actions.MoveCamera(camPos, camRot, getUpTime));
        for (float t = 0f; t < 1f; t += Time.deltaTime / getUpTime)
        {
            if (sleepOverlay != null) sleepOverlay.alpha = Mathf.Lerp(a0, 0f, t * 2f);
            yield return null;
        }
        if (sleepOverlay != null) sleepOverlay.alpha = 0f;
        if (avatar != null) avatar.SetLying(false);
        actions.EndScene();
        busy = false;
    }
}
