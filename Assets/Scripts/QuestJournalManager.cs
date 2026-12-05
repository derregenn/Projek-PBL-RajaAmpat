using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

[System.Serializable]
public class IslandAwardData
{
    public IslandName island;
    public string displayName;
    [Tooltip("UI Image slot di Travel Journal untuk award pulau ini")]
    public Image awardImage;
    [Tooltip("Sprite siluet/terkunci (gelap)")]
    public Sprite lockedSprite;
    [Tooltip("Sprite award berwarna/terbuka (terang)")]
    public Sprite unlockedSprite;
}

[System.Serializable]
public class JournalEntry
{
    public int pageID;
    public string title;
    [TextArea(2, 5)]
    public string triviaDescription;
    public Sprite pageBackgroundSprite;
    public bool requiresPhoto = false;
    public int photoIDToDisplay;

    [Tooltip("QuestID yang membuka halaman ini jika diselesaikan (opsional)")]
    public string unlockOnQuestID;
    [Tooltip("Atau Pulau yang membuka halaman ini jika pulau tuntas (opsional)")]
    public bool unlockOnIslandComplete = false;
    public IslandName unlockIsland;
}

public class QuestJournalManager : MonoBehaviour
{
    public static QuestJournalManager Instance { get; private set; }

    [Header("Camera & Polaroid Settings")]
    public Image cameraFlash;
    public GameObject polaroidPopup;
    public Image popupPhotoDisplay;
    [Tooltip("Lama tampilan Polaroid sebelum menghilang / lanjut transisi (detik, default 5 detik).")]
    [SerializeField] private float polaroidDisplayDuration = 5f;
    [Header("Photo Capture Feedback")]
    [SerializeField] private AudioClip cameraShutterSfx;
    [SerializeField, Range(0f, 1f)] private float cameraShutterVolume = 0.8f;
    [SerializeField, Min(0f)] private float photoCaptureFeedbackDelay = 0.4f;
    [SerializeField, Min(0f)] private float playerPhotoPoseDuration = 0.6f;
    public float PhotoCaptureFeedbackDelay => 0f * photoCaptureFeedbackDelay;

    [Header("Travel Journal Panel")]
    public GameObject questTabPanel;
    public Button btnCloseJournal;

    [Header("Progress Tracking UI (Kiri Atas Jurnal)")]
    [Tooltip("Teks persentase progres total di kiri atas jurnal")]
    public TextMeshProUGUI progressPercentageText;

    [Header("Quest Tabs (Ongoing & Completed)")]
    [Tooltip("Folder visual/tab sprite")]
    public Image folderImage;
    [Tooltip("Tombol tab untuk switch Ongoing/Completed")]
    public Button tabSwitchButton;
    [Tooltip("Teks quest di panel kiri (akan diisi quest ongoing atau list quest completed)")]
    public TextMeshProUGUI ongoingQuestText;
    public Image questIconImage;
    public Sprite tabOngoingSprite;
    public Sprite tabCompletedSprite;

    [Header("Quest Cards (Ongoing & Completed Multi-Panel)")]
    public GameObject questBoxPanel; // Card 1 (top)
    public GameObject completedCard2; // Card 2 (middle)
    public GameObject completedCard3; // Card 3 (bottom)
    public TextMeshProUGUI completedText2;
    public TextMeshProUGUI completedText3;

    [Header("Island Map Quest Icons")]
    [Tooltip("Daftar sprite *_Icon Quest 1/2/3 dari Map Player per-pulau agar icon Objective Travel Journal selaras dengan Island Map.")]
    public Sprite[] islandMapQuestIconSprites;
    private AudioSource shutterAudioSource;
    private readonly Dictionary<string, Sprite> questIconSpriteLookup = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

    private bool isOngoingTabActive = true;

    [Header("Island Awards Bar")]
    public List<IslandAwardData> islandAwards = new List<IslandAwardData>();
    public Image awardRajaAmpat;
    public Image awardSecretEnding;
    public Sprite awardRajaAmpatLockedSprite;
    public Sprite awardRajaAmpatUnlockedSprite;
    public Sprite awardSecretEndingLockedSprite;
    public Sprite awardSecretEndingUnlockedSprite;
    public TextMeshProUGUI trashStatusText;

    [Header("Halaman Jurnal (Kanan)")]
    public Image journalPageImage;
    public Image journalPhotoImage;
    public GameObject noPhotoWarning;
    public TextMeshProUGUI pageNumberText;
    public Button btnPrevPage;
    public Button btnNextPage;

    [Tooltip("Sprite halaman terkunci")]
    public Sprite lockedPageSprite;

    [Header("Database Jurnal & Foto")]
    public JournalEntry[] allJournalDatabase;
    public List<int> unlockedPages = new List<int>();

    public Sprite[] allPhotoSpritesDatabase;
    private Dictionary<int, Sprite> collectedPhotos = new Dictionary<int, Sprite>();

    private int currentJournalIndex = 0;
    private bool isFlashing = false;
    private Coroutine playerPhotoPoseRoutine;
    private GamePhaseManager subscribedGamePhaseManager;
    private bool isListeningToGameEvents;

    // Quest caching
    [HideInInspector] public string currentOngoingQuest = "Jelajahi keindahan Raja Ampat!";
    [HideInInspector] public string lastCompletedQuest = "Belum ada misi selesai.";
    private List<string> completedQuestTitles = new List<string>();
    private HashSet<string> completedQuestIDs = new HashSet<string>();
    private HashSet<IslandName> unlockedAwardIslands = new HashSet<IslandName>();

    private const string SaveKeyUnlockedPages = "QJM_UnlockedPages";
    private const string SaveKeyCollectedPhotos = "QJM_CollectedPhotos";
    private const string SaveKeyCompletedQuests = "QJM_CompletedQuests";
    private const string SaveKeyCompletedQuestIDs = "QJM_CompletedQuestIDs";
    private const string SaveKeyUnlockedIslands = "QJM_UnlockedIslands";
    private const string SaveKeyJournalUnlocked = "QJM_JournalUnlocked";
    private static HashSet<string> cachedPersistentCompletedQuestIDs;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticPersistentCaches()
    {
        cachedPersistentCompletedQuestIDs = null;
    }

    public static void InvalidatePersistentQuestCache()
    {
        cachedPersistentCompletedQuestIDs = null;
    }

    private static void EnsurePersistentQuestCacheLoaded()
    {
        if (cachedPersistentCompletedQuestIDs != null) return;
        cachedPersistentCompletedQuestIDs = new HashSet<string>(StringComparer.Ordinal);
        AddDelimitedQuestIdsToSet(PlayerPrefs.GetString("GPM_CompletedQuests", ""), cachedPersistentCompletedQuestIDs);
        AddDelimitedQuestIdsToSet(PlayerPrefs.GetString(SaveKeyCompletedQuestIDs, ""), cachedPersistentCompletedQuestIDs);
    }

    private static void AddDelimitedQuestIdsToSet(string raw, HashSet<string> targetSet)
    {
        if (string.IsNullOrEmpty(raw)) return;
        string[] parts = raw.Split(',', '|');
        for (int i = 0; i < parts.Length; i++)
        {
            string trimmed = parts[i].Trim();
            if (!string.IsNullOrEmpty(trimmed)) targetSet.Add(trimmed);
        }
    }

