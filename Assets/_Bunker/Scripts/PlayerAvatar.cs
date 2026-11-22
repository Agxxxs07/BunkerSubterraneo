using System.Collections;
using UnityEngine;

/// <summary>
/// Personaje visible del jugador (modelo de Blender con Armature).
/// Envía la velocidad al Animator, dispara la animación de interactuar, acuesta el modelo en el catre,
/// oculta el cuerpo en primera persona y, en tercera persona, lleva la linterna sujeta al chaleco.
/// </summary>
public class PlayerAvatar : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Transform model;
    [SerializeField] private Transform rightHand;
    [SerializeField] private Transform flashlightLight;
    [SerializeField] private Transform flashlightModel;
    [SerializeField] private float dampTime = 0.12f;

    [Header("Linterna en el chaleco (tercera persona)")]
    [SerializeField] private Vector3 vestOffset = new Vector3(-0.11f, 0.0f, 0.2f);
    [SerializeField] private float vestTilt = 8f;
    [SerializeField] private float vestModelScale = 1f;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int InteractId = Animator.StringToHash("Interact");
    private static readonly int LyingId = Animator.StringToHash("Acostado");
    private static readonly int PickupId = Animator.StringToHash("Recoger");

    private CharacterController controller;
    private Renderer[] renderers;
    private bool firstPerson;
    private bool lying;
    private Vector3 modelLocalPos;
    private Quaternion modelLocalRot;
    private Vector3 lightLocalPos, modelFlashLocalPos, modelFlashLocalScale;
    private Quaternion lightLocalRot, modelFlashLocalRot;
    private Transform chestBone;
    private bool vestWasApplied;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        renderers = model != null ? model.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
        if (model != null) { modelLocalPos = model.localPosition; modelLocalRot = model.localRotation; }
        if (flashlightLight != null) { lightLocalPos = flashlightLight.localPosition; lightLocalRot = flashlightLight.localRotation; }
        if (flashlightModel != null) { modelFlashLocalPos = flashlightModel.localPosition; modelFlashLocalRot = flashlightModel.localRotation; modelFlashLocalScale = flashlightModel.localScale; }
        if (animator != null && animator.isHuman)
            chestBone = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
        if (chestBone == null) chestBone = rightHand;
    }

    public void SetFirstPerson(bool value)
    {
        firstPerson = value;
        // En primera persona el cuerpo solo proyecta sombra, para no tapar la cámara
        foreach (var r in renderers)
            r.shadowCastingMode = value ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        if (value) RestoreFlashlight();
    }

    public const string ActBeber = "Beber";
    public const string ActPalanca = "Palanca";
    public const string ActArrodillarse = "Arrodillarse";
    public const string ActTrabajar = "TrabajarArrodillado";
    public const string ActLevantarse = "Levantarse";
    public const string ActApuntar = "ApuntarArrodillado";
    public const string ActRadio = "Radio";
    public const string ActEmpujar = "Empujar";
    public const string ActMuerte = "Muerte";
    public const string ActBostezo = "Bostezo";
    public const string ActLevantarseCama = "LevantarseCama";
    public const string ActSentarse = "Sentarse";
    public const string ActLevantarseSilla = "LevantarseSilla";

    public bool IsLying => lying;
    public bool Seated { get; set; }
    /// <summary>Velocidad forzada para el Animator en movimientos guionizados (-1 = usar la real).</summary>
    public float SpeedOverride { get; set; } = -1f;
    /// <summary>Hay una escena o acción guionizada en curso (bloquea inventario y linterna).</summary>
    public bool Busy { get; set; }

    /// <summary>Reproduce un estado del Animator por nombre si existe.</summary>
    public bool PlayAction(string state, float fade = 0.2f)
    {
        if (animator == null) return false;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return false;
        animator.CrossFadeInFixedTime(hash, fade);
        return true;
    }

    /// <summary>Reproduce al revés la animación de acostarse (de acostado a sentado).</summary>
    public void PlayGetUp()
    {
        if (animator == null) return;
        animator.SetBool(LyingId, false);
        int hash = Animator.StringToHash(ActLevantarseCama);
        if (animator.HasState(0, hash)) animator.CrossFade(hash, 0.1f, 0, 0.999f);
    }

    /// <summary>En las escenas guionizadas el cuerpo se ve aunque el jugador esté en primera persona.</summary>
    public void ForceVisible(bool visible)
    {
        if (visible)
            foreach (var r in renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        else SetFirstPerson(firstPerson);
    }

    public void PlayInteract() { if (animator != null && !lying) animator.SetTrigger(InteractId); }
    public void PlayPickup() { if (animator != null && !lying) animator.SetTrigger(PickupId); }

    /// <summary>Acuesta el modelo sobre el catre (bodyPoint) o lo devuelve a su lugar.</summary>
    public void SetLying(bool value, Transform bodyPoint = null)
    {
        if (value && lying) return;
        lying = value;
        HideFlashlightWhileLying(value);
        if (moveRoutine != null) StopCoroutine(moveRoutine);
        if (value)
        {
            if (animator != null) animator.SetBool(LyingId, true);
            foreach (var r in renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (model != null && bodyPoint != null) moveRoutine = StartCoroutine(MoveModel(bodyPoint.position, bodyPoint.rotation, true, 0.9f));
        }
        else
        {
            if (animator != null) { animator.SetBool(LyingId, false); animator.CrossFadeInFixedTime(LocomotionId, 0.4f); }
            if (model != null) moveRoutine = StartCoroutine(MoveModel(model.parent.TransformPoint(modelLocalPos), model.parent.rotation * modelLocalRot, false, 0.4f));
            SetFirstPerson(firstPerson);
        }
    }

    private Coroutine moveRoutine;
    private static readonly int LocomotionId = Animator.StringToHash("Locomocion");

    // Desliza el modelo entre su lugar en el jugador y el catre para que no se teletransporte.
    private IEnumerator MoveModel(Vector3 pos, Quaternion rot, bool toBed, float time)
    {
        Vector3 p0 = model.position; Quaternion r0 = model.rotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            float k = Mathf.SmoothStep(0f, 1f, t);
            model.SetPositionAndRotation(Vector3.Lerp(p0, pos, k), Quaternion.Slerp(r0, rot, k));
            yield return null;
        }
        if (toBed) model.SetPositionAndRotation(pos, rot);
        else { model.localPosition = modelLocalPos; model.localRotation = modelLocalRot; }
        moveRoutine = null;
    }

    private void Update()
    {
        if (animator == null) return;
        float speed = lying ? 0f : SpeedOverride >= 0f ? SpeedOverride : new Vector3(controller.velocity.x, 0f, controller.velocity.z).magnitude;
        animator.SetFloat(SpeedId, speed, dampTime, Time.deltaTime);
    }

    private void LateUpdate()
    {
        // En tercera persona la linterna va fija en el pecho y alumbra hacia donde mira el cuerpo
        bool bodyView = !firstPerson || Busy;
        if (!bodyView || lying || chestBone == null)
        {
            if (vestWasApplied && firstPerson && !lying) { RestoreFlashlight(); vestWasApplied = false; }
            return;
        }
        vestWasApplied = true;
        Quaternion body = Quaternion.Euler(vestTilt, transform.eulerAngles.y, 0f);
        Vector3 mount = chestBone.position + Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * vestOffset;
        if (flashlightLight != null) flashlightLight.SetPositionAndRotation(mount, body);
        if (flashlightModel != null)
        {
            // Misma orientación relativa linterna-luz que en primera persona; el cuerpo queda justo detrás del foco
            Quaternion rel = Quaternion.Inverse(lightLocalRot) * modelFlashLocalRot;
            flashlightModel.SetPositionAndRotation(mount - body * Vector3.forward * 0.05f, body * rel);
            flashlightModel.localScale = modelFlashLocalScale * vestModelScale;
        }
    }

    // Al dormir la linterna se guarda (sin modelo ni luz) y al levantarse vuelve a como estaba
    private bool flashModelWasActive, flashLightWasOn;
    private void HideFlashlightWhileLying(bool hide)
    {
        var lightComp = flashlightLight != null ? flashlightLight.GetComponent<Light>() : null;
        if (hide)
        {
            flashModelWasActive = flashlightModel != null && flashlightModel.gameObject.activeSelf;
            flashLightWasOn = lightComp != null && lightComp.enabled;
            if (flashlightModel != null) flashlightModel.gameObject.SetActive(false);
            if (lightComp != null) lightComp.enabled = false;
        }
        else
        {
            if (flashlightModel != null) flashlightModel.gameObject.SetActive(flashModelWasActive);
            if (lightComp != null) lightComp.enabled = flashLightWasOn;
        }
    }

    private void RestoreFlashlight()
    {
        if (flashlightLight != null) { flashlightLight.localPosition = lightLocalPos; flashlightLight.localRotation = lightLocalRot; }
        if (flashlightModel != null) { flashlightModel.localPosition = modelFlashLocalPos; flashlightModel.localRotation = modelFlashLocalRot; flashlightModel.localScale = modelFlashLocalScale; }
    }
}
