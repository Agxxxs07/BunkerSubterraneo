using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Inventario de 5 espacios. Teclas 1-5 eligen el objeto en la mano, G lo deja sobre la superficie
/// que se mira y Q usa el objeto (botiquín). La linterna no ocupa espacio: va en el chaleco (F).
/// </summary>
public class Inventory : MonoBehaviour
{
    public const int Slots = 5;

    [SerializeField] private Text hudText;
    [SerializeField] private Light flashlight;
    [SerializeField] private GameObject flashlightViewModel;
    [SerializeField] private InputActionReference toggleFlashlight;

    [Header("Objeto en la mano")]
    [SerializeField] private Transform firstPersonHold;
    [SerializeField] private Vector3 handOffset = new Vector3(0.02f, 0.06f, 0.04f);
    [SerializeField] private float dropReach = 3f;
    [SerializeField] private float medkitHeal = 25f;

    private readonly PickupItem[] slots = new PickupItem[Slots];
    private PlayerAvatar avatar;
    private ThirdPersonCamera thirdPerson;
    private Camera viewCamera;
    private Transform rightHand;
    private GameObject heldView;
    private int heldViewSlot = -1;

    public bool HasFlashlight { get; private set; }
    public int Selected { get; private set; }
    public PickupItem this[int i] => slots[i];
    public event Action Changed;

    private void OnEnable() { if (toggleFlashlight != null) toggleFlashlight.action.Enable(); }

