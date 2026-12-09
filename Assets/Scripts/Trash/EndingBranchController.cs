using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Mengelola percabangan ending di scene Waisai Ending dan Cutscene Airstrip Ending:
/// Menentukan Tour Guide berdasarkan kriteria Secret Ending di jurnal:
///   - Pulau utama selesai dan 2 Sasi atau 20 sampah terkumpul : Aktifkan TourGuide_AltEnding
///   - Jika total sampah di semua scene kurang dari 20, seluruh sampah harus terkumpul.
///
/// Catatan:
/// - Sistem dialog dan sertifikat penghargaan diatur langsung di masing-masing NPC Tour Guide.
/// - Status ending dari 11_Waisai Ending otomatis tersinkronisasi ke 12_CutsceneAirstripEnding
///   (baik melalui GlobalTrashManager maupun status sesi jika sedang mode testing).
/// </summary>
public class EndingBranchController : MonoBehaviour
{
    public static EndingBranchController Instance { get; private set; }

    // Menyimpan hasil pengecekan dari scene Waisai Ending agar tetap konsisten saat lanjut ke Airstrip Ending
    // (terutama saat pengujian langsung di Editor dengan testForceAltEnding).
    private static bool? sessionAltEndingOverride;
    private static bool isSceneHookRegistered;
    private const string SessionAltEndingKey = "EndingBranch_SessionAltEnding";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        sessionAltEndingOverride = null;
        if (isSceneHookRegistered)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            isSceneHookRegistered = false;
        }
    }

    public static void ResetSessionOverride()
    {
        sessionAltEndingOverride = null;
        PlayerPrefs.DeleteKey(SessionAltEndingKey);
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void RegisterSceneHook()
    {
        if (!isSceneHookRegistered)
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            isSceneHookRegistered = true;
        }
    }

    private static bool IsEndingScene(string sceneName)
    {
        return sceneName == "11_Waisai Ending" || sceneName == "12_CutsceneAirstripEnding";
    }

    private static bool RedirectIfEndgameLocked(Scene scene)
    {
        if (IsEndingScene(scene.name) && FreeRoamManager.IsFreeRoamUnlocked())
        {
            PlayerPrefs.SetString("SavedScene", "02_Waisai");
            PlayerPrefs.SetInt("ShouldRestoreSavedPosition", 0);
            PlayerPrefs.DeleteKey("PlayerX");
            PlayerPrefs.DeleteKey("PlayerY");
            PlayerPrefs.DeleteKey("PlayerZ");
            PlayerPrefs.Save();
            SceneManager.LoadScene("02_Waisai");
            return true;
        }
        return false;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (RedirectIfEndgameLocked(scene)) return;

        // Jika di scene tujuan (misal 12_CutsceneAirstripEnding) belum dipasang EndingBranchController,
        // tetap sinkronkan TourGuide_NormalEnding & TourGuide_AltEnding secara otomatis.
        if (scene.name == "12_CutsceneAirstripEnding" && FindFirstObjectByType<EndingBranchController>() == null)
        {
            bool is100Percent = ResolveIsAltEnding(false);
            GameObject normalGuide = FindInSceneByName(scene, "TourGuide_NormalEnding");
            GameObject altGuide = FindInSceneByName(scene, "TourGuide_AltEnding");

            if (normalGuide != null || altGuide != null)
            {
                if (normalGuide != null) normalGuide.SetActive(!is100Percent);
                if (altGuide != null) altGuide.SetActive(is100Percent);
                Debug.Log($"[EndingBranchController] Auto-sync scene '{scene.name}' -> AltEnding: {is100Percent}");
            }
        }
    }

    [Header("Referensi Tour Guide (Check & Uncheck)")]
    [Tooltip("GameObject Tour Guide untuk Normal Ending (sampah belum 100%)")]
    public GameObject tourGuideNormal;

    [Tooltip("GameObject Tour Guide untuk Alternative Ending (sampah 100%)")]
    public GameObject tourGuideAlt;

    [Header("Opsi Otomatisasi")]
    [Tooltip("Jika dicentang, otomatis cek sampah dan aktifkan Tour Guide yang sesuai saat scene dimulai.")]
    public bool autoCheckOnStart = true;

    [Tooltip("Jika dicentang, otomatis mulai dialog pada Tour Guide yang aktif setelah dicek.")]
    public bool autoStartDialogueOnCheck = false;

    [Header("Objective Tracker Awal Scene (Opsional)")]
    [SerializeField] private bool showInitialObjectiveOnCheck = true;
    [SerializeField] private string initialObjectiveText = "Temui Tour Guide";

    [Header("Mode Testing (Editor Only)")]
    [Tooltip("Centang ini untuk menguji Alternative Ending secara langsung di Unity Editor tanpa harus mengumpulkan sampah.")]
    public bool testForceAltEnding = false;

    [Header("Events Tambahan (Opsional)")]
    public UnityEvent onNormalEnding;
    public UnityEvent onAlternativeEnding;

    private void Awake()
    {
        if (RedirectIfEndgameLocked(gameObject.scene)) return;

        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        AutoFindTourGuidesIfEmpty();
    }

    private void Start()
    {
        if (RedirectIfEndgameLocked(gameObject.scene)) return;

        if (autoCheckOnStart)
        {
            CheckAndBranchEnding();
        }
    }

    /// <summary>
    /// Mencari referensi Tour Guide secara otomatis jika belum diisi di Inspector.
    /// </summary>
    private void AutoFindTourGuidesIfEmpty()
    {
        if (tourGuideNormal == null)
        {
            tourGuideNormal = FindInSceneByName(gameObject.scene, "TourGuide_NormalEnding");
        }

        if (tourGuideAlt == null)
        {
            tourGuideAlt = FindInSceneByName(gameObject.scene, "TourGuide_AltEnding");
        }
    }

    private static GameObject FindInSceneByName(Scene scene, string targetName)
    {
        GameObject[] allObjects = Resources.FindObjectsOfTypeAll<GameObject>();
        foreach (GameObject go in allObjects)
        {
            if (go.name == targetName && go.scene == scene)
            {
                return go;
            }
        }
        return null;
    }

    public static bool ResolveIsAltEnding(bool forceAlt)
    {
        if (forceAlt)
        {
            sessionAltEndingOverride = true;
            PlayerPrefs.SetInt(SessionAltEndingKey, 1);
            PlayerPrefs.Save();
            Debug.Log("[EndingBranchController] Mode Testing aktif: testForceAltEnding = true -> Mengaktifkan Alt Ending.");
            return true;
        }

        if (sessionAltEndingOverride.HasValue)
        {
            Debug.Log($"[EndingBranchController] Menggunakan status ending dari scene sebelumnya: AltEnding = {sessionAltEndingOverride.Value}");
            return sessionAltEndingOverride.Value;
        }

        if (PlayerPrefs.HasKey(SessionAltEndingKey))
        {
            bool savedAltEnding = PlayerPrefs.GetInt(SessionAltEndingKey, 0) == 1;
            sessionAltEndingOverride = savedAltEnding;
            Debug.Log($"[EndingBranchController] Menggunakan status ending sesi: AltEnding = {savedAltEnding}");
            return savedAltEnding;
        }

        bool allMainIslandsUnlocked =
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Piaynemo) &&
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Arborek) &&
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Misool) &&
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Friwen) &&
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Sawinggrai) &&
            QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag);

        bool allIslandsDone =
            PlayerPrefs.GetInt("GameCompleted", 0) == 1 ||
            (GamePhaseManager.Instance != null && GamePhaseManager.Instance.GetCurrentPercentage() >= 99f) ||
            allMainIslandsUnlocked;

        int sasiCount = PlayerPrefs.GetInt("Sasi_Count", 0);
        int trashCount = PlayerPrefs.GetInt("TotalTrashCollected", TrashInteractable.totalCollected);
        GlobalTrashManager trashManager = GlobalTrashManager.Instance;
        int totalTrashInGame = trashManager.TotalInGame;
        bool allAvailableTrashCollected = totalTrashInGame > 0
            && totalTrashInGame < 20
            && trashManager.TotalCollected >= totalTrashInGame;
        int endingTrashCount = allAvailableTrashCollected ? 20 : trashCount;
        bool isSecretEndingUnlocked = allIslandsDone && (sasiCount >= 2 || endingTrashCount >= 20);
        sessionAltEndingOverride = isSecretEndingUnlocked;
        PlayerPrefs.SetInt(SessionAltEndingKey, isSecretEndingUnlocked ? 1 : 0);
        PlayerPrefs.Save();

        Debug.Log($"[EndingBranchController] Cek Ending. Pulau selesai: {allIslandsDone}, " +
                  $"Sasi: {sasiCount}, Sampah jurnal: {endingTrashCount}/20 " +
                  $"(terkumpul {trashCount}, total scene {totalTrashInGame}), AltEnding: {isSecretEndingUnlocked}");
        return isSecretEndingUnlocked;
    }

    /// <summary>
    /// Memeriksa kriteria Secret Ending jurnal dan mengaktifkan Tour Guide yang sesuai.
    /// </summary>
    public void CheckAndBranchEnding()
    {
        if (RedirectIfEndgameLocked(gameObject.scene)) return;

        AutoFindTourGuidesIfEmpty();

        if (gameObject.scene.name == "11_Waisai Ending" && !testForceAltEnding)
        {
            ResetSessionOverride();
        }

        bool is100Percent = ResolveIsAltEnding(testForceAltEnding);

        // Terapkan Check & Uncheck (Active / Inactive) pada GameObject Tour Guide
        if (tourGuideNormal != null)
        {
            tourGuideNormal.SetActive(!is100Percent);
            Debug.Log($"[EndingBranchController] TourGuide_NormalEnding set Active: {!is100Percent}");
        }

        if (tourGuideAlt != null)
        {
            tourGuideAlt.SetActive(is100Percent);
            Debug.Log($"[EndingBranchController] TourGuide_AltEnding set Active: {is100Percent}");
        }

        // Panggil UnityEvent opsional jika ada
        if (is100Percent)
        {
            onAlternativeEnding?.Invoke();
        }
        else
        {
            onNormalEnding?.Invoke();
        }

        // Jika diatur untuk langsung memulai dialog secara otomatis
        if (autoStartDialogueOnCheck)
        {
            GameObject targetGuide = is100Percent ? tourGuideAlt : tourGuideNormal;
            if (targetGuide != null)
            {
                Dialogue dialogue = targetGuide.GetComponent<Dialogue>();
                if (dialogue != null)
                {
                    dialogue.StartDialogue();
                }
            }
        }
        else if (showInitialObjectiveOnCheck && !string.IsNullOrWhiteSpace(initialObjectiveText))
        {
            StartCoroutine(ShowInitialObjectiveDelayedRoutine(initialObjectiveText));
        }
    }

    private System.Collections.IEnumerator ShowInitialObjectiveDelayedRoutine(string objectiveText)
    {
        // Tunggu 2 frame agar QuestController.ReconnectUINextFrame() dan UI siap lebih dulu
        yield return null;
        yield return null;

        QuestUI qui = FindFirstObjectByType<QuestUI>(FindObjectsInactive.Include);
        if (qui != null && qui.currentActiveQuest == null)
        {
            qui.ShowStandalonePrompt(objectiveText);
        }
    }
}
