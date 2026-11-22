using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interfaz del Acto 2, creada en código dentro del Canvas: reloj, barras, inventario,
/// teclas rápidas (QTE), dial de la radio y subtítulos.
/// </summary>
public class SurvivalHUD : MonoBehaviour
{
    public static SurvivalHUD Instance { get; private set; }

    [SerializeField] private Font font;
    [SerializeField] private SurvivalStats stats;
    [SerializeField] private Inventory inventory;
    [SerializeField] private GameObject countdownToHide;

    private RectTransform root;
    private GameObject barsPanel, hotbarPanel;
    private Text clockText;
    private Image[] bars;
    private Text[] barLabels;
    private GameObject radiationRow;
    private Image[] slotBg;
    private Text[] slotText;
    private GameObject qtePanel;
    private Text qteKey, qteLabel, qteStep;
    private Image qteTimer;
    private GameObject dialPanel;
    private Text dialText;
    private Image dialMarker, dialTarget;
    private Text subtitle;
    private float subtitleUntil;

    private static readonly string[] BarNames = { "SALUD", "HAMBRE", "SED", "ENERGÍA", "RADIACIÓN" };
    private static readonly Color[] BarColors =
    {
        new Color(0.85f, 0.18f, 0.16f), new Color(0.95f, 0.6f, 0.15f), new Color(0.25f, 0.6f, 0.95f),
        new Color(0.95f, 0.85f, 0.25f), new Color(0.45f, 0.95f, 0.3f)
    };

    private void Awake()
    {
        Instance = this;
        root = (RectTransform)transform;
        Build();
        SetVisible(false);
    }

    private void Start() { RefreshSlots(); }

    private void OnEnable() { if (inventory != null) inventory.Changed += RefreshSlots; }
    private void OnDisable() { if (inventory != null) inventory.Changed -= RefreshSlots; }

    public void SetVisible(bool v)
    {
        clockText.gameObject.SetActive(v);
        barsPanel.SetActive(v);
        RefreshSlots();
        if (countdownToHide != null && v) countdownToHide.SetActive(false);
    }

