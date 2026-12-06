using UnityEngine;

public class GagSceneManager : MonoBehaviour
{
    public static GagSceneManager Instance { get; private set; }
    private int lastObservedStage = -1;
    private bool lastObservedMapUnlocked = false;

    [Header("Referensi NPC Peneliti")]
    [Tooltip("Peneliti di awal pulau (Quest Sampel Air)")]
    [SerializeField] private GameObject penelitiAwal;

    [Tooltip("Peneliti pada Quest 2")]
    [SerializeField] private GameObject penelitiQuest2;

    [Tooltip("Peneliti pada Quest 3")]
    [SerializeField] private GameObject penelitiQuest3;

    [Tooltip("NPC asisten peneliti opsional")]
    [SerializeField] private GameObject npcAsistenPeneliti;

    [Header("Referensi Tetua Lemas")]
    [SerializeField] private GameObject tetuaLemas1;
    [SerializeField] private GameObject tetuaLemas2;
    [SerializeField] private GameObject tetuaLemas3;
    [SerializeField] private GameObject tetuaLemas4;

    [Header("Referensi NPC Kampanye / Akhir")]
    [Tooltip("NPC Kampanye lingkungan di akhir")]
    [SerializeField] private GameObject npcKampanye;

    [Header("Referensi NPC Locked & Unlocked")]
    [Tooltip("NPC saat quest masih terkunci")]
    [SerializeField] private GameObject npcLocked;

    [Tooltip("NPC saat quest sudah terbuka")]
    [SerializeField] private GameObject npcUnlocked;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        AutoFindReferencesIfNull();
    }

    private void AutoFindReferencesIfNull()
    {
        if (penelitiAwal == null) penelitiAwal = GameObject.Find("NPC_Peneliti_Awal");
        if (penelitiQuest2 == null) penelitiQuest2 = GameObject.Find("NPC_Peneliti_Quest2");
        if (penelitiQuest3 == null) penelitiQuest3 = GameObject.Find("NPC_Peneliti_Quest3");
        if (npcAsistenPeneliti == null) npcAsistenPeneliti = GameObject.Find("NPC_AsistenPeneliti");

        if (tetuaLemas1 == null) tetuaLemas1 = GameObject.Find("NPC_Tetua_Lemas");
        if (tetuaLemas2 == null) tetuaLemas2 = GameObject.Find("NPC_Tetua_Lemas2");
        if (tetuaLemas3 == null) tetuaLemas3 = GameObject.Find("NPC_Tetua_Lemas3");
        if (tetuaLemas4 == null) tetuaLemas4 = GameObject.Find("NPC_Tetua_Lemas4");

        if (npcKampanye == null) npcKampanye = GameObject.Find("NPC_Kampanye");
    }

    private void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopBGM();
        }

        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.SetActiveIsland(IslandType.Gag);
            MasterQuestManager.Instance.EnsureStageInitialized();
            Debug.Log($"<color=cyan>[GagSceneManager] STAGE GAG SAAT INI: {MasterQuestManager.Instance.CurrentStage}</color>");
        }

        RefreshSceneState();
    }

    private void Update()
    {
        if (MasterQuestManager.Instance == null) return;

        int stage = MasterQuestManager.Instance.CurrentStage;
        bool mapUnlocked = QuestJournalManager.CanCompleteIslandOrOpenMap(IslandName.Gag);
        if (stage != lastObservedStage || mapUnlocked != lastObservedMapUnlocked)
        {
            RefreshSceneState();
        }
    }

    public void RefreshSceneState()
    {
        if (MasterQuestManager.Instance == null) return;

        int stage = MasterQuestManager.Instance.CurrentStage;
        lastObservedStage = stage;

        bool isUnlocked = stage >= 4 || QuestJournalManager.CanCompleteIslandOrOpenMap(IslandName.Gag);
        lastObservedMapUnlocked = isUnlocked;

        Debug.Log($"<color=cyan>[GagSceneManager] Refresh State Gag. Stage Aktif: {stage}</color>");

        // Asisten Peneliti (NPC_Kampanye) selalu hadir sejak awal di meja kampanyenya
        if (npcKampanye != null) npcKampanye.SetActive(true);
        if (npcAsistenPeneliti != null) npcAsistenPeneliti.SetActive(true);

        // NPC Locked / Unlocked (NPCMap) selalu sinkron dengan progres pulau
        if (npcLocked != null && npcUnlocked != null)
        {
            npcLocked.SetActive(!isUnlocked);
            npcUnlocked.SetActive(isUnlocked);
        }
        else if (npcUnlocked != null)
        {
            npcUnlocked.SetActive(true);
        }

        // Jika Pulau Gag sudah tamat, serahkan restorasi state ke GagFaderManager.ApplyCompletedState()
        if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag) ||
            PlayerPrefs.GetInt("GameCompleted", 0) == 1)
        {
            return;
        }

        // Jangan menimpa state NPC yang sudah diaktifkan oleh UnityEvent quest di stage 0-1
        bool anyLaterPeneliti =
            (penelitiQuest2 != null && penelitiQuest2.activeSelf) ||
            (penelitiQuest3 != null && penelitiQuest3.activeSelf);

        bool anyLaterTetua =
            (tetuaLemas2 != null && tetuaLemas2.activeSelf) ||
            (tetuaLemas3 != null && tetuaLemas3.activeSelf) ||
            (tetuaLemas4 != null && tetuaLemas4.activeSelf);

        if (stage <= 1)
        {
            if (penelitiAwal != null && !anyLaterPeneliti)
            {
                penelitiAwal.SetActive(true);
            }
            if (tetuaLemas1 != null && !anyLaterTetua)
            {
                // Tetua Adat tetap terlihat sejak awal (tidak bisa di-interact sebelum quest 03_Gag/02_Gag aktif)
                tetuaLemas1.SetActive(true);
            }
            return;
        }

        // Stage 2+: hanya aktifkan target stage jika progres memang dipulihkan dari stage lebih tinggi
        if (stage == 2)
        {
            if (penelitiAwal != null) penelitiAwal.SetActive(false);
            if (penelitiQuest2 != null && !anyLaterPeneliti) penelitiQuest2.SetActive(true);
            if (tetuaLemas2 != null && !anyLaterTetua) tetuaLemas2.SetActive(true);
            if (tetuaLemas1 != null && tetuaLemas2 != null && tetuaLemas2.activeSelf) tetuaLemas1.SetActive(false);
        }
        else if (stage == 3)
        {
            if (penelitiAwal != null) penelitiAwal.SetActive(false);
            if (penelitiQuest3 != null) penelitiQuest3.SetActive(true);
            if (tetuaLemas3 != null && !anyLaterTetua) tetuaLemas3.SetActive(true);
        }
        else if (stage >= 4)
        {
            if (penelitiAwal != null) penelitiAwal.SetActive(false);
            if (penelitiQuest2 != null) penelitiQuest2.SetActive(false);
            if (penelitiQuest3 != null) penelitiQuest3.SetActive(false);
            if (tetuaLemas1 != null) tetuaLemas1.SetActive(false);
            if (tetuaLemas2 != null) tetuaLemas2.SetActive(false);
            if (tetuaLemas3 != null) tetuaLemas3.SetActive(false);
            if (tetuaLemas4 != null) tetuaLemas4.SetActive(true);
        }
    }

    public void AdvanceStageTo(int newStage)
    {
        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.AdvanceStageTo(newStage);
        }
        else
        {
            RefreshSceneState();
        }
    }
}
