using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class GagFaderManager : MonoBehaviour
{
    private bool isTransitioning = false;
    private bool isReadyToBoardBoat = false;
    public float durasiFade = 1.0f;

    [Header("Transisi 1: Peneliti Pamit Pulang (Quest 2 Minta Air)")]
    [Tooltip("Drag NPC_Peneliti_Awal (Peneliti Cewek) ke sini")]
    public GameObject npcPeneliti;

    private void Awake()
    {
        isReadyToBoardBoat = false;
    }

    private void Start()
    {
        if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag) ||
            PlayerPrefs.GetInt("GameCompleted", 0) == 1)
        {
            isReadyToBoardBoat = true;
            ApplyCompletedState();
            return;
        }

        if (MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage >= 5)
        {
            isReadyToBoardBoat = true;
        }

        if (!isReadyToBoardBoat && !FreeRoamManager.IsFreeRoamUnlocked())
        {
            Dialogue npcMapDlg = FindNpcMapDialogueInScene();
            if (npcMapDlg != null)
            {
                npcMapDlg.ConfigureLines(
                    new string[]
                    {
                        "Saya tunggu di sini ya.",
                        "Selesaikan dulu eksplorasi mu di pulau ini baru kita lanjut berlayar.",
                        "Oke bang!"
                    },
                    new bool[] { false, false, true });
            }
        }
    }

    private Dialogue FindNpcMapDialogueInScene()
    {
        GameObject npcMapObj = IslandCompletedStateRestorer.FindObjectInScene(gameObject.scene, "NPCMap");
        return npcMapObj != null ? npcMapObj.GetComponentInChildren<Dialogue>(true) : null;
    }

    /// <summary>
    /// Memulihkan state akhir Pulau Gag ketika pemain mengunjungi kembali pulau tersebut.
    /// </summary>
    public void ApplyCompletedState()
    {
        if (npcPeneliti != null) npcPeneliti.SetActive(false);

        UnityEngine.SceneManagement.Scene scene = gameObject.scene;
        IslandCompletedStateRestorer.SetObjectsActive(scene, false,
            "NPC_Peneliti_Awal",
            "NPC_Peneliti_Quest2",
            "NPC_Peneliti_Quest3",
            "NPC_Tetua_Lemas",
            "NPC_Tetua_Lemas2",
            "NPC_Tetua_Lemas3",
            "Item_Sagu");

        IslandCompletedStateRestorer.SetObjectsActive(scene, true,
            "NPC_AsistenPeneliti",
            "NPC_Tetua_Lemas4",
            "TourGuide",
            "Area_ViewTambang",
            "NPCMap");

        GameObject tourGuideObj = IslandCompletedStateRestorer.FindObjectInScene(scene, "TourGuide");
        if (tourGuideObj != null)
        {
            Dialogue dlg = tourGuideObj.GetComponent<Dialogue>();
            if (dlg != null && !dlg.HasPostQuestLoopLines)
            {
                dlg.SetPostQuestLoopLines(new string[]
                {
                    "Semua urusan kita di Pulau Gag sudah selesai, kawan.",
                    "Kalau mau kembali ke Pelabuhan Waisai atau mampir ke pulau lain, langsung bicara ke Supir Perahu di dermaga ya!"
                });
            }
        }

        IslandCompletedStateRestorer.RefreshAllSceneDialogueLoops(scene);
    }

    [Header("Events")]
    [Tooltip("Dipanggil tepat SETELAH fade in selesai (layar kembali terang)")]
    public UnityEvent OnPenelitiPulangFadeCompleted;

    [Header("Transisi 2: Ending Pulau Gag (Pindah Scene)")]
    public string sceneTujuanEnding = "11_Waisai Ending";

    [Header("Cutscene Sunset Pulau Gag")]
    public CutsceneTransitionManager cutsceneManager;
    public Sprite[] sunsetPortraits;
    [TextArea(2, 5)]
    public string[] sunsetDialogues;

    [Header("Event Tamat Game")]
    public UnityEvent OnGameFinished;

    // =========================================================
    // PUBLIC METHODS FOR INSPECTOR EVENTS
    // =========================================================

    private string ResolveEndingScene()
    {
        if (string.IsNullOrEmpty(sceneTujuanEnding) || sceneTujuanEnding == "02_Waisai")
        {
            return "11_Waisai Ending";
        }
        return sceneTujuanEnding;
    }

    // 1. Panggil ini di On Dialogue End NPC_Peneliti_Quest2 setelah menyerahkan sampel air keruh
    public void SelesaiSerahkanSampelKePeneliti()
    {
        if (QuestController.Instance != null)
        {
            QuestController.Instance.ProgressObjective("serahkan_sampel", 1);
            QuestController.Instance.MarkQuestCompleted("01_Gag");
        }

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.CheckJournalPageUnlocks("01_Gag");
        }

        QuestGiver qg = GetComponent<QuestGiver>();
        if (qg != null)
        {
            qg.GiveQuest();
        }

        UnityEngine.SceneManagement.Scene scene = gameObject.scene;
        GameObject tetua1 = IslandCompletedStateRestorer.FindObjectInScene(scene, "NPC_Tetua_Lemas");
        if (tetua1 != null)
        {
            tetua1.SetActive(true);
            Collider2D col = tetua1.GetComponent<Collider2D>();
            if (col != null) col.enabled = true;
        }

        GameObject peneliti2 = IslandCompletedStateRestorer.FindObjectInScene(scene, "NPC_Peneliti_Quest2");
        if (peneliti2 != null)
        {
            Dialogue dlg = peneliti2.GetComponentInChildren<Dialogue>(true);
            if (dlg != null)
            {
                dlg.SetPostQuestLoopLines(new string[]
                {
                    "Tolong bawa sampel air keruh itu ke Tetua Adat di gubuk ujung kanan ya."
                });
                dlg.SwitchToLoopDialogue();
            }
        }
    }

    // 1b. Panggil ini di On Dialogue End NPC_Peneliti_Quest3 saat MC minta air bersih lalu peneliti pamit pulang
    public void PenelitiPulang()
    {
        if (!isTransitioning) StartCoroutine(RoutinePenelitiPulang());
    }

    // 2. Panggil ini di On Dialogue End TourGuide di Dermaga (arahkan ke Supir Perahu / NPCMap)
    public void OnTourGuidePierDialogueEnd()
    {
        if (FreeRoamManager.IsFreeRoamUnlocked())
        {
            CloseDialogueUI();
            return;
        }
        if (isTransitioning || CutsceneTransitionManager.IsCutsceneActive) return;

        isReadyToBoardBoat = true;
        CloseDialogueUI();

        if (QuestController.Instance != null)
        {
            QuestController.Instance.ProgressObjective("Kembali", 1);
            QuestController.Instance.MarkQuestCompleted("08_Gag");
        }

        if (MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage < 5)
        {
            MasterQuestManager.Instance.AdvanceStageTo(5);
        }

        QuestUI qui = FindFirstObjectByType<QuestUI>(FindObjectsInactive.Include);
        if (qui != null)
        {
            qui.ShowStandalonePrompt("Kembali ke perahu untuk kembali ke Pulau Waisai");
        }

        GameObject tourGuideObj = IslandCompletedStateRestorer.FindObjectInScene(gameObject.scene, "TourGuide");
        if (tourGuideObj != null)
        {
            Dialogue tgDlg = tourGuideObj.GetComponentInChildren<Dialogue>(true);
            if (tgDlg != null)
            {
                tgDlg.SetPostQuestLoopLines(new string[]
                {
                    "Ayo, naik ke perahu di dermaga. Supir Perahu sudah menunggu kita untuk berlayar kembali ke Pelabuhan Waisai!"
                });
            }
        }

        GameObject npcMapObj = IslandCompletedStateRestorer.FindObjectInScene(gameObject.scene, "NPCMap");
        if (npcMapObj != null)
        {
            npcMapObj.SetActive(true);
            Dialogue npcMapDlg = npcMapObj.GetComponentInChildren<Dialogue>(true);
            if (npcMapDlg != null)
            {
                npcMapDlg.ConfigureLines(
                    new string[]
                    {
                        "Udah siap berangkat kembali ke Pelabuhan Waisai?",
                        "Siap bang!"
                    },
                    new bool[] { false, true });
            }
        }
    }

    // 2b. Panggil ini di On Dialogue End NPCMap di Pulau Gag
    public void OnBoatDepartToWaisaiEnding()
    {
        if (FreeRoamManager.IsFreeRoamUnlocked())
        {
            GameObject npcMapObj = IslandCompletedStateRestorer.FindObjectInScene(gameObject.scene, "NPCMap");
            NPCMapTrigger mapTrig = npcMapObj != null ? npcMapObj.GetComponentInChildren<NPCMapTrigger>(true) : null;
            if (mapTrig != null)
            {
                mapTrig.OpenWorldMap();
            }
            return;
        }

        if (!isReadyToBoardBoat)
        {
            if ((MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage >= 5)
                || QuestJournalManager.HasCompletedQuestIDPersistent("08_Gag")
                || QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag))
            {
                isReadyToBoardBoat = true;
            }
            else
            {
                CloseDialogueUI();
                return;
            }
        }

        PindahKeWaisai();
    }

    // 2c. Jalankan Portrait Cutscene Sunset Pulau Gag -> 11_Waisai Ending (tanpa membuka World Map)
    public void PindahKeWaisai()
    {
        if (FreeRoamManager.IsFreeRoamUnlocked())
        {
            CloseDialogueUI();
            return;
        }
        if (isTransitioning || CutsceneTransitionManager.IsCutsceneActive) return;

        CloseDialogueUI();
        DisableTourGuideReentry();
        RecordGagCompletion();

        string targetScene = ResolveEndingScene();
        CutsceneTransitionManager ctm = cutsceneManager != null ? cutsceneManager : CutsceneTransitionManager.Instance;
        if (ctm == null) ctm = FindFirstObjectByType<CutsceneTransitionManager>(FindObjectsInactive.Include);

        if (ctm != null && sunsetPortraits != null && sunsetPortraits.Length > 0)
        {
            isTransitioning = true;
            Player p = FindFirstObjectByType<Player>();
            if (p != null) p.isMovementLocked = true;
            ctm.StartPortraitCutscene(sunsetPortraits, sunsetDialogues, targetScene);
        }
        else
        {
            StartCoroutine(RoutinePindahScene(targetScene));
        }
    }

    // 3. Panggil ini saat cerita Pulau Gag dan seluruh quest tamat
    public void TamatGame()
    {
        if (FreeRoamManager.IsFreeRoamUnlocked())
        {
            CloseDialogueUI();
            return;
        }
        if (isTransitioning || CutsceneTransitionManager.IsCutsceneActive) return;

        CloseDialogueUI();
        DisableTourGuideReentry();
        RecordGagCompletion();

        string targetScene = ResolveEndingScene();
        CutsceneTransitionManager ctm = cutsceneManager != null ? cutsceneManager : CutsceneTransitionManager.Instance;
        if (ctm == null) ctm = FindFirstObjectByType<CutsceneTransitionManager>(FindObjectsInactive.Include);

        if (ctm != null && sunsetPortraits != null && sunsetPortraits.Length > 0)
        {
            isTransitioning = true;
            Player p = FindFirstObjectByType<Player>();
            if (p != null) p.isMovementLocked = true;
            ctm.StartPortraitCutscene(sunsetPortraits, sunsetDialogues, targetScene);
        }
        else
        {
            StartCoroutine(RoutineTamatGame());
        }
    }

    private void DisableTourGuideReentry()
    {
        GameObject[] roots = gameObject.scene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            if (roots[r] == null) continue;
            if (roots[r].name == "TourGuide")
            {
                Dialogue[] dialogues = roots[r].GetComponentsInChildren<Dialogue>(true);
                for (int i = 0; i < dialogues.Length; i++)
                {
                    if (dialogues[i] != null) dialogues[i].enabled = false;
                }
                Collider2D[] cols = roots[r].GetComponentsInChildren<Collider2D>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) cols[i].enabled = false;
                }
            }
        }
    }

    public void PindahKeScene(string sceneName)
    {
        if (!isTransitioning) StartCoroutine(RoutinePindahScene(sceneName));
    }

    // =========================================================
    // COROUTINES
    // =========================================================

    private IEnumerator RoutinePenelitiPulang()
    {
        isTransitioning = true;
        ScreenFader fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();

        // Fade out ke hitam
        if (UniversalFader.Instance != null) yield return StartCoroutine(UniversalFader.Instance.FadeOutRoutine(durasiFade));
        else if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());
        else yield return new WaitForSeconds(durasiFade);

        CloseDialogueUI();

        // Nonaktifkan Peneliti Cewek (pamit pulang ke lab pusat)
        if (npcPeneliti != null)
        {
            ResetKamera(npcPeneliti);
            npcPeneliti.SetActive(false);
        }

        UnityEngine.SceneManagement.Scene scene = gameObject.scene;
        IslandCompletedStateRestorer.SetObjectsActive(scene, false,
            "NPC_Peneliti_Awal",
            "NPC_Peneliti_Quest2");
        IslandCompletedStateRestorer.SetObjectsActive(scene, true,
            "NPC_AsistenPeneliti");

        yield return new WaitForSeconds(0.3f);

        // Fade in kembali ke game
        if (UniversalFader.Instance != null) yield return StartCoroutine(UniversalFader.Instance.FadeInRoutine(durasiFade));
        else if (fader != null) yield return StartCoroutine(fader.FadeInRoutine());
        isTransitioning = false;

        if (QuestController.Instance != null)
        {
            QuestController.Instance.ProgressObjective("serahkan_sampel", 1);
            QuestController.Instance.ProgressObjective("bicara_peneliti", 1);
        }

        OnPenelitiPulangFadeCompleted?.Invoke();
    }

    private IEnumerator RoutinePindahScene(string sceneName)
    {
        isTransitioning = true;
        ScreenFader fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();

        if (UniversalFader.Instance != null) yield return StartCoroutine(UniversalFader.Instance.FadeOutRoutine(durasiFade));
        else if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());
        else yield return new WaitForSeconds(durasiFade);

        CloseDialogueUI();

        // Catat progres pulau selesai
        RecordGagCompletion();

        SceneManager.LoadScene(sceneName);
    }

    private IEnumerator RoutineTamatGame()
    {
        isTransitioning = true;
        ScreenFader fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();

        if (UniversalFader.Instance != null) yield return StartCoroutine(UniversalFader.Instance.FadeOutRoutine(durasiFade));
        else if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());
        else yield return new WaitForSeconds(durasiFade);

        CloseDialogueUI();
        RecordGagCompletion();

        OnGameFinished?.Invoke();

        yield return new WaitForSeconds(1.0f);

        // Pindah ke scene tujuan ending
        string nextScene = ResolveEndingScene();
        SceneManager.LoadScene(nextScene);
    }

    private void RecordGagCompletion()
    {
        if (QuestController.Instance != null)
        {
            QuestController.Instance.ProgressObjective("Kembali", 1);
            QuestController.Instance.CompleteAllActiveQuests();
        }

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.CompleteIsland(IslandName.Gag);
            GamePhaseManager.Instance.SetPercentageDirectly(100f);
        }

        if (StoryManager.Instance != null)
        {
            StoryManager.Instance.CompleteIsland(6); // Indeks 6 = Gag
        }

        PlayerPrefs.SetInt("Visited_10_Gag", 1);
        PlayerPrefs.Save();

        // GameCompleted diset saat pemain menaiki pesawat di 12_CutsceneAirstripEnding,
        // agar dialog ending di 11_Waisai Ending & 12_CutsceneAirstripEnding tidak ter-skip ke loop.
        Debug.Log("<color=gold>[GagFaderManager] Pulau Gag selesai! Melanjutkan ke Waisai Ending.</color>");
    }

    private void ResetKamera(GameObject npc)
    {
        if (npc == null) return;
        Dialogue dialogue = npc.GetComponentInChildren<Dialogue>();
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) playerObj = GameObject.Find("Player");

        if (dialogue != null && dialogue.dialogueCamera != null)
        {
            dialogue.dialogueCamera.Priority.Value = 0;
            if (playerObj != null) dialogue.dialogueCamera.Target.TrackingTarget = playerObj.transform;
        }
    }

    private void CloseDialogueUI()
    {
        GameObject dialogueBox = GameObject.Find("DialogueBox");
        if (dialogueBox != null) dialogueBox.SetActive(false);

        GameObject playerDialogueBox = GameObject.Find("PlayerDialogueBox");
        if (playerDialogueBox != null) playerDialogueBox.SetActive(false);
    }
}
