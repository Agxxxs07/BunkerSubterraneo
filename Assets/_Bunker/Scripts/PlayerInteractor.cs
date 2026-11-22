using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Raycast desde la cámara: detecta el Interactable al que mira el jugador (hasta 2.5 m),
/// muestra su mensaje y lo usa con la acción Interact (E).
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private Camera viewCamera;
    [SerializeField] private InputActionReference interactAction;
    [SerializeField] private InteractionPrompt lookPrompt;
    [SerializeField] private float reach = 2.5f;
    [SerializeField] private LayerMask mask = ~0;

    [Header("Recoger objetos (tercera persona)")]
    [SerializeField] private float pickupGrabTime = 1.05f;   // momento en que la mano llega al objeto
    [SerializeField] private float pickupTotalTime = 3.0f;   // agacharse y volver a pararse
    [SerializeField] private float faceTurnSpeed = 540f;

    public Inventory Inventory { get; private set; }
    private PlayerAvatar avatar;
    private Interactable current;
    private FirstPersonController controller;
    private ThirdPersonCamera thirdPerson;
    private bool busy;

    private void Awake() { Inventory = GetComponent<Inventory>(); avatar = GetComponent<PlayerAvatar>(); controller = GetComponent<FirstPersonController>(); thirdPerson = GetComponent<ThirdPersonCamera>(); if (viewCamera == null) viewCamera = GetComponentInChildren<Camera>(); }
    private void OnEnable() { if (interactAction != null) interactAction.action.Enable(); }
    private void OnDisable() { current = null; if (lookPrompt != null) lookPrompt.Hide(); }

    private void Update()
    {
        if (busy) return;
        if (BunkerStateManager.Instance != null && BunkerStateManager.Instance.GameOver) { if (lookPrompt != null) lookPrompt.Hide(); return; }
        Interactable found = null;
        // El rayo sale de la cámara (en tercera persona está detrás del personaje),
        // pero el alcance se mide desde los ojos del personaje.
        var ray = new Ray(viewCamera.transform.position, viewCamera.transform.forward);
        Vector3 eyes = transform.position + Vector3.up * 1.55f;
        float extra = Vector3.Distance(viewCamera.transform.position, eyes);
        if (Physics.Raycast(ray, out RaycastHit hit, reach + extra, mask, QueryTriggerInteraction.Ignore)
            && Vector3.Distance(eyes, hit.point) <= reach + 0.3f)
            found = hit.collider.GetComponentInParent<Interactable>();
        if (found != null && !found.CanInteract) found = null;

        if (found != current)
        {
            current = found;
            if (lookPrompt != null) { if (current != null) lookPrompt.Show(current.Prompt); else lookPrompt.Hide(); }
        }
        else if (current != null && lookPrompt != null) lookPrompt.Show(current.Prompt);

        if (current != null && interactAction != null && interactAction.action.WasPressedThisFrame())
        {
            var target = current;
            current = null;
            if (lookPrompt != null) lookPrompt.Hide();
            bool visibleBody = avatar != null && thirdPerson != null && thirdPerson.IsThirdPerson;
            if (target.Anim == InteractAnim.Recoger && visibleBody) StartCoroutine(PickupRoutine(target));
            else
            {
                if (avatar != null && target.Anim == InteractAnim.Presionar) avatar.PlayInteract();
                target.Interact(this);
            }
        }
    }

    /// <summary>El personaje se gira hacia el objeto, se agacha, lo toma y se vuelve a parar.</summary>
    private IEnumerator PickupRoutine(Interactable target)
    {
        busy = true;
        if (controller != null) controller.InputEnabled = false;
        avatar.PlayPickup();

        Vector3 to = target.transform.position - transform.position; to.y = 0f;
        Quaternion face = to.sqrMagnitude > 0.001f ? Quaternion.LookRotation(to) : transform.rotation;
        bool grabbed = false;
        for (float t = 0f; t < pickupTotalTime; t += Time.deltaTime)
        {
            transform.rotation = Quaternion.RotateTowards(transform.rotation, face, faceTurnSpeed * Time.deltaTime);
            if (!grabbed && t >= pickupGrabTime)
            {
                grabbed = true;
                if (target != null) target.Interact(this);
            }
            yield return null;
        }

        if (controller != null) controller.InputEnabled = true;
        busy = false;
    }
}
