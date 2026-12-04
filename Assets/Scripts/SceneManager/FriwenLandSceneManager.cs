using UnityEngine;

public class FriwenLandSceneManager : MonoBehaviour
{
    public static FriwenLandSceneManager Instance { get; private set; }
    private int lastObservedStage = -1;
    private bool lastObservedMapUnlocked = false;

    [Header("Referensi Quest 1 (Tarik Perahu QTE)")]
    [Tooltip("Warlok 1 yang meminta bantuan menarik perahu")]
    [SerializeField] private GameObject warlok1Qte;

    [Tooltip("Trigger QTE untuk menarik perahu")]
    [SerializeField] private GameObject triggerQtePerahu;

    [Header("Referensi Quest 2 (Trivia Friwen)")]
    [Tooltip("Warlok 2 untuk sesi Trivia Friwen")]
    [SerializeField] private GameObject warlok2;

    [Header("Referensi Quest 3 & 4 (Foto Pasir Timbul & Friwen Wall)")]
    [Tooltip("Tour Guide di spot Pasir Timbul")]
    [SerializeField] private GameObject tourGuidePasirTimbul;

    [Tooltip("NPC Warlok opsional di pesisir")]
    [SerializeField] private GameObject warlokOpsional1;
    [SerializeField] private GameObject warlokOpsional2;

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
        if (warlok1Qte == null) warlok1Qte = GameObject.Find("NPC_Warlok1_QTE");
        if (triggerQtePerahu == null) triggerQtePerahu = GameObject.Find("Trigger_QTE_Perahu");

        if (warlok2 == null) warlok2 = GameObject.Find("NPC_Warlok2");
        if (tourGuidePasirTimbul == null) tourGuidePasirTimbul = GameObject.Find("Spot_TourGuide_PasirTimbul");

        if (warlokOpsional1 == null) warlokOpsional1 = GameObject.Find("NPC_warlok_opsional");
        if (warlokOpsional2 == null) warlokOpsional2 = GameObject.Find("NPC_warlok_opsional (1)");
    }

    private void Start()
    {
        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.SetActiveIsland(IslandType.Friwen);
            MasterQuestManager.Instance.EnsureStageInitialized();
            Debug.Log($"<color=cyan>[FriwenLandSceneManager] STAGE FRIWEN SAAT INI: {MasterQuestManager.Instance.CurrentStage}</color>");
        }

        RefreshLandState();
    }

    private void Update()
    {
        if (MasterQuestManager.Instance == null) return;

        int stage = MasterQuestManager.Instance.CurrentStage;
        bool mapUnlocked = QuestJournalManager.CanCompleteIslandOrOpenMap(IslandName.Friwen);
        if (stage != lastObservedStage || mapUnlocked != lastObservedMapUnlocked)
        {
            RefreshLandState();
        }
    }

    public void RefreshLandState()
    {
        if (MasterQuestManager.Instance == null) return;

        int stage = MasterQuestManager.Instance.CurrentStage;
        lastObservedStage = stage;

        Debug.Log($"<color=cyan>[FriwenLandSceneManager] Refresh State Friwen. Stage Aktif: {stage}</color>");

        // Stage 1: QTE Tarik Perahu — Warlok 1 baru muncul setelah QTE perahu sukses via FriwenEventManager
        bool q1Done = QuestJournalManager.HasCompletedQuestIDPersistent("01_Friwen");
        bool postQ1Stage = stage >= 2 || q1Done;
        if (warlok1Qte != null)
        {
            if (postQ1Stage)
            {
                warlok1Qte.SetActive(true);
                Dialogue w1Dlg = warlok1Qte.GetComponentInChildren<Dialogue>(true);
                if (w1Dlg != null && !w1Dlg.IsDialogueActive && q1Done)
                {
                    w1Dlg.SwitchToLoopDialogue();
                }
            }
            else if (stage == 0 && !warlok1Qte.activeSelf)
            {
                warlok1Qte.SetActive(false);
            }
        }
        if (triggerQtePerahu != null)
        {
            bool enableTrigger = !postQ1Stage && stage <= 1;
            if (triggerQtePerahu.GetComponent<FriwenEventManager>() != null)
            {
                // Penting: FriwenEventManager menempel pada Trigger_QTE_Perahu sehingga GameObject-nya
                // harus tetap aktif untuk menjalankan coroutine foto & Tour Guide!
                if (!triggerQtePerahu.activeSelf) triggerQtePerahu.SetActive(true);
                Collider2D[] cols = triggerQtePerahu.GetComponents<Collider2D>();
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) cols[i].enabled = enableTrigger;
                }
                FriwenSequenceTrigger seqTrig = triggerQtePerahu.GetComponent<FriwenSequenceTrigger>();
                if (seqTrig != null) seqTrig.enabled = enableTrigger;
            }
            else
            {
                triggerQtePerahu.SetActive(enableTrigger);
            }
        }

        // Stage 1-2: Warlok 2 baru muncul ketika SignBoard UI dibuka (stage >= 3 saat revisit setelah trivia)
        if (warlok2 != null)
        {
            if (stage >= 3 || QuestJournalManager.HasCompletedQuestIDPersistent("02_Friwen"))
            {
                warlok2.SetActive(true);
                NPCTourGuide quizGuide = warlok2.GetComponent<NPCTourGuide>();
                Dialogue mainDlg = warlok2.GetComponent<Dialogue>();
                Transform postCanvas = warlok2.transform.Find("DialogueCanvas_PostTrivia");
                Dialogue postDlg = postCanvas != null ? postCanvas.GetComponent<Dialogue>() : null;

                if (postDlg != null && !postDlg.IsDialogueActive && (stage >= 4 || QuestJournalManager.IsIslandCompletedPersistent(IslandName.Friwen) || (QuestController.Instance != null && QuestController.Instance.IsQuestActive("03_Friwen"))))
                {
                    if (quizGuide != null) quizGuide.enabled = false;
                    if (mainDlg != null)
                    {
                        mainDlg.HideInteractPrompt();
                        mainDlg.enabled = false;
                    }
                    postCanvas.gameObject.SetActive(true);
                    postDlg.enabled = true;
                    postDlg.SwitchToLoopDialogue();
                }
            }
            else if (stage < 2)
            {
                warlok2.SetActive(false);
            }
        }

        // Stage 2 - 3: Foto Pasir Timbul
        if (tourGuidePasirTimbul != null) tourGuidePasirTimbul.SetActive(stage >= 2);

        // Warlok opsional
        if (warlokOpsional1 != null) warlokOpsional1.SetActive(true);
        if (warlokOpsional2 != null) warlokOpsional2.SetActive(true);

        // NPC Locked / Unlocked
        bool isUnlocked = QuestJournalManager.CanCompleteIslandOrOpenMap(IslandName.Friwen);
        lastObservedMapUnlocked = isUnlocked;
        if (npcLocked != null && npcUnlocked != null)
        {
            npcLocked.SetActive(!isUnlocked);
            npcUnlocked.SetActive(isUnlocked);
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
            RefreshLandState();
        }
    }
}
