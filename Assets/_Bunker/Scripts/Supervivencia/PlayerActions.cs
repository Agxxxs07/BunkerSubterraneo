using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Escenas guionizadas del jugador: bloquea el control, coloca al personaje frente al objeto,
/// pasa la cámara a un encuadre de tercera persona y corre secuencias de teclas rápidas (QTE).
/// Al terminar devuelve la cámara a la vista que tenía el jugador.
/// </summary>
public class PlayerActions : MonoBehaviour
{
    [SerializeField] private Transform cameraPivot;
    [SerializeField] private float cameraBlend = 0.6f;
    [SerializeField] private float eyeHeight = 1.65f;
    [SerializeField] private LayerMask cameraMask = ~(1 << 2);

#if UNITY_EDITOR
    /// <summary>Solo en el editor: completa las teclas rápidas sola para probar las escenas.</summary>
    public static bool DebugAutoQte;
#endif

    private static readonly Key[] QteKeys = { Key.E, Key.R, Key.T, Key.Y, Key.Space };

    private FirstPersonController fpc;
    private ThirdPersonCamera tpc;
    private PlayerInteractor interactor;
    private CharacterController cc;
    private PlayerAvatar avatar;
    private bool sceneActive;

    public bool InScene => sceneActive;
    public PlayerAvatar Avatar => avatar;

