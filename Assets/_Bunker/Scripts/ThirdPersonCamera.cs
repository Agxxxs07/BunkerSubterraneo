using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Cámara en tercera persona detrás del hombro, con colisión contra paredes.
/// La tecla V (acción View) alterna entre tercera y primera persona.
/// Se ejecuta después de FirstPersonController y antes del temblor (ImpactShaker.LateUpdate).
/// </summary>
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(FirstPersonController))]
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private InputActionReference viewAction;
    [SerializeField] private PlayerAvatar avatar;
    [SerializeField] private bool startInThirdPerson = true;

    [Header("Encuadre")]
    [SerializeField] private float focusHeight = 1.55f;
    [SerializeField] private float shoulderOffset = 0.45f;
    [SerializeField] private float distance = 2.4f;
    [SerializeField] private float minDistance = 0.35f;
    [SerializeField] private float collisionRadius = 0.2f;
    [SerializeField] private LayerMask collisionMask = ~(1 << 2);
    [SerializeField] private float smoothing = 18f;

    [Header("Primera persona")]
    [SerializeField] private float eyeHeight = 1.65f;

    private FirstPersonController controller;
    private float currentDistance;

    public bool IsThirdPerson { get; private set; }

    private void Awake()
    {
        controller = GetComponent<FirstPersonController>();
        currentDistance = distance;
    }

    private void OnEnable() { if (viewAction != null) viewAction.action.Enable(); }

    private void Start() { SetThirdPerson(startInThirdPerson); }

    public void SetThirdPerson(bool value)
    {
        IsThirdPerson = value;
        if (avatar != null) avatar.SetFirstPerson(!value);
        if (!value && cameraPivot != null)
        {
            cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraPivot.localEulerAngles = new Vector3(controller.Pitch, 0f, 0f);
        }
        currentDistance = distance;
    }

    private void Update()
    {
        if (viewAction != null && viewAction.action.WasPressedThisFrame() && controller.enabled)
            SetThirdPerson(!IsThirdPerson);

        // Mientras el jugador está en la cama (controlador desactivado) la cámara la mueve Bed.
        if (!IsThirdPerson || cameraPivot == null || !controller.enabled) return;

        Quaternion view = Quaternion.Euler(controller.Pitch, transform.eulerAngles.y, 0f);
        // El hombro se acerca al centro si hay una pared al lado, para que el rayo no nazca dentro de ella.
        Vector3 head = transform.position + Vector3.up * focusHeight;
        float shoulder = shoulderOffset;
        if (Physics.SphereCast(head, collisionRadius, transform.right, out RaycastHit side, shoulderOffset + collisionRadius, collisionMask, QueryTriggerInteraction.Ignore))
            shoulder = Mathf.Max(0f, side.distance - 0.05f);
        Vector3 focus = head + transform.right * shoulder;
        Vector3 back = view * Vector3.back;

        float target = distance;
        if (Physics.SphereCast(focus, collisionRadius, back, out RaycastHit hit, distance, collisionMask, QueryTriggerInteraction.Ignore))
            target = Mathf.Max(minDistance, hit.distance - 0.05f);

        // Acercarse de inmediato al chocar; alejarse suavemente al despejarse
        currentDistance = target < currentDistance ? target : Mathf.Lerp(currentDistance, target, smoothing * 0.25f * Time.deltaTime);

        cameraPivot.SetPositionAndRotation(focus + back * currentDistance, view);
    }
}
