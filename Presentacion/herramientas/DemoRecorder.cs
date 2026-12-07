using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Herramienta de presentación: juega una partida completa (Acto 1 y Acto 2) y guarda cuadros JPG
/// de los momentos clave en Presentacion/frames para armar el video resumen.
/// Camina con rutas calculadas sobre una rejilla para no chocar con muros ni muebles.
/// Se agrega en modo Play desde el editor; no forma parte del juego.
/// </summary>
public class DemoRecorder : MonoBehaviour
{
    const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    const float Cell = 0.25f, MinX = -1f, MinZ = -1f;
    const int GW = 172, GH = 92;
    const float WalkSpeed = 3.0f, RunSpeed = 5.5f, Accel = 10f;

    public bool Done { get; private set; }
    public string Log => log.ToString();

    bool rec;
    int frame;
    string dir;
    readonly StringBuilder log = new StringBuilder();
    readonly StringBuilder captions = new StringBuilder();
    RenderTexture rt;
    Texture2D outTex;
    Vector3 vel;
    float pitch = 10f, pitchTarget = 10f;
    bool keepHealth = true;
    bool[] free;
    int[] clearance;

    GameObject player;
    CharacterController cc;
    PlayerInteractor pi;
    PlayerActions actions;
    PlayerAvatar avatar;
    FirstPersonController fpc;
    ThirdPersonCamera tpc;
    Inventory inv;
    SurvivalStats stats;