    private void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        tpc = GetComponent<ThirdPersonCamera>();
        interactor = GetComponent<PlayerInteractor>();
        cc = GetComponent<CharacterController>();
        avatar = GetComponent<PlayerAvatar>();
    }

    /// <summary>Bloquea el control y lleva la cámara a un encuadre lateral que muestra al personaje y el objetivo.</summary>
    public IEnumerator BeginScene(Vector3 focus, Transform stand, float side = 1f)
    {
        return stand != null ? BeginScene(focus, stand.position, stand.eulerAngles.y, side) : BeginScene(focus, null, 0f, side);
    }

    public IEnumerator BeginScene(Vector3 focus, Vector3? standPosition = null, float standYaw = 0f, float side = 1f)
    {
        sceneActive = true;
        if (fpc != null) fpc.InputEnabled = false;
        if (interactor != null) interactor.enabled = false;
        if (tpc != null) tpc.enabled = false;
        if (avatar != null) { avatar.Busy = true; avatar.ForceVisible(true); }
        if (standPosition.HasValue) yield return MoveTo(standPosition.Value, standYaw);
        else yield return FaceTowards(focus);

        SceneShot(focus, side, out Vector3 desired, out Quaternion rot);
        yield return MoveCamera(desired, rot);
    }

    /// <summary>
    /// Encuadre de tercera persona que muestra al personaje y el objetivo: prueba ambos lados
    /// y se queda con el que tenga más espacio libre, sin atravesar paredes.
    /// </summary>
    public void SceneShot(Vector3 focus, float side, out Vector3 position, out Quaternion rotation)
    {
        Vector3 chest = transform.position + Vector3.up * 1.3f;
        Vector3 look = Vector3.Lerp(chest, focus, 0.5f);
        Vector3 desired = look; float best = -1f;
        foreach (float s in new[] { side, -side })
        {
            Vector3 candidate = transform.position + transform.right * (1.5f * s) - transform.forward * 1.6f + Vector3.up * 1.75f;
            Vector3 dir = candidate - look;
            float free = dir.magnitude;
            if (Physics.SphereCast(look, 0.25f, dir.normalized, out RaycastHit hit, free, cameraMask, QueryTriggerInteraction.Ignore))
                free = Mathf.Max(0.6f, hit.distance - 0.15f);
            if (free > best + 0.05f) { best = free; desired = look + dir.normalized * free; }
        }
        position = desired;
        rotation = Quaternion.LookRotation(look - desired);

    }

    public IEnumerator MoveCamera(Vector3 pos, Quaternion rot, float time = -1f)
    {
        if (time < 0f) time = cameraBlend;
        Vector3 p0 = cameraPivot.position; Quaternion r0 = cameraPivot.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            if (!sceneActive) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t);
            cameraPivot.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
            yield return null;
        }
        if (sceneActive) cameraPivot.SetPositionAndRotation(pos, rot);
    }

    public void EndScene()
    {
        if (!sceneActive) return;
        sceneActive = false;
        if (avatar != null) { avatar.Busy = false; avatar.ForceVisible(false); if (!avatar.IsLying) avatar.PlayAction("Locomocion", 0.35f); }
        bool third = tpc != null && tpc.IsThirdPerson;
        if (!third)
        {
            cameraPivot.localPosition = new Vector3(0f, eyeHeight, 0f);
            cameraPivot.localRotation = Quaternion.identity;
            if (fpc != null) fpc.ResetPitch();
        }
        if (tpc != null) tpc.enabled = true;
        if (fpc != null) fpc.InputEnabled = true;
        if (interactor != null) interactor.enabled = true;
    }

    /// <summary>Lleva al jugador a un punto y orientación (con un deslizamiento corto).</summary>
    public IEnumerator MoveTo(Vector3 position, float yaw, float time = 0.35f)
    {
        cc.enabled = false;
        Vector3 p0 = transform.position; Quaternion r0 = transform.rotation, r1 = Quaternion.Euler(0f, yaw, 0f);
        position.y = p0.y;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            transform.SetPositionAndRotation(Vector3.Lerp(p0, position, t), Quaternion.Slerp(r0, r1, t));
            yield return null;
        }
        transform.SetPositionAndRotation(position, r1);
        cc.enabled = true;
    }

    public IEnumerator FaceTowards(Vector3 target, float time = 0.3f)
    {
        Vector3 to = target - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) yield break;
        Quaternion r0 = transform.rotation, r1 = Quaternion.LookRotation(to);
        for (float t = 0f; t < 1f; t += Time.deltaTime / time) { transform.rotation = Quaternion.Slerp(r0, r1, t); yield return null; }
        transform.rotation = r1;
    }

    public struct QteStep
    {
        public string label;
        public string animState;
        public float actionTime;
        public QteStep(string label, string animState, float actionTime) { this.label = label; this.animState = animState; this.actionTime = actionTime; }
    }

    /// <summary>
    /// Pide una tecla por paso; si se pulsa a tiempo se reproduce la animación del paso.
    /// Una tecla equivocada o el tiempo agotado cuentan como fallo y el paso se repite.
    /// </summary>
    public IEnumerator RunQte(QteStep[] steps, float window, Action onFail)
    {
        var hud = SurvivalHUD.Instance;
        for (int i = 0; i < steps.Length; i++)
        {
            bool done = false;
            while (!done)
            {
                Key key = QteKeys[UnityEngine.Random.Range(0, QteKeys.Length)];
                if (hud != null) hud.ShowQte(KeyLabel(key), steps[i].label, i + 1, steps.Length);
                bool pressed = false, wrong = false;
                for (float t = 0f; t < window && !pressed && !wrong; t += Time.deltaTime)
                {
                    if (hud != null) hud.SetQteTime(1f - t / window);
#if UNITY_EDITOR
                    if (DebugAutoQte && t > 0.4f) pressed = true;
#endif
                    var kb = Keyboard.current;
                    if (kb != null && kb.anyKey.wasPressedThisFrame)
                    {
                        if (kb[key].wasPressedThisFrame) pressed = true;
                        else foreach (var k in QteKeys) if (kb[k].wasPressedThisFrame) wrong = true;
                    }
                    yield return null;
                }
                if (pressed)
                {
                    if (hud != null) hud.QteResult(true);
                    if (avatar != null && !string.IsNullOrEmpty(steps[i].animState)) avatar.PlayAction(steps[i].animState);
                    yield return new WaitForSeconds(steps[i].actionTime);
                    done = true;
                }
                else
                {
                    if (hud != null) hud.QteResult(false);
                    onFail?.Invoke();
                    yield return new WaitForSeconds(0.6f);
                }
            }
        }
        if (hud != null) hud.HideQte();
    }

    private static string KeyLabel(Key k) => k == Key.Space ? "ESPACIO" : k.ToString().ToUpper();
}
