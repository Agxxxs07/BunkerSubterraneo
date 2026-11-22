using System.Collections;
using UnityEngine;

/// <summary>Rata que corretea cerca de la despensa. Con el spray en el inventario, E la ahuyenta.</summary>
public class Rat : Interactable
{
    [SerializeField] private float speed = 0.9f;
    [SerializeField] private float wanderRadius = 1.2f;
    [SerializeField] private float sprayRadius = 2.5f;

    private RatsEvent owner;
    private Transform[] points;
    private Vector3 target;
    private bool fleeing;

    public override InteractAnim Anim => InteractAnim.Ninguna;
    public override bool CanInteract => !fleeing;
    public override string Prompt => "E · Rociar spray (alcanza a las ratas cercanas)";

    public void Init(RatsEvent e, Transform[] spawnPoints) { owner = e; points = spawnPoints; PickTarget(); }

    private void PickTarget()
    {
        var p = points[Random.Range(0, points.Length)].position;
        target = p + new Vector3(Random.Range(-wanderRadius, wanderRadius), 0f, Random.Range(-wanderRadius, wanderRadius));
        target.y = transform.position.y;
    }

    private void Update()
    {
        if (fleeing) return;
        Vector3 to = target - transform.position; to.y = 0f;
        if (to.magnitude < 0.1f) { if (Random.value < 0.02f) PickTarget(); return; }
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 8f * Time.deltaTime);
        transform.position += transform.forward * speed * Time.deltaTime;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (fleeing) return;
        if (player.Inventory == null || !player.Inventory.Has(ItemId.Spray))
        {
            BunkerStateManager.Instance?.Notify("Necesitas el spray para ahuyentarlas");
            return;
        }
        StartCoroutine(Spray(player));
    }

    private static IEnumerator StandUp(PlayerActions actions, FirstPersonController fpc)
    {
        yield return new WaitForSeconds(0.4f);
        actions.Avatar?.PlayAction(PlayerAvatar.ActLevantarse);
        yield return new WaitForSeconds(1.2f);
        if (fpc != null) fpc.InputEnabled = true;
    }

    private IEnumerator Spray(PlayerInteractor player)
    {
        fleeing = true;
        var actions = player.GetComponent<PlayerActions>();
        var fpc = player.GetComponent<FirstPersonController>();
        if (fpc != null) fpc.InputEnabled = false;
        yield return actions.FaceTowards(transform.position, 0.2f);
        // En primera persona no se arrodilla: la cámara quedaría dentro del cuerpo.
        var tpc = player.GetComponent<ThirdPersonCamera>();
        bool kneel = tpc != null && tpc.IsThirdPerson;
        if (kneel)
        {
            actions.Avatar?.PlayAction(PlayerAvatar.ActArrodillarse);
            yield return new WaitForSeconds(0.8f);
            actions.Avatar?.PlayAction(PlayerAvatar.ActApuntar);
        }
        SpawnCloud(player.transform.position + player.transform.forward * 0.8f + Vector3.up * 0.3f, player.transform.forward);
        yield return new WaitForSeconds(0.5f);

        // La nube alcanza a todas las ratas dentro del radio, no solo a la que se apuntó.
        Vector3 center = Vector3.Lerp(player.transform.position, transform.position, 0.6f);
        foreach (var r in FindObjectsByType<Rat>(FindObjectsSortMode.None))
        {
            if (r == this || r.fleeing) continue;
            Vector3 d = r.transform.position - center; d.y = 0f;
            if (d.magnitude <= sprayRadius) r.StartCoroutine(r.Flee(player.transform.position));
        }
        StartCoroutine(Flee(player.transform.position));
        yield return new WaitForSeconds(0.4f);
        if (kneel) actions.StartCoroutine(StandUp(actions, fpc));
        else if (fpc != null) fpc.InputEnabled = true;
    }

    private IEnumerator Flee(Vector3 from)
    {
        fleeing = true;
        yield return new WaitForSeconds(Random.Range(0f, 0.25f));
        Vector3 away = transform.position - from; away.y = 0f;
        transform.rotation = Quaternion.LookRotation(away.sqrMagnitude > 0.01f ? away : transform.forward);
        for (float t = 0f; t < 0.8f; t += Time.deltaTime)
        {
            transform.position += transform.forward * speed * 3f * Time.deltaTime;
            transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.2f, t / 0.8f);
            yield return null;
        }
        owner?.OnRatGone(this);
        Destroy(gameObject);
    }

    private static void SpawnCloud(Vector3 pos, Vector3 dir)
    {
        var go = new GameObject("Nube_Spray");
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.loop = false; main.duration = 0.6f; main.startLifetime = 1.6f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f); main.startColor = new Color(0.85f, 0.95f, 0.85f, 0.35f); main.gravityModifier = 0.02f;
        var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.05f;
        var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.5f));
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var mat = Resources.Load<Material>("MAT_ParticulaAire");
        if (mat != null) go.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        ps.Play();
        Destroy(go, 3f);
    }
}
