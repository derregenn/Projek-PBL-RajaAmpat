using System.Collections;
using UnityEngine;
using Unity.Cinemachine;

public class FriwenEventManager : MonoBehaviour
{
    [Header("Tahap 1: Referensi Perahu")]
    public GameObject perahuLepas;
    public GameObject perahuKeikat;
    public GameObject perahuMenjauh;

    [Header("Tahap 1: Kamera & Animasi")]
    public CinemachineCamera camViewPerahu;
    public CinemachineCamera playerCamera;
    public Animator playerAnimator;
    public string crouchBoolName = "isCrouching";

    [Header("Tahap 1: UI, NPC & Reset Point")]
    public GameObject qtePanel;
    public GameObject npcWarlok1;
    [Tooltip("Drag Starting point dari Hierarchy ke sini untuk titik reset saat QTE gagal")]
    public Transform playerResetPoint;
    [Tooltip("Waktu tunggu (detik) agar SFX QTE Berhasil sempat terputar sebelum UI ditutup")]
    [SerializeField] private float qteSuccessDelay = 0.6f; // 👈 Jeda suara sukses

    [Header("Tahap 2: Referensi Tour Guide (Pasir Timbul)")]
    public GameObject tourGuide;
    public Transform spotTourGuideSpawn; 

    private ScreenFader fader;
    private Player playerScript;
    private FriwenSequenceTrigger currentTrigger;
    private bool hasTriggeredPerahu = false;