    private static readonly Dictionary<string, string> KnownQuestTitles = new Dictionary<string, string>
    {
        { "01_Airstrip", "Keluar dari Bandara" },
        { "01_Waisai", "Baca Papan Informasi di Sekitar Pulau" },
        { "02_Waisai", "Temui Tour Guide di Dekat Pantai" },
        { "03_Waisai", "Menuju Petugas Hub" },
        { "01_Piaynemo", "Temui Tour Guide di Piaynemo" },
        { "02_Piaynemo", "Naik ke Puncak Bukit" },
        { "03_Piaynemo", "Potret Keindahan Piaynemo" },
        { "04_Piaynemo", "Turun dari Puncak Bukit" },
        { "05_Piaynemo", "Bersihkan Sampah di Pesisir Pantai" },
        { "06_Piaynemo", "Kembali ke Dermaga" },
        { "06_Pianemo", "Kembali ke Dermaga" },
        { "01_Misool", "Temui Tour Guide di Misool" },
        { "02_Misool", "Baca Papan Informasi di Misool" },
        { "03_Misool", "Temui Warga Lokal Misool" },
        { "04_Misool", "Menyelam ke Bawah Laut Misool" },
        { "05_Misool", "Selamatkan Biota Laut dari Sampah" },
        { "06_Misool", "Foto Biota Laut Misool" },
        { "07_Misool", "Kembali ke Daratan Misool" },
        { "08_Misool", "Kembali ke Dermaga Misool" },
        { "01_Arborek", "Bantu Tetua Adat Mencari Kotak Umpan" },
        { "02_Arborek", "Bantu Tetua Adat Mencari Kerang" },
        { "03_Arborek", "Lakukan Ritual Sasi di Pantai" },
        { "04_Arborek", "Jawab Pertanyaan Tetua Adat" },
        { "05_Arborek", "Potret Desa Wisata Arborek" },
        { "06_Arborek", "Kembali ke Dermaga Arborek" },
        { "01_Sawinggrai", "Beri Makan Ikan di Dermaga" },
        { "02_Sawinggrai", "Menyelam ke Laut Sawinggrai" },
        { "03_Sawinggrai", "Potret Ikan di Laut Sawinggrai" },
        { "04_Sawinggrai", "Serahkan Foto ke Pembisnis" },
        { "05_Sawinggrai", "Serahkan Foto ke Pembisnis" },
        { "01_Friwen", "Ikat Perahu yang Lepas di Pantai" },
        { "02_Friwen", "Jawab Trivia Warga Lokal Friwen" },
        { "03_Friwen", "Potret Keindahan Pasir Timbul" },
        { "04_Friwen", "Jalan ke kiri dan baca Friwen Wall" },
        { "10", "Kembali ke Tour Guide Friwen" },
        { "01_Gag", "Bantu Peneliti Mengambil Sampel Air" },
        { "02_Gag", "Minta Air Bersih ke Peneliti" },
        { "03_Gag", "Berikan Air Bersih ke Tetua Adat" },
        { "04_Gag", "Bicara dengan Peneliti Gag" },
        { "05_Gag", "Antarkan Air ke Tetua Adat" },
        { "06_Gag", "Lihat Kondisi Tambang dari Bukit" },
        { "07_Gag", "Bicara dengan Tetua Adat Gag" },
        { "08_Gag", "Kembali ke Dermaga Pulau Gag" },
        { "01", "Bantu Peneliti Mengambil Sampel Air" },
        { "02", "Minta Air Bersih ke Peneliti" },
        { "03", "Berikan Air Bersih ke Tetua Adat" },
        { "04", "Cari Sagu untuk Tetua Adat" },
        { "05", "Berikan Sagu ke Tetua Adat" },
        { "06", "Bicara dengan Tetua Adat Gag" },
        { "07", "Lihat Kondisi Tambang dari Bukit" },
        { "08", "Kembali ke Dermaga Pulau Gag" }
    };

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            CheckFreshTestPlayReset();
            LoadJournalSaveData();
        }
        else if (Instance != this)
        {
            // Jika ada instance baru di scene baru, transfer referensi UI scene ke Instance persistent
            Instance.AdoptUIReferences(this);
            Destroy(gameObject);
            return;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (this != Instance) return;
        RebindSceneJournalUI(scene);
        StartCoroutine(RebindSceneJournalUINextFrame(scene));
    }

    private IEnumerator RebindSceneJournalUINextFrame(Scene scene)
    {
        yield return null;
        if (this == Instance && scene.IsValid() && scene.isLoaded)
        {
            RebindSceneJournalUI(scene);
        }
    }

    private void RebindSceneJournalUI(Scene scene)
    {
        ConfigurePhotoPopup();
        QuestTabUI tabUI = FindSceneQuestTabUI(scene) ?? FindFirstObjectByType<QuestTabUI>(FindObjectsInactive.Include);
        if (tabUI != null)
        {
            bool wasOpen = tabUI.gameObject.activeSelf;
            questTabPanel = tabUI.gameObject;
            tabUI.EnsureDropShadow();
            tabUI.EnsureStandardTransform();
            tabUI.EnsureCanvasSortingOrder();
            tabUI.EnsureStandardPageIndicator();
            tabUI.RegisterToJournalManager();
            if (!wasOpen && questTabPanel != null)
            {
                questTabPanel.SetActive(false);
            }
        }
        SelectJournalPageForScene(scene.name);
        UpdateAllJournalSystems();
    }

    private void SelectJournalPageForScene(string sceneName)
    {
        IslandName? island = GetIslandFromSceneName(sceneName);
        if (!island.HasValue || allJournalDatabase == null) return;

        int firstIslandPage = -1;
        for (int i = 0; i < allJournalDatabase.Length; i++)
        {
            JournalEntry entry = allJournalDatabase[i];
            if (entry == null || entry.unlockIsland != island.Value) continue;

            if (firstIslandPage < 0) firstIslandPage = i;
            if (unlockedPages.Contains(entry.pageID))
            {
                currentJournalIndex = i;
                return;
            }
        }

        if (firstIslandPage >= 0)
        {
            currentJournalIndex = firstIslandPage;
        }
    }

    private static QuestTabUI FindSceneQuestTabUI(Scene scene)
    {
        if (!scene.IsValid()) return null;
        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] == null) continue;
            QuestTabUI found = roots[i].GetComponentInChildren<QuestTabUI>(true);
            if (found != null) return found;
        }
        return null;
    }

    private void CheckFreshTestPlayReset()
    {
        const string FreshTestPlayKey = "FreshTestPlay_Reset_v2";
        if (PlayerPrefs.GetInt(FreshTestPlayKey, 0) == 0)
        {
            Debug.Log("<color=cyan>[QuestJournalManager] Menginisialisasi Fresh Test Play: Mereset seluruh save data ke 0%.</color>");
            ResetAllProgress(false);
            PlayerPrefs.SetInt(FreshTestPlayKey, 1);
            PlayerPrefs.Save();
        }
    }

    private void Start()
    {
        InitializeUI();
        ListenToGameEvents();
        UpdateAllJournalSystems();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }
        UnlistenGameEvents();
    }

    private void Update()
    {
        if (Dialogue.IsAnyDialogueActive || InteractionInputLock.IsDialogueActive)
        {
            if (questTabPanel != null && questTabPanel.activeSelf)
            {
                CloseJournal();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Tab) && !isFlashing)
        {
            if (!IsJournalUnlocked()) return;
            ToggleJournalPanel();
        }
    }

    public static bool IsJournalUnlockedPersistent()
    {
        if (PlayerPrefs.GetInt(SaveKeyJournalUnlocked, 0) == 1) return true;
        if (HasCompletedQuestIDPersistent("02_Waisai") ||
            HasCompletedQuestIDPersistent("Tour_Guide_Quest") ||
            HasCompletedQuestIDPersistent("03_Waisai"))
        {
            return true;
        }

        string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(activeScene)) return false;

        if (activeScene == "01_MainMenu" || activeScene == "02_CutsceneAirstrip" || activeScene == "02_Waisai")
        {
            return false;
        }

        return true;
    }

    public bool IsJournalUnlocked() => IsJournalUnlockedPersistent();

    public void UnlockJournal()
    {
        PlayerPrefs.SetInt(SaveKeyJournalUnlocked, 1);
        PlayerPrefs.Save();
        CanvasHUDAutoBinder.Instance?.RefreshJournalButtonState();
    }

    // =========================================================
    // INITIALIZATION & UI ADOPTION
    // =========================================================

    private void InitializeUI()
    {
        ConfigurePhotoPopup();

        if (questTabPanel == null)
        {
            QuestTabUI tabUI = FindFirstObjectByType<QuestTabUI>(FindObjectsInactive.Include);
            if (tabUI != null)
            {
                tabUI.RegisterToJournalManager();
                questTabPanel = tabUI.gameObject;
            }
        }

        if (cameraFlash != null) cameraFlash.color = new Color(1, 1, 1, 0);
        if (polaroidPopup != null) polaroidPopup.SetActive(false);
        if (questTabPanel != null)
        {
            if (journalPageImage == null)
            {
                Transform bgTr = questTabPanel.transform.Find("RightPanel/JournalBackground")
                              ?? questTabPanel.transform.Find("RightPanel");
                if (bgTr != null)
                {
                    journalPageImage = bgTr.GetComponent<Image>();
                }
            }
            questTabPanel.SetActive(false);
        }

        // Pasang listener tombol UI jika belum terhubung
        if (btnPrevPage != null)
        {
            btnPrevPage.onClick.RemoveListener(PrevPage);
            btnPrevPage.onClick.AddListener(PrevPage);
        }
        if (btnNextPage != null)
        {
            btnNextPage.onClick.RemoveListener(NextPage);
            btnNextPage.onClick.AddListener(NextPage);
        }
        if (btnCloseJournal != null)
        {
            btnCloseJournal.onClick.RemoveListener(CloseJournal);
            btnCloseJournal.onClick.AddListener(CloseJournal);
        }
        if (tabSwitchButton != null)
        {
            tabSwitchButton.onClick.RemoveListener(ToggleQuestTab);
            tabSwitchButton.onClick.AddListener(ToggleQuestTab);
        }

        // Halaman awal default selalu terbuka (Page 1)
        if (allJournalDatabase != null && allJournalDatabase.Length > 0)
        {
            // Pastikan seluruh halaman tidak memblokir render karena foto terpisah (semua gambar halaman sudah pre-rendered)
            foreach (var entry in allJournalDatabase)
            {
                if (entry != null)
                {
                    entry.requiresPhoto = false;
                }
            }

            if (!unlockedPages.Contains(allJournalDatabase[0].pageID))
            {
                unlockedPages.Add(allJournalDatabase[0].pageID);
                SaveJournalSaveData();
            }
        }
    }

    public void AdoptUIReferences(QuestJournalManager sceneManager)
    {
        if (sceneManager == null) return;

        if (sceneManager.cameraFlash != null) this.cameraFlash = sceneManager.cameraFlash;
        this.polaroidPopup = sceneManager.polaroidPopup;
        this.popupPhotoDisplay = sceneManager.popupPhotoDisplay;
        if (sceneManager.polaroidDisplayDuration > 0f) this.polaroidDisplayDuration = sceneManager.polaroidDisplayDuration;

        if (sceneManager.questTabPanel != null) this.questTabPanel = sceneManager.questTabPanel;
        if (sceneManager.btnCloseJournal != null) this.btnCloseJournal = sceneManager.btnCloseJournal;
        if (sceneManager.progressPercentageText != null) this.progressPercentageText = sceneManager.progressPercentageText;

        if (sceneManager.folderImage != null) this.folderImage = sceneManager.folderImage;
        if (sceneManager.tabSwitchButton != null) this.tabSwitchButton = sceneManager.tabSwitchButton;
        if (sceneManager.ongoingQuestText != null) this.ongoingQuestText = sceneManager.ongoingQuestText;
        if (sceneManager.questIconImage != null) this.questIconImage = sceneManager.questIconImage;
        if (sceneManager.questBoxPanel != null) this.questBoxPanel = sceneManager.questBoxPanel;
        if (sceneManager.completedCard2 != null) this.completedCard2 = sceneManager.completedCard2;
        if (sceneManager.completedCard3 != null) this.completedCard3 = sceneManager.completedCard3;
        if (sceneManager.completedText2 != null) this.completedText2 = sceneManager.completedText2;
        if (sceneManager.completedText3 != null) this.completedText3 = sceneManager.completedText3;
        if (sceneManager.awardRajaAmpat != null) this.awardRajaAmpat = sceneManager.awardRajaAmpat;
        if (sceneManager.awardSecretEnding != null) this.awardSecretEnding = sceneManager.awardSecretEnding;
        if (sceneManager.awardRajaAmpatLockedSprite != null) this.awardRajaAmpatLockedSprite = sceneManager.awardRajaAmpatLockedSprite;
        if (sceneManager.awardRajaAmpatUnlockedSprite != null) this.awardRajaAmpatUnlockedSprite = sceneManager.awardRajaAmpatUnlockedSprite;
        if (sceneManager.awardSecretEndingLockedSprite != null) this.awardSecretEndingLockedSprite = sceneManager.awardSecretEndingLockedSprite;
        if (sceneManager.awardSecretEndingUnlockedSprite != null) this.awardSecretEndingUnlockedSprite = sceneManager.awardSecretEndingUnlockedSprite;
        if (sceneManager.trashStatusText != null) this.trashStatusText = sceneManager.trashStatusText;
        if (sceneManager.tabOngoingSprite != null && !IsLegacyV1Sprite(sceneManager.tabOngoingSprite))
            this.tabOngoingSprite = sceneManager.tabOngoingSprite;
        if (sceneManager.tabCompletedSprite != null && !IsLegacyV1Sprite(sceneManager.tabCompletedSprite))
            this.tabCompletedSprite = sceneManager.tabCompletedSprite;
        if (sceneManager.cameraShutterSfx != null) this.cameraShutterSfx = sceneManager.cameraShutterSfx;
        if (sceneManager.islandMapQuestIconSprites != null && sceneManager.islandMapQuestIconSprites.Length > 0)
        {
            this.islandMapQuestIconSprites = sceneManager.islandMapQuestIconSprites;
            questIconSpriteLookup.Clear();
        }

        if (sceneManager.journalPageImage != null) this.journalPageImage = sceneManager.journalPageImage;
        if (sceneManager.journalPhotoImage != null) this.journalPhotoImage = sceneManager.journalPhotoImage;
        if (sceneManager.noPhotoWarning != null) this.noPhotoWarning = sceneManager.noPhotoWarning;
        if (sceneManager.pageNumberText != null) this.pageNumberText = sceneManager.pageNumberText;
        if (sceneManager.btnPrevPage != null) this.btnPrevPage = sceneManager.btnPrevPage;
        if (sceneManager.btnNextPage != null) this.btnNextPage = sceneManager.btnNextPage;

        if (this.islandAwards == null || this.islandAwards.Count == 0)
        {
            if (sceneManager.islandAwards != null && sceneManager.islandAwards.Count > 0)
            {
                this.islandAwards = sceneManager.islandAwards;
            }
        }
        else if (sceneManager.islandAwards != null && sceneManager.islandAwards.Count > 0)
        {
            foreach (var sceneAward in sceneManager.islandAwards)
            {
                if (sceneAward == null) continue;
                var existing = this.islandAwards.Find(a => a.island == sceneAward.island);
                if (existing != null)
                {
                    if (sceneAward.awardImage != null) existing.awardImage = sceneAward.awardImage;
                    if (existing.lockedSprite == null && sceneAward.lockedSprite != null) existing.lockedSprite = sceneAward.lockedSprite;
                    if (existing.unlockedSprite == null && sceneAward.unlockedSprite != null) existing.unlockedSprite = sceneAward.unlockedSprite;
                }
            }
        }

        if (sceneManager.allJournalDatabase != null && sceneManager.allJournalDatabase.Length >= 17)
        {
            this.allJournalDatabase = sceneManager.allJournalDatabase;
        }
        this.allPhotoSpritesDatabase = sceneManager.allPhotoSpritesDatabase;

        QuestTabUI tabUI = FindSceneQuestTabUI(sceneManager.gameObject.scene)
                        ?? FindFirstObjectByType<QuestTabUI>(FindObjectsInactive.Include);
        if (tabUI != null)
        {
            tabUI.RegisterToJournalManager();
        }

        InitializeUI();
        UpdateAllJournalSystems();
    }

    private static bool IsLegacyV1Sprite(Sprite sp)
    {
        if (sp == null) return false;
        string n = sp.name.ToLower();
        return n.Contains("tabquest") || n == "journal1" || n == "journal2" || n.Contains("award_pianemo_");
    }

    private void ListenToGameEvents()
    {
        if (isListeningToGameEvents) return;

        QuestController.OnQuestCompleted += HandleQuestCompleted;

        subscribedGamePhaseManager = GamePhaseManager.Instance;
        if (subscribedGamePhaseManager != null)
        {
            subscribedGamePhaseManager.OnPercentageUpdated?.AddListener(OnGameProgressUpdated);
            subscribedGamePhaseManager.OnIslandCompleted?.AddListener(OnIslandCompletedHandler);
        }

        isListeningToGameEvents = true;
    }

    private void ConfigurePhotoPopup()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (polaroidPopup == null || polaroidPopup.scene != activeScene)
        {
            string popupName = polaroidPopup != null ? polaroidPopup.name : "PolaroidPopup";
            polaroidPopup = FindSceneObject(activeScene, popupName);
        }

        if (popupPhotoDisplay == null || popupPhotoDisplay.gameObject.scene != activeScene)
        {
            string displayName = popupPhotoDisplay != null ? popupPhotoDisplay.gameObject.name : null;
            popupPhotoDisplay = null;

            if (polaroidPopup != null)
            {
                Image[] images = polaroidPopup.GetComponentsInChildren<Image>(true);
                if (!string.IsNullOrEmpty(displayName))
                {
                    foreach (Image image in images)
                    {
                        if (image.gameObject.name == displayName)
                        {
                            popupPhotoDisplay = image;
                            break;
                        }
                    }
                }

                if (popupPhotoDisplay == null)
                {
                    foreach (Image image in images)
                    {
                        if (image.gameObject != polaroidPopup && image.gameObject.activeSelf && image.sprite != null)
                        {
                            popupPhotoDisplay = image;
                            break;
                        }
                    }
                }

                if (popupPhotoDisplay == null)
                {
                    popupPhotoDisplay = polaroidPopup.GetComponent<Image>();
                }
            }
        }

        if (popupPhotoDisplay != null && popupPhotoDisplay.sprite != null &&
            (allPhotoSpritesDatabase == null || allPhotoSpritesDatabase.Length <= 1))
        {
            allPhotoSpritesDatabase = new[] { popupPhotoDisplay.sprite };
        }
    }

    private static GameObject FindSceneObject(Scene scene, string objectName)
    {
        if (!scene.IsValid() || string.IsNullOrEmpty(objectName))
        {
            return null;
        }

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform[] transforms = root.GetComponentsInChildren<Transform>(true);
            foreach (Transform item in transforms)
            {
                if (item.name == objectName)
                {
                    return item.gameObject;
                }
            }
        }

        return null;
    }

    private void UnlistenGameEvents()
    {
        if (!isListeningToGameEvents) return;

        QuestController.OnQuestCompleted -= HandleQuestCompleted;

        if (subscribedGamePhaseManager != null)
        {
            subscribedGamePhaseManager.OnPercentageUpdated?.RemoveListener(OnGameProgressUpdated);
            subscribedGamePhaseManager.OnIslandCompleted?.RemoveListener(OnIslandCompletedHandler);
        }

        subscribedGamePhaseManager = null;
        isListeningToGameEvents = false;
    }

    // =========================================================
    // EVENT HANDLERS
    // =========================================================

    public void RecordCompletedQuest(string questID, string questTitle = null)
    {
        if (!string.IsNullOrEmpty(questID) && completedQuestIDs.Contains(questID))
        {
            UpdateProgressUI();
            RefreshQuestTabText();
            return;
        }

        string resolvedTitle = questTitle;

        if (!string.IsNullOrEmpty(questID) && KnownQuestTitles.TryGetValue(questID, out string canonicalTitle))
        {
            if (string.IsNullOrEmpty(resolvedTitle) ||
                resolvedTitle == "Tidak ada misi aktif." ||
                resolvedTitle == "Jelajahi keindahan Raja Ampat!")
            {
                resolvedTitle = canonicalTitle;
            }
        }

        if (!string.IsNullOrEmpty(resolvedTitle) &&
            resolvedTitle != "Tidak ada misi aktif." &&
            resolvedTitle != "Jelajahi keindahan Raja Ampat!")
        {
            if (!string.IsNullOrEmpty(questID))
            {
                completedQuestIDs.Add(questID);
            }

            lastCompletedQuest = resolvedTitle;
            if (!completedQuestTitles.Contains(resolvedTitle))
            {
                completedQuestTitles.Add(resolvedTitle);
                SaveJournalSaveData();
            }
        }

        UpdateProgressUI();
        RefreshQuestTabText();
    }

    private void HandleQuestCompleted(string questID)
    {
        RecordCompletedQuest(questID, null);

        if (string.Equals(questID, "02_Waisai", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(questID, "Tour_Guide_Quest", System.StringComparison.OrdinalIgnoreCase)
            || string.Equals(questID, "03_Waisai", System.StringComparison.OrdinalIgnoreCase))
        {
            UnlockJournal();
        }

        // Cek unlock halaman berdasarkan QuestID yang selesai
        CheckJournalPageUnlocks(questID);

        // Cek apakah quest ini adalah quest terakhir pulau yang membuka Award
        CheckFinalQuestIslandUnlock(questID);

        // Update UI
        UpdateAllJournalSystems();
    }

    private void CheckFinalQuestIslandUnlock(string questID)
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        IslandName? completedIsland = null;

        switch (questID)
        {
            case "01_Airstrip":
                completedIsland = IslandName.Airstrip;
                break;
            case "03_Waisai":
                completedIsland = IslandName.Waisai;
                break;
            case "06_Piaynemo":
                completedIsland = IslandName.Piaynemo;
                break;
            case "07_Misool":
            case "08_Misool":
                if (IsFinalQuestOfIslandDone(IslandName.Misool))
                    completedIsland = IslandName.Misool;
                break;
            case "05_Arborek":
            case "06_Arborek":
                completedIsland = IslandName.Arborek;
                break;
            case "04_Sawinggrai":
            case "03_Sawinggrai":
                if (IsFinalQuestOfIslandDone(IslandName.Sawinggrai))
                    completedIsland = IslandName.Sawinggrai;
                break;
            case "10":
            case "03_Friwen":
            case "04_Friwen":
                if (IsFinalQuestOfIslandDone(IslandName.Friwen))
                    completedIsland = IslandName.Friwen;
                break;
            case "08_Gag":
                completedIsland = IslandName.Gag;
                break;
            case "08":
                // Quest ID 08 adalah Gag HANYA jika berada di Pulau Gag (di Friwen 08 adalah quest Friwen)
                if (sceneName.Contains("Gag") && !sceneName.Contains("Friwen"))
                {
                    completedIsland = IslandName.Gag;
                }
                break;
        }

        if (completedIsland.HasValue)
        {
            UnlockIslandAward(completedIsland.Value);
            Debug.Log($"<color=green>[QuestJournalManager] Quest '{questID}' menuntaskan pulau {completedIsland.Value}! Award & Halaman Pulau Terbuka!</color>");
        }
    }

    public void UnlockIslandAward(IslandName island)
    {
        unlockedAwardIslands.Add(island);
        PlayerPrefs.SetInt("QJM_Award_" + island.ToString(), 1);
        PlayerPrefs.SetInt("GPM_Island_" + island.ToString(), 1);
        PlayerPrefs.SetInt("Island_" + (int)island, 1);
        PlayerPrefs.SetInt("BoatTriviaDone_" + island.ToString(), 1);
        PlayerPrefs.Save();
        SaveJournalSaveData();
        CheckIslandPageUnlocks(island);
        UpdateAwardsUI();
    }

    public static IslandName? GetIslandFromSceneName(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return null;

        if (sceneName.Contains("Airstrip")) return IslandName.Airstrip;
        if (sceneName.Contains("Waisai")) return IslandName.Waisai;
        if (sceneName.Contains("Pianemo") || sceneName.Contains("Piaynemo")) return IslandName.Piaynemo;
        if (sceneName.Contains("Misool")) return IslandName.Misool;
        if (sceneName.Contains("Arborek")) return IslandName.Arborek;
        if (sceneName.Contains("Sawinggrai")) return IslandName.Sawinggrai;
        if (sceneName.Contains("Friwen")) return IslandName.Friwen;
        if (sceneName.Contains("Gag")) return IslandName.Gag;

        return null;
    }

    public void UnlockIslandAwardForCurrentScene()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        IslandName? island = GetIslandFromSceneName(sceneName);

        if (island.HasValue && IsFinalQuestOfIslandDone(island.Value))
        {
            UnlockIslandAward(island.Value);
        }
    }

    private void OnGameProgressUpdated(float percentage)
    {
        UpdateProgressUI(percentage);
        if (percentage >= 100f)
        {
            UnlockNewPage(12);
            UnlockNewPage(17);
        }
    }

    private void OnIslandCompletedHandler(IslandName island)
    {
        UnlockIslandAward(island);
    }

    // =========================================================
    // JOURNAL VISIBILITY & CONTROLS
    // =========================================================

    public void ToggleJournalPanel()
    {
        if (!IsJournalUnlocked()) return;

        if (questTabPanel == null)
        {
            // Coba auto-find QuestTabUI jika belum terhubung
            QuestTabUI tabUI = FindFirstObjectByType<QuestTabUI>(FindObjectsInactive.Include);
            if (tabUI != null)
            {
                tabUI.RegisterToJournalManager();
                questTabPanel = tabUI.gameObject;
            }
            else
            {
                GameObject found = GameObject.Find("QuestTabUI");
                if (found != null) questTabPanel = found;
            }

            if (questTabPanel == null)
            {
                Debug.LogWarning("[QuestJournalManager] questTabPanel belum ter-assign.");
                return;
            }
        }

        if (questTabPanel == null || !questTabPanel.activeSelf)
        {
            if (Dialogue.IsAnyDialogueActive || InteractionInputLock.IsDialogueActive) return;
        }

        bool willOpen = !questTabPanel.activeSelf;
        questTabPanel.SetActive(willOpen);
        Time.timeScale = willOpen ? 0f : 1f;

        if (willOpen)
        {
            QuestTabUI tabUI = questTabPanel.GetComponent<QuestTabUI>();
            if (tabUI != null)
            {
                tabUI.EnsureStandardTransform();
                tabUI.EnsureStandardJournalLayout();
                tabUI.EnsureStandardAwardsLayout();
                tabUI.EnsureCanvasSortingOrder();
            }
            UpdateAllJournalSystems();
        }
    }

    public void CloseJournal()
    {
        if (questTabPanel != null) questTabPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    // =========================================================
    // PROGRESS TRACKING (KIRI ATAS)
    // =========================================================

    private bool isUpdatingProgressUI = false;

    private void UpdateProgressUI(float percentage = -1f)
    {
        if (isUpdatingProgressUI) return;
        isUpdatingProgressUI = true;

        try
        {
            if (percentage < 0f && GamePhaseManager.Instance != null)
            {
                percentage = GamePhaseManager.Instance.GetCurrentPercentage();
            }

            // Jika persentase masih 0 atau GamePhaseManager belum menghitung, hitung secara mandiri dari aktivitas player
            if (percentage <= 0f)
            {
                float calculated = CalculateFallbackPercentageFromIslands();
                if (calculated <= 0f)
                {
                    int completedCount = completedQuestTitles != null ? completedQuestTitles.Count : 0;
                    if (completedQuestIDs != null && completedQuestIDs.Count > completedCount)
                    {
                        completedCount = completedQuestIDs.Count;
                    }
                    int trashCountFallback = PlayerPrefs.GetInt("TotalTrashCollected", TrashInteractable.totalCollected);
                    calculated = Mathf.Clamp((completedCount * 2.1f) + Mathf.Min(10f, (trashCountFallback / 20f * 10f)), 0f, 84f);
                }
                percentage = Mathf.Clamp(calculated, 0f, 100f);

                if (percentage > 0f &&
                    GamePhaseManager.Instance != null &&
                    !Mathf.Approximately(GamePhaseManager.Instance.GetCurrentPercentage(), percentage))
                {
                    GamePhaseManager.Instance.SetPercentageDirectly(percentage);
                }
            }

            int displayPct = Mathf.FloorToInt(percentage);

            if (progressPercentageText != null)
            {
                progressPercentageText.text = $"Progress: {displayPct}%";
            }

            if (trashStatusText != null)
            {
                int trashCount = PlayerPrefs.GetInt("TotalTrashCollected", TrashInteractable.totalCollected);
                trashStatusText.text = $"{trashCount}/20";
            }
        }
        finally
        {
            isUpdatingProgressUI = false;
        }
    }

    public string GetCurrentIslandDisplayName()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (sceneName.Contains("Waisai") || sceneName.Contains("Airstrip")) return "Pulau Waisai";
        if (sceneName.Contains("Pianemo")) return "Pulau Piaynemo";
        if (sceneName.Contains("Misool")) return "Pulau Misool";
        if (sceneName.Contains("Arborek")) return "Pulau Arborek";
        if (sceneName.Contains("Sawinggrai")) return "Pulau Sawinggrai";
        if (sceneName.Contains("Friwen")) return "Pulau Friwen";
        if (sceneName.Contains("Gag")) return "Pulau Gag";
        return "Raja Ampat";
    }

    // =========================================================
    // QUEST TAB (ONGOING & COMPLETED)
    // =========================================================

    public void ToggleQuestTab()
    {
        if (!IsJournalUnlocked()) return;

        if (questTabPanel == null)
        {
            QuestTabUI tabUI = FindFirstObjectByType<QuestTabUI>(FindObjectsInactive.Include);
            if (tabUI != null)
            {
                tabUI.RegisterToJournalManager();
                questTabPanel = tabUI.gameObject;
            }
        }

        if (questTabPanel != null && !questTabPanel.activeSelf)
        {
            if (Dialogue.IsAnyDialogueActive || InteractionInputLock.IsDialogueActive) return;
            ToggleJournalPanel();
            return;
        }

        isOngoingTabActive = !isOngoingTabActive;
        RefreshTabVisual();
        RefreshQuestTabText();
    }

    public void SetTab(bool ongoing)
    {
        isOngoingTabActive = ongoing;
        RefreshTabVisual();
        RefreshQuestTabText();
    }

    private void RefreshTabVisual()
    {
        if (folderImage != null)
        {
            folderImage.sprite = isOngoingTabActive ? tabOngoingSprite : tabCompletedSprite;
        }
    }

    private Sprite ResolveQuestIconSpriteForOngoing()
    {
        string activeQuestId = "";
        if (QuestController.Instance != null && QuestController.Instance.ActiveQuests != null)
        {
            for (int i = 0; i < QuestController.Instance.ActiveQuests.Count; i++)
            {
                Quest q = QuestController.Instance.ActiveQuests[i];
                if (q != null && !q.IsComplete && !string.IsNullOrEmpty(q.QuestID))
                {
                    activeQuestId = q.QuestID;
                    break;
                }
            }
        }

        IslandName? sceneIsland = GetIslandFromSceneName(SceneManager.GetActiveScene().name);
        Sprite resolved = ResolveQuestIconSprite(activeQuestId, currentOngoingQuest, sceneIsland);
        if (resolved != null) return resolved;

        // Fallback ke LevelMinimap di scene aktif berdasarkan questTargetIcons[0/1/2]
        LevelMinimap minimap = FindFirstObjectByType<LevelMinimap>(FindObjectsInactive.Include);
        if (minimap != null && minimap.questTargetIcons != null && minimap.questTargetIcons.Count > 0)
        {
            int idx = 0;
            if (MasterQuestManager.Instance != null)
            {
                int st = MasterQuestManager.Instance.CurrentStage;
                if (minimap.questTargetIcons.Count >= 3)
                {
                    if (st >= 6) idx = 2;
                    else if (st >= 3) idx = 1;
                }
                else if (minimap.questTargetIcons.Count == 2 && st >= 5)
                {
                    idx = 1;
                }
            }
            idx = Mathf.Clamp(idx, 0, minimap.questTargetIcons.Count - 1);
            if (minimap.questTargetIcons[idx] != null) return minimap.questTargetIcons[idx];
        }

        return null;
    }

    private Sprite ResolveQuestIconSprite(string questID, string questTitle, IslandName? fallbackIsland = null)
    {
        EnsureQuestIconLookup();

        string id = questID ?? "";
        if (string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(questTitle))
        {
            foreach (var kv in KnownQuestTitles)
            {
                if (string.Equals(kv.Value, questTitle, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(questTitle) && questTitle.IndexOf(kv.Value, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    id = kv.Key;
                    break;
                }
            }
        }

        string prefix = null;
        int iconNum = 1;

        if (!string.IsNullOrEmpty(id))
        {
            if (id.Contains("Piaynemo") || id.Contains("Pianemo"))
            {
                prefix = "Piaynemo";
                iconNum = (id == "03_Piaynemo") ? 2 : ((id == "05_Piaynemo" || id == "06_Piaynemo" || id == "06_Pianemo") ? 3 : 1);
            }
            else if (id.Contains("Misool"))
            {
                prefix = "Misool";
                iconNum = (id == "04_Misool" || id == "05_Misool") ? 2 : ((id == "06_Misool" || id == "07_Misool") ? 3 : 1);
            }
            else if (id.Contains("Arborek"))
            {
                prefix = "Arborek";
                iconNum = (id == "03_Arborek" || id == "04_Arborek") ? 2 : ((id == "05_Arborek" || id == "06_Arborek") ? 3 : 1);
            }
            else if (id.Contains("Sawinggrai"))
            {
                prefix = "Sawinggrai";
                iconNum = (id == "02_Sawinggrai" || id == "03_Sawinggrai") ? 2 : ((id == "04_Sawinggrai" || id == "05_Sawinggrai") ? 3 : 1);
            }
            else if (id.Contains("Friwen") || id == "10")
            {
                prefix = "Friwen";
                iconNum = (id == "03_Friwen") ? 2 : ((id == "04_Friwen" || id == "10") ? 3 : 1);
            }
            else if (id.Contains("Gag") || (fallbackIsland == IslandName.Gag && int.TryParse(id, out _)))
            {
                prefix = "Gag";
                iconNum = (id == "06_Gag" || id == "07_Gag" || id == "08_Gag" || id == "06" || id == "07" || id == "08") ? 2 : 1;
            }
        }

        if (string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(questTitle))
        {
            string low = questTitle.ToLower();
            if (low.Contains("piaynemo") || low.Contains("puncak bukit") || low.Contains("pesisir pantai"))
            {
                prefix = "Piaynemo";
                iconNum = (low.Contains("potret") || low.Contains("foto")) ? 2 : ((low.Contains("sampah") || low.Contains("dermaga")) ? 3 : 1);
            }
            else if (low.Contains("misool") || low.Contains("biota") || low.Contains("bulu seribu"))
            {
                prefix = "Misool";
                iconNum = (low.Contains("menyelam") || low.Contains("selamatkan")) ? 2 : ((low.Contains("foto") || low.Contains("daratan")) ? 3 : 1);
            }
            else if (low.Contains("arborek") || low.Contains("umpan") || low.Contains("kerang") || low.Contains("sasi"))
            {
                prefix = "Arborek";
                iconNum = (low.Contains("sasi") || low.Contains("pertanyaan")) ? 2 : ((low.Contains("potret") || low.Contains("dermaga")) ? 3 : 1);
            }
            else if (low.Contains("sawinggrai") || low.Contains("cendrawasih") || low.Contains("pembisnis") || low.Contains("makan ikan"))
            {
                prefix = "Sawinggrai";
                iconNum = (low.Contains("menyelam") || low.Contains("potret ikan")) ? 2 : (low.Contains("pembisnis") ? 3 : 1);
            }
            else if (low.Contains("friwen") || low.Contains("perahu") || low.Contains("pasir timbul"))
            {
                prefix = "Friwen";
                iconNum = low.Contains("pasir timbul") ? 2 : ((low.Contains("wall") || low.Contains("tour guide friwen")) ? 3 : 1);
            }
            else if (low.Contains("gag") || low.Contains("peneliti") || low.Contains("tetua adat") || low.Contains("tambang") || low.Contains("sagu") || low.Contains("sampel air"))
            {
                prefix = "Gag";
                iconNum = (low.Contains("tambang") || low.Contains("kembali ke dermaga")) ? 2 : 1;
            }
        }

        if (string.IsNullOrEmpty(prefix) && fallbackIsland.HasValue)
        {
            switch (fallbackIsland.Value)
            {
                case IslandName.Piaynemo: prefix = "Piaynemo"; break;
                case IslandName.Misool: prefix = "Misool"; break;
                case IslandName.Arborek: prefix = "Arborek"; break;
                case IslandName.Sawinggrai: prefix = "Sawinggrai"; break;
                case IslandName.Friwen: prefix = "Friwen"; break;
                case IslandName.Gag: prefix = "Gag"; break;
            }
        }

        if (!string.IsNullOrEmpty(prefix))
        {
            string key = $"{prefix}_Icon Quest {iconNum}";
            if (questIconSpriteLookup.TryGetValue(key, out Sprite exact) && exact != null) return exact;
            for (int n = 1; n <= 3; n++)
            {
                if (questIconSpriteLookup.TryGetValue($"{prefix}_Icon Quest {n}", out Sprite fb) && fb != null) return fb;
            }
        }

        return null;
    }

    private void EnsureQuestIconLookup()
    {
        if (questIconSpriteLookup.Count > 0) return;

        if (islandMapQuestIconSprites != null)
        {
            for (int i = 0; i < islandMapQuestIconSprites.Length; i++)
            {
                Sprite sp = islandMapQuestIconSprites[i];
                if (sp != null && !questIconSpriteLookup.ContainsKey(sp.name))
                {
                    questIconSpriteLookup[sp.name] = sp;
                }
            }
        }

        foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
        {
            if (sp != null && sp.name.IndexOf("Icon Quest", StringComparison.OrdinalIgnoreCase) >= 0 && !questIconSpriteLookup.ContainsKey(sp.name))
            {
                questIconSpriteLookup[sp.name] = sp;
            }
        }
    }

    private void ApplyQuestCardIcon(Image iconImage, Sprite mapIcon, bool active)
    {
        if (iconImage == null) return;
        iconImage.gameObject.SetActive(active);
        if (!active) return;

        TextMeshProUGUI bangTmp = iconImage.GetComponentInChildren<TextMeshProUGUI>(true);
        if (mapIcon != null)
        {
            iconImage.sprite = mapIcon;
            iconImage.color = Color.white;
            iconImage.preserveAspect = true;
            if (bangTmp != null) bangTmp.gameObject.SetActive(false);
        }
        else
        {
            iconImage.color = new Color(0.95f, 0.62f, 0.12f, 1f);
            if (bangTmp != null)
            {
                bangTmp.gameObject.SetActive(true);
                bangTmp.text = "!";
            }
        }
    }

    private void SetCompletedCardIcon(GameObject cardObj, Sprite mapIcon)
    {
        if (cardObj == null) return;
        Transform iconTr = cardObj.transform.Find("QuestIcon");
        if (iconTr == null && mapIcon == null) return;

        Image iconImg = iconTr != null ? iconTr.GetComponent<Image>() : null;
        if (iconImg == null && mapIcon != null)
        {
            GameObject iconObj = new GameObject("QuestIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconObj.layer = cardObj.layer;
            iconObj.transform.SetParent(cardObj.transform, false);
            iconImg = iconObj.GetComponent<Image>();
        }
        if (iconImg == null) return;

        RectTransform rt = iconImg.rectTransform;
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(142f, 0f);
            rt.sizeDelta = new Vector2(40f, 40f);
            rt.localScale = Vector3.one;
        }
        ApplyQuestCardIcon(iconImg, mapIcon, true);
    }

    public void RefreshQuestTabText()
    {
        EnsureQuestCardsInitialized();

        if (isOngoingTabActive)
        {
            // === ONGOING TAB ===
            if (questBoxPanel != null) questBoxPanel.SetActive(true);
            if (completedCard2 != null) completedCard2.SetActive(false);
            if (completedCard3 != null) completedCard3.SetActive(false);

            ApplyQuestCardIcon(questIconImage, ResolveQuestIconSpriteForOngoing(), true);

            if (ongoingQuestText != null)
            {
                ongoingQuestText.gameObject.SetActive(true);
                RectTransform rtText = ongoingQuestText.GetComponent<RectTransform>();
                if (rtText != null)
                {
                    rtText.anchoredPosition = new Vector2(-28f, 70f);
                    rtText.sizeDelta = new Vector2(285f, 58f);
                }
                ongoingQuestText.alignment = TextAlignmentOptions.MidlineLeft;
                ongoingQuestText.enableAutoSizing = true;
                ongoingQuestText.fontSizeMin = 12f;
                ongoingQuestText.fontSizeMax = 20f;
                ongoingQuestText.fontSize = 20f;
                ongoingQuestText.overflowMode = TextOverflowModes.Ellipsis;

                string islandTitle = GetCurrentIslandDisplayName();
                ongoingQuestText.text = $"<size=20><color=#555555>{islandTitle}</color></size>\n<size=16><color=#111111><b>{currentOngoingQuest}</b></color></size>";
            }
        }
        else
        {
            // === COMPLETED TAB ===
            if (completedQuestTitles == null || completedQuestTitles.Count == 0)
            {
                if (questIconImage != null) questIconImage.gameObject.SetActive(false);
                // Belum ada misi selesai -> Tampilkan 1 card pesan kosong
                if (questBoxPanel != null) questBoxPanel.SetActive(true);
                if (ongoingQuestText != null)
                {
                    ongoingQuestText.gameObject.SetActive(true);
                    RectTransform rtText = ongoingQuestText.GetComponent<RectTransform>();
                    if (rtText != null)
                    {
                        rtText.anchoredPosition = new Vector2(-10f, 70f);
                        rtText.sizeDelta = new Vector2(314f, 53f);
                    }
                    ongoingQuestText.alignment = TextAlignmentOptions.MidlineLeft;
                    ongoingQuestText.enableAutoSizing = true;
                    ongoingQuestText.fontSizeMin = 12f;
                    ongoingQuestText.fontSizeMax = 18f;
                    ongoingQuestText.fontSize = 16f;
                    ongoingQuestText.text = "<size=16><color=#555555><i>Belum ada misi selesai.</i></color></size>";
                }
                if (completedCard2 != null) completedCard2.SetActive(false);
                if (completedCard3 != null) completedCard3.SetActive(false);
            }
            else
            {
                int count = completedQuestTitles.Count;
                int startIdx = Mathf.Max(0, count - 3);
                IslandName? sceneIsland = GetIslandFromSceneName(SceneManager.GetActiveScene().name);

                // Card 1
                if (questBoxPanel != null) questBoxPanel.SetActive(true);
                string title1 = completedQuestTitles[startIdx];
                ApplyQuestCardIcon(questIconImage, ResolveQuestIconSprite("", title1, sceneIsland), true);
                if (ongoingQuestText != null)
                {
                    ongoingQuestText.gameObject.SetActive(true);
                    RectTransform rtText = ongoingQuestText.GetComponent<RectTransform>();
                    if (rtText != null)
                    {
                        rtText.anchoredPosition = new Vector2(-28f, 70f);
                        rtText.sizeDelta = new Vector2(285f, 53f);
                    }
                    ongoingQuestText.alignment = TextAlignmentOptions.MidlineLeft;
                    ongoingQuestText.enableAutoSizing = true;
                    ongoingQuestText.fontSizeMin = 12f;
                    ongoingQuestText.fontSizeMax = 20f;
                    ongoingQuestText.fontSize = 18f;
                    ongoingQuestText.text = $"<size=18><color=#111111><b>{title1}</b></color></size>";
                }

                // Card 2
                if (count >= 2)
                {
                    if (completedCard2 != null)
                    {
                        completedCard2.SetActive(true);
                        string title2 = completedQuestTitles[startIdx + 1];
                        SetCompletedCardIcon(completedCard2, ResolveQuestIconSprite("", title2, sceneIsland));
                        if (completedText2 != null)
                        {
                            RectTransform rtT2 = completedText2.GetComponent<RectTransform>();
                            if (rtT2 != null)
                            {
                                rtT2.offsetMin = new Vector2(18f, 6f);
                                rtT2.offsetMax = new Vector2(-58f, -6f);
                            }
                            completedText2.enableAutoSizing = true;
                            completedText2.fontSizeMin = 12f;
                            completedText2.fontSizeMax = 20f;
                            completedText2.fontSize = 18f;
                            completedText2.text = $"<size=18><color=#111111><b>{title2}</b></color></size>";
                        }
                    }
                }
                else
                {
                    if (completedCard2 != null) completedCard2.SetActive(false);
                }

                // Card 3
                if (count >= 3)
                {
                    if (completedCard3 != null)
                    {
                        completedCard3.SetActive(true);
                        string title3 = completedQuestTitles[startIdx + 2];
                        SetCompletedCardIcon(completedCard3, ResolveQuestIconSprite("", title3, sceneIsland));
                        if (completedText3 != null)
                        {
                            RectTransform rtT3 = completedText3.GetComponent<RectTransform>();
                            if (rtT3 != null)
                            {
                                rtT3.offsetMin = new Vector2(18f, 6f);
                                rtT3.offsetMax = new Vector2(-58f, -6f);
                            }
                            completedText3.enableAutoSizing = true;
                            completedText3.fontSizeMin = 12f;
                            completedText3.fontSizeMax = 20f;
                            completedText3.fontSize = 18f;
                            completedText3.text = $"<size=18><color=#111111><b>{title3}</b></color></size>";
                        }
                    }
                }
                else
                {
                    if (completedCard3 != null) completedCard3.SetActive(false);
                }
            }
        }
    }

    private void EnsureQuestCardsInitialized()
    {
        if (folderImage == null) return;
        Transform leftPanel = folderImage.transform; // LeftPanel

        // Find or setup questBoxPanel (Card 1)
        if (questBoxPanel == null)
        {
            Transform panelT = leftPanel.Find("Panel");
            if (panelT != null) questBoxPanel = panelT.gameObject;
        }

        if (questBoxPanel != null)
        {
            RectTransform rt1 = questBoxPanel.GetComponent<RectTransform>();
            if (rt1 != null)
            {
                rt1.anchorMin = new Vector2(0.5f, 0.5f);
                rt1.anchorMax = new Vector2(0.5f, 0.5f);
                rt1.pivot = new Vector2(0.5f, 0.5f);
                rt1.anchoredPosition = new Vector2(-10f, 70f);
                rt1.sizeDelta = new Vector2(350f, 65f);
                rt1.localScale = Vector3.one;
            }
        }

        // Setup ongoingQuestText inside Card 1 / LeftPanel
        if (ongoingQuestText != null)
        {
            RectTransform rtText = ongoingQuestText.GetComponent<RectTransform>();
            if (rtText != null)
            {
                if (rtText.parent != leftPanel && rtText.parent != questBoxPanel.transform)
                {
                    rtText.SetParent(leftPanel, false);
                }
                rtText.anchorMin = new Vector2(0.5f, 0.5f);
                rtText.anchorMax = new Vector2(0.5f, 0.5f);
                rtText.pivot = new Vector2(0.5f, 0.5f);
                rtText.anchoredPosition = new Vector2(-28f, 70f);
                rtText.sizeDelta = new Vector2(285f, 58f);
                rtText.localScale = Vector3.one;
            }
            ongoingQuestText.margin = Vector4.zero;
        }

        // Setup questIconImage ("!" penanda quest ongoing terlihat jelas di kanan kartu)
        if (questIconImage == null && questBoxPanel != null)
        {
            Transform existingIcon = questBoxPanel.transform.Find("QuestIcon");
            if (existingIcon == null && leftPanel != null) existingIcon = leftPanel.Find("QuestIcon");
            if (existingIcon != null)
            {
                questIconImage = existingIcon.GetComponent<Image>();
            }
            else if (leftPanel != null)
            {
                GameObject iconObj = new GameObject("QuestIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObj.transform.SetParent(leftPanel, false);
                questIconImage = iconObj.GetComponent<Image>();
            }
        }
        if (questIconImage != null)
        {
            questIconImage.gameObject.SetActive(true);
            RectTransform rtIcon = questIconImage.GetComponent<RectTransform>();
            if (rtIcon != null)
            {
                if (leftPanel != null && rtIcon.parent != leftPanel) rtIcon.SetParent(leftPanel, false);
                rtIcon.anchorMin = new Vector2(0.5f, 0.5f);
                rtIcon.anchorMax = new Vector2(0.5f, 0.5f);
                rtIcon.pivot = new Vector2(0.5f, 0.5f);
                rtIcon.anchoredPosition = new Vector2(138f, 70f);
                rtIcon.sizeDelta = new Vector2(40f, 40f);
                rtIcon.localScale = Vector3.one;
                rtIcon.SetAsLastSibling();
            }

            Transform bangTf = questIconImage.transform.Find("BangText");
            TextMeshProUGUI bangTmp = bangTf != null
                ? bangTf.GetComponent<TextMeshProUGUI>()
                : questIconImage.GetComponentInChildren<TextMeshProUGUI>(true);
            if (bangTmp == null)
            {
                GameObject bangObj = new GameObject("BangText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                bangObj.transform.SetParent(questIconImage.transform, false);
                bangTmp = bangObj.GetComponent<TextMeshProUGUI>();
            }
            if (bangTmp != null)
            {
                RectTransform bangRt = bangTmp.GetComponent<RectTransform>();
                if (bangRt != null)
                {
                    bangRt.anchorMin = Vector2.zero;
                    bangRt.anchorMax = Vector2.one;
                    bangRt.offsetMin = Vector2.zero;
                    bangRt.offsetMax = Vector2.zero;
                    bangRt.localScale = Vector3.one;
                }
                if (ongoingQuestText != null && bangTmp.font == null)
                {
                    bangTmp.font = ongoingQuestText.font;
                    bangTmp.fontSharedMaterial = ongoingQuestText.fontSharedMaterial;
                }
                bangTmp.text = "!";
                bangTmp.fontSize = 24f;
                bangTmp.fontStyle = FontStyles.Bold;
                bangTmp.color = Color.white;
                bangTmp.alignment = TextAlignmentOptions.Center;
                bangTmp.raycastTarget = false;
            }
        }

        // Setup Card 2 (Completed Card 2)
        if (completedCard2 == null || completedCard2.transform.parent != leftPanel)
        {
            Transform t2 = leftPanel.Find("CompletedCard2");
            if (t2 != null) completedCard2 = t2.gameObject;
        }
        if (completedCard2 == null && questBoxPanel != null)
        {
            completedCard2 = Instantiate(questBoxPanel, leftPanel);
            completedCard2.name = "CompletedCard2";
            // Hapus QuestIcon jika terbawa clone
            Transform iconClone = completedCard2.transform.Find("QuestIcon");
            if (iconClone != null) Destroy(iconClone.gameObject);
        }
        if (completedCard2 != null)
        {
            RectTransform rt2 = completedCard2.GetComponent<RectTransform>();
            if (rt2 != null)
            {
                rt2.anchorMin = new Vector2(0.5f, 0.5f);
                rt2.anchorMax = new Vector2(0.5f, 0.5f);
                rt2.pivot = new Vector2(0.5f, 0.5f);
                rt2.anchoredPosition = new Vector2(-10f, -2f);
                rt2.sizeDelta = new Vector2(350f, 65f);
                rt2.localScale = Vector3.one;
            }
            if (completedText2 == null || completedText2.transform.parent != completedCard2.transform)
            {
                completedText2 = completedCard2.GetComponentInChildren<TextMeshProUGUI>();
            }
            if (completedText2 == null)
            {
                GameObject tObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                tObj.transform.SetParent(completedCard2.transform, false);
                completedText2 = tObj.GetComponent<TextMeshProUGUI>();
                if (ongoingQuestText != null)
                {
                    completedText2.font = ongoingQuestText.font;
                    completedText2.fontSharedMaterial = ongoingQuestText.fontSharedMaterial;
                }
            }
            if (completedText2 != null)
            {
                RectTransform rtT2 = completedText2.GetComponent<RectTransform>();
                rtT2.anchorMin = new Vector2(0f, 0f);
                rtT2.anchorMax = new Vector2(1f, 1f);
                rtT2.pivot = new Vector2(0.5f, 0.5f);
                rtT2.offsetMin = new Vector2(18f, 6f);
                rtT2.offsetMax = new Vector2(-18f, -6f);
                rtT2.localScale = Vector3.one;
                completedText2.margin = Vector4.zero;
                completedText2.alignment = TextAlignmentOptions.MidlineLeft;
                completedText2.enableAutoSizing = true;
                completedText2.fontSizeMin = 12f;
                completedText2.fontSizeMax = 20f;
                completedText2.fontSize = 18f;
            }
        }

        // Setup Card 3 (Completed Card 3)
        if (completedCard3 == null || completedCard3.transform.parent != leftPanel)
        {
            Transform t3 = leftPanel.Find("CompletedCard3");
            if (t3 != null) completedCard3 = t3.gameObject;
        }
        if (completedCard3 == null && questBoxPanel != null)
        {
            completedCard3 = Instantiate(questBoxPanel, leftPanel);
            completedCard3.name = "CompletedCard3";
            Transform iconClone = completedCard3.transform.Find("QuestIcon");
            if (iconClone != null) Destroy(iconClone.gameObject);
        }
        if (completedCard3 != null)
        {
            RectTransform rt3 = completedCard3.GetComponent<RectTransform>();
            if (rt3 != null)
            {
                rt3.anchorMin = new Vector2(0.5f, 0.5f);
                rt3.anchorMax = new Vector2(0.5f, 0.5f);
                rt3.pivot = new Vector2(0.5f, 0.5f);
                rt3.anchoredPosition = new Vector2(-10f, -74f);
                rt3.sizeDelta = new Vector2(350f, 65f);
                rt3.localScale = Vector3.one;
            }
            if (completedText3 == null || completedText3.transform.parent != completedCard3.transform)
            {
                completedText3 = completedCard3.GetComponentInChildren<TextMeshProUGUI>();
            }
            if (completedText3 == null)
            {
                GameObject tObj = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                tObj.transform.SetParent(completedCard3.transform, false);
                completedText3 = tObj.GetComponent<TextMeshProUGUI>();
                if (ongoingQuestText != null)
                {
                    completedText3.font = ongoingQuestText.font;
                    completedText3.fontSharedMaterial = ongoingQuestText.fontSharedMaterial;
                }
            }
            if (completedText3 != null)
            {
                RectTransform rtT3 = completedText3.GetComponent<RectTransform>();
                rtT3.anchorMin = new Vector2(0f, 0f);
                rtT3.anchorMax = new Vector2(1f, 1f);
                rtT3.pivot = new Vector2(0.5f, 0.5f);
                rtT3.offsetMin = new Vector2(18f, 6f);
                rtT3.offsetMax = new Vector2(-18f, -6f);
                rtT3.localScale = Vector3.one;
                completedText3.margin = Vector4.zero;
                completedText3.alignment = TextAlignmentOptions.MidlineLeft;
                completedText3.enableAutoSizing = true;
                completedText3.fontSizeMin = 12f;
                completedText3.fontSizeMax = 20f;
                completedText3.fontSize = 18f;
            }
        }
    }

    // =========================================================
    // AWARDS SYSTEM (PER PULAU DARI GAMEPHASEMANAGER)
    // =========================================================

    public void UpdateAwardsUI()
    {
        if (islandAwards != null)
        {
            foreach (var award in islandAwards)
            {
                if (award == null || award.awardImage == null) continue;

                bool isUnlocked = IsIslandUnlocked(award.island);

                if (isUnlocked)
                {
                    if (award.unlockedSprite != null)
                    {
                        award.awardImage.sprite = award.unlockedSprite;
                        award.awardImage.color = Color.white;
                    }
                }
                else
                {
                    if (award.lockedSprite != null)
                    {
                        award.awardImage.sprite = award.lockedSprite;
                        award.awardImage.color = Color.white;
                    }
                    else
                    {
                        if (award.unlockedSprite != null)
                            award.awardImage.sprite = award.unlockedSprite;
                        award.awardImage.color = new Color(0.25f, 0.25f, 0.25f, 0.85f);
                    }
                }
            }
        }

        // Update Award Raja Ampat (Tamat) & Secret Ending
        bool allMainIslandsUnlocked =
            IsIslandUnlocked(IslandName.Piaynemo) &&
            IsIslandUnlocked(IslandName.Arborek) &&
            IsIslandUnlocked(IslandName.Misool) &&
            IsIslandUnlocked(IslandName.Friwen) &&
            IsIslandUnlocked(IslandName.Sawinggrai) &&
            IsIslandUnlocked(IslandName.Gag);

        bool allIslandsDone =
            PlayerPrefs.GetInt("GameCompleted", 0) == 1 ||
            (GamePhaseManager.Instance != null && GamePhaseManager.Instance.GetCurrentPercentage() >= 99f) ||
            allMainIslandsUnlocked;

        UpdateSpecialAwardVisual(
            awardRajaAmpat,
            allIslandsDone,
            awardRajaAmpatLockedSprite,
            awardRajaAmpatUnlockedSprite
        );

        int sasiCount = PlayerPrefs.GetInt("Sasi_Count", 0);
        int trashCount = PlayerPrefs.GetInt("TotalTrashCollected", TrashInteractable.totalCollected);
        bool secretEndingUnlocked = allIslandsDone && (sasiCount >= 2 || trashCount >= 20);

        UpdateSpecialAwardVisual(
            awardSecretEnding,
            secretEndingUnlocked,
            awardSecretEndingLockedSprite,
            awardSecretEndingUnlockedSprite
        );
    }

    private static void UpdateSpecialAwardVisual(Image awardImage, bool isUnlocked, Sprite lockedSprite, Sprite unlockedSprite)
    {
        if (awardImage == null) return;
        awardImage.preserveAspect = true;

        if (isUnlocked)
        {
            if (unlockedSprite != null)
            {
                awardImage.sprite = unlockedSprite;
            }
            awardImage.color = Color.white;
        }
        else
        {
            if (lockedSprite != null)
            {
                awardImage.sprite = lockedSprite;
                awardImage.color = Color.white;
            }
            else
            {
                awardImage.color = new Color(0.25f, 0.25f, 0.25f, 0.85f);
            }
        }
    }

    private static bool IsArborekInProgressPreFinal()
    {
        if (IsFinalQuestOfIslandDonePersistent(IslandName.Arborek)) return false;
        if (MasterQuestManager.Instance != null
            && MasterQuestManager.Instance.CurrentIsland == IslandType.Arborek
            && MasterQuestManager.Instance.CurrentStage < 7)
        {
            return true;
        }
        return !IsQuestDoneAny("05_Arborek") && IsQuestDoneAny("06_Arborek");
    }

    public bool IsIslandUnlocked(IslandName island)
    {
        if (island == IslandName.Arborek && IsArborekInProgressPreFinal())
        {
            unlockedAwardIslands.Remove(IslandName.Arborek);
            if (PlayerPrefs.GetInt("QJM_Award_Arborek", 0) == 1
                || PlayerPrefs.GetInt("GPM_Island_Arborek", 0) == 1
                || PlayerPrefs.GetInt("Island_" + (int)IslandName.Arborek, 0) == 1)
            {
                PlayerPrefs.SetInt("QJM_Award_Arborek", 0);
                PlayerPrefs.SetInt("GPM_Island_Arborek", 0);
                PlayerPrefs.SetInt("Island_" + (int)IslandName.Arborek, 0);
                PlayerPrefs.Save();
            }
            return false;
        }

        if (unlockedAwardIslands.Contains(island))
        {
            return true;
        }

        if (PlayerPrefs.GetInt("QJM_Award_" + island.ToString(), 0) == 1)
        {
            unlockedAwardIslands.Add(island);
            return true;
        }

        if (PlayerPrefs.GetInt("GPM_Island_" + island.ToString(), 0) == 1)
        {
            unlockedAwardIslands.Add(island);
            return true;
        }

        // Cek PlayerPrefs dari IslandCompletionTrigger ("Island_X")
        if (PlayerPrefs.GetInt("Island_" + (int)island, 0) == 1)
        {
            unlockedAwardIslands.Add(island);
            return true;
        }

        // Cek apakah quest terakhir pulau sudah selesai di completedQuestIDs / GamePhaseManager
        if (IsFinalQuestOfIslandDone(island))
        {
            unlockedAwardIslands.Add(island);
            return true;
        }

        return false;
    }

    private static bool IsQuestDoneAny(string qid)
    {
        return HasCompletedQuestIDPersistent(qid)
            || (QuestController.Instance != null && QuestController.Instance.IsQuestCompleted(qid));
    }

    public static bool IsFinalQuestOfIslandDonePersistent(IslandName island)
    {
        switch (island)
        {
            case IslandName.Airstrip:
                return IsQuestDoneAny("01_Airstrip");
            case IslandName.Waisai:
                return IsQuestDoneAny("03_Waisai") || IsQuestDoneAny("02_Waisai");
            case IslandName.Piaynemo:
                return IsQuestDoneAny("06_Pianemo") || IsQuestDoneAny("06_Piaynemo") || IsQuestDoneAny("05_Piaynemo");
            case IslandName.Misool:
                return PlayerPrefs.GetInt("Misool_QuestStage", 0) >= 9
                    || (MasterQuestManager.Instance != null
                        && MasterQuestManager.Instance.CurrentIsland == IslandType.Misool
                        && MasterQuestManager.Instance.CurrentStage >= 9);
            case IslandName.Arborek:
                return IsQuestDoneAny("05_Arborek");
            case IslandName.Sawinggrai:
                return IsQuestDoneAny("05_Sawinggrai") || IsQuestDoneAny("04_Sawinggrai");
            case IslandName.Friwen:
                return IsQuestDoneAny("03_Friwen")
                    || (IsQuestDoneAny("10") && IsQuestDoneAny("07"));
            case IslandName.Gag:
                return IsQuestDoneAny("08_Gag") || IsQuestDoneAny("07_Gag");
            default:
                return false;
        }
    }

    public bool IsFinalQuestOfIslandDone(IslandName island)
    {
        return IsFinalQuestOfIslandDonePersistent(island);
    }

    public bool HasCompletedQuestID(string qid)
    {
        if (string.IsNullOrEmpty(qid)) return false;
        if (completedQuestIDs.Contains(qid)) return true;
        if (GamePhaseManager.Instance != null && GamePhaseManager.Instance.IsQuestCompleted(qid)) return true;
        return false;
    }

    public static bool HasCompletedQuestIDPersistent(string qid)
    {
        if (string.IsNullOrEmpty(qid)) return false;
        if (Instance != null && Instance.HasCompletedQuestID(qid)) return true;
        if (GamePhaseManager.Instance != null && GamePhaseManager.Instance.IsQuestCompleted(qid)) return true;

        EnsurePersistentQuestCacheLoaded();
        return cachedPersistentCompletedQuestIDs.Contains(qid);
    }

    public static bool IsIslandCompletedPersistent(IslandName island)
    {
        if (island == IslandName.Arborek && IsArborekInProgressPreFinal())
        {
            if (Instance != null) Instance.unlockedAwardIslands.Remove(IslandName.Arborek);
            if (PlayerPrefs.GetInt("QJM_Award_Arborek", 0) == 1
                || PlayerPrefs.GetInt("GPM_Island_Arborek", 0) == 1
                || PlayerPrefs.GetInt("Island_" + (int)IslandName.Arborek, 0) == 1)
            {
                PlayerPrefs.SetInt("QJM_Award_Arborek", 0);
                PlayerPrefs.SetInt("GPM_Island_Arborek", 0);
                PlayerPrefs.SetInt("Island_" + (int)IslandName.Arborek, 0);
                PlayerPrefs.Save();
            }
            return false;
        }

        if (Instance != null && Instance.IsIslandUnlocked(island))
        {
            return true;
        }

        return PlayerPrefs.GetInt("QJM_Award_" + island.ToString(), 0) == 1 ||
               PlayerPrefs.GetInt("GPM_Island_" + island.ToString(), 0) == 1 ||
               PlayerPrefs.GetInt("Island_" + (int)island, 0) == 1;
    }

    public bool IsCurrentSceneIslandCompleted()
    {
        return IsCurrentSceneIslandCompletedPersistent();
    }

    public static bool IsCurrentSceneIslandCompletedPersistent()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (sceneName.IndexOf("Ending", System.StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        IslandName? island = GetIslandFromSceneName(sceneName);
        if (island.HasValue)
        {
            if (island.Value == IslandName.Arborek && IsArborekInProgressPreFinal())
            {
                return false;
            }

            if (HasAnyActiveQuestForIsland(island.Value))
            {
                return false;
            }

            if (IsIslandCompletedPersistent(island.Value))
            {
                return true;
            }

            if (FreeRoamManager.IsFreeRoamUnlocked() || PlayerPrefs.GetInt("GameCompleted", 0) == 1)
            {
                if (MasterQuestManager.Instance == null || IsPrerequisiteIslandCompleted(island.Value) || !IsIslandStagePreFinal(island.Value))
                {
                    return true;
                }
            }

            return false;
        }

        return PlayerPrefs.GetInt("GameCompleted", 0) == 1;
    }

    private static bool HasAnyActiveQuestForIsland(IslandName island)
    {
        if (QuestController.Instance == null) return false;
        var activeQuests = QuestController.Instance.ActiveQuests;
        if (activeQuests == null || activeQuests.Count == 0) return false;

        for (int i = 0; i < activeQuests.Count; i++)
        {
            Quest q = activeQuests[i];
            if (q == null || q.IsComplete || string.IsNullOrEmpty(q.QuestID)) continue;
            string qid = q.QuestID;
            bool belongsToIsland = false;
            switch (island)
            {
                case IslandName.Airstrip:
                    belongsToIsland = qid.IndexOf("Airstrip", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Waisai:
                    belongsToIsland = qid.IndexOf("Waisai", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Piaynemo:
                    belongsToIsland = qid.IndexOf("Pianemo", System.StringComparison.OrdinalIgnoreCase) >= 0
                        || qid.IndexOf("Piaynemo", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Misool:
                    belongsToIsland = qid.IndexOf("Misool", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Arborek:
                    belongsToIsland = qid.IndexOf("Arborek", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Sawinggrai:
                    belongsToIsland = qid.IndexOf("Sawinggrai", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
                case IslandName.Friwen:
                    belongsToIsland = qid.IndexOf("Friwen", System.StringComparison.OrdinalIgnoreCase) >= 0 || qid == "07" || qid == "10";
                    break;
                case IslandName.Gag:
                    belongsToIsland = qid.IndexOf("Gag", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    break;
            }
            if (belongsToIsland)
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsIslandStagePreFinal(IslandName island)
    {
        if (MasterQuestManager.Instance == null) return false;
        int stage = MasterQuestManager.Instance.CurrentStage;
        switch (island)
        {
            case IslandName.Waisai: return stage < 2;
            case IslandName.Piaynemo: return stage < 5;
            case IslandName.Misool: return stage < 9;
            case IslandName.Arborek: return stage < 7;
            case IslandName.Sawinggrai: return stage < 7;
            case IslandName.Friwen: return stage < 4;
            case IslandName.Gag: return stage < 4;
            default: return false;
        }
    }

    private static float CalculateFallbackPercentageFromIslands()
    {
        float pct = 0f;
        if (IsPrerequisiteIslandCompleted(IslandName.Airstrip)) pct += 1f;
        if (IsPrerequisiteIslandCompleted(IslandName.Waisai)) pct += 9f;
        if (IsPrerequisiteIslandCompleted(IslandName.Piaynemo)) pct += 15f;
        if (IsPrerequisiteIslandCompleted(IslandName.Misool)) pct += 15f;
        if (IsPrerequisiteIslandCompleted(IslandName.Arborek)) pct += 15f;
        if (IsPrerequisiteIslandCompleted(IslandName.Sawinggrai)) pct += 15f;
        if (IsPrerequisiteIslandCompleted(IslandName.Friwen)) pct += 15f;
        if (IsPrerequisiteIslandCompleted(IslandName.Gag)) pct += 15f;
        return Mathf.Clamp(pct, 0f, 100f);
    }

    public static bool IsPrerequisiteIslandCompleted(IslandName island)
    {
        return IsIslandCompletedPersistent(island) || IsFinalQuestOfIslandDonePersistent(island);
    }

    /// <summary>
    /// Mengecek apakah seluruh pulau prasyarat sebelum Pulau Gag (Waisai, Piaynemo, Misool, Arborek, Sawinggrai, Friwen)
    /// telah dituntaskan quest-nya.
    /// </summary>
    public static bool AreAllPrerequisiteIslandsCompleted()
    {
        return IsPrerequisiteIslandCompleted(IslandName.Waisai)
            && IsPrerequisiteIslandCompleted(IslandName.Piaynemo)
            && IsPrerequisiteIslandCompleted(IslandName.Misool)
            && IsPrerequisiteIslandCompleted(IslandName.Arborek)
            && IsPrerequisiteIslandCompleted(IslandName.Sawinggrai)
            && IsPrerequisiteIslandCompleted(IslandName.Friwen);
    }

    /// <summary>
    /// Mengecek apakah seluruh quest wajib untuk sebuah pulau sudah tuntas sehingga pulau boleh ditamatkan / ditinggalkan.
    /// </summary>
    public static bool CanCompleteIslandOrOpenMap(IslandName island)
    {
        if (PlayerPrefs.GetInt("GameCompleted", 0) == 1)
        {
            return true;
        }

        if (island != IslandName.Gag && AreAllPrerequisiteIslandsCompleted())
        {
            return true;
        }

        return IsPrerequisiteIslandCompleted(island);
    }

    /// <summary>
    /// Mengecek apakah pemain sudah boleh membuka MapMenuPanel dan teleport dari pulau pada scene aktif.
    /// </summary>
    public static bool CanLeaveCurrentIslandForMap()
    {
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        IslandName? island = GetIslandFromSceneName(sceneName);
        if (!island.HasValue)
        {
            return true;
        }

        return CanCompleteIslandOrOpenMap(island.Value);
    }

    public void DebugResetIslandCompletion(IslandName island)
    {
        unlockedAwardIslands.Remove(island);
        PlayerPrefs.DeleteKey("QJM_Award_" + island.ToString());
        PlayerPrefs.DeleteKey("GPM_Island_" + island.ToString());
        PlayerPrefs.DeleteKey("Island_" + (int)island);
        PlayerPrefs.DeleteKey("GameCompleted");

        string suffix = "_" + island.ToString();
        var toRemove = new List<string>();
        foreach (string qid in completedQuestIDs)
        {
            if (qid.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) toRemove.Add(qid);
        }
        foreach (string qid in toRemove) completedQuestIDs.Remove(qid);

        if (island == IslandName.Piaynemo) completedQuestIDs.Remove("06_Pianemo");
        else if (island == IslandName.Friwen) { completedQuestIDs.Remove("07"); completedQuestIDs.Remove("08"); completedQuestIDs.Remove("09"); completedQuestIDs.Remove("10"); }
        else if (island == IslandName.Misool) PlayerPrefs.DeleteKey("Misool_QuestStage");
        else if (island == IslandName.Gag)
        {
            for (int n = 1; n <= 8; n++) completedQuestIDs.Remove($"0{n}");
        }

        SaveJournalSaveData();
        InvalidatePersistentQuestCache();
        UpdateAllJournalSystems();
    }

    /// <summary>
    /// Menyelesaikan seluruh progres pulau tertentu (quest, award, halaman jurnal terkait, dan state scene).
    /// </summary>
    public void DebugCompleteIsland(IslandName island)
    {
        string suffix = "_" + island.ToString();
        foreach (var kv in KnownQuestTitles)
        {
            bool belongsToIsland = kv.Key.EndsWith(suffix, StringComparison.OrdinalIgnoreCase);
            if (!belongsToIsland && island == IslandName.Friwen)
            {
                belongsToIsland = kv.Key == "10" || kv.Key == "07";
            }

            if (!belongsToIsland) continue;

            completedQuestIDs.Add(kv.Key);
            if (!completedQuestTitles.Contains(kv.Value))
            {
                completedQuestTitles.Add(kv.Value);
            }
            lastCompletedQuest = kv.Value;
            GamePhaseManager.Instance?.HandleQuestCompleted(kv.Key);
        }

        if (island == IslandName.Friwen)
        {
            completedQuestIDs.Add("03_Friwen");
            completedQuestIDs.Add("07");
            GamePhaseManager.Instance?.HandleQuestCompleted("03_Friwen");
            GamePhaseManager.Instance?.HandleQuestCompleted("07");
        }
        else if (island == IslandName.Piaynemo)
        {
            completedQuestIDs.Add("06_Pianemo");
            GamePhaseManager.Instance?.HandleQuestCompleted("06_Pianemo");
        }
        else if (island == IslandName.Sawinggrai)
        {
            completedQuestIDs.Add("05_Sawinggrai");
            GamePhaseManager.Instance?.HandleQuestCompleted("05_Sawinggrai");
        }
        else if (island == IslandName.Misool)
        {
            PlayerPrefs.SetInt("Misool_QuestStage", 9);
            if (MasterQuestManager.Instance != null &&
                MasterQuestManager.Instance.CurrentIsland == IslandType.Misool)
            {
                MasterQuestManager.Instance.AdvanceStageTo(9);
            }
        }
        else if (island == IslandName.Gag)
        {
            completedQuestIDs.Add("08_Gag");
            GamePhaseManager.Instance?.HandleQuestCompleted("08_Gag");
            PlayerPrefs.SetInt("Visited_10_Gag", 1);
            GamePhaseManager.Instance?.UnlockGag(true);
        }

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.CompleteIsland(island);
        }
        else
        {
            StoryManager.Instance?.CompleteIsland(island);
        }

        UnlockIslandAward(island);
        currentOngoingQuest = "Jelajahi keindahan Raja Ampat!";

        IslandName? activeIsland = GetIslandFromSceneName(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        if (activeIsland.HasValue && activeIsland.Value == island && QuestController.Instance != null)
        {
            QuestController.Instance.CompleteAllActiveQuests();
        }

        SaveJournalSaveData();
        UpdateAllJournalSystems();

        if (activeIsland.HasValue && activeIsland.Value == island)
        {
            IslandCompletedStateRestorer.RestoreActiveSceneState();
        }
    }

    /// <summary>
    /// Membuka seluruh halaman jurnal, foto, award pulau, dan progress 100% tanpa memicu popup flash.
    /// </summary>
    public void DebugUnlockAllJournalContent()
    {
        for (int p = 1; p <= 17; p++)
        {
            UnlockPageInternal(p);
        }

        if (allJournalDatabase != null)
        {
            foreach (var entry in allJournalDatabase)
            {
                if (entry != null)
                {
                    UnlockPageInternal(entry.pageID);
                }
            }
        }

        if (allPhotoSpritesDatabase != null)
        {
            for (int i = 0; i < allPhotoSpritesDatabase.Length; i++)
            {
                if (allPhotoSpritesDatabase[i] != null && !collectedPhotos.ContainsKey(i))
                {
                    collectedPhotos.Add(i, allPhotoSpritesDatabase[i]);
                }
            }
        }

        foreach (var kv in KnownQuestTitles)
        {
            completedQuestIDs.Add(kv.Key);
            if (!completedQuestTitles.Contains(kv.Value))
            {
                completedQuestTitles.Add(kv.Value);
            }
            lastCompletedQuest = kv.Value;
            GamePhaseManager.Instance?.HandleQuestCompleted(kv.Key);
        }

        TrashInteractable.totalCollected = 20;
        PlayerPrefs.SetInt("TotalTrashCollected", 20);
        PlayerPrefs.SetInt("Sasi_Count", 2);
        PlayerPrefs.SetInt("Misool_QuestStage", 9);
        PlayerPrefs.SetInt("Visited_10_Gag", 1);
        PlayerPrefs.SetInt("GameCompleted", 1);

        foreach (IslandName island in Enum.GetValues(typeof(IslandName)))
        {
            UnlockIslandAward(island);
            StoryManager.Instance?.CompleteIsland(island);
            PlayerPrefs.SetInt("GPM_Island_" + island.ToString(), 1);
            PlayerPrefs.SetInt("Island_" + (int)island, 1);
        }

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.UnlockGag(true);
            GamePhaseManager.Instance.SetPercentageDirectly(100f);
        }

        QuestController.Instance?.CompleteAllActiveQuests();
        currentOngoingQuest = "Seluruh Pulau Raja Ampat Telah Selesai!";

        SaveJournalSaveData();
        UpdateAllJournalSystems();
        IslandCompletedStateRestorer.RestoreActiveSceneState();
    }

    // =========================================================
    // JOURNAL PAGE NAVIGATION & CONTENT UNLOCK
    // =========================================================

    public void CheckJournalPageUnlocks(string questID)
    {
        if (string.IsNullOrEmpty(questID)) return;

        bool newlyUnlocked = false;

        // Custom direct mappings according to story progression
        string activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        if (questID == "01_Waisai" || questID == "02_Waisai" || questID == "03_Waisai")
        {
            newlyUnlocked |= UnlockPageInternal(1);
            newlyUnlocked |= UnlockPageInternal(2);
        }
        else if (questID == "01_Piaynemo" || questID == "02_Piaynemo")
        {
            newlyUnlocked |= UnlockPageInternal(3);
        }
        else if (questID == "03_Piaynemo" || questID == "04_Piaynemo" || questID == "05_Piaynemo" || questID == "06_Piaynemo")
        {
            newlyUnlocked |= UnlockPageInternal(4);
        }
        else if (questID == "05_Arborek")
        {
            newlyUnlocked |= UnlockPageInternal(5); // Page 5: Desa Wisata & Kearifan Adat Sasi Arborek (Quest 3 Selesai)
        }
        else if (questID == "01_Misool" || questID == "02_Misool")
        {
            newlyUnlocked |= UnlockPageInternal(16); // Page 16: Poster Edukasi Goa Keramat Misool
        }
        else if (questID == "03_Misool" || questID == "04_Misool" || questID == "05_Misool" || questID == "06_Misool")
        {
            newlyUnlocked |= UnlockPageInternal(15); // Page 15: Laut Misool
        }
        else if (questID == "07_Misool" || questID == "08_Misool")
        {
            newlyUnlocked |= UnlockPageInternal(6); // Page 6: Manta Misool
        }
        else if (questID == "01_Sawinggrai" || questID == "04_Sawinggrai")
        {
            newlyUnlocked |= UnlockPageInternal(14); // Page 14: Sawinggrai Burung Cendrawasih
        }
        else if (questID == "02_Sawinggrai" || questID == "03_Sawinggrai")
        {
            if (HasCompletedQuestID("04_Sawinggrai"))
            {
                newlyUnlocked |= UnlockPageInternal(7); // Page 7: Selesai Sawinggrai
            }
        }
        else if ((questID == "07" || questID == "02_Friwen") && activeScene.Contains("Friwen"))
        {
            newlyUnlocked |= UnlockPageInternal(8); // Page 8: Friwen Navigasi
        }
        else if (questID == "08" && activeScene.Contains("Friwen"))
        {
            newlyUnlocked |= UnlockPageInternal(8);
        }
        else if ((questID == "09" || questID == "03_Friwen") && activeScene.Contains("Friwen"))
        {
            newlyUnlocked |= UnlockPageInternal(9); // Page 9: Pasir Timbul Friwen
        }
        else if ((questID == "10" || questID == "04_Friwen") && activeScene.Contains("Friwen"))
        {
            newlyUnlocked |= UnlockPageInternal(8);
        }
        else if ((questID == "01" || questID == "01_Gag") && (activeScene.Contains("Gag") || !activeScene.Contains("Friwen")))
        {
            newlyUnlocked |= UnlockPageInternal(10); // Page 10: Tiba di Gag / Sampel
        }
        else if ((questID == "06" || questID == "07" || questID == "06_Gag" || questID == "07_Gag") && activeScene.Contains("Gag"))
        {
            newlyUnlocked |= UnlockPageInternal(11); // Page 11: Jeritan Tanah Asli Gag
        }
        else if ((questID == "08" || questID == "08_Gag") && activeScene.Contains("Gag"))
        {
            newlyUnlocked |= UnlockPageInternal(12); // Page 12: 100% Progress / Setelah Gag
            newlyUnlocked |= UnlockPageInternal(17); // Page 17: Sertifikat ECO-HERO 100%
        }

        if (allJournalDatabase != null)
        {
            foreach (var entry in allJournalDatabase)
            {
                if (entry == null) continue;

                if (!string.IsNullOrEmpty(entry.unlockOnQuestID) && entry.unlockOnQuestID == questID)
                {
                    newlyUnlocked |= UnlockPageInternal(entry.pageID);
                }
            }
        }

        if (newlyUnlocked) SaveJournalSaveData();
    }

    public void CheckIslandPageUnlocks(IslandName island)
    {
        bool newlyUnlocked = false;

        switch (island)
        {
            case IslandName.Waisai:
                newlyUnlocked |= UnlockPageInternal(1);
                newlyUnlocked |= UnlockPageInternal(2);
                break;
            case IslandName.Piaynemo:
                newlyUnlocked |= UnlockPageInternal(3);
                newlyUnlocked |= UnlockPageInternal(4);
                break;
            case IslandName.Arborek:
                newlyUnlocked |= UnlockPageInternal(5);
                newlyUnlocked |= UnlockPageInternal(13); // Page 13: Selesai Arborek
                break;
            case IslandName.Misool:
                newlyUnlocked |= UnlockPageInternal(6);  // Page 6: Manta Misool
                newlyUnlocked |= UnlockPageInternal(15); // Page 15: Laut Misool
                newlyUnlocked |= UnlockPageInternal(16); // Page 16: Poster Edukasi Goa Keramat
                break;
            case IslandName.Sawinggrai:
                newlyUnlocked |= UnlockPageInternal(7);  // Page 7: Selesai Sawinggrai
                newlyUnlocked |= UnlockPageInternal(14); // Page 14: Sawinggrai Burung Cendrawasih
                break;
            case IslandName.Friwen:
                newlyUnlocked |= UnlockPageInternal(8);  // Page 8: Friwen Navigasi
                newlyUnlocked |= UnlockPageInternal(9);  // Page 9: Pasir Timbul Friwen
                break;
            case IslandName.Gag:
                newlyUnlocked |= UnlockPageInternal(10); // Page 10: Tiba di Gag
                newlyUnlocked |= UnlockPageInternal(11); // Page 11: Jeritan Tanah Asli Gag
                newlyUnlocked |= UnlockPageInternal(12); // Page 12: 100% Progress / Setelah Gag
                newlyUnlocked |= UnlockPageInternal(17); // Page 17: Sertifikat ECO-HERO 100%
                break;
        }

        if (allJournalDatabase != null)
        {
            foreach (var entry in allJournalDatabase)
            {
                if (entry == null) continue;

                if (entry.unlockOnIslandComplete && entry.unlockIsland == island)
                {
                    newlyUnlocked |= UnlockPageInternal(entry.pageID);
                }
            }
        }

        if (newlyUnlocked) SaveJournalSaveData();
    }

    private bool UnlockPageInternal(int pageID)
    {
        if (!unlockedPages.Contains(pageID))
        {
            unlockedPages.Add(pageID);
            Debug.Log($"<color=cyan>[QuestJournalManager] Halaman Jurnal ID {pageID} Terbuka!</color>");
            return true;
        }
        return false;
    }

    public void UnlockNewPage(int pageID)
    {
        if (!unlockedPages.Contains(pageID))
        {
            unlockedPages.Add(pageID);
            SaveJournalSaveData();
            UpdateJournalPageUI();
        }
    }

    public void NextPage()
    {
        if (allJournalDatabase == null || allJournalDatabase.Length == 0) return;
        currentJournalIndex = (currentJournalIndex + 1) % allJournalDatabase.Length;
        UpdateJournalPageUI();
    }

    public void PrevPage()
    {
        if (allJournalDatabase == null || allJournalDatabase.Length == 0) return;
        currentJournalIndex--;
        if (currentJournalIndex < 0) currentJournalIndex = allJournalDatabase.Length - 1;
        UpdateJournalPageUI();
    }

    private void UpdateJournalPageUI()
    {
        if (questTabPanel != null)
        {
            QuestTabUI tabUI = questTabPanel.GetComponent<QuestTabUI>();
            if (tabUI != null)
            {
                tabUI.EnsureStandardPageIndicator();
                if (pageNumberText == null) pageNumberText = tabUI.pageNumberText;
                if (journalPageImage == null) journalPageImage = tabUI.journalPageImage;
                if (journalPhotoImage == null) journalPhotoImage = tabUI.journalPhotoImage;
            }
        }

        if (allJournalDatabase == null || allJournalDatabase.Length == 0)
        {
            if (journalPageImage != null) journalPageImage.gameObject.SetActive(false);
            if (journalPhotoImage != null) journalPhotoImage.gameObject.SetActive(false);
            if (noPhotoWarning != null) noPhotoWarning.SetActive(false);
            if (pageNumberText != null)
            {
                if (!pageNumberText.gameObject.activeSelf) pageNumberText.gameObject.SetActive(true);
                pageNumberText.text = "Page 1";
            }
            return;
        }

        if (currentJournalIndex < 0 || currentJournalIndex >= allJournalDatabase.Length)
        {
            currentJournalIndex = 0;
        }

        JournalEntry entry = allJournalDatabase[currentJournalIndex];
        bool isUnlocked = unlockedPages.Contains(entry.pageID);

        if (pageNumberText != null)
        {
            if (!pageNumberText.gameObject.activeSelf) pageNumberText.gameObject.SetActive(true);
            pageNumberText.enabled = true;
            pageNumberText.text = $"Page {currentJournalIndex + 1}";
        }

        if (isUnlocked)
        {
            if (journalPageImage != null)
            {
                journalPageImage.gameObject.SetActive(true);
                journalPageImage.sprite = entry.pageBackgroundSprite;
            }

            if (entry.requiresPhoto)
            {
                if (collectedPhotos.ContainsKey(entry.photoIDToDisplay))
                {
                    if (journalPhotoImage != null)
                    {
                        journalPhotoImage.gameObject.SetActive(true);
                        journalPhotoImage.sprite = collectedPhotos[entry.photoIDToDisplay];
                    }
                    if (noPhotoWarning != null) noPhotoWarning.SetActive(false);
                }
                else
                {
                    if (journalPhotoImage != null) journalPhotoImage.gameObject.SetActive(false);
                    if (noPhotoWarning != null) noPhotoWarning.SetActive(true);
                }
            }
            else
            {
                if (journalPhotoImage != null) journalPhotoImage.gameObject.SetActive(false);
                if (noPhotoWarning != null) noPhotoWarning.SetActive(false);
            }
        }
        else
        {
            // Halaman Terkunci
            if (journalPageImage != null)
            {
                journalPageImage.gameObject.SetActive(true);
                journalPageImage.sprite = lockedPageSprite != null ? lockedPageSprite : entry.pageBackgroundSprite;
            }
            if (journalPhotoImage != null) journalPhotoImage.gameObject.SetActive(false);
            if (noPhotoWarning != null) noPhotoWarning.SetActive(false);
        }
    }

    // =========================================================
    // REFRESH ALL
    // =========================================================

    public void UpdateAllJournalSystems()
    {
        UpdateProgressUI();
        RefreshTabVisual();
        RefreshQuestTabText();
        UpdateAwardsUI();
        UpdateJournalPageUI();
    }

    // =========================================================
    // PHOTO POPUP SEQUENCING
    // =========================================================

    public void TakeSpecificPhoto(int photoID)
    {
        TakeSpecificPhoto(photoID, null);
    }

    public void CaptureSpecificPhoto(int photoID, Action onComplete = null)
    {
        CaptureSpecificPhoto(photoID, null, null, onComplete);
    }

    public void CaptureSpecificPhoto(int photoID, AudioClip captureSfx, Sprite photoPoseSprite, Action onComplete = null)
    {
        if (isFlashing)
        {
            onComplete?.Invoke();
            return;
        }

        StartPhotoSequence(photoID, onComplete, captureSfx, 0f, true);
    }

    public void CaptureSpecificPhotoWithFade(int photoID, AudioClip captureSfx, Sprite photoPoseSprite, Action onComplete = null)
    {
        CaptureSpecificPhoto(photoID, captureSfx, photoPoseSprite, () => StartCoroutine(FadeAfterPhotoSequence(onComplete)));
    }

    private IEnumerator FadeAfterPhotoSequence(Action onComplete)
    {
        ScreenFader screenFader = ScreenFader.Instance != null
            ? ScreenFader.Instance
            : FindFirstObjectByType<ScreenFader>();

        if (screenFader != null)
        {
            yield return screenFader.FadeOutRoutine();
            HidePolaroidPopup();
            onComplete?.Invoke();
            yield return screenFader.FadeInRoutine();
            yield break;
        }

        UniversalFader universalFader = UniversalFader.Instance;
        if (universalFader != null)
        {
            yield return universalFader.FadeOutRoutine();
            HidePolaroidPopup();
            onComplete?.Invoke();
            yield return universalFader.FadeInRoutine();
            yield break;
        }

        Debug.LogWarning("[QuestJournalManager] Screen fader tidak ditemukan setelah foto diambil.");
        HidePolaroidPopup();
        onComplete?.Invoke();
    }

    public void TakeSpecificPhoto(int photoID, Action onComplete)
    {
        StartPhotoSequence(photoID, onComplete, null, 0f, false);
    }

    private void StartPhotoSequence(int photoID, Action onComplete, AudioClip captureSfx, float feedbackDelay, bool playCaptureSfx)
    {
        if (isFlashing)
        {
            onComplete?.Invoke();
            return;
        }

        Sprite photoSprite = GetPhotoSpriteByID(photoID);
        if (photoSprite != null)
        {
            if (popupPhotoDisplay != null)
            {
                popupPhotoDisplay.sprite = photoSprite;
                popupPhotoDisplay.preserveAspect = true;
            }
            if (!collectedPhotos.ContainsKey(photoID))
            {
                collectedPhotos.Add(photoID, photoSprite);
                SaveJournalSaveData();
            }
        }

        StartCoroutine(PhotoSequence(onComplete, captureSfx, feedbackDelay, playCaptureSfx));
    }

    private void PlayPhotoCaptureFeedback(Sprite photoPoseSprite)
    {
        Player player = FindFirstObjectByType<Player>();
        if (player == null || photoPoseSprite == null)
            return;

        if (playerPhotoPoseRoutine != null)
            StopCoroutine(playerPhotoPoseRoutine);

        playerPhotoPoseRoutine = StartCoroutine(ShowPlayerPhotoPose(player, photoPoseSprite));
    }

    private IEnumerator ShowPlayerPhotoPose(Player player, Sprite photoPoseSprite)
    {
        SpriteRenderer playerRenderer = player.GetComponent<SpriteRenderer>();
        if (playerRenderer == null)
            playerRenderer = player.GetComponentInChildren<SpriteRenderer>();
        if (playerRenderer == null)
        {
            Debug.LogWarning("[QuestJournalManager] SpriteRenderer Player tidak ditemukan; pose foto dilewati.");
            playerPhotoPoseRoutine = null;
            yield break;
        }

        Animator playerAnimator = player.GetComponent<Animator>();
        Sprite previousSprite = playerRenderer.sprite;
        bool rendererWasEnabled = playerRenderer.enabled;
        bool animatorWasEnabled = playerAnimator != null && playerAnimator.enabled;
        bool movementWasLocked = player.isMovementLocked;
        float photoScale = previousSprite != null && photoPoseSprite.bounds.size.y > Mathf.Epsilon
            ? previousSprite.bounds.size.y / photoPoseSprite.bounds.size.y
            : 1f;
        GameObject poseObject = new GameObject("PlayerPhotoPose");
        poseObject.layer = playerRenderer.gameObject.layer;
        poseObject.transform.SetParent(playerRenderer.transform, false);
        poseObject.transform.localPosition = previousSprite != null
            ? previousSprite.bounds.min - photoPoseSprite.bounds.min * photoScale
            : Vector3.zero;
        poseObject.transform.localScale = Vector3.one * photoScale;

        player.isMovementLocked = true;
        if (playerAnimator != null)
            playerAnimator.enabled = false;
        playerRenderer.enabled = false;

        SpriteRenderer poseRenderer = poseObject.AddComponent<SpriteRenderer>();
        poseRenderer.sprite = photoPoseSprite;
        poseRenderer.enabled = rendererWasEnabled;
        poseRenderer.color = playerRenderer.color;
        poseRenderer.flipX = playerRenderer.flipX;
        poseRenderer.flipY = playerRenderer.flipY;
        poseRenderer.sharedMaterial = playerRenderer.sharedMaterial;
        poseRenderer.maskInteraction = playerRenderer.maskInteraction;
        poseRenderer.spriteSortPoint = playerRenderer.spriteSortPoint;
        poseRenderer.sortingLayerID = playerRenderer.sortingLayerID;
        poseRenderer.sortingOrder = playerRenderer.sortingOrder;

        yield return new WaitForSecondsRealtime(playerPhotoPoseDuration);

        if (playerRenderer != null)
            playerRenderer.enabled = rendererWasEnabled;
        if (poseObject != null)
        {
            poseObject.SetActive(false);
            Destroy(poseObject);
        }
        if (playerAnimator != null)
            playerAnimator.enabled = animatorWasEnabled;
        if (player != null)
            player.isMovementLocked = movementWasLocked;

        playerPhotoPoseRoutine = null;
    }

    public void HidePolaroidPopup()
    {
        if (polaroidPopup != null && polaroidPopup.activeSelf)
        {
            polaroidPopup.SetActive(false);
        }
        if (cameraFlash != null)
        {
            cameraFlash.color = new Color(1, 1, 1, 0);
        }
    }

    private IEnumerator PhotoSequence(Action onComplete, AudioClip captureSfx, float feedbackDelay, bool playCaptureSfx)
    {
        isFlashing = true;

        if (feedbackDelay > 0f)
            yield return new WaitForSecondsRealtime(feedbackDelay);

        if (playCaptureSfx)
        {
            AudioClip shutterSfx = captureSfx != null ? captureSfx : cameraShutterSfx;
            if (shutterSfx != null)
            {
                if (shutterAudioSource == null)
                {
                    shutterAudioSource = GetComponent<AudioSource>();
                    if (shutterAudioSource == null)
                    {
                        shutterAudioSource = gameObject.AddComponent<AudioSource>();
                        shutterAudioSource.playOnAwake = false;
                        shutterAudioSource.loop = false;
                        shutterAudioSource.spatialBlend = 0f;
                    }
                }
                if (shutterSfx.loadState == AudioDataLoadState.Unloaded)
                {
                    shutterSfx.LoadAudioData();
                }
                shutterAudioSource.PlayOneShot(shutterSfx, cameraShutterVolume);
            }
        }

        if (cameraFlash != null)
        {
            if (!cameraFlash.gameObject.activeSelf) cameraFlash.gameObject.SetActive(true);
            cameraFlash.color = new Color(1, 1, 1, 1);
        }
        if (polaroidPopup != null) polaroidPopup.SetActive(true);

        float alpha = 1f;
        while (alpha > 0)
        {
            alpha -= Time.unscaledDeltaTime * 2.5f;
            if (cameraFlash != null) cameraFlash.color = new Color(1, 1, 1, Mathf.Max(0f, alpha));
            yield return null;
        }

        float displayTime = onComplete != null
            ? Mathf.Clamp(polaroidDisplayDuration, 1.4f, 2.2f)
            : Mathf.Max(0.1f, polaroidDisplayDuration);
        yield return new WaitForSecondsRealtime(displayTime);

        if (cameraFlash != null) cameraFlash.color = new Color(1, 1, 1, 0);
        isFlashing = false;

        if (onComplete != null)
        {
            // Biarkan polaroid tetap tampil hingga layar benar-benar gelap tertutup FadeOut
            onComplete.Invoke();
            StartCoroutine(HidePolaroidWhenFadedOrFallbackRoutine());
        }
        else
        {
            if (polaroidPopup != null) polaroidPopup.SetActive(false);
        }
    }

    private IEnumerator HidePolaroidWhenFadedOrFallbackRoutine()
    {
        float waited = 0f;
        while (waited < 1.5f)
        {
            if (polaroidPopup == null || !polaroidPopup.activeSelf) yield break;
            if (ScreenFader.Instance != null && ScreenFader.Instance.CurrentAlpha >= 0.96f)
            {
                HidePolaroidPopup();
                yield break;
            }
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        HidePolaroidPopup();
    }

    private Sprite GetPhotoSpriteByID(int id)
    {
        if (allPhotoSpritesDatabase != null && id >= 0 && id < allPhotoSpritesDatabase.Length)
        {
            return allPhotoSpritesDatabase[id];
        }
        return null;
    }

    // =========================================================
    // COMPATIBILITY API
    // =========================================================

    public void AddCompletedQuest()
    {
        // Legacy stub for QuestUI
        UpdateAllJournalSystems();
    }

    public void UnlockPianemoAward()
    {
        // Legacy stub for QuestUI
        UpdateAwardsUI();
    }

    // =========================================================
    // SAVE / LOAD
    // =========================================================

    private void SaveJournalSaveData()
    {
        string pagesStr = string.Join(",", unlockedPages);
        PlayerPrefs.SetString(SaveKeyUnlockedPages, pagesStr);

        string photoKeysStr = string.Join(",", collectedPhotos.Keys);
        PlayerPrefs.SetString(SaveKeyCollectedPhotos, photoKeysStr);

        string completedStr = string.Join("|", completedQuestTitles);
        PlayerPrefs.SetString(SaveKeyCompletedQuests, completedStr);

        string completedIDsStr = string.Join(",", completedQuestIDs);
        PlayerPrefs.SetString(SaveKeyCompletedQuestIDs, completedIDsStr);
        InvalidatePersistentQuestCache();

        List<string> islandList = new List<string>();
        foreach (var isl in unlockedAwardIslands)
        {
            islandList.Add(isl.ToString());
        }
        PlayerPrefs.SetString(SaveKeyUnlockedIslands, string.Join(",", islandList));

        PlayerPrefs.Save();
    }

    private void LoadJournalSaveData()
    {
        unlockedPages.Clear();
        string pagesStr = PlayerPrefs.GetString(SaveKeyUnlockedPages, "1");
        if (!unlockedPages.Contains(1)) unlockedPages.Add(1);
        if (!string.IsNullOrEmpty(pagesStr))
        {
            foreach (var p in pagesStr.Split(','))
            {
                if (int.TryParse(p.Trim(), out int id) && !unlockedPages.Contains(id))
                {
                    unlockedPages.Add(id);
                }
            }
        }

        collectedPhotos.Clear();
        string photoKeysStr = PlayerPrefs.GetString(SaveKeyCollectedPhotos, "");
        if (!string.IsNullOrEmpty(photoKeysStr))
        {
            foreach (var k in photoKeysStr.Split(','))
            {
                if (int.TryParse(k.Trim(), out int id))
                {
                    Sprite s = GetPhotoSpriteByID(id);
                    if (s != null && !collectedPhotos.ContainsKey(id))
                    {
                        collectedPhotos.Add(id, s);
                    }
                }
            }
        }

        completedQuestIDs.Clear();
        string completedIDsStr = PlayerPrefs.GetString(SaveKeyCompletedQuestIDs, "");
        if (!string.IsNullOrEmpty(completedIDsStr))
        {
            foreach (var qid in completedIDsStr.Split(','))
            {
                string trimmed = qid.Trim();
                if (!string.IsNullOrEmpty(trimmed))
                {
                    completedQuestIDs.Add(trimmed);
                }
            }
        }

        unlockedAwardIslands.Clear();
        string unlockedIslandsStr = PlayerPrefs.GetString(SaveKeyUnlockedIslands, "");
        if (!string.IsNullOrEmpty(unlockedIslandsStr))
        {
            foreach (var islStr in unlockedIslandsStr.Split(','))
            {
                if (Enum.TryParse(islStr.Trim(), out IslandName parsedIsland))
                {
                    unlockedAwardIslands.Add(parsedIsland);
                }
            }
        }

        completedQuestTitles.Clear();
        string completedStr = PlayerPrefs.GetString(SaveKeyCompletedQuests, "");
        if (!string.IsNullOrEmpty(completedStr))
        {
            foreach (var title in completedStr.Split('|'))
            {
                string trimmed = title.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !completedQuestTitles.Contains(trimmed))
                {
                    completedQuestTitles.Add(trimmed);
                }
            }
            if (completedQuestTitles.Count > 0)
            {
                lastCompletedQuest = completedQuestTitles[completedQuestTitles.Count - 1];
            }
        }
    }

    [ContextMenu("Reset All Progress To 0")]
    public void ResetAllProgress(bool keepFreshFlag = true)
    {
        unlockedPages.Clear();
        if (allJournalDatabase != null && allJournalDatabase.Length > 0)
        {
            unlockedPages.Add(allJournalDatabase[0].pageID);
        }
        else
        {
            unlockedPages.Add(1);
        }

        collectedPhotos.Clear();
        completedQuestIDs.Clear();
        unlockedAwardIslands.Clear();
        completedQuestTitles.Clear();
        currentOngoingQuest = "Jelajahi keindahan Raja Ampat!";
        lastCompletedQuest = "Belum ada misi selesai.";
        currentJournalIndex = 0;

        TrashInteractable.totalCollected = 0;

        PlayerPrefs.DeleteAll();
        InvalidatePersistentQuestCache();
        PlayerPrefs.DeleteKey(SaveKeyJournalUnlocked);
        if (keepFreshFlag)
        {
            PlayerPrefs.SetInt("FreshTestPlay_Reset_v2", 1);
        }
        PlayerPrefs.Save();
        CanvasHUDAutoBinder.Instance?.RefreshJournalButtonState();

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.ResetAllProgress();
        }

        if (StoryManager.Instance != null)
        {
            StoryManager.Instance.ResetProgress();
        }

        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.ResetAllProgress();
        }

        if (QuestController.Instance != null)
        {
            QuestController.Instance.ActiveQuests.Clear();
        }

        UpdateAllJournalSystems();
        Debug.Log("<color=green>[QuestJournalManager] Seluruh progres jurnal, award, dan trivia berhasil direset ke 0!</color>");
    }
}
