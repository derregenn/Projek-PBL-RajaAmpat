using System.Collections;
using UnityEngine;

public class ArborekFaderManager : MonoBehaviour
{
    public static bool IsAnyTransitioning { get; private set; }
    private bool isTransitioning = false;

    [Header("Pengaturan Durasi Fade")]
    [Tooltip("Waktu tunggu menuju hitam jika ScreenFader tidak tersedia.")]
    public float durasiMenujuHitam = 1.0f;
    [Tooltip("Jeda layar hitam sebelum kembali terang (detik).")]
    public float durasiTahanHitam = 0.5f;
    [Tooltip("Waktu dari layar hitam pekat sampai terang kembali.")]
    public float durasiMenujuTerang = 1.0f;

    [Header("Stage Target Setelah Fade (Inspector)")]
    [SerializeField] private int stageAfterTransition1 = 3;
    [SerializeField] private int stageAfterSasi = 4;
    [SerializeField] private int stageAfterTransition2 = 5;
    [SerializeField] private int stageAfterTransition3 = 6;
    [SerializeField] private int stageAfterTransition4 = 7;

    [Header("Transisi 1 (Awal -> Terima Karang)")]
    public GameObject npcMatiTransisi1;
    public GameObject npcHidupTransisi1;

    [Header("Transisi Sasi (Sasi Before / Titik Sasi -> Sasi After)")]
    public GameObject npcSasiBefore;
    public GameObject npcSasiAfter;

    [Header("Transisi 2 (Sasi -> Fotografi)")]
    public GameObject npcMatiTransisi2;
    public GameObject npcHidupTransisi2;

    [Header("Transisi 3 (Fotografi -> Tour Guide)")]
    public GameObject npcFotografi; // NPC_TetuaAdat_Fotografi (TETAP VISIBEL)
    public GameObject npcTourGuide; // GameObject NPC Tour Guide

    [Header("Transisi 4 (Foto Selesai -> Hilangkan Kedua NPC)")]
    public GameObject npcFotoToHide;      // Drag NPC_TetuaAdat_Fotografi
    public GameObject npcTourGuideToHide; // Drag TourGuide