    private void Start()
    {
        fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();
        playerScript = FindFirstObjectByType<Player>();

        if (camViewPerahu == null)
        {
            GameObject go = GameObject.Find("Cam_ViewPerahu");
            if (go != null) camViewPerahu = go.GetComponent<CinemachineCamera>();
        }
        if (playerCamera == null)
        {
            GameObject go = GameObject.Find("CinemachineCamera");
            if (go != null) playerCamera = go.GetComponent<CinemachineCamera>();
        }

        // Pastikan kamera perahu tidak membajak kamera pemain di awal permainan
        if (camViewPerahu != null) camViewPerahu.Priority.Value = 0;
        if (playerCamera != null) playerCamera.Priority.Value = 10;

        if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Friwen))
        {
            ApplyCompletedState();
            return;
        }

        if (perahuLepas) perahuLepas.SetActive(true);
        if (perahuKeikat) perahuKeikat.SetActive(false);
        if (perahuMenjauh) perahuMenjauh.SetActive(false);
        if (npcWarlok1) npcWarlok1.SetActive(false);
        if (tourGuide) tourGuide.SetActive(false);
        if (areaFotoPasirTimbul != null
            && QuestController.Instance != null
            && !QuestController.Instance.IsQuestActive("03_Friwen"))
        {
            areaFotoPasirTimbul.SetActive(false);
        }
    }

    /// <summary>
    /// Memulihkan state akhir Pulau Friwen ketika pulau sudah diselesaikan sebelumnya.
    /// </summary>
    public void ApplyCompletedState()
    {
        hasTriggeredPerahu = true;

        if (perahuLepas != null) perahuLepas.SetActive(false);
        if (perahuKeikat != null) perahuKeikat.SetActive(true);
        if (perahuMenjauh != null) perahuMenjauh.SetActive(false);
        if (npcWarlok1 != null)
        {
            npcWarlok1.SetActive(true);
            Dialogue warlokDialogue = npcWarlok1.GetComponentInChildren<Dialogue>(true);
            warlokDialogue?.RefreshPostQuestLoopState();
        }

        if (tourGuide != null)
        {
            if (spotTourGuideSpawn != null)
            {
                tourGuide.transform.position = spotTourGuideSpawn.position;
                tourGuide.transform.rotation = spotTourGuideSpawn.rotation;
            }
            tourGuide.SetActive(true);

            Dialogue guideDialogue = tourGuide.GetComponentInChildren<Dialogue>(true);
            guideDialogue?.RefreshPostQuestLoopState();
        }

        if (areaFotoPasirTimbul != null) areaFotoPasirTimbul.SetActive(false);
        if (qtePanel != null) qtePanel.SetActive(false);

        UnityEngine.SceneManagement.Scene activeScene = gameObject.scene;
        IslandCompletedStateRestorer.SetObjectsActive(activeScene, false, "Kerang", "AreaFoto_Sasi");
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasTriggeredPerahu) return;
        if (QuestJournalManager.HasCompletedQuestIDPersistent("01_Friwen")
            || (MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage >= 2))
        {
            hasTriggeredPerahu = true;
            return;
        }

        if (other.CompareTag("Player"))
        {
            hasTriggeredPerahu = true;
            StartSequencePerahu();
        }
    }

    public void StartSequencePerahu(FriwenSequenceTrigger trigger = null)
    {
        currentTrigger = trigger;
        StartCoroutine(RoutineSequencePerahu());
    }

    private IEnumerator RoutineSequencePerahu()
    {
        FreezePlayer(true);

        if (camViewPerahu != null) camViewPerahu.Priority.Value = 30;
        yield return new WaitForSeconds(0.85f);

        SetPlayerCrouch(true);

        if (qtePanel != null)
        {
            qtePanel.SetActive(true);

            SequenceQTE seq = qtePanel.GetComponent<SequenceQTE>();
            if (seq != null)
            {
                seq.StartQTE();
            }
        }
    }

    public void QTESelesai()
    {
        StartCoroutine(RoutineQTESelesai());
    }

    private void CompleteWarlok1QuestAndSwitchLoop()
    {
        if (npcWarlok1 != null)
        {
            Dialogue warlokDlg = npcWarlok1.GetComponentInChildren<Dialogue>(true);
            if (warlokDlg != null)
            {
                warlokDlg.OnDialogueEndEvent.RemoveListener(CompleteWarlok1QuestAndSwitchLoop);
                warlokDlg.SwitchToLoopDialogue();
            }
        }

        if (QuestController.Instance != null)
        {
            QuestController.Instance.ProgressObjective("perahu_friwen", 1);
            QuestController.Instance.MarkQuestCompleted("01_Friwen");
        }
        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.RecordCompletedQuest("01_Friwen", "Tarik perahu");
        }
    }

    // ==========================================
    // ALUR SUKSES QTE (DENGAN JEDA SFX & AUTO-DIALOG)
    // ==========================================
    private IEnumerator RoutineQTESelesai()
    {
        // 1. Beri jeda waktu agar SFX sukses QTE terputar mulus sampai habis
        yield return new WaitForSeconds(qteSuccessDelay);

        // 2. Baru matikan UI QTE dan animasi crouch
        if (qtePanel != null) qtePanel.SetActive(false);
        QuestUI questUI = FindFirstObjectByType<QuestUI>();
        if (questUI != null && questUI.panelHUD != null)
        {
            QuestSlider slider = questUI.panelHUD.GetComponent<QuestSlider>();
            if (slider != null)
            {
                slider.HideQuestPopup();
            }
            else
            {
                questUI.panelHUD.SetActive(false);
            }
        }
        SetPlayerCrouch(false);

        // 3. Lanjutkan Fade Out ke perahu terikat
        if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());

        if (perahuLepas != null) perahuLepas.SetActive(false);
        if (perahuKeikat != null) perahuKeikat.SetActive(true);
        if (npcWarlok1 != null) npcWarlok1.SetActive(true);

        if (camViewPerahu != null) camViewPerahu.Priority.Value = 0;
        if (playerCamera != null) playerCamera.Priority.Value = 10;

        if (fader != null) yield return StartCoroutine(fader.FadeInRoutine());

        FreezePlayer(false);

        // 4. Auto-trigger dialog terima kasih Warlok 1; Quest 2 baru dibuka setelah dialog ini selesai
        if (npcWarlok1 != null)
        {
            Dialogue warlokDlg = npcWarlok1.GetComponentInChildren<Dialogue>(true);
            if (warlokDlg != null)
            {
                warlokDlg.OnDialogueEndEvent.RemoveListener(CompleteWarlok1QuestAndSwitchLoop);
                warlokDlg.OnDialogueEndEvent.AddListener(CompleteWarlok1QuestAndSwitchLoop);
                warlokDlg.StartDialogueForced(true);
            }
            else
            {
                CompleteWarlok1QuestAndSwitchLoop();
            }
        }
        else
        {
            CompleteWarlok1QuestAndSwitchLoop();
        }
    }

    public void QTEGagal()
    {
        StartCoroutine(RoutineQTEGagal());
    }

    private IEnumerator RoutineQTEGagal()
    {
        if (qtePanel != null) qtePanel.SetActive(false);
        SetPlayerCrouch(false);

        if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());

        if (playerScript != null && playerResetPoint != null)
        {
            playerScript.transform.position = playerResetPoint.position;
        }

        if (camViewPerahu != null) camViewPerahu.Priority.Value = 0;
        if (playerCamera != null) playerCamera.Priority.Value = 10;

        yield return new WaitForSeconds(0.2f);

        if (fader != null) yield return StartCoroutine(fader.FadeInRoutine());

        FreezePlayer(false);
        hasTriggeredPerahu = false;
        if (currentTrigger != null) currentTrigger.ResetTrigger();
    }

    private void FreezePlayer(bool freeze)
    {
        if (playerScript == null) playerScript = FindFirstObjectByType<Player>();
        if (playerScript == null) return;

        playerScript.isMovementLocked = freeze;
        playerScript.enabled = true;

        Rigidbody2D rb = playerScript.GetComponent<Rigidbody2D>();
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
            Animator anim = playerScript.GetComponent<Animator>();
            if (anim == null) anim = playerScript.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.Play("Player_Idle");
            }
        }
    }

    private void SetPlayerCrouch(bool isCrouching)
    {
        if (playerAnimator == null && playerScript != null)
        {
            playerAnimator = playerScript.GetComponentInChildren<Animator>();
        }

        if (playerAnimator != null)
        {
            playerAnimator.SetBool(crouchBoolName, isCrouching);
        }
    }

    public void GantiPerahuMenjauh()
    {
        if (perahuLepas != null) perahuLepas.SetActive(false);
        if (perahuKeikat != null) perahuKeikat.SetActive(false);
        if (perahuMenjauh != null) perahuMenjauh.SetActive(true);
    }

    public void MunculkanTourGuide()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (fader == null) fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();
        StartCoroutine(RoutineMunculTourGuide());
    }

    private IEnumerator RoutineMunculTourGuide()
    {
        FreezePlayer(true);

        if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());

        if (tourGuide != null && spotTourGuideSpawn != null)
        {
            tourGuide.transform.position = spotTourGuideSpawn.position;
            tourGuide.SetActive(true);
        }

        if (fader != null) yield return StartCoroutine(fader.FadeInRoutine());
        
        FreezePlayer(false);
        
        if (camViewPerahu != null) camViewPerahu.Priority.Value = 0;
        if (playerCamera != null) playerCamera.Priority.Value = 10;
    }

    [Header("Tahap 2: Trigger Foto")]
    [SerializeField] private GameObject areaFotoPasirTimbul;

    public void OnPhotoTakenSequence()
    {
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        if (fader == null) fader = ScreenFader.Instance != null ? ScreenFader.Instance : FindFirstObjectByType<ScreenFader>();
        StartCoroutine(RoutinePostFotoSequence());
    }

    private void CompleteTourGuidePasirTimbul()
    {
        if (tourGuide != null)
        {
            Dialogue dialogueTourGuide = tourGuide.GetComponentInChildren<Dialogue>(true);
            if (dialogueTourGuide != null)
            {
                dialogueTourGuide.OnDialogueEndEvent.RemoveListener(CompleteTourGuidePasirTimbul);
                dialogueTourGuide.SwitchToLoopDialogue();
            }
        }

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.UnlockIslandAward(IslandName.Friwen);
            QuestJournalManager.Instance.currentOngoingQuest = "Kembali ke perahu untuk menuju pulau berikutnya";
            QuestJournalManager.Instance.RefreshQuestTabText();
        }

        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.AdvanceStageTo(4);
        }

        QuestUI ui = FindFirstObjectByType<QuestUI>();
        if (ui != null)
        {
            ui.ShowStandalonePrompt("Kembali ke perahu untuk menuju pulau berikutnya");
        }
    }

    private IEnumerator RoutinePostFotoSequence()
    {
        FreezePlayer(true);

        if (fader != null) yield return StartCoroutine(fader.FadeOutRoutine());

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.HidePolaroidPopup();
        }

        if (tourGuide != null)
        {
            if (spotTourGuideSpawn != null)
            {
                tourGuide.transform.position = spotTourGuideSpawn.position;
                tourGuide.transform.rotation = spotTourGuideSpawn.rotation;
            }
            tourGuide.SetActive(true);
        }

        if (areaFotoPasirTimbul != null)
        {
            areaFotoPasirTimbul.SetActive(false);
        }

        yield return new WaitForSeconds(0.15f);

        if (fader != null) yield return StartCoroutine(fader.FadeInRoutine());

        FreezePlayer(false);

        if (tourGuide != null)
        {
            Dialogue dialogueTourGuide = tourGuide.GetComponentInChildren<Dialogue>(true);
            if (dialogueTourGuide != null)
            {
                dialogueTourGuide.OnDialogueEndEvent.RemoveListener(CompleteTourGuidePasirTimbul);
                dialogueTourGuide.OnDialogueEndEvent.AddListener(CompleteTourGuidePasirTimbul);
                dialogueTourGuide.StartDialogueForced(true);
            }
            else
            {
                CompleteTourGuidePasirTimbul();
            }
        }
        else
        {
            CompleteTourGuidePasirTimbul();
        }
    }
}