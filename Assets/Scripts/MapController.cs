using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MapController : MonoBehaviour
{
    // Variabel static untuk menyimpan scene pulau tujuan (misal: "03_Pianemo")
    public static string targetIslandScene = "03_Pianemo";

    [Header("Linear Minimap (Key Q)")]
    public CanvasGroup minimapCanvasGroup; // Masukkan MinimapTrack ke sini
    public KeyCode toggleKey = KeyCode.Q;
    public float fadeDuration = 0.2f;

    [Header("World Map Panel (NPC Only)")]
    public CanvasGroup worldMapCanvasGroup; // Masukkan MapMenuPanel ke sini

    [Header("Standard MapMenuPanel Layout (Waisai Reference)")]
    [SerializeField] private bool normalizeMapPanelToWaisaiLayout = true;
    [SerializeField] private Vector3 standardMapPanelScale = new Vector3(0.83738f, 0.83738f, 0.83738f);
    [SerializeField] private float standardIslandsScaleOn800x600 = 0.7f;
    [SerializeField] private bool autoBindMissingIslandButtons = true;

    [Header("Current Island Marker (KAMU DI SINI)")]
    [SerializeField] private RectTransform currentLocationMarker;
    [SerializeField] private TMP_Text currentLocationText;
    [SerializeField] private string currentLocationLabel = "KAMU DI SINI";
    [SerializeField] private Vector2 markerOffset = new Vector2(0f, 52f);
    [SerializeField] private Vector2 markerSize = new Vector2(154f, 36f);
    [SerializeField] private Color markerBackgroundColor = new Color(0.86f, 0.22f, 0.16f, 0.96f);
    [SerializeField] private Color markerTextColor = Color.white;
    [SerializeField] private bool animateLocationMarker = true;

    private bool isMinimapOpen = false; // Default tersembunyi sampai pemain menekan Q
    private Coroutine minimapFadeRoutine;
    private Coroutine worldMapFadeRoutine;
    private Vector2 markerBaseAnchoredPos;
    private static MapController activeInstance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeInstance = null;
    }

    private void Awake()
    {
        activeInstance = this;
    }

    private void OnDestroy()
    {
        if (activeInstance == this) activeInstance = null;
    }

    void Start()
    {
        activeInstance = this;
        EnsureStandardMapPanelSetup();
        UpdateCurrentLocationMarker();

        // Auto-bind minimapCanvasGroup jika belum diatur di Inspector
        if (minimapCanvasGroup == null)
        {
            LevelMinimap lm = FindFirstObjectByType<LevelMinimap>(FindObjectsInactive.Include);
            if (lm != null)
            {
                minimapCanvasGroup = lm.GetComponent<CanvasGroup>();
                if (minimapCanvasGroup == null) minimapCanvasGroup = lm.gameObject.AddComponent<CanvasGroup>();
            }
        }

        if (minimapCanvasGroup != null)
        {
            LevelMinimap lm = minimapCanvasGroup.GetComponent<LevelMinimap>();
            if (lm != null) lm.NormalizeMinimapLayout();
            HideCanvasGroupImmediate(minimapCanvasGroup);
        }
        isMinimapOpen = false;

        // Pastikan World Map tertutup di awal game
        if (worldMapCanvasGroup != null)
        {
            worldMapCanvasGroup.alpha = 0f;
            worldMapCanvasGroup.interactable = false;
            worldMapCanvasGroup.blocksRaycasts = false;
            worldMapCanvasGroup.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (IsAnyQTEActive())
        {
            if (isMinimapOpen) ForceCloseMinimapImmediate();
        }
        // Tekan Q hanya untuk toggle MinimapTrack (jika peta NPC sedang tidak terbuka & tidak sedang QTE)
        else if (Input.GetKeyDown(toggleKey))
        {
            if (worldMapCanvasGroup != null && worldMapCanvasGroup.gameObject.activeSelf)
            {
                CloseWorldMap(); // Jika world map lagi aktif, tombol Q bisa dipakai menutupnya
            }
            else if (IsMinimapAllowedInCurrentScene())
            {
                ToggleMinimap();
            }
        }

        if (animateLocationMarker && currentLocationMarker != null &&
            worldMapCanvasGroup != null && worldMapCanvasGroup.gameObject.activeInHierarchy &&
            currentLocationMarker.gameObject.activeInHierarchy)
        {
            float pulse = Mathf.Sin(Time.unscaledTime * 3.5f);
            currentLocationMarker.anchoredPosition = markerBaseAnchoredPos + new Vector2(0f, pulse * 4f);
            float scale = 1f + pulse * 0.04f;
            currentLocationMarker.localScale = new Vector3(scale, scale, 1f);
        }
    }

    public static bool IsAnyQTEActive()
    {
        return SequenceQTE.IsAnySequenceQTEActive || QTE1.IsAnyQTE1Active || QTE2.IsAnyQTE2Active;
    }

    public static void CloseActiveMinimapImmediate()
    {
        if (activeInstance == null) return;
        activeInstance.ForceCloseMinimapImmediate();
    }

    public void ForceCloseMinimapImmediate()
    {
        if (minimapFadeRoutine != null)
        {
            StopCoroutine(minimapFadeRoutine);
            minimapFadeRoutine = null;
        }
        isMinimapOpen = false;
        HideCanvasGroupImmediate(minimapCanvasGroup);
    }

    private static bool IsMinimapAllowedInCurrentScene()
    {
        string name = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(name)) return false;
        string lower = name.ToLowerInvariant();
        if (lower.Contains("cutscene") || lower.Contains("mainmenu") || lower.Contains("waisai"))
            return false;
        return true;
    }

    // --- LOGIKA MINIMAP LINEAR (Q KEY) ---
    public void ToggleMinimap()
    {
        if (IsAnyQTEActive() || !IsMinimapAllowedInCurrentScene()) return;

        if (minimapCanvasGroup == null)
        {
            LevelMinimap lm = FindFirstObjectByType<LevelMinimap>(FindObjectsInactive.Include);
            if (lm != null)
            {
                minimapCanvasGroup = lm.GetComponent<CanvasGroup>();
                if (minimapCanvasGroup == null) minimapCanvasGroup = lm.gameObject.AddComponent<CanvasGroup>();
            }
        }
        if (minimapCanvasGroup == null) return;

        isMinimapOpen = !isMinimapOpen;
        if (isMinimapOpen)
        {
            LevelMinimap lm = minimapCanvasGroup.GetComponent<LevelMinimap>();
            if (lm != null) lm.NormalizeMinimapLayout();
        }

        if (minimapFadeRoutine != null) StopCoroutine(minimapFadeRoutine);
        minimapFadeRoutine = StartCoroutine(FadeGroup(minimapCanvasGroup, isMinimapOpen, false));
    }

    // --- LOGIKA WORLD MAP PULAU (DIPANGGIL NPC) ---
    public void OpenWorldMap()
    {
        if (!QuestJournalManager.CanLeaveCurrentIslandForMap())
        {
            HideCanvasGroupImmediate(worldMapCanvasGroup);
            Time.timeScale = 1f;
            Debug.Log("[MapController] MapMenuPanel ditahan karena quest di pulau ini belum semua selesai.");
            return;
        }

        EnsureStandardMapPanelSetup();
        RefreshGagButtonState();
        UpdateCompletedIslandBadges();
        UpdateCurrentLocationMarker();
        UpdateCompletedIslandCheckmarks();
        if (worldMapFadeRoutine != null) StopCoroutine(worldMapFadeRoutine);
        worldMapFadeRoutine = StartCoroutine(FadeGroup(worldMapCanvasGroup, true, true));
    }

    private static readonly (string buttonName, string sceneName)[] StandardIslandButtonBindings =
    {
        ("Btn_Waisai", "02_Waisai"),
        ("Btn_Piaynemo", "03_Pianemo"),
        ("Btn_Pianemo", "03_Pianemo"),
        ("Btn_Misool", "04_Misool"),
        ("Btn_Arborek", "05_Arborek"),
        ("Btn_Sawinggrai", "06_Sawinggrai"),
        ("Btn_Friwen", "07_Friwen")
    };

    private bool buttonsConfiguredOnce = false;

    public void EnsureStandardMapPanelSetup()
    {
        if (worldMapCanvasGroup == null) return;

        if (normalizeMapPanelToWaisaiLayout)
        {
            RectTransform panelRt = worldMapCanvasGroup.GetComponent<RectTransform>();
            if (panelRt != null)
            {
                panelRt.anchorMin = Vector2.zero;
                panelRt.anchorMax = Vector2.one;
                panelRt.pivot = new Vector2(0.5f, 0.5f);
                panelRt.sizeDelta = Vector2.zero;
                panelRt.anchoredPosition = Vector2.zero;
                panelRt.localScale = standardMapPanelScale;
            }

            Transform islandsContainer = FindChildByName(worldMapCanvasGroup.transform, "IslandsContainer");
            if (islandsContainer != null)
            {
                float refWidth = 800f;
                Canvas parentCanvas = worldMapCanvasGroup.GetComponentInParent<Canvas>(true);
                if (parentCanvas != null)
                {
                    CanvasScaler scaler = parentCanvas.GetComponent<CanvasScaler>();
                    if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution.x > 1f)
                    {
                        refWidth = scaler.referenceResolution.x;
                    }
                }

                float targetScale = standardIslandsScaleOn800x600 * (refWidth / 800f);
                islandsContainer.localScale = new Vector3(targetScale, targetScale, 1f);
            }
        }

        // Nonaktifkan tombol duplikat legacy (Btn_Pulau5 / Btn_Pulau6) agar tidak menelan klik Btn_Gag / Btn_Friwen
        DisableBlockingDuplicateButton("Btn_Pulau5");
        DisableBlockingDuplicateButton("Btn_Pulau6");

        if (autoBindMissingIslandButtons && !buttonsConfiguredOnce)
        {
            buttonsConfiguredOnce = true;
            for (int i = 0; i < StandardIslandButtonBindings.Length; i++)
            {
                var entry = StandardIslandButtonBindings[i];
                Transform btnTr = FindChildByName(worldMapCanvasGroup.transform, entry.buttonName);
                if (btnTr == null) continue;

                Button btn = btnTr.GetComponent<Button>();
                if (btn == null) continue;

                Image img = btnTr.GetComponent<Image>();
                if (img != null) img.raycastTarget = true;

                if (!HasValidPersistentIslandClick(btn, entry.sceneName))
                {
                    int persistentCount = btn.onClick.GetPersistentEventCount();
                    for (int p = 0; p < persistentCount; p++)
                    {
                        btn.onClick.SetPersistentListenerState(p, UnityEngine.Events.UnityEventCallState.Off);
                    }
                    string sceneTarget = entry.sceneName;
                    btn.onClick.AddListener(() => LoadIslandScene(sceneTarget));
                }
            }
        }

        RefreshGagButtonState();
        UpdateCompletedIslandBadges();
    }

    private static readonly (IslandName island, string[] buttonNames)[] IslandBadgeMappings =
    {
        (IslandName.Waisai, new[] { "Btn_Waisai" }),
        (IslandName.Piaynemo, new[] { "Btn_Piaynemo", "Btn_Pianemo" }),
        (IslandName.Misool, new[] { "Btn_Misool" }),
        (IslandName.Arborek, new[] { "Btn_Arborek" }),
        (IslandName.Sawinggrai, new[] { "Btn_Sawinggrai" }),
        (IslandName.Friwen, new[] { "Btn_Friwen" }),
        (IslandName.Gag, new[] { "Btn_Gag" })
    };

    public void UpdateCompletedIslandBadges()
    {
        if (worldMapCanvasGroup == null) return;

        for (int i = 0; i < IslandBadgeMappings.Length; i++)
        {
            var entry = IslandBadgeMappings[i];
            Transform btnTr = null;
            for (int b = 0; b < entry.buttonNames.Length && btnTr == null; b++)
            {
                btnTr = FindChildByName(worldMapCanvasGroup.transform, entry.buttonNames[b]);
            }
            if (btnTr == null) continue;

            bool isCompleted = entry.island == IslandName.Gag
                ? QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag)
                : QuestJournalManager.IsPrerequisiteIslandCompleted(entry.island);

            Transform badgeTr = btnTr.Find("DoneBadge");
            if (badgeTr == null)
            {
                if (!isCompleted) continue;
                badgeTr = CreateDoneBadge(btnTr);
            }

            if (badgeTr != null)
            {
                badgeTr.SetAsLastSibling();
                badgeTr.gameObject.SetActive(isCompleted);
            }
        }
    }

    private static Transform CreateDoneBadge(Transform parentButton)
    {
        GameObject badgeGo = new GameObject("DoneBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(ProceduralRoundedRect));
        badgeGo.layer = parentButton.gameObject.layer;
        badgeGo.transform.SetParent(parentButton, false);

        RectTransform badgeRt = badgeGo.GetComponent<RectTransform>();
        badgeRt.anchorMin = new Vector2(1f, 1f);
        badgeRt.anchorMax = new Vector2(1f, 1f);
        badgeRt.pivot = new Vector2(0.5f, 0.5f);
        badgeRt.anchoredPosition = new Vector2(-18f, -18f);
        badgeRt.sizeDelta = new Vector2(40f, 40f);
        badgeRt.localScale = Vector3.one;

        ProceduralRoundedRect bg = badgeGo.GetComponent<ProceduralRoundedRect>();
        bg.cornerRadius = 20f;
        bg.cornerSegments = 14;
        bg.color = new Color(0.14f, 0.72f, 0.30f, 0.98f);
        bg.outlineThickness = 3f;
        bg.outlineColor = Color.white;
        bg.raycastTarget = false;

        // Gambar centang putih (2 garis miring) agar selalu tajam tanpa bergantung glyph font
        CreateCheckStroke(badgeGo.transform, "CheckShort", new Vector2(-4.5f, -1.5f), new Vector2(11f, 4.5f), -45f);
        CreateCheckStroke(badgeGo.transform, "CheckLong", new Vector2(3.5f, 0.5f), new Vector2(19f, 4.5f), 45f);

        return badgeGo.transform;
    }

    private static void CreateCheckStroke(Transform parent, string name, Vector2 anchoredPos, Vector2 size, float zAngle)
    {
        GameObject stroke = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        stroke.layer = parent.gameObject.layer;
        stroke.transform.SetParent(parent, false);

        RectTransform rt = stroke.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.Euler(0f, 0f, zAngle);
        rt.localScale = Vector3.one;

        Image img = stroke.GetComponent<Image>();
        img.color = Color.white;
        img.raycastTarget = false;
    }

    private void RefreshGagButtonState()
    {
        if (worldMapCanvasGroup == null) return;

        MapGagUnlocker gagUnlocker = worldMapCanvasGroup.GetComponentInChildren<MapGagUnlocker>(true);
        if (gagUnlocker == null)
        {
            Transform gagTr = FindChildByName(worldMapCanvasGroup.transform, "Btn_Gag");
            if (gagTr != null)
            {
                gagUnlocker = gagTr.gameObject.AddComponent<MapGagUnlocker>();
            }
        }

        if (gagUnlocker != null)
        {
            gagUnlocker.RefreshGagState();
        }
    }

    private void DisableBlockingDuplicateButton(string duplicateName)
    {
        Transform dupTr = FindChildByName(worldMapCanvasGroup.transform, duplicateName);
        if (dupTr == null) return;

        Image dupImg = dupTr.GetComponent<Image>();
        if (dupImg != null) dupImg.raycastTarget = false;
        dupTr.gameObject.SetActive(false);
    }

    private static bool HasValidPersistentIslandClick(Button btn, string expectedScene)
    {
        int count = btn.onClick.GetPersistentEventCount();
        if (count <= 0) return false;

        for (int i = 0; i < count; i++)
        {
            UnityEngine.Object target = btn.onClick.GetPersistentTarget(i);
            string method = btn.onClick.GetPersistentMethodName(i);
            if (target != null && (method == "PindahKePulau" || method == "LoadIslandScene"))
            {
                if (!string.IsNullOrEmpty(expectedScene))
                {
                    return true;
                }
            }
        }
        return false;
    }

    public void UpdateCurrentLocationMarker()
    {
        if (worldMapCanvasGroup == null) return;

        string targetButtonName = ResolveCurrentIslandButtonName(SceneManager.GetActiveScene().name);
        Transform targetButton = !string.IsNullOrEmpty(targetButtonName)
            ? FindChildByName(worldMapCanvasGroup.transform, targetButtonName)
            : null;

        if (targetButton == null && targetButtonName == "Btn_Piaynemo")
        {
            targetButton = FindChildByName(worldMapCanvasGroup.transform, "Btn_Pianemo");
        }

        if (targetButton == null)
        {
            if (currentLocationMarker != null)
            {
                currentLocationMarker.gameObject.SetActive(false);
            }
            return;
        }

        EnsureLocationMarker();
        if (currentLocationMarker == null) return;

        currentLocationMarker.SetParent(targetButton, false);
        currentLocationMarker.SetAsLastSibling();
        currentLocationMarker.anchorMin = new Vector2(0.5f, 0.5f);
        currentLocationMarker.anchorMax = new Vector2(0.5f, 0.5f);
        currentLocationMarker.pivot = new Vector2(0.5f, 0.5f);
        currentLocationMarker.localScale = Vector3.one;
        currentLocationMarker.sizeDelta = markerSize;
        markerBaseAnchoredPos = markerOffset;
        currentLocationMarker.anchoredPosition = markerBaseAnchoredPos;

        Image bg = currentLocationMarker.GetComponent<Image>();
        if (bg != null)
        {
            bg.color = markerBackgroundColor;
        }

        if (currentLocationText == null)
        {
            currentLocationText = currentLocationMarker.GetComponentInChildren<TMP_Text>(true);
        }

        if (currentLocationText != null)
        {
            currentLocationText.text = currentLocationLabel;
            currentLocationText.color = markerTextColor;
        }

        currentLocationMarker.gameObject.SetActive(true);
    }

    private void EnsureLocationMarker()
    {
        if (currentLocationMarker != null) return;

        Transform existing = FindChildByName(worldMapCanvasGroup.transform, "CurrentLocationMarker");
        if (existing != null)
        {
            currentLocationMarker = existing.GetComponent<RectTransform>();
            if (currentLocationMarker != null)
            {
                currentLocationText = existing.GetComponentInChildren<TMP_Text>(true);
                return;
            }
        }

        GameObject markerGo = new GameObject("CurrentLocationMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
        currentLocationMarker = markerGo.GetComponent<RectTransform>();
        currentLocationMarker.SetParent(worldMapCanvasGroup.transform, false);
        currentLocationMarker.sizeDelta = markerSize;

        Image bg = markerGo.GetComponent<Image>();
        bg.color = markerBackgroundColor;
        bg.raycastTarget = false;

        Outline outline = markerGo.GetComponent<Outline>();
        outline.effectColor = new Color(0.18f, 0.06f, 0.04f, 0.95f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        GameObject textGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.SetParent(currentLocationMarker, false);
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(8f, 2f);
        textRt.offsetMax = new Vector2(-8f, -2f);

        TextMeshProUGUI tmp = textGo.GetComponent<TextMeshProUGUI>();
        TMP_Text refTmp = worldMapCanvasGroup.GetComponentInChildren<TMP_Text>(true);
        if (refTmp != null && refTmp.font != null)
        {
            tmp.font = refTmp.font;
        }
        tmp.text = currentLocationLabel;
        tmp.color = markerTextColor;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 11f;
        tmp.fontSizeMax = 18f;
        tmp.raycastTarget = false;
        currentLocationText = tmp;
    }

    private static Sprite cachedMapDoneSprite;

    private static Sprite GetOrCreateMapDoneSprite()
    {
        if (cachedMapDoneSprite != null) return cachedMapDoneSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[size * size];
        Vector2 center = new Vector2((size - 1) * 0.5f, (size - 1) * 0.5f);
        float radius = size * 0.44f;
        Color badgeGreen = new Color(0.16f, 0.72f, 0.32f, 1f);
        Color borderWhite = new Color(1f, 1f, 1f, 1f);

        // Titik segmen tanda centang (koordinat 0..63, y ke atas)
        Vector2 p1 = new Vector2(18f, 33f);
        Vector2 p2 = new Vector2(28f, 22f);
        Vector2 p3 = new Vector2(46f, 43f);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2(x, y);
                float distCenter = Vector2.Distance(p, center);
                if (distCenter > radius + 1.5f)
                {
                    pixels[y * size + x] = Color.clear;
                    continue;
                }

                float circleAlpha = Mathf.Clamp01((radius + 1f) - distCenter);
                float dCheck = Mathf.Min(DistanceToSegment(p, p1, p2), DistanceToSegment(p, p2, p3));

                if (dCheck <= 3.6f)
                {
                    float checkBlend = Mathf.Clamp01(3.6f - dCheck);
                    Color col = Color.Lerp(badgeGreen, borderWhite, checkBlend);
                    col.a = circleAlpha;
                    pixels[y * size + x] = col;
                }
                else if (distCenter >= radius - 2.6f)
                {
                    Color col = borderWhite;
                    col.a = circleAlpha;
                    pixels[y * size + x] = col;
                }
                else
                {
                    Color col = badgeGreen;
                    col.a = circleAlpha;
                    pixels[y * size + x] = col;
                }
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();

        cachedMapDoneSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedMapDoneSprite;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq <= 0.0001f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        return Vector2.Distance(p, a + t * ab);
    }

    private static readonly (string buttonName, IslandName island)[] IslandDoneBadgeMappings =
    {
        ("Btn_Piaynemo", IslandName.Piaynemo),
        ("Btn_Pianemo", IslandName.Piaynemo),
        ("Btn_Misool", IslandName.Misool),
        ("Btn_Arborek", IslandName.Arborek),
        ("Btn_Sawinggrai", IslandName.Sawinggrai),
        ("Btn_Friwen", IslandName.Friwen),
        ("Btn_Gag", IslandName.Gag)
    };

    private void UpdateCompletedIslandCheckmarks()
    {
        if (worldMapCanvasGroup == null) return;

        foreach (var (buttonName, island) in IslandDoneBadgeMappings)
        {
            Transform btnTr = FindChildByName(worldMapCanvasGroup.transform, buttonName);
            if (btnTr == null || !btnTr.gameObject.activeInHierarchy) continue;

            bool isDone = QuestJournalManager.IsPrerequisiteIslandCompleted(island);

            Transform badgeTr = btnTr.Find("map_done");
            if (badgeTr == null) badgeTr = btnTr.Find("MapDone");
            if (badgeTr == null) badgeTr = btnTr.Find("Checkmark");

            if (badgeTr == null && isDone)
            {
                GameObject badgeObj = new GameObject("map_done", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                badgeObj.transform.SetParent(btnTr, false);
                badgeTr = badgeObj.transform;

                RectTransform rt = badgeObj.GetComponent<RectTransform>();
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(-14f, -14f);
                rt.sizeDelta = new Vector2(46f, 46f);
                rt.localScale = Vector3.one;

                Image img = badgeObj.GetComponent<Image>();
                img.sprite = GetOrCreateMapDoneSprite();
                img.color = Color.white;
                img.preserveAspect = true;
                img.raycastTarget = false;
            }

            if (badgeTr != null)
            {
                badgeTr.gameObject.SetActive(isDone);
                if (isDone)
                {
                    badgeTr.SetAsLastSibling();
                }
            }
        }
    }

    private static string ResolveCurrentIslandButtonName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return null;
        string lower = sceneName.ToLowerInvariant();
        if (lower.Contains("waisai")) return "Btn_Waisai";
        if (lower.Contains("pianemo") || lower.Contains("piaynemo")) return "Btn_Piaynemo";
        if (lower.Contains("arborek")) return "Btn_Arborek";
        if (lower.Contains("misool")) return "Btn_Misool";
        if (lower.Contains("sawinggrai")) return "Btn_Sawinggrai";
        if (lower.Contains("friwen")) return "Btn_Friwen";
        if (lower.Contains("gag")) return "Btn_Gag";
        return null;
    }

    private static Transform FindChildByName(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName)) return null;
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindChildByName(root.GetChild(i), targetName);
            if (found != null) return found;
        }
        return null;
    }

    public static void HideCanvasGroupImmediate(CanvasGroup cg)
    {
        if (cg == null) return;
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;
        cg.gameObject.SetActive(false);
    }

    public void CloseWorldMap()
    {
        if (worldMapFadeRoutine != null) StopCoroutine(worldMapFadeRoutine);
        worldMapFadeRoutine = StartCoroutine(FadeGroup(worldMapCanvasGroup, false, true));
    }

    private IEnumerator FadeGroup(CanvasGroup cg, bool open, bool affectTimeScale)
    {
        if (cg == null) yield break;

        if (open) cg.gameObject.SetActive(true);

        float startAlpha = cg.alpha;
        float targetAlpha = open ? 1f : 0f;
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / fadeDuration);
            yield return null;
        }

        cg.alpha = targetAlpha;
        cg.interactable = open;
        cg.blocksRaycasts = open;

        if (!open)
        {
            cg.gameObject.SetActive(false);
            if (affectTimeScale) Time.timeScale = 1f;
        }
        else
        {
            if (affectTimeScale) Time.timeScale = 0f; // Jeda game saat World Map dibuka lewat NPC
        }
    }

    // --- PANGGIL FUNGSI INI DARI TOMBOL PETA ---
    public void LoadIslandScene(string sceneName)
    {
        BoatTransitionController.NavigateToIsland(sceneName);
    }
}