    private void Start()
    {
        if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Arborek))
        {
            ApplyCompletedState();
        }
    }

    /// <summary>
    /// Memulihkan state akhir Desa Arborek agar NPC quest awal tidak muncul ulang setelah pulau selesai.
    /// </summary>
    public void ApplyCompletedState()
    {
        GameObject[] stageObjects =
        {
            npcMatiTransisi1,
            npcHidupTransisi1,
            npcSasiBefore,
            npcSasiAfter,
            npcMatiTransisi2,
            npcHidupTransisi2,
            npcFotografi,
            npcTourGuide,
            npcFotoToHide,
            npcTourGuideToHide
        };

        for (int i = 0; i < stageObjects.Length; i++)
        {
            if (stageObjects[i] != null && stageObjects[i].activeSelf)
            {
                stageObjects[i].SetActive(false);
            }
        }

        IslandCompletedStateRestorer.SetObjectsActive(gameObject.scene, false,
            "NPC_TetuaAdat_Awal",
            "NPC_TetuaAdat_TerimaUmpan",
            "NPC_TetuaAdat_TerimaKarang",
            "Umpan",
            "Kerang",
            "AreaFoto_Sasi");

        // Pertahankan visual Patok Sasi yang sudah ditancapkan tanpa collider interaksi
        SasiInteractable[] sasiPoints = FindObjectsByType<SasiInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sasiPoints.Length; i++)
        {
            SasiInteractable sasi = sasiPoints[i];
            if (sasi == null || sasi.gameObject.scene != gameObject.scene) continue;
            sasi.gameObject.SetActive(true);
            Collider2D sasiCol = sasi.GetComponent<Collider2D>();
            if (sasiCol != null) sasiCol.enabled = false;
            sasi.enabled = false;
            foreach (Transform child in sasi.transform)
            {
                if (child != null && child.name.Contains("Sasi"))
                {
                    child.gameObject.SetActive(true);
                }
            }
        }

        // Pertahankan Tetua Adat di depan Gapura dalam mode Dialog Loop pasca-quest (sesuai brief naskah)
        if (npcFotografi != null)
        {
            npcFotografi.SetActive(true);
            Collider2D col = npcFotografi.GetComponent<Collider2D>();
            if (col != null) col.enabled = true;
            NPCTourGuide quizGuide = npcFotografi.GetComponent<NPCTourGuide>();
            if (quizGuide != null) quizGuide.enabled = false;
            Dialogue dlg = npcFotografi.GetComponentInChildren<Dialogue>(true);
            if (dlg != null)
            {
                dlg.enabled = true;
                dlg.SwitchToLoopDialogue();
            }
        }
    }

    // --- METHOD PEMANGGIL TRANSISI ---

    private void Awake()
    {
        IsAnyTransitioning = false;
    }

    private void OnDestroy()
    {
        IsAnyTransitioning = false;
    }

    public void PlayTransition1()
    {
        if (!isTransitioning) StartCoroutine(FadeAndSwap(npcMatiTransisi1, npcHidupTransisi1, true, 1, stageAfterTransition1));
    }

    public void PlayTransitionSasi()
    {
        ResolveSasiNPCReferences();
        if (!isTransitioning) StartCoroutine(FadeAndSwap(npcSasiBefore, npcSasiAfter, true, 2, stageAfterSasi));
    }

    public void CompleteSasiImmediateAndTransition()
    {
        ResolveSasiNPCReferences();
        if (!isTransitioning)
        {
            StartCoroutine(FadeAndSwap(npcSasiBefore, npcSasiAfter, true, 2, stageAfterSasi));
        }
    }

    private void ResolveSasiNPCReferences()
    {
        if (npcSasiBefore == null || npcSasiBefore.name.Contains("TitikSasi"))
        {
            if (npcHidupTransisi1 != null && !npcHidupTransisi1.name.Contains("TitikSasi"))
            {
                npcSasiBefore = npcHidupTransisi1;
            }
            else
            {
                GameObject[] allObjs = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var go in allObjs)
                {
                    if (go != null && go.name == "NPC_TetuaAdat_Sasi_Before")
                    {
                        npcSasiBefore = go;
                        break;
                    }
                }
            }
        }

        if (npcSasiAfter == null)
        {
            GameObject[] allObjs = FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var go in allObjs)
            {
                if (go != null && go.name == "NPC_TetuaAdat_Sasi_After")
                {
                    npcSasiAfter = go;
                    break;
                }
            }
        }
    }

    public void PlayTransition2()
    {
        if (!isTransitioning) StartCoroutine(FadeAndSwap(npcMatiTransisi2, npcHidupTransisi2, true, 3, stageAfterTransition2));
    }

    public void PlayTransition3()
    {
        if (!isTransitioning) StartCoroutine(FadeAndSwap(npcFotografi, npcTourGuide, false, 4, stageAfterTransition3));
    }

    // PANGGIL METHOD INI SETELAH QUEST FOTO / DIALOG TOUR GUIDE SELESAI
    public void PlayTransition4()
    {
        if (!isTransitioning) StartCoroutine(FadeAndHideBoth(npcFotoToHide, npcTourGuideToHide, stageAfterTransition4));
    }

    // --- COROUTINES UTAMA ---

    private IEnumerator FadeAndSwap(GameObject npcToDisable, GameObject npcToEnable, bool disableOldNpc, int transitionType = 0, int targetStageAfterFade = -1)
    {
        isTransitioning = true;
        IsAnyTransitioning = true;
        FreezePlayerDuringFade(true);

        if (ScreenFader.Instance != null)
        {
            yield return StartCoroutine(ScreenFader.Instance.FadeOutRoutine());
        }
        else
        {
            yield return new WaitForSecondsRealtime(durasiMenujuHitam);
        }

        CloseDialogueUI();

        if (npcToDisable != null && !npcToDisable.name.Contains("TitikSasi"))
        {
            ResetNPCCamera(npcToDisable);

            if (disableOldNpc)
            {
                npcToDisable.SetActive(false);
            }
            else
            {
                Collider2D col = npcToDisable.GetComponent<Collider2D>();
                if (col != null) col.enabled = false;

                Dialogue oldDialogue = npcToDisable.GetComponentInChildren<Dialogue>();
                if (oldDialogue != null) oldDialogue.enabled = false;
            }
        }

        // Pada Transisi Sasi, pastikan NPC_TetuaAdat_Sasi_Before juga ikut disembunyikan saat layar sudah gelap
        if (transitionType == 2 && npcHidupTransisi1 != null && !npcHidupTransisi1.name.Contains("TitikSasi"))
        {
            ResetNPCCamera(npcHidupTransisi1);
            npcHidupTransisi1.SetActive(false);
        }

        if (npcToEnable != null)
        {
            // Pastikan QuestGiver pada NPC yang baru diaktifkan tidak langsung menimpa quest saat tersentuh collider
            QuestGiver enableGiver = npcToEnable.GetComponent<QuestGiver>();
            if (enableGiver != null)
            {
                enableGiver.enabled = true;
                enableGiver.giveQuestOnPlayerCollision = false;
            }

            npcToEnable.SetActive(true);
        }

        // Penanganan alur quest spesifik per transisi Arborek:
        if (transitionType == 1)
        {
            // Setelah serahkan kerang -> arahkan pemain ke Tetua Adat untuk ritual Sasi
            SetTrackerHint("Temui Tetua Adat untuk ritual Sasi");
        }
        else if (transitionType == 2)
        {
            // Setelah kedua Titik Sasi dipasang -> pastikan Quest06_Arborek aktif
            if (QuestController.Instance == null || !QuestController.Instance.IsQuestActive("06_Arborek"))
            {
                QuestGiver sasiDoneGiver = null;
                if (npcSasiBefore != null) sasiDoneGiver = npcSasiBefore.GetComponent<QuestGiver>();
                if (sasiDoneGiver != null && sasiDoneGiver.QuestToGive != null && sasiDoneGiver.QuestToGive.QuestID == "06_Arborek")
                {
                    sasiDoneGiver.GiveQuest();
                }
                else
                {
                    SetTrackerHint("Bicara kembali dengan Tetua Adat");
                }
            }
        }
        else if (transitionType == 3)
        {
            // Setelah bicara dengan NPC_TetuaAdat_Sasi_After -> berikan Quest04_Arborek ("Temui tetua adat di depan Gapura")
            if (npcMatiTransisi2 != null)
            {
                QuestGiver quizPrepGiver = npcMatiTransisi2.GetComponent<QuestGiver>();
                if (quizPrepGiver != null)
                {
                    quizPrepGiver.GiveQuest();
                }
            }
        }
        else if (transitionType == 4)
        {
            // Setelah kuis Tetua Adat Fotografi selesai -> TourGuide muncul untuk mengarahkan foto Sasi
            SetTrackerHint("Bicara dengan Tour Guide");
        }

        if (targetStageAfterFade >= 0 && MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage < targetStageAfterFade)
        {
            IsAnyTransitioning = false;
            MasterQuestManager.Instance.AdvanceStageTo(targetStageAfterFade);
            IsAnyTransitioning = true;
        }

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, durasiTahanHitam));

        if (ScreenFader.Instance != null)
        {
            yield return StartCoroutine(ScreenFader.Instance.FadeInRoutine());
        }
        else
        {
            yield return new WaitForSecondsRealtime(durasiMenujuTerang);
        }

        isTransitioning = false;
        IsAnyTransitioning = false;
        FreezePlayerDuringFade(false);

        // Pada Transisi 3 (setelah trivia Sasi), langsung mulai dialog Tour Guide secara otomatis sesuai Rules naskah
        if (transitionType == 4 && npcToEnable != null && npcToEnable.activeInHierarchy)
        {
            Dialogue tgDialogue = npcToEnable.GetComponentInChildren<Dialogue>();
            if (tgDialogue != null)
            {
                tgDialogue.StartDialogue();
            }
        }
    }

    private IEnumerator FadeAndHideBoth(GameObject npc1, GameObject npc2, int targetStageAfterFade = 7)
    {
        isTransitioning = true;
        IsAnyTransitioning = true;
        FreezePlayerDuringFade(true);

        // 1. Fade ke hitam hingga layar benar-benar gelap sebelum NPC hilang
        if (ScreenFader.Instance != null)
        {
            yield return StartCoroutine(ScreenFader.Instance.FadeOutRoutine());
        }
        else
        {
            yield return new WaitForSecondsRealtime(durasiMenujuHitam);
        }

        // 2. Sembunyikan TourGuide, ubah Tetua Adat di depan Gapura ke mode Dialog Loop pasca-quest, & reset kamera saat layar hitam pekat
        CloseDialogueUI();

        if (npc1 != null)
        {
            ResetNPCCamera(npc1);
            npc1.SetActive(true);
            Collider2D col = npc1.GetComponent<Collider2D>();
            if (col != null) col.enabled = true;
            NPCTourGuide quizGuide = npc1.GetComponent<NPCTourGuide>();
            if (quizGuide != null) quizGuide.enabled = false;
            Dialogue dlg = npc1.GetComponentInChildren<Dialogue>(true);
            if (dlg != null)
            {
                dlg.enabled = true;
                dlg.SwitchToLoopDialogue();
            }
        }

        if (npc2 != null)
        {
            ResetNPCCamera(npc2);
            npc2.SetActive(false);
        }

        IslandCompletedStateRestorer.SetObjectsActive(gameObject.scene, false, "AreaFoto_Sasi");

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.UnlockIslandAward(IslandName.Arborek);
        }
        else
        {
            PlayerPrefs.SetInt("QJM_Award_Arborek", 1);
            PlayerPrefs.SetInt("GPM_Island_Arborek", 1);
            PlayerPrefs.SetInt("Island_" + (int)IslandName.Arborek, 1);
            PlayerPrefs.Save();
        }
        SetTrackerHint("Kembali ke Dermaga Arborek");

        isTransitioning = false;
        IsAnyTransitioning = false;

        if (targetStageAfterFade >= 0 && MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage < targetStageAfterFade)
        {
            MasterQuestManager.Instance.AdvanceStageTo(targetStageAfterFade);
        }

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, durasiTahanHitam));

        // 3. Fade kembali terang
        if (ScreenFader.Instance != null)
        {
            yield return StartCoroutine(ScreenFader.Instance.FadeInRoutine());
        }
        else
        {
            yield return new WaitForSecondsRealtime(durasiMenujuTerang);
        }

        FreezePlayerDuringFade(false);
    }

    private void FreezePlayerDuringFade(bool freeze)
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj == null) playerObj = GameObject.Find("Player");
        if (playerObj == null) return;

        Player player = playerObj.GetComponent<Player>();
        if (player != null)
        {
            player.isMovementLocked = freeze;
        }

        Rigidbody2D rb = playerObj.GetComponent<Rigidbody2D>();
        if (rb != null && rb.bodyType != RigidbodyType2D.Kinematic)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.constraints = freeze
                ? (RigidbodyConstraints2D.FreezePositionX | RigidbodyConstraints2D.FreezeRotation)
                : RigidbodyConstraints2D.FreezeRotation;
        }

        if (freeze)
        {
            Animator anim = playerObj.GetComponent<Animator>();
            if (anim == null) anim = playerObj.GetComponentInChildren<Animator>();
            if (anim != null && anim.HasState(0, Animator.StringToHash("Player_Idle")))
            {
                anim.Play("Player_Idle");
            }
        }
    }

    private void SetTrackerHint(string hintText)
    {
        QuestUI ui = FindFirstObjectByType<QuestUI>();
        if (ui != null && ui.hudQuestTitle != null)
        {
            ui.hudQuestTitle.text = hintText;
        }
        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.currentOngoingQuest = hintText;
            QuestJournalManager.Instance.RefreshQuestTabText();
        }
    }

    private void ResetNPCCamera(GameObject npcObj)
    {
        Dialogue dialogue = npcObj.GetComponentInChildren<Dialogue>();
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");

        if (dialogue != null && dialogue.dialogueCamera != null)
        {
            dialogue.dialogueCamera.Priority.Value = 0;

            if (playerObj != null)
            {
                dialogue.dialogueCamera.Target.TrackingTarget = playerObj.transform;
            }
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