    private void Start()
    {
        avatar = GetComponent<PlayerAvatar>();
        thirdPerson = GetComponent<ThirdPersonCamera>();
        viewCamera = GetComponentInChildren<Camera>();
        var anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman) rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        if (flashlight != null) flashlight.enabled = false;
        if (flashlightViewModel != null) flashlightViewModel.SetActive(false);
        if (hudText != null) hudText.text = "";
    }

    /// <summary>Guarda el objeto. Devuelve false si el inventario está lleno.</summary>
    public bool Add(PickupItem item)
    {
        if (item.Kind == ItemKind.Linterna)
        {
            HasFlashlight = true;
            if (flashlightViewModel != null) flashlightViewModel.SetActive(true);
            if (flashlight != null) flashlight.enabled = true;
            Notify("Linterna en el chaleco · F para encender o apagar");
            return true;
        }
        int free = Array.IndexOf(slots, null);
        if (free < 0) { Notify("Inventario lleno · deja algo con G"); return false; }
        slots[free] = item;
        if (slots[Selected] == null || free == Selected) Selected = free;
        Notify(item.ItemName + " guardado en el espacio " + (free + 1));
        Changed?.Invoke();
        return true;
    }

    public bool Has(ItemId id) => Count(id) > 0;

    public int Count(ItemId id)
    {
        int n = 0;
        foreach (var s in slots) if (s != null && s.Id == id) n++;
        return n;
    }

    /// <summary>Gasta un objeto (por ejemplo el filtro de repuesto al instalarlo).</summary>
    public bool Consume(ItemId id)
    {
        for (int i = 0; i < Slots; i++)
        {
            if (slots[i] == null || slots[i].Id != id) continue;
            Destroy(slots[i].gameObject);
            slots[i] = null;
            Changed?.Invoke();
            return true;
        }
        return false;
    }

    private void Update()
    {
        bool busy = avatar != null && (avatar.IsLying || avatar.Busy);
        if (!busy && HasFlashlight && flashlight != null && toggleFlashlight != null && toggleFlashlight.action.WasPressedThisFrame())
            flashlight.enabled = !flashlight.enabled;

        var kb = Keyboard.current;
        if (kb == null || busy || Cursor.lockState != CursorLockMode.Locked) return;
        for (int i = 0; i < Slots; i++)
            if (kb[Key.Digit1 + i].wasPressedThisFrame && Selected != i) { Selected = i; Changed?.Invoke(); }
        if (kb.gKey.wasPressedThisFrame) DropSelected();
        if (kb.qKey.wasPressedThisFrame) UseSelected();
    }

    private void DropSelected()
    {
        var item = slots[Selected];
        if (item == null) return;
        Vector3 place = transform.position + transform.forward * 0.8f + Vector3.up * 0.05f;
        int mask = ~(1 << 2);
        if (viewCamera != null && Physics.Raycast(viewCamera.transform.position, viewCamera.transform.forward, out RaycastHit hit, dropReach + 3f, mask, QueryTriggerInteraction.Ignore)
            && Vector3.Distance(hit.point, transform.position + Vector3.up) <= dropReach)
        {
            Vector3 from = hit.point + hit.normal * 0.05f + Vector3.up * 0.3f;
            if (Physics.Raycast(from, Vector3.down, out RaycastHit floor, 3f, mask, QueryTriggerInteraction.Ignore)) place = floor.point + Vector3.up * 0.02f;
        }
        else if (Physics.Raycast(place + Vector3.up, Vector3.down, out RaycastHit floor2, 3f, mask, QueryTriggerInteraction.Ignore)) place = floor2.point + Vector3.up * 0.02f;

        slots[Selected] = null;
        item.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        item.gameObject.SetActive(true);
        item.SetAvailable(true);
        Notify(item.ItemName + " dejado");
        Changed?.Invoke();
    }

    [Header("Consumibles")]
    [SerializeField] private float canFood = 35f;
    [SerializeField] private float bottleWater = 40f;
    private float nextUse;

    private void UseSelected()
    {
        var item = slots[Selected];
        if (item == null || Time.time < nextUse) return;
        var stats = GetComponent<SurvivalStats>();
        switch (item.Id)
        {
            case ItemId.Botiquin:
                if (stats == null || stats.Health >= 99f) { Notify("No necesitas el botiquín ahora"); return; }
                stats.Heal(medkitHeal);
                if (SurvivalDirector.Instance != null) SurvivalDirector.Instance.MedkitsUsed++;
                Notify("Botiquín usado · +" + medkitHeal + "% de salud");
                break;
            case ItemId.Lata:
                if (stats == null || stats.Hunger > 90f) { Notify("No tienes hambre ahora"); return; }
                stats.Eat(canFood);
                Notify("Comiste una lata · +" + canFood + " de hambre");
                break;
            case ItemId.Agua:
                if (stats == null || stats.Thirst > 90f) { Notify("No tienes sed ahora"); return; }
                stats.Drink(bottleWater);
                Notify("Bebiste agua · +" + bottleWater + " de sed");
                break;
            default:
                Notify(item.ItemName + " · se usa en las reparaciones");
                return;
        }
        Consume(item.Id);
        nextUse = Time.time + 2f;
        // Sentado no se reproduce la animación de pie para no levantarlo de la silla.
        if (avatar != null && !avatar.Seated) avatar.PlayAction(PlayerAvatar.ActBeber);
    }

    private void LateUpdate()
    {
        var item = slots[Selected];
        bool show = item != null && avatar != null && !avatar.IsLying;
        if (!show || heldViewSlot != Selected || (heldView != null && heldView.name != item.name + "_EnMano"))
        {
            if (heldView != null) Destroy(heldView);
            heldView = null; heldViewSlot = -1;
            if (show) { heldView = BuildView(item); heldViewSlot = Selected; }
        }
        if (heldView == null) return;

        bool tp = (thirdPerson != null && thirdPerson.IsThirdPerson) || (avatar != null && avatar.Busy);
        if (tp && rightHand != null)
            heldView.transform.SetPositionAndRotation(rightHand.position + rightHand.rotation * handOffset, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        else if (firstPersonHold != null)
            heldView.transform.SetPositionAndRotation(firstPersonHold.position, firstPersonHold.rotation);
    }

    // Copia solo la parte visual del objeto guardado (sin colisiones ni scripts).
    private static GameObject BuildView(PickupItem item)
    {
        bool wasActive = item.gameObject.activeSelf;
        item.gameObject.SetActive(false);
        var copy = Instantiate(item.gameObject);
        item.gameObject.SetActive(wasActive);
        copy.name = item.name + "_EnMano";
        foreach (var c in copy.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var b in copy.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(b);
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        foreach (var t in copy.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
        copy.transform.localScale = item.transform.lossyScale * item.HeldScale;
        copy.SetActive(true);
        return copy;
    }

    private static void Notify(string msg)
    {
        if (BunkerStateManager.Instance != null) BunkerStateManager.Instance.Notify(msg);
    }
}