    private void Update()
    {
        var clock = SurvivalClock.Instance;
        if (clock != null && (clock.Running || clock.TotalDays > 0)) clockText.text = clock.Label + (clock.DemoMode ? "  [DEMO]" : "");
        if (stats != null)
        {
            float[] v = { stats.Health, stats.Hunger, stats.Thirst, stats.Energy, stats.Radiation };
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i].fillAmount = v[i] / 100f;
                bool low = i < 4 ? v[i] < 20f : v[i] > 25f;
                barLabels[i].color = low ? new Color(1f, 0.35f, 0.3f) : Color.white;
            }
            radiationRow.SetActive(stats.Radiation > 0.5f);
        }
        if (subtitle.gameObject.activeSelf && Time.time > subtitleUntil) subtitle.gameObject.SetActive(false);
    }

    public void RefreshSlots()
    {
        if (inventory == null) return;
        for (int i = 0; i < Inventory.Slots; i++)
        {
            var it = inventory[i];
            slotText[i].text = (i + 1) + "\n" + (it != null ? it.ItemName : "");
            slotBg[i].color = i == inventory.Selected ? new Color(0.95f, 0.75f, 0.2f, 0.55f) : new Color(0f, 0f, 0f, 0.45f);
        }
    }

    public void ShowSubtitle(string text, float seconds)
    {
        subtitle.text = text;
        subtitle.gameObject.SetActive(true);
        subtitleUntil = Time.time + seconds;
    }

    public void ShowQte(string key, string label, int step, int total)
    {
        qtePanel.SetActive(true);
        qteKey.text = key; qteKey.color = Color.white;
        qteLabel.text = label;
        qteStep.text = "Paso " + step + " de " + total;
    }
    public void SetQteTime(float t) { qteTimer.fillAmount = t; }
    public void QteResult(bool ok) { qteKey.color = ok ? new Color(0.4f, 1f, 0.45f) : new Color(1f, 0.3f, 0.25f); }
    public void HideQte() { qtePanel.SetActive(false); }

    public void ShowDial(bool v) { dialPanel.SetActive(v); }
    public void SetDial(float value, float target, float min, float max, bool locked)
    {
        dialText.text = value.ToString("0.0") + " MHz\n<size=16>Objetivo: " + target.ToString("0.0") + " MHz · A / D para sintonizar · E para transmitir</size>";
        float w = ((RectTransform)dialMarker.transform.parent).rect.width;
        ((RectTransform)dialMarker.transform).anchoredPosition = new Vector2(Mathf.InverseLerp(min, max, value) * w, 0f);
        ((RectTransform)dialTarget.transform).anchoredPosition = new Vector2(Mathf.InverseLerp(min, max, target) * w, 0f);
        dialMarker.color = locked ? new Color(0.4f, 1f, 0.45f) : Color.white;
    }

    private void Build()
    {
        clockText = MakeText("Reloj", root, new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(420, 40), 26, TextAnchor.MiddleCenter);
        clockText.fontStyle = FontStyle.Bold;

        var panel = MakeRect("Barras", root, new Vector2(0f, 0f), new Vector2(24f, 64f), new Vector2(260, 150));
        panel.pivot = Vector2.zero;
        var col = MakeRect("Contenido", panel, new Vector2(0f, 0f), Vector2.zero, new Vector2(260, 150));
        col.pivot = Vector2.zero;
        bars = new Image[5]; barLabels = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            var row = MakeRect("Fila_" + BarNames[i], col, new Vector2(0f, 0f), new Vector2(0f, 26f * (4 - i)), new Vector2(260, 22));
            row.pivot = Vector2.zero;
            barLabels[i] = MakeText("Nombre", row, new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(96, 22), 14, TextAnchor.MiddleLeft);
            ((RectTransform)barLabels[i].transform).pivot = new Vector2(0f, 0.5f);
            barLabels[i].text = BarNames[i];
            var bg = MakeImage("Fondo", row, new Vector2(0f, 0.5f), new Vector2(100f, 0f), new Vector2(150, 12), new Color(0f, 0f, 0f, 0.55f));
            ((RectTransform)bg.transform).pivot = new Vector2(0f, 0.5f);
            var fill = MakeImage("Relleno", bg.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 12), BarColors[i]);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.sprite = WhiteSprite();
            bars[i] = fill;
            if (i == 4) radiationRow = row.gameObject;
        }

        var hotbar = MakeRect("Inventario5", root, new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(5 * 96 + 4 * 6, 70));
        slotBg = new Image[5]; slotText = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            slotBg[i] = MakeImage("Espacio_" + (i + 1), hotbar, new Vector2(0f, 0.5f), new Vector2(48f + i * 102f, 0f), new Vector2(96, 64), new Color(0f, 0f, 0f, 0.45f));
            slotText[i] = MakeText("Texto", slotBg[i].rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92, 60), 13, TextAnchor.MiddleCenter);
        }
        barsPanel = panel.gameObject; hotbarPanel = hotbar.gameObject;

        qtePanel = MakeImage("QTE", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -120f), new Vector2(380, 150), new Color(0f, 0f, 0f, 0.6f)).gameObject;
        var qr = (RectTransform)qtePanel.transform;
        qteStep = MakeText("Paso", qr, new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(360, 24), 14, TextAnchor.MiddleCenter);
        qteKey = MakeText("Tecla", qr, new Vector2(0.5f, 0.5f), new Vector2(0f, 12f), new Vector2(360, 60), 44, TextAnchor.MiddleCenter);
        qteKey.fontStyle = FontStyle.Bold;
        qteLabel = MakeText("Accion", qr, new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(360, 24), 16, TextAnchor.MiddleCenter);
        qteTimer = MakeImage("Tiempo", qr, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(320, 6), new Color(0.95f, 0.75f, 0.2f));
        qteTimer.type = Image.Type.Filled; qteTimer.fillMethod = Image.FillMethod.Horizontal; qteTimer.sprite = WhiteSprite();
        qtePanel.SetActive(false);

        dialPanel = MakeImage("DialRadio", root, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(520, 140), new Color(0.02f, 0.05f, 0.03f, 0.8f)).gameObject;
        var dr = (RectTransform)dialPanel.transform;
        dialText = MakeText("Frecuencia", dr, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(500, 70), 30, TextAnchor.MiddleCenter);
        var track = MakeImage("Banda", dr, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(460, 4), new Color(1f, 1f, 1f, 0.35f));
        dialTarget = MakeImage("Objetivo", track.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(4, 22), new Color(0.95f, 0.75f, 0.2f));
        dialMarker = MakeImage("Aguja", track.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(6, 30), Color.white);
        dialPanel.SetActive(false);

        subtitle = MakeText("Subtitulo", root, new Vector2(0.5f, 0f), new Vector2(0f, 210f), new Vector2(900, 90), 20, TextAnchor.MiddleCenter);
        var outline = subtitle.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        subtitle.gameObject.SetActive(false);
    }

    private static Sprite white;
    private static Sprite WhiteSprite()
    {
        if (white == null) white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        return white;
    }

    private RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    private Image MakeImage(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Color c)
    {
        var img = MakeRect(name, parent, anchor, pos, size).gameObject.AddComponent<Image>();
        img.color = c; img.raycastTarget = false;
        return img;
    }

    private Text MakeText(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
    {
        var t = MakeRect(name, parent, anchor, pos, size).gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = Color.white; t.raycastTarget = false; t.supportRichText = true;
        t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