    void Start()
    {
        dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Presentacion/frames"));
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "*.jpg")) File.Delete(f);
        rt = new RenderTexture(1280, 720, 0);
        outTex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        Time.captureFramerate = 30;
        player = GameObject.FindWithTag("Player");
        cc = player.GetComponent<CharacterController>();
        pi = player.GetComponent<PlayerInteractor>();
        actions = player.GetComponent<PlayerActions>();
        avatar = player.GetComponent<PlayerAvatar>();
        fpc = player.GetComponent<FirstPersonController>();
        tpc = player.GetComponent<ThirdPersonCamera>();
        inv = player.GetComponent<Inventory>();
        stats = player.GetComponent<SurvivalStats>();
        PlayerActions.DebugAutoQte = true;
        StartCoroutine(Capture());
        StartCoroutine(KeepAlive());
        StartCoroutine(Safe(Run()));
    }

    IEnumerator Safe(IEnumerator body)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(body);
        while (stack.Count > 0)
        {
            var top = stack.Peek();
            object cur;
            try
            {
                if (!top.MoveNext()) { stack.Pop(); continue; }
                cur = top.Current;
            }
            catch (Exception e) { log.AppendLine("ERROR " + e); break; }
            if (cur is IEnumerator nested) { stack.Push(nested); continue; }
            yield return cur;
        }
        rec = false;
        if (avatar != null) avatar.SpeedOverride = -1f;
        Time.timeScale = 1f;
        Time.captureFramerate = 0;
        PlayerActions.DebugAutoQte = false;
        if (fpc != null) fpc.InputEnabled = true;
        File.WriteAllText(Path.Combine(dir, "captions.txt"), captions.ToString());
        File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
        Done = true;
    }

    IEnumerator Capture()
    {
        var wait = new WaitForEndOfFrame();
        while (!Done)
        {
            yield return wait;
            if (!rec) continue;
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            float aspect = (float)shot.width / shot.height, target = 16f / 9f;
            Vector2 scale = Vector2.one, offset = Vector2.zero;
            if (aspect > target) { scale.x = target / aspect; offset.x = (1f - scale.x) / 2f; }
            else { scale.y = aspect / target; offset.y = (1f - scale.y) / 2f; }
            Graphics.Blit(shot, rt, scale, offset);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            outTex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); outTex.Apply();
            RenderTexture.active = prev;
            Destroy(shot);
            File.WriteAllBytes(Path.Combine(dir, "f_" + frame.ToString("00000") + ".jpg"), outTex.EncodeToJPG(88));
            frame++;
        }
    }

    // Mantiene al personaje con vida, sin eventos al azar y sin que el mouse real interfiera.
    IEnumerator KeepAlive()
    {
        while (!Done)
        {
            var ed = BunkerEventDirector.Instance;
            if (ed != null) ((List<float>)Get(ed, "schedule")).Clear();
            if (stats != null && stats.Active)
            {
                if (keepHealth) Set(stats, "Health", 100f);
                Set(stats, "Radiation", 0f);
                if (stats.Hunger < 65f) Set(stats, "Hunger", 80f);
                if (stats.Thirst < 50f) Set(stats, "Thirst", 70f);
                if (stats.Energy < 60f) Set(stats, "Energy", 75f);
            }
            if (fpc != null && fpc.InputEnabled) fpc.InputEnabled = false;
            pitch = Mathf.MoveTowards(pitch, pitchTarget, 12f * Time.deltaTime);
            if (tpc != null && tpc.IsThirdPerson) Set(fpc, "pitch", pitch);
            yield return null;
        }
    }

    void Rec(bool on, string caption = null)
    {
        rec = on;
        Time.timeScale = on ? 1f : 4f;
        if (on && caption != null) captions.AppendLine(frame + "|" + caption);
        log.AppendLine((on ? "REC " : "SKIP ") + frame + " " + caption);
    }
    void Caption(string text) { captions.AppendLine(frame + "|" + text); }

    static object Get(object o, string name)
    {
        var t = o.GetType();
        var f = t.GetField(name, Any); if (f != null) return f.GetValue(o);
        var p = t.GetProperty(name, Any); return p != null ? p.GetValue(o, null) : null;
    }
    static void Set(object o, string name, object v)
    {
        var t = o.GetType();
        var f = t.GetField(name, Any); if (f != null) { f.SetValue(o, v); return; }
        var p = t.GetProperty(name, Any); if (p != null) p.GetSetMethod(true).Invoke(o, new[] { v });
        else throw new MissingMemberException(t.Name, name);
    }
    static object Call(object o, string name, params object[] args)
    {
        foreach (var m in o.GetType().GetMethods(Any))
            if (m.Name == name && m.GetParameters().Length == args.Length) return m.Invoke(o, args);
        throw new MissingMethodException(o.GetType().Name, name);
    }
    static Coroutine Co(MonoBehaviour host, string name, params object[] args)
    {
        return host.StartCoroutine((IEnumerator)Call(host, name, args));
    }
    static T Find<T>(string name) where T : Component
    {
        foreach (var c in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.name == name) return c;
        throw new Exception("No encontrado: " + name);
    }
    static T FindEvent<T>() where T : Component => FindFirstObjectByType<T>(FindObjectsInactive.Include);

    IEnumerator Wait(float s) { yield return new WaitForSeconds(s); }

    IEnumerator Idle()
    {
        float t = 0f;
        while ((actions.InScene || avatar.Busy) && t < 40f) { t += Time.deltaTime; yield return null; }
        yield return new WaitForSeconds(0.3f);
    }

    // ---------- Manos: solo se sostiene un objeto cuando se usa ----------
    void Hands(ItemId id)
    {
        for (int i = 0; i < Inventory.Slots; i++)
            if (id == ItemId.Ninguno ? inv[i] == null : inv[i] != null && inv[i].Id == id) { Set(inv, "Selected", i); return; }
    }
    void EmptyHands() { Hands(ItemId.Ninguno); }

    // ---------- Navegación ----------
    void BuildGrid()
    {
        bool was = cc.enabled; cc.enabled = false;
        free = new bool[GW * GH];
        int mask = ~(1 << 2);
        for (int x = 0; x < GW; x++)
            for (int z = 0; z < GH; z++)
            {
                Vector3 p = CellPos(x, z);
                free[x + z * GW] = !Physics.CheckCapsule(new Vector3(p.x, 0.42f, p.z), new Vector3(p.x, 1.6f, p.z), 0.34f, mask, QueryTriggerInteraction.Ignore);
            }
        cc.enabled = was;
        clearance = new int[GW * GH];
        var q = new Queue<int>();
        for (int i = 0; i < free.Length; i++) { if (!free[i]) { clearance[i] = 0; q.Enqueue(i); } else clearance[i] = 99; }
        while (q.Count > 0)
        {
            int c = q.Dequeue(); int cx = c % GW, cz = c / GW;
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                {
                    int nx = cx + dx, nz = cz + dz; if (nx < 0 || nz < 0 || nx >= GW || nz >= GH) continue;
                    int n = nx + nz * GW; if (clearance[n] > clearance[c] + 1) { clearance[n] = clearance[c] + 1; q.Enqueue(n); }
                }
        }
    }
    static Vector3 CellPos(int x, int z) => new Vector3(MinX + (x + 0.5f) * Cell, 0f, MinZ + (z + 0.5f) * Cell);
    static void ToCell(Vector3 p, out int x, out int z)
    {
        x = Mathf.Clamp(Mathf.FloorToInt((p.x - MinX) / Cell), 0, GW - 1);
        z = Mathf.Clamp(Mathf.FloorToInt((p.z - MinZ) / Cell), 0, GH - 1);
    }
    int NearestFree(int x, int z)
    {
        int best = -1, bd = int.MaxValue;
        for (int r = 0; r < 12 && best < 0; r++)
            for (int dx = -r; dx <= r; dx++) for (int dz = -r; dz <= r; dz++)
                {
                    int nx = x + dx, nz = z + dz; if (nx < 0 || nz < 0 || nx >= GW || nz >= GH) continue;
                    int n = nx + nz * GW; if (!free[n]) continue;
                    int d = dx * dx + dz * dz; if (d < bd) { bd = d; best = n; }
                }
        return best;
    }
    bool LineFree(Vector3 a, Vector3 b)
    {
        float len = Vector3.Distance(a, b); int steps = Mathf.CeilToInt(len / (Cell * 0.5f));
        for (int i = 0; i <= steps; i++)
        {
            ToCell(Vector3.Lerp(a, b, i / (float)Mathf.Max(1, steps)), out int x, out int z);
            int n = x + z * GW; if (!free[n] || clearance[n] < 2) return false;
        }
        return true;
    }
    List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        BuildGrid();
        ToCell(from, out int sx, out int sz); ToCell(to, out int tx, out int tz);
        int s = NearestFree(sx, sz), t = NearestFree(tx, tz);
        if (s < 0 || t < 0) return null;
        var g = new float[GW * GH]; var came = new int[GW * GH]; var closed = new bool[GW * GH];
        for (int i = 0; i < g.Length; i++) { g[i] = float.MaxValue; came[i] = -1; }
        var open = new List<int> { s }; var f = new Dictionary<int, float>(); g[s] = 0; f[s] = 0;
        while (open.Count > 0)
        {
            int bi = 0; for (int i = 1; i < open.Count; i++) if (f[open[i]] < f[open[bi]]) bi = i;
            int c = open[bi]; open.RemoveAt(bi);
            if (c == t) break;
            if (closed[c]) continue; closed[c] = true;
            int cx = c % GW, cz = c / GW;
            for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cx + dx, nz = cz + dz; if (nx < 0 || nz < 0 || nx >= GW || nz >= GH) continue;
                    int n = nx + nz * GW; if (!free[n] || closed[n]) continue;
                    if (dx != 0 && dz != 0 && (!free[cx + dx + cz * GW] || !free[cx + (cz + dz) * GW])) continue;
                    float wall = clearance[n] >= 3 ? 0f : (3 - clearance[n]) * 1.5f;
                    float ng = g[c] + ((dx != 0 && dz != 0) ? 1.414f : 1f) + wall;
                    if (ng < g[n])
                    {
                        g[n] = ng; came[n] = c;
                        float h = Mathf.Sqrt((nx - tx) * (nx - tx) + (nz - tz) * (nz - tz));
                        f[n] = ng + h; open.Add(n);
                    }
                }
        }
        if (came[t] < 0 && t != s) return null;
        var cells = new List<Vector3>();
        for (int c = t; c >= 0; c = came[c]) { int cx = c % GW, cz = c / GW; cells.Add(CellPos(cx, cz)); if (c == s) break; }
        cells.Reverse();
        ToCell(to, out int gx, out int gz);
        if (free[gx + gz * GW]) cells[cells.Count - 1] = new Vector3(to.x, 0f, to.z);
        else log.AppendLine("destino ocupado, se usa el punto libre más cercano a " + to.x + "," + to.z);
        Vector3 end = cells[cells.Count - 1];
        // Recorta la ruta a segmentos rectos con visibilidad libre.
        var path = new List<Vector3>(); Vector3 anchor = new Vector3(from.x, 0f, from.z);
        int k = 0;
        while (k < cells.Count - 1)
        {
            int far = k + 1;
            for (int j = cells.Count - 1; j > k + 1; j--) if (LineFree(anchor, cells[j])) { far = j; break; }
            path.Add(cells[far]); anchor = cells[far]; k = far;
        }
        if (path.Count == 0) path.Add(end);
        return path;
    }

    IEnumerator Go(float x, float z, bool run = false, float stop = 0.12f)
    {
        yield return Idle();
        Vector3 goal = new Vector3(x, 0f, z);
        var path = FindPath(player.transform.position, goal);
        if (path == null) { log.AppendLine("sin ruta a " + x + "," + z); path = new List<Vector3> { goal }; }
        float top = run ? RunSpeed : WalkSpeed;
        int repaths = 0;
        for (int i = 0; i < path.Count; i++)
        {
            bool last = i == path.Count - 1;
            float stuck = 0f;
            while (true)
            {
                Vector3 pos = player.transform.position; pos.y = 0f;
                Vector3 to = path[i] - pos; float d = to.magnitude;
                if (d < (last ? stop : 0.4f)) break;
                Quaternion face = Quaternion.LookRotation(to / d);
                player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, face, 300f * Time.deltaTime);
                float ang = Quaternion.Angle(player.transform.rotation, face);
                float spd = top * Mathf.Clamp01(1f - (ang - 25f) / 70f);
                if (last) spd = Mathf.Min(spd, Mathf.Max(0.7f, d * 2.2f));
                vel = Vector3.MoveTowards(vel, player.transform.forward * spd, Accel * Time.deltaTime);
                Vector3 before = player.transform.position;
                cc.Move(vel * Time.deltaTime);
                avatar.SpeedOverride = vel.magnitude;
                stuck = (player.transform.position - before).magnitude < 0.002f && spd > 0.3f ? stuck + Time.deltaTime : 0f;
                if (stuck > 1.2f)
                {
                    if (repaths++ < 2)
                    {
                        log.AppendLine("ruta recalculada hacia " + x + "," + z);
                        path = FindPath(player.transform.position, goal) ?? new List<Vector3> { goal };
                        i = -1; break;
                    }
                    log.AppendLine("atascado cerca de " + x + "," + z); i = path.Count; break;
                }
                yield return null;
            }
        }
        while (vel.sqrMagnitude > 0.0025f)
        {
            vel = Vector3.MoveTowards(vel, Vector3.zero, Accel * 1.4f * Time.deltaTime);
            cc.Move(vel * Time.deltaTime);
            avatar.SpeedOverride = vel.magnitude;
            yield return null;
        }
        vel = Vector3.zero;
        avatar.SpeedOverride = -1f;
    }

    IEnumerator Face(Vector3 p, float speed = 220f)
    {
        Vector3 to = p - player.transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.001f) yield break;
        Quaternion face = Quaternion.LookRotation(to);
        while (Quaternion.Angle(player.transform.rotation, face) > 1f)
        {
            player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, face, speed * Time.deltaTime);
            yield return null;
        }
    }

    // Mirar alrededor como un jugador: girar despacio a un lado y volver.
    IEnumerator LookAround(float degrees, float hold = 0.5f)
    {
        Quaternion start = player.transform.rotation;
        Quaternion side = start * Quaternion.Euler(0f, degrees, 0f);
        while (Quaternion.Angle(player.transform.rotation, side) > 1f) { player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, side, 70f * Time.deltaTime); yield return null; }
        yield return new WaitForSeconds(hold);
        while (Quaternion.Angle(player.transform.rotation, start) > 1f) { player.transform.rotation = Quaternion.RotateTowards(player.transform.rotation, start, 90f * Time.deltaTime); yield return null; }
    }

    // Recoge del piso agachándose; de una repisa o mesa, solo estira la mano.
    IEnumerator Take(Interactable target)
    {
        yield return Idle();
        yield return Face(target.transform.position);
        yield return new WaitForSeconds(0.25f);
        if (target.transform.position.y < 0.45f)
            yield return Co(pi, "PickupRoutine", target);
        else
        {
            avatar.PlayInteract();
            yield return new WaitForSeconds(0.55f);
            target.Interact(pi);
            yield return new WaitForSeconds(0.9f);
        }
        EmptyHands();
        yield return new WaitForSeconds(0.3f);
    }

    IEnumerator Run()
    {
        for (int i = 0; i < 10; i++) yield return null;
        var clock = SurvivalClock.Instance;
        var director = SurvivalDirector.Instance;
        var radio = RadioStation.Instance;
        EmptyHands();
        // El reloj del modo demo corre muy rápido para grabar: se frena y el tiempo se adelanta a mano.
        Set(clock, "demoDayLengthSeconds", 3600f);
        Set(radio, "windowHours", 24f);

        // ---------------- ACTO 1 ----------------
        Rec(true, "ACTO 1 · Alarma: hay 3 minutos para sellar el búnker");
        yield return Wait(1.2f);
        yield return LookAround(-35f, 0.3f);
        yield return Go(3.9f, 2.15f, true);
        Caption("Cofre de suministros");
        var chest = Find<ChestInteractable>("Cofre_Suministros");
        yield return Face(chest.transform.position);
        yield return Co(pi, "PickupRoutine", chest);
        yield return Wait(0.4f);
        Caption("La linterna va al chaleco");
        yield return Take(Find<PickupItem>("PF_Linterna"));
        Caption("Botiquín, llave inglesa y caja de herramientas al inventario");
        yield return Take(Find<PickupItem>("Botiquin_Cofre"));
        yield return Take(Find<PickupItem>("PF_LlaveInglesa"));
        yield return Take(Find<PickupItem>("PF_CajaHerramientas"));
        pitchTarget = 6f;
        yield return Go(4.5f, 8.5f, true);
        Caption("Pasillo hecho con el kit modular y los arcos de Geometry Nodes");
        yield return Go(25.7f, 10f, true);
        var door = Find<DoorInteraction>("Zona_Trigger_Puerta");
        Caption("La puerta blindada gira sobre su bisagra");
        yield return Face(new Vector3(28.4f, 0f, 10.2f));
        avatar.PlayInteract();
        yield return Co(door, "OpenRoutine");
        yield return Wait(0.3f);
        yield return Go(30.8f, 11.4f);
        yield return Go(29.4f, 12.6f);
        Caption("Botón de seguridad de la Cámara B");
        Find<RedButton>("Boton_Seguridad").Interact(pi);
        yield return Wait(0.5f);
        yield return Idle();
        clock.SetDemoMode(true);
        var lockZone = Find<ChamberLock>("Zona_Cierre_CamaraB");
        Set(lockZone, "actions", actions);
        yield return Go(30.4f, 10.4f);
        Caption("Cerrar desde dentro: volante y cerrojo");
        yield return Co(lockZone, "LockScene");
        yield return Idle();
        yield return Wait(0.8f);
        Rec(false);
        Set(FindEvent<AttackCountdown>(), "Remaining", 2f);
        yield return Wait(1.6f);
        Rec(true, "Impacto: el búnker resiste");
        yield return Wait(4.5f);
        Rec(false);
        float guard = 0f;
        while (!clock.Running && guard < 60f) { guard += Time.deltaTime; yield return null; }
        pitchTarget = 10f;

        // ---------------- ACTO 2 ----------------
        Rec(true, "ACTO 2 · Sobrevivir: hambre, sed, energía y radiación");
        yield return Wait(3.5f);
        yield return LookAround(40f, 0.4f);
        yield return Go(38.3f, 14f);
        Caption("Toma una botella de agua: va al inventario");
        yield return Take(Find<SupplyStation>("Repisa_11"));
        Set(stats, "Thirst", 55f);
        Hands(ItemId.Agua);
        yield return Wait(0.6f);
        Caption("Q: beber");
        Call(inv, "UseSelected");
        yield return Wait(2.6f);
        EmptyHands();
        keepHealth = false;
        Set(stats, "Health", 68f);
        yield return Wait(0.8f);
        Hands(ItemId.Botiquin);
        yield return Wait(0.7f);
        Caption("Q: usar el botiquín (+25% de salud)");
        Call(inv, "UseSelected");
        yield return Wait(2.6f);
        EmptyHands();
        keepHealth = true;
        yield return Go(35.6f, 12.5f);
        Caption("Sentarse a descansar");
        var seat = Find<Seat>("Silla_Comedor_2");
        seat.Interact(pi);
        yield return Wait(4.5f);
        yield return Co(seat, "StandUp");
        yield return Idle();

        // Radio: primera señal y respuesta
        radio.ForceBroadcast();
        guard = 0f;
        while (!radio.Broadcasting && guard < 3f) { guard += Time.deltaTime; yield return null; }
        yield return Wait(1.5f);
        yield return Face(radio.transform.position);
        Caption("La radio recibe una señal");
        yield return Go(32.4f, 17.6f);
        Caption("Escuchar la radio: Faro-7 da una frecuencia");
        radio.Interact(pi);
        yield return Wait(0.5f);
        yield return Idle();
        yield return Wait(0.6f);
        Caption("Responder: sintonizar la frecuencia en el dial");
        radio.Interact(pi);
        yield return Wait(0.5f);
        yield return Idle();
        Rec(false);
        log.AppendLine("radio hito " + radio.Milestone);

        // Emergencia: filtro de aire
        clock.AdvanceHours(9f);
        yield return Go(37.5f, 7f);
        var filter = FindEvent<AirFilterEvent>();
        filter.Trigger();
        Rec(true, "Emergencia: el filtro de aire se tapó");
        yield return Wait(1.4f);
        yield return LookAround(-50f, 0.4f);
        Caption("Busca un filtro de repuesto");
        yield return Go(37.4f, 4f);
        yield return Go(34.5f, 1.9f);
        yield return Take(Find<PickupItem>("Filtro_Repuesto_1"));
        Hands(ItemId.Filtro);
        yield return Wait(0.4f);
        yield return Go(37.4f, 6f);
        yield return Go(38.3f, 10f);
        Caption("Cambiar el filtro: quitar la rejilla, sacar el viejo, poner el nuevo");
        Find<EventInteractable>("Rejilla_Aire").Interact(pi);
        yield return Wait(0.5f);
        guard = 0f;
        while (filter.Active && guard < 25f) { guard += Time.deltaTime; yield return null; }
        yield return Idle();
        EmptyHands();
        yield return Wait(0.6f);
        Rec(false);

        // Tubería rota: llave inglesa y caja de herramientas
        yield return Go(31f, 6f);
        var pipe = FindEvent<PipeLeakEvent>();
        pipe.Trigger();
        Rec(true, "Emergencia: se rompió una tubería");
        yield return Wait(1.2f);
        yield return Face(new Vector3(28.6f, 0f, 3.2f));
        Hands(ItemId.LlaveInglesa);
        yield return Wait(0.3f);
        yield return Go(29.9f, 4.2f);
        Caption("Reparar con la llave inglesa y la caja de herramientas");
        Find<EventInteractable>("Tuberia_Agua").Interact(pi);
        yield return Wait(0.5f);
        guard = 0f;
        while (pipe.Active && guard < 25f) { guard += Time.deltaTime; yield return null; }
        yield return Idle();
        EmptyHands();
        yield return Wait(0.6f);
        Rec(false);

        // Ratas
        yield return Go(32.2f, 17.7f);
        yield return Take(Find<PickupItem>("Spray_Insecticida"));
        yield return Go(35.5f, 13.5f);
        var rats = FindEvent<RatsEvent>();
        rats.Trigger();
        yield return Wait(1.2f);
        Rec(true, "Ratas en la despensa");
        guard = 0f;
        bool sprayed = false;
        while (rats.Active && guard < 30f)
        {
            Rat r = NearestRat();
            if (r == null) { yield return Wait(0.5f); guard += 0.5f; continue; }
            Hands(ItemId.Spray);
            Vector3 rp = r.transform.position, me = player.transform.position; me.y = rp.y;
            Vector3 stand = rp + (me - rp).normalized * 1.4f;
            yield return Go(stand.x, stand.z);
            r = NearestRat();
            if (r == null) continue;
            yield return Face(r.transform.position);
            yield return Wait(0.3f);
            if (!sprayed) { Caption("Spray: ahuyenta a las ratas cercanas"); sprayed = true; }
            r.Interact(pi);
            yield return Wait(2.2f);
            guard += 3f;
            if (guard > 9f) Rec(false);
        }
        EmptyHands();
        Rec(false);

        // Apagón
        yield return Go(35.5f, 9.5f);
        var outage = FindEvent<PowerOutageEvent>();
        outage.Trigger();
        Rec(true, "Apagón: se encienden las luces de emergencia");
        yield return Wait(1.5f);
        yield return Go(37.6f, 5.5f);
        yield return Go(36.6f, 2.7f);
        Caption("Arrancar el generador");
        Find<EventInteractable>("Generador").Interact(pi);
        yield return Wait(0.5f);
        guard = 0f;
        while (outage.Active && guard < 25f) { guard += Time.deltaTime; yield return null; }
        yield return Idle();
        yield return Wait(0.8f);
        Rec(false);

        // Primera persona
        yield return Go(37f, 6f);
        tpc.SetThirdPerson(false);
        Set(fpc, "pitch", 0f);
        Rec(true, "Tecla V: vista en primera persona");
        yield return Go(33f, 13.8f);
        Rec(false);
        tpc.SetThirdPerson(true);

        // Radio: confirmación del rescate
        clock.AdvanceHours(4f);
        radio.ForceBroadcast();
        guard = 0f;
        while (!radio.Broadcasting && guard < 3f) { guard += Time.deltaTime; yield return null; }
        log.AppendLine("confirmacion emitiendo=" + radio.Broadcasting);
        yield return Wait(1f);
        yield return Go(32.4f, 17.6f);
        Rec(true, "Confirmación por radio: el rescate llega mañana a las 10:00");
        radio.Interact(pi);
        yield return Wait(0.5f);
        yield return Idle();
        Rec(false);
        log.AppendLine("radio hito " + radio.Milestone + " hora " + clock.Hour + " dia " + clock.Day);

        // Dormir
        float toNight = 22f - clock.Hour; if (toNight > 0f) clock.AdvanceHours(toNight);
        yield return Go(30.6f, 16.1f);
        var bed = Find<Bed>("Cama_Catre");
        Rec(true, "Dormir: el tiempo avanza hasta la mañana");
        bed.Interact(pi);
        yield return Wait(6f);
        Rec(false);
        guard = 0f;
        while (bed.Occupied && guard < 60f) { guard += Time.deltaTime; clock.AdvanceHours(0.08f); yield return null; }
        yield return Idle();
        log.AppendLine("desperto dia " + clock.Day + " hora " + clock.Hour);

        // Esperar el rescate
        yield return Go(33.5f, 12.5f);
        float rescueAt = (clock.TotalDays - 1) * 24f + 10f;
        float left = rescueAt - clock.AbsoluteHours - 0.4f;
        if (left > 0f) clock.AdvanceHours(left);
        yield return Face(new Vector3(28.4f, 0f, 10.2f));
        clock.AdvanceHours(0.45f);
        Rec(true, "Final: llega el rescate (uno de los 3 finales)");
        guard = 0f;
        while (!director.Ended && guard < 20f) { guard += Time.deltaTime; yield return null; }
        yield return Wait(11f);
        Rec(false);
        log.AppendLine("FIN frames=" + frame + " hito " + radio.Milestone);
    }

    Rat NearestRat()
    {
        Rat best = null; float bd = float.MaxValue;
        foreach (var r in FindObjectsByType<Rat>(FindObjectsSortMode.None))
        {
            if (!r.CanInteract) continue;
            float d = (r.transform.position - player.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = r; }
        }
        return best;
    }
}
