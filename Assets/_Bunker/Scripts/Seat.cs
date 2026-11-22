using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Silla de la mesa de la Cámara B. E para sentarse (recupera energía despacio) y E para levantarse.
/// Sentado se puede comer y beber con Q.
/// </summary>
public class Seat : Interactable
{
    [SerializeField] private Transform standPoint;   // sobre el asiento, mirando hacia la mesa
    [SerializeField] private Transform exitPoint;    // al costado de la silla, donde queda al levantarse
    [SerializeField] private InputActionReference interactAction;
    [SerializeField] private float sitTime = 2.2f;
    [SerializeField] private float standTime = 2.0f;
    [SerializeField] private float seatedEyeDrop = -0.5f;
    [SerializeField] private float frontOffset = 0.32f;
    [SerializeField] private float sideStepTime = 0.7f;

    private bool occupied, busy;
    private PlayerInteractor interactor;
    private PlayerAvatar avatar;
    private FirstPersonController fpc;
    private SurvivalStats stats;
    private PlayerActions actions;
    private CharacterController cc;

    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => !occupied && !busy;
    public override string Prompt => "E · Sentarse";

    public override void Interact(PlayerInteractor player)
    {
        if (occupied || busy) return;
        interactor = player;
        avatar = player.GetComponent<PlayerAvatar>();
        fpc = player.GetComponent<FirstPersonController>();
        stats = player.GetComponent<SurvivalStats>();
        StartCoroutine(SitDown());
    }

    private IEnumerator SitDown()
    {
        busy = true;
        fpc.InputEnabled = false;
        interactor.enabled = false;
        actions = interactor.GetComponent<PlayerActions>();
        cc = interactor.GetComponent<CharacterController>();

        float faceYaw = standPoint.eulerAngles.y;
        Vector3 side = exitPoint != null ? exitPoint.position : standPoint.position - standPoint.right * 0.75f;
        Vector3 front = standPoint.position + standPoint.forward * frontOffset;

        // Camina hasta el costado de la silla, se gira hacia la mesa y entra de lado frente al asiento.
        Vector3 toSide = side - interactor.transform.position; toSide.y = 0f;
        if (toSide.magnitude > 0.15f)
        {
            avatar.SpeedOverride = 2.2f;
            yield return actions.MoveTo(side, Quaternion.LookRotation(toSide).eulerAngles.y, toSide.magnitude / 1.6f);
        }
        avatar.SpeedOverride = 0f;
        yield return actions.MoveTo(side, faceYaw, 0.3f);
        avatar.SpeedOverride = 1.0f;
        yield return actions.MoveTo(front, faceYaw, sideStepTime);
        avatar.SpeedOverride = 0f;

        // Sin CharacterController mientras está sentado: su cápsula chocaría con el respaldo y la mesa.
        cc.enabled = false;
        avatar.Seated = true;
        avatar.PlayAction(PlayerAvatar.ActSentarse, 0.15f);
        fpc.EyeOffset = seatedEyeDrop;
        yield return SlideRoot(front, standPoint.position, sitTime * 0.6f);
        yield return new WaitForSeconds(sitTime * 0.4f);
        avatar.SpeedOverride = -1f;
        if (stats != null) stats.Resting = true;
        BunkerStateManager.Instance?.Notify("Descansando · Q comer/beber · E levantarse", 4f);
        occupied = true; busy = false;
    }

    // Lleva la raíz del jugador hacia atrás (al sentarse) o hacia delante (al levantarse) mientras corre la animación.
    private IEnumerator SlideRoot(Vector3 from, Vector3 to, float time)
    {
        from.y = to.y = interactor.transform.position.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            interactor.transform.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        interactor.transform.position = to;
    }

    private void Update()
    {
        if (occupied && !busy && interactAction != null && interactAction.action.WasPressedThisFrame()) StartCoroutine(StandUp());
    }

    private IEnumerator StandUp()
    {
        busy = true; occupied = false;
        if (stats != null) stats.Resting = false;
        float faceYaw = standPoint.eulerAngles.y;
        Vector3 front = standPoint.position + standPoint.forward * frontOffset;
        Vector3 side = exitPoint != null ? exitPoint.position : standPoint.position - standPoint.right * 0.75f;
        avatar.SpeedOverride = 0f;
        avatar.PlayAction(PlayerAvatar.ActLevantarseSilla, 0.15f);
        fpc.EyeOffset = 0f;
        yield return SlideRoot(standPoint.position, front, standTime * 0.6f);
        yield return new WaitForSeconds(standTime * 0.4f);
        avatar.Seated = false;
        avatar.SpeedOverride = 1.0f;
        yield return actions.MoveTo(side, faceYaw, sideStepTime);
        avatar.SpeedOverride = -1f;
        fpc.InputEnabled = true;
        interactor.enabled = true;
        busy = false;
    }
}
