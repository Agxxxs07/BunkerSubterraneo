using System.Collections;
using UnityEngine;

/// <summary>Botón rojo de seguridad de la Cámara B. Al pulsarlo con E asegura la cámara (luces en verde).</summary>
public class RedButton : Interactable
{
    [SerializeField] private Transform cap;
    [SerializeField] private float pressDepth = 0.025f;

    public override string Prompt
    {
        get
        {
            var m = BunkerStateManager.Instance;
            if (m != null && m.State == BunkerState.Alarma) return "Botón de seguridad · primero abre la puerta blindada";
            return "E · Pulsar botón de seguridad";
        }
    }

    public override bool CanInteract
    {
        get { var m = BunkerStateManager.Instance; return m == null || m.State == BunkerState.Alarma || m.State == BunkerState.PuertaAbierta; }
    }

    public override InteractAnim Anim => InteractAnim.Ninguna;

    public override void Interact(PlayerInteractor player)
    {
        var m = BunkerStateManager.Instance;
        if (m != null && m.State == BunkerState.Alarma) { m.Notify("La puerta blindada sigue cerrada"); return; }
        var actions = player.GetComponent<PlayerActions>();
        if (actions != null && cap != null) StartCoroutine(PressScene(actions));
        else { StartCoroutine(Press()); if (m != null) m.SecureChamber(); }
    }

    // Escena en tercera persona: el personaje se coloca frente al panel y pulsa el botón.
    private IEnumerator PressScene(PlayerActions actions)
    {
        Vector3 wallNormal = -cap.forward; wallNormal.y = 0f; wallNormal.Normalize();
        Vector3 stand = cap.position + wallNormal * 0.55f;
        yield return actions.BeginScene(cap.position, stand, Quaternion.LookRotation(-wallNormal).eulerAngles.y);
        actions.Avatar?.PlayInteract();
        yield return new WaitForSeconds(0.85f);
        StartCoroutine(Press());
        BunkerStateManager.Instance?.SecureChamber();
        yield return new WaitForSeconds(1.4f);
        actions.EndScene();
    }

    private IEnumerator Press()
    {
        if (cap == null) yield break;
        Vector3 start = cap.localPosition, pressed = start + new Vector3(0f, 0f, pressDepth); // +Z local = hacia la pared
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.12f) { cap.localPosition = Vector3.Lerp(start, pressed, t); yield return null; }
        for (float t = 0; t < 1f; t += Time.deltaTime / 0.25f) { cap.localPosition = Vector3.Lerp(pressed, start, t); yield return null; }
        cap.localPosition = start;
    }
}
