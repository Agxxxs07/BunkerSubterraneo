using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Volumen trigger que cubre el interior de la Cámara B. Dentro de él, la tecla L (Lock) lanza la escena
/// de cierre en tercera persona: el personaje empuja la puerta, gira el volante y los pasadores entran en el marco.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class ChamberLock : MonoBehaviour
{
    [SerializeField] private DoorInteraction door;
    [SerializeField] private DoorBolt bolt;
    [SerializeField] private InputActionReference lockAction;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private Transform standPoint;
    [SerializeField] private Transform wheelStandPoint;
    [SerializeField] private Transform wheelFocus;
    private bool inside, running;
    private PlayerActions actions;

    private void Awake() { GetComponent<BoxCollider>().isTrigger = true; }
    private void OnEnable() { if (lockAction != null) lockAction.action.Enable(); }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;
        inside = true;
        actions = other.GetComponent<PlayerActions>();
    }

    private void OnTriggerExit(Collider other) { if (other.CompareTag(playerTag)) inside = false; }

    private void Update()
    {
        if (running || !inside || door == null || lockAction == null || !lockAction.action.WasPressedThisFrame()) return;
        if (BunkerStateManager.Instance != null && BunkerStateManager.Instance.GameOver) return;
        if (!door.IsOpen || door.IsMoving) return;
        if (actions != null && standPoint != null) StartCoroutine(LockScene());
        else
        {
            door.Close();
            if (bolt != null) bolt.Engage();
            BunkerStateManager.Instance?.OnDoorLocked();
        }
    }

    private IEnumerator LockScene()
    {
        running = true;
        Vector3 focus = wheelFocus != null ? wheelFocus.position : door.transform.position;
        yield return actions.BeginScene(focus, standPoint);

        actions.Avatar?.PlayAction(PlayerAvatar.ActEmpujar);
        yield return new WaitForSeconds(0.45f);
        door.Close();
        while (door.IsMoving) yield return null;
        if (wheelStandPoint != null) yield return actions.MoveTo(wheelStandPoint.position, wheelStandPoint.eulerAngles.y, 0.6f);

        actions.Avatar?.PlayAction(PlayerAvatar.ActPalanca);
        if (bolt != null) bolt.Engage();
        yield return new WaitForSeconds(2.4f);

        actions.EndScene();
        BunkerStateManager.Instance?.OnDoorLocked();
        running = false;
    }
}
