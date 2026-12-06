using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

public class IslandSceneTransition : MonoBehaviour, IInteractable
{
    [Header("Pengaturan Scene")]
    public string targetSceneName = "02_Waisai";
    public float fadeDuration = 1.0f;

    [Header("Ending & Credits (Khusus Pesawat Airstrip Ending)")]
    [SerializeField] private bool markGameCompletedOnTransition = false;
    [SerializeField] private bool showEndCreditsBeforeLoad = false;
    [SerializeField] private float creditsDuration = 10.0f;
    [SerializeField] private Sprite epilogCutsceneSprite;
    [TextArea(2, 4)]
    [SerializeField] private string epilogCutsceneText = "";
    [SerializeField] private float epilogMinDisplayDuration = 0.5f;
    [Tooltip("Durasi fade in/out panel epilog cutscene (detik).")]
    [SerializeField, Min(0.05f)] private float epilogPanelFadeDuration = 0.6f;
    [Tooltip("Jika aktif, panel epilog otomatis lanjut/selesai setelah durasi habis (pemain tetap bisa klik untuk skip).")]
    [SerializeField] private bool autoAdvanceEpilog = true;
    [Tooltip("Durasi tampil panel epilog sebelum otomatis lanjut ke credits / selesai (detik).")]
    [SerializeField, Min(0f)] private float epilogAutoAdvanceDuration = 5.0f;
    [SerializeField] private Sprite creditsPanelSprite;

    [Header("Multi-Panel Epilog Cutscene (Urutan Sprite & Monolog)")]
    [SerializeField] private Sprite[] epilogCutsceneSprites;
    [TextArea(2, 4)]
    [SerializeField] private string[] epilogCutsceneTexts;
    [SerializeField, Min(0.005f)] private float epilogTypingSpeed = 0.035f;
    [SerializeField] private AudioClip epilogTypingAudioClip;
    [SerializeField, Range(0f, 1f)] private float epilogTypingVolume = 0.85f;
    [SerializeField, Min(0f)] private float epilogTypingAudioInterval = 0.06f;

    [Header("UI Epilog di Hierarchy (Opsional - Kontrol di Inspector)")]
    [SerializeField] private GameObject epilogCanvasRoot;
    [SerializeField] private Image epilogImageUI;
    [SerializeField] private GameObject epilogDialogueBox;
    [SerializeField] private TMP_Text epilogDialogueText;
    [SerializeField] private Image epilogFadeOverlay;

    [Header("Objective Tracker & Prompt (Opsional)")]
    [SerializeField] private string objectivePromptOnEnable = "";
    [SerializeField] private string interactPromptText = "";

    [Header("UI Fade Settings")]
    public Image fadeBlackScreen; // Tarik FadePanel dari Hierarchy ke sini

    [Header("Interaksi")]
    public bool requirePressE = true;
    public GameObject promptPanel; // Panel petunjuk untuk menekan E

    private CanvasGroup canvasGroup;
    private Collider2D triggerCollider;
    private bool isTransitioning = false;
    private bool playerInRange = false;
    private TMP_Text promptLabel;
    private string cachedDefaultPromptLabel = "";

    public static bool IsAnyEpilogPlaying { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        IsAnyEpilogPlaying = false;
    }

    private void OnDestroy()
    {
        IsAnyEpilogPlaying = false;
    }

    private void Awake()
    {
        triggerCollider = GetComponent<Collider2D>();
        if (promptPanel != null)
        {
            promptLabel = promptPanel.GetComponentInChildren<TMP_Text>(true);
            if (promptLabel != null)
            {
                cachedDefaultPromptLabel = promptLabel.text;
            }
        }
    }

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(objectivePromptOnEnable))
        {
            ShowObjectiveTracker(objectivePromptOnEnable);
            StartCoroutine(RefreshObjectiveTrackerNextFrame(objectivePromptOnEnable));
        }

        if (triggerCollider == null) triggerCollider = GetComponent<Collider2D>();
        CheckPlayerOverlapImmediate();
    }

    private IEnumerator RefreshObjectiveTrackerNextFrame(string title)
    {
        yield return null;
        if (!isTransitioning && gameObject.activeInHierarchy)
        {
            ShowObjectiveTracker(title);
        }
    }

    private static void ShowObjectiveTracker(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        QuestUI qui = FindFirstObjectByType<QuestUI>(FindObjectsInactive.Include);
        if (qui != null)
        {
            qui.ShowStandalonePrompt(title);
        }
    }

    private void CheckPlayerOverlapImmediate()
    {
        if (triggerCollider == null || !triggerCollider.enabled) return;
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) playerObj = GameObject.Find("Player");
        if (playerObj == null) return;

        Collider2D playerCol = playerObj.GetComponent<Collider2D>();
        if (playerCol != null && triggerCollider.bounds.Intersects(playerCol.bounds))
        {
            playerInRange = true;
        }
    }

    private void Start()
    {
        if (epilogCanvasRoot != null)
        {
            epilogCanvasRoot.SetActive(false);
        }

        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }

        if (fadeBlackScreen != null)
        {
            canvasGroup = fadeBlackScreen.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = fadeBlackScreen.GetComponentInParent<CanvasGroup>();
            }

            ScreenFader fader = fadeBlackScreen.GetComponent<ScreenFader>();
            if (fader == null) fader = fadeBlackScreen.GetComponentInParent<ScreenFader>();
            if (fader != null && fader.enabled && fader.FadeInOnStart)
            {
                return;
            }

            SetFadeAlpha(0f);
        }
    }

    public string GetPromptText()
    {
        if (!isActiveAndEnabled || !requirePressE || isTransitioning) return "";
        return string.IsNullOrWhiteSpace(interactPromptText) ? "Masuk" : interactPromptText;
    }

    public void Interact()
    {
        if (isTransitioning || InteractionInputLock.IsAnyModalBlockingWorldInteract) return;
        HideLocalPrompt();
        InteractionInputLock.ConsumeInteractKeyThisFrame();
        StartCoroutine(FadeAndLoadScene());
    }

    private void ShowLocalPrompt()
    {
        if (promptPanel == null) return;
        promptPanel.SetActive(true);
    }

    private void HideLocalPrompt()
    {
        if (promptPanel != null)
        {
            promptPanel.SetActive(false);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isTransitioning) return;

        if (IsPlayer(collision))
        {
            playerInRange = true;
            if (requirePressE)
            {
                ShowLocalPrompt();
            }
            else
            {
                StartCoroutine(FadeAndLoadScene());
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (IsPlayer(collision))
        {
            playerInRange = false;
            HideLocalPrompt();
        }
    }

    private void Update()
    {
        if (requirePressE && playerInRange && !isTransitioning
            && !InteractionInputLock.IsAnyModalBlockingWorldInteract
            && !InteractionInputLock.IsSignboardOpen
            && !InteractionInputLock.WasInteractKeyConsumedThisFrame
            && Input.GetKeyDown(KeyCode.E))
        {
            HideLocalPrompt();
            InteractionInputLock.ConsumeInteractKeyThisFrame();
            StartCoroutine(FadeAndLoadScene());
        }
    }

    private bool IsPlayer(Collider2D collision)
    {
        return collision.CompareTag("Player") ||
               (collision.transform.root != null && collision.transform.root.CompareTag("Player")) ||
               collision.gameObject.name.ToLower().Contains("player");
    }

    private IEnumerator FadeAndLoadScene()
    {
        isTransitioning = true;
        HideLocalPrompt();

        Player p = FindFirstObjectByType<Player>();
        if (p != null) p.isMovementLocked = true;

        QuestUI qui = FindFirstObjectByType<QuestUI>();
        if (qui != null && qui.panelHUD != null)
        {
            qui.panelHUD.SetActive(false);
        }

        bool hasMultiEpilog = epilogCutsceneSprites != null && epilogCutsceneSprites.Length > 0;
        if (hasMultiEpilog || epilogCutsceneSprite != null)
        {
            yield return StartCoroutine(PlayEpilogSingleFadeAndCreditsRoutine());
            yield break;
        }

        if (fadeBlackScreen == null)
        {
            Debug.LogError("[Transition Error] Slot 'Fade Black Screen' belum ditarik dari Hierarchy scene saat ini!");
            SceneManager.LoadScene(targetSceneName);
            yield break;
        }

        // Pastikan GameObject FadePanel dan parent Canvas-nya aktif
        fadeBlackScreen.gameObject.SetActive(true);
        if (fadeBlackScreen.transform.parent != null)
        {
            fadeBlackScreen.transform.parent.gameObject.SetActive(true);
        }

        float timer = 0f;

        while (timer < fadeDuration)
        {
            timer += Time.deltaTime;
            float alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(timer / fadeDuration));
            SetFadeAlpha(alpha);
            yield return null;
        }

        SetFadeAlpha(1f);
        PersistEndingCompletion();

        if (showEndCreditsBeforeLoad)
        {
            yield return StartCoroutine(ShowEndCreditsRoutine());
        }

        SceneManager.LoadScene(targetSceneName);
    }

    private void PersistEndingCompletion()
    {
        if (QuestController.Instance != null)
        {
            QuestController.Instance.CompleteAllActiveQuests();
        }

        if (markGameCompletedOnTransition)
        {
            bool isAlt = EndingBranchController.ResolveIsAltEnding(false);
            PlayerPrefs.SetInt("AltEndingReached", isAlt ? 1 : 0);
            PlayerPrefs.SetInt("NormalEndingReached", isAlt ? 0 : 1);
            PlayerPrefs.SetInt("GameCompleted", 1);
            PlayerPrefs.Save();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SaveGame();
        }

        if (markGameCompletedOnTransition)
        {
            PlayerPrefs.SetString("SavedScene", "02_Waisai");
            PlayerPrefs.SetInt("ShouldRestoreSavedPosition", 0);
            PlayerPrefs.DeleteKey("PlayerX");
            PlayerPrefs.DeleteKey("PlayerY");
            PlayerPrefs.DeleteKey("PlayerZ");
            PlayerPrefs.Save();
        }
    }

    private IEnumerator PlayEpilogSingleFadeAndCreditsRoutine()
    {
        IsAnyEpilogPlaying = true;
        Sprite[] panels = (epilogCutsceneSprites != null && epilogCutsceneSprites.Length > 0)
            ? epilogCutsceneSprites
            : new Sprite[] { epilogCutsceneSprite };

        Transform overlayTransform;
        Image epilogImg;
        CanvasGroup captionGroup = null;
        TMP_Text captionTmp = null;
        Image blackImg = null;

        if (epilogCanvasRoot != null && epilogImageUI != null)
        {
            epilogCanvasRoot.SetActive(true);
            overlayTransform = epilogCanvasRoot.transform;

            epilogImg = epilogImageUI;
            epilogImg.gameObject.SetActive(true);
            epilogImg.color = new Color(1f, 1f, 1f, 0f);
            epilogImg.raycastTarget = true;

            if (epilogDialogueBox != null)
            {
                captionGroup = epilogDialogueBox.GetComponent<CanvasGroup>();
                if (captionGroup == null)
                {
                    captionGroup = epilogDialogueBox.AddComponent<CanvasGroup>();
                }
                captionTmp = epilogDialogueText != null
                    ? epilogDialogueText
                    : epilogDialogueBox.GetComponentInChildren<TMP_Text>(true);
                captionGroup.alpha = 0f;
                epilogDialogueBox.SetActive(false);
            }

            if (epilogFadeOverlay != null)
            {
                epilogFadeOverlay.gameObject.SetActive(true);
                epilogFadeOverlay.color = new Color(0f, 0f, 0f, 0f);
                epilogFadeOverlay.raycastTarget = false;
                blackImg = epilogFadeOverlay;
            }
            else
            {
                GameObject blackObj = new GameObject("SingleBlackFade", typeof(RectTransform), typeof(Image));
                blackObj.transform.SetParent(overlayTransform, false);
                RectTransform blackRt = blackObj.GetComponent<RectTransform>();
                blackRt.anchorMin = Vector2.zero;
                blackRt.anchorMax = Vector2.one;
                blackRt.offsetMin = Vector2.zero;
                blackRt.offsetMax = Vector2.zero;
                blackImg = blackObj.GetComponent<Image>();
                blackImg.color = new Color(0f, 0f, 0f, 0f);
                blackImg.raycastTarget = false;
            }
        }
        else
        {
            GameObject overlayRoot = new GameObject(
                "EpilogEndingOverlayCanvas",
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            overlayTransform = overlayRoot.transform;

            Canvas canvas = overlayRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            CanvasScaler scaler = overlayRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Layer 0: Solid Black Base agar fade antar panel mulus tanpa tembus ke scene
            GameObject baseBlackObj = new GameObject("BaseBlack", typeof(RectTransform), typeof(Image));
            baseBlackObj.transform.SetParent(overlayTransform, false);
            RectTransform baseBlackRt = baseBlackObj.GetComponent<RectTransform>();
            baseBlackRt.anchorMin = Vector2.zero;
            baseBlackRt.anchorMax = Vector2.one;
            baseBlackRt.offsetMin = Vector2.zero;
            baseBlackRt.offsetMax = Vector2.zero;
            Image baseBlackImg = baseBlackObj.GetComponent<Image>();
            baseBlackImg.color = Color.black;
            baseBlackImg.raycastTarget = true;

            // Layer 1: Epilog Cutscene Image
            GameObject epilogObj = new GameObject("EpilogImage", typeof(RectTransform), typeof(Image));
            epilogObj.transform.SetParent(overlayTransform, false);
            RectTransform epilogRt = epilogObj.GetComponent<RectTransform>();
            epilogRt.anchorMin = Vector2.zero;
            epilogRt.anchorMax = Vector2.one;
            epilogRt.offsetMin = Vector2.zero;
            epilogRt.offsetMax = Vector2.zero;

            epilogImg = epilogObj.GetComponent<Image>();
            epilogImg.preserveAspect = false;
            epilogImg.color = new Color(1f, 1f, 1f, 0f);
            epilogImg.raycastTarget = true;

            // Layer 2: Caption Box (hanya aktif jika panel punya teks monolog)
            captionTmp = CreateCutsceneCaption(overlayTransform, out captionGroup);
            if (captionGroup != null)
            {
                captionGroup.alpha = 0f;
                captionGroup.gameObject.SetActive(false);
            }

            // Layer 3: Single Black Fade Backdrop (untuk transisi akhir ke credits / Main Menu)
            GameObject blackObj = new GameObject("SingleBlackFade", typeof(RectTransform), typeof(Image));
            blackObj.transform.SetParent(overlayTransform, false);
            RectTransform blackRt = blackObj.GetComponent<RectTransform>();
            blackRt.anchorMin = Vector2.zero;
            blackRt.anchorMax = Vector2.one;
            blackRt.offsetMin = Vector2.zero;
            blackRt.offsetMax = Vector2.zero;

            blackImg = blackObj.GetComponent<Image>();
            blackImg.color = new Color(0f, 0f, 0f, 0f);
            blackImg.raycastTarget = false;
        }

        AudioSource typingSource = gameObject.GetComponent<AudioSource>();
        if (typingSource == null)
        {
            typingSource = gameObject.AddComponent<AudioSource>();
            typingSource.playOnAwake = false;
            typingSource.loop = false;
            typingSource.spatialBlend = 0f;
        }
        AudioClip clipToUse = epilogTypingAudioClip != null
            ? epilogTypingAudioClip
            : Resources.Load<AudioClip>("Dialog_TypingSlow");
        if (clipToUse != null && clipToUse.loadState == AudioDataLoadState.Unloaded)
        {
            clipToUse.LoadAudioData();
        }

        float revealDur = Mathf.Max(0.05f, epilogPanelFadeDuration);

        for (int i = 0; i < panels.Length; i++)
        {
            Sprite panelSprite = panels[i];
            if (panelSprite == null) continue;

            string panelText = "";
            if (epilogCutsceneTexts != null && i < epilogCutsceneTexts.Length && !string.IsNullOrWhiteSpace(epilogCutsceneTexts[i]))
            {
                panelText = epilogCutsceneTexts[i];
            }
            else if (panels.Length == 1 && !string.IsNullOrWhiteSpace(epilogCutsceneText))
            {
                panelText = epilogCutsceneText;
            }

            bool hasText = !string.IsNullOrWhiteSpace(panelText);
            epilogImg.sprite = panelSprite;
            epilogImg.color = new Color(1f, 1f, 1f, 0f);

            if (captionGroup != null && captionTmp != null)
            {
                captionTmp.text = hasText ? panelText : "";
                captionTmp.maxVisibleCharacters = 0;
                captionGroup.alpha = 0f;
                captionGroup.gameObject.SetActive(hasText);
            }

            // Fade In panel
            float t = 0f;
            while (t < revealDur)
            {
                t += Time.unscaledDeltaTime;
                float a = Mathf.Clamp01(t / revealDur);
                epilogImg.color = new Color(1f, 1f, 1f, a);
                if (hasText && captionGroup != null) captionGroup.alpha = a;
                yield return null;
            }
            epilogImg.color = Color.white;
            if (hasText && captionGroup != null) captionGroup.alpha = 1f;

            // Typewriter monolog (jika panel memiliki teks)
            if (hasText && captionTmp != null)
            {
                int totalChars = panelText.Length;
                int revealed = 0;
                float charTimer = 0f;
                float nextSfxTime = 0f;
                int typeStartFrame = Time.frameCount;

                while (revealed < totalChars)
                {
                    if (Time.frameCount > typeStartFrame && Input.GetMouseButtonDown(0))
                    {
                        revealed = totalChars;
                        captionTmp.maxVisibleCharacters = totalChars;
                        if (typingSource != null) typingSource.Stop();
                        break;
                    }

                    charTimer += Time.unscaledDeltaTime;
                    if (charTimer >= epilogTypingSpeed)
                    {
                        charTimer = 0f;
                        revealed++;
                        captionTmp.maxVisibleCharacters = revealed;

                        char ch = panelText[revealed - 1];
                        if (!char.IsWhiteSpace(ch) && clipToUse != null && typingSource != null && Time.unscaledTime >= nextSfxTime && !typingSource.isPlaying)
                        {
                            typingSource.PlayOneShot(clipToUse, epilogTypingVolume);
                            nextSfxTime = Time.unscaledTime + epilogTypingAudioInterval;
                        }
                    }
                    yield return null;
                }
                if (typingSource != null) typingSource.Stop();
            }

            // Tunggu input Left Click untuk skip ATAU auto-advance sesuai durasi Inspector
            int epilogStartFrame = Time.frameCount;
            float epilogDisplayElapsed = 0f;
            while (true)
            {
                epilogDisplayElapsed += Time.unscaledDeltaTime;
                if (epilogDisplayElapsed >= Mathf.Max(0f, epilogMinDisplayDuration)
                    && Time.frameCount > epilogStartFrame
                    && Input.GetMouseButtonDown(0))
                {
                    break;
                }
                if (autoAdvanceEpilog
                    && epilogAutoAdvanceDuration > 0f
                    && epilogDisplayElapsed >= Mathf.Max(epilogMinDisplayDuration, epilogAutoAdvanceDuration))
                {
                    break;
                }
                yield return null;
            }

            // Fade Out panel antar epilog (ke BaseBlack)
            if (i < panels.Length - 1)
            {
                t = 0f;
                while (t < revealDur)
                {
                    t += Time.unscaledDeltaTime;
                    float a = 1f - Mathf.Clamp01(t / revealDur);
                    epilogImg.color = new Color(1f, 1f, 1f, a);
                    if (hasText && captionGroup != null) captionGroup.alpha = a;
                    yield return null;
                }
                epilogImg.color = new Color(1f, 1f, 1f, 0f);
                if (captionGroup != null)
                {
                    captionGroup.alpha = 0f;
                    captionGroup.gameObject.SetActive(false);
                }
            }
        }

        // Fade hitam SATU KALI setelah panel terakhir
        float fadeTime = Mathf.Max(0.25f, fadeDuration);
        float fadeT = 0f;
        while (fadeT < fadeTime)
        {
            fadeT += Time.unscaledDeltaTime;
            blackImg.color = new Color(0f, 0f, 0f, Mathf.Clamp01(fadeT / fadeTime));
            yield return null;
        }
        blackImg.color = Color.black;
        epilogImg.gameObject.SetActive(false);
        if (captionGroup != null) captionGroup.gameObject.SetActive(false);

        PersistEndingCompletion();

        // Tampilkan Credits di atas layar hitam (jika diaktifkan) sebelum ke Main Menu
        if (showEndCreditsBeforeLoad)
        {
            if (creditsPanelSprite != null)
            {
                yield return StartCoroutine(ShowSpriteCreditsRoutine(overlayTransform));
            }
            else
            {
                fadeBlackScreen = blackImg;
                canvasGroup = null;
                yield return StartCoroutine(ShowEndCreditsRoutine());
            }
        }

        IsAnyEpilogPlaying = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(targetSceneName);
    }

    private static TMP_Text CreateCutsceneCaption(Transform parent, out CanvasGroup captionGroup)
    {
        GameObject hintGo = new GameObject("EpilogCaption", typeof(RectTransform), typeof(CanvasGroup), typeof(ProceduralRoundedRect));
        hintGo.transform.SetParent(parent, false);
        RectTransform rt = hintGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 40f);
        rt.sizeDelta = new Vector2(1400f, 160f);

        captionGroup = hintGo.GetComponent<CanvasGroup>();
        captionGroup.alpha = 0f;

        ProceduralRoundedRect bg = hintGo.GetComponent<ProceduralRoundedRect>();
        bg.color = new Color(0f, 0f, 0f, 0.78f);
        bg.cornerRadius = 25f;
        bg.cornerSegments = 8;
        bg.outlineThickness = 0f;
        bg.outlineColor = Color.clear;
        bg.showBottomArrow = false;
        bg.raycastTarget = false;
        bg.SetVerticesDirty();

        GameObject txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(hintGo.transform, false);
        RectTransform txtRt = txtGo.GetComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero;
        txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = new Vector2(40f, 20f);
        txtRt.offsetMax = new Vector2(-40f, -20f);

        TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
        tmp.text = "";
        tmp.fontSize = 26f;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
        return tmp;
    }

    private IEnumerator ShowSpriteCreditsRoutine(Transform overlayParent)
    {
        GameObject panelObj = new GameObject("CreditPanelOverlay", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        panelObj.transform.SetParent(overlayParent, false);

        RectTransform panelRt = panelObj.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = new Vector2(1520f, 920f);
        panelRt.anchoredPosition = Vector2.zero;

        Image panelImg = panelObj.GetComponent<Image>();
        panelImg.sprite = creditsPanelSprite;
        panelImg.preserveAspect = true;
        panelImg.raycastTarget = true;

        CanvasGroup cg = panelObj.GetComponent<CanvasGroup>();
        cg.alpha = 0f;

        bool dismissed = false;

        // Tombol X di pojok kanan atas panel credits agar konsisten dengan Main Menu
        GameObject closeObj = new GameObject("Btn_CloseCredits", typeof(RectTransform), typeof(Image), typeof(Button));
        closeObj.transform.SetParent(panelObj.transform, false);
        RectTransform closeRt = closeObj.GetComponent<RectTransform>();
        closeRt.anchorMin = new Vector2(1f, 1f);
        closeRt.anchorMax = new Vector2(1f, 1f);
        closeRt.pivot = new Vector2(1f, 1f);
        closeRt.sizeDelta = new Vector2(140f, 140f);
        closeRt.anchoredPosition = new Vector2(-18f, -18f);

        Image closeImg = closeObj.GetComponent<Image>();
        closeImg.color = new Color(1f, 1f, 1f, 0f);
        Button closeBtn = closeObj.GetComponent<Button>();
        closeBtn.onClick.AddListener(() => dismissed = true);

        float t = 0f;
        while (t < 0.45f)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Clamp01(t / 0.45f);
            yield return null;
        }
        cg.alpha = 1f;

        float elapsed = 0f;
        float waitDuration = creditsDuration > 0f ? creditsDuration : 8f;
        int creditsStartFrame = Time.frameCount;
        while (elapsed < waitDuration && !dismissed)
        {
            elapsed += Time.unscaledDeltaTime;
            if (Time.frameCount > creditsStartFrame && Input.GetMouseButtonDown(0))
            {
                dismissed = true;
            }
            yield return null;
        }

        // Pudarkan Credit Panel di atas layar hitam sebelum langsung ke Main Menu
        t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = 1f - Mathf.Clamp01(t / 0.35f);
            yield return null;
        }
        cg.alpha = 0f;
    }

    private IEnumerator ShowEndCreditsRoutine()
    {
        if (fadeBlackScreen == null)
        {
            yield return new WaitForSeconds(Mathf.Min(creditsDuration, 2f));
            yield break;
        }

        GameObject creditObj = new GameObject("EndCreditsOverlay", typeof(RectTransform), typeof(TextMeshProUGUI));
        creditObj.transform.SetParent(fadeBlackScreen.transform, false);

        RectTransform rt = creditObj.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.1f, 0.1f);
        rt.anchorMax = new Vector2(0.9f, 0.9f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = creditObj.GetComponent<TextMeshProUGUI>();
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontSize = 28f;
        tmp.color = Color.white;
        tmp.text =
            "<size=42><b>RAJA AMPAT: JEJAK EKOWISATA</b></size>\n\n" +
            "Terima kasih telah menjelajahi keindahan alam dan kearifan lokal Raja Ampat.\n" +
            "Mari terus menjaga laut dan alam kita tetap lestari!\n\n" +
            "<size=22><i>Klik kiri untuk kembali ke Main Menu</i></size>";

        float elapsed = 0f;
        int creditsStartFrame = Time.frameCount;
        while (elapsed < creditsDuration)
        {
            elapsed += Time.deltaTime;
            if (Time.frameCount > creditsStartFrame && Input.GetMouseButtonDown(0))
            {
                break;
            }
            yield return null;
        }

        Destroy(creditObj);
    }

    private void SetFadeAlpha(float alpha)
    {
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
        }

        if (fadeBlackScreen != null)
        {
            Color c = fadeBlackScreen.color;
            c.a = alpha;
            fadeBlackScreen.color = c;
        }
    }
}