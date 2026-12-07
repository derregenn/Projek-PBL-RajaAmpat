using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using Unity.Cinemachine;

public class BirdInteractable : MonoBehaviour
{
    [Header("QTE Jalan Perlahan)")]
    [Tooltip("Masukkan objek Player")]
    [SerializeField] private Transform playerTarget;
    [Tooltip("Titik awal jalan mengendap-endap. Player akan dilempar ke sini jika gagal QTE.")]
    [SerializeField] private Transform resetPoint;

    [Tooltip("Masukkan 3 GameObject Trigger/Area QTE yang ada di scene")]
    [SerializeField] private GameObject[] qteTriggers;
    private int currentQTEProgress = 0;

    [Header("Animasi Burung")]
    [Tooltip("Objek animasi burung yang akan dinyalakan saat QTE gagal")]
    [SerializeField] private GameObject birdAnimation;
    [Tooltip("Animator burung yang memiliki state diam")]
    [SerializeField] private Animator birdAnimator;
    [SerializeField] private string birdIdleState = "Idle";
    [SerializeField] private string birdAnimationTrigger = "Play";
    [SerializeField] private float delayBeforeBirdAnimation = 0.5f;
    [SerializeField] private float delayAfterBirdAnimation = 3f;

    [Header("Kamera Saat QTE Gagal")]
    [Tooltip("Kamera khusus untuk menampilkan animasi burung")]
    [SerializeField] private CinemachineCamera birdShowcaseCamera;
    [Tooltip("Kamera player yang dinonaktifkan sementara")]
    [SerializeField] private Camera playerCamera;
    [Tooltip("Target kamera. Jika kosong, posisi objek animasi burung digunakan")]
    [SerializeField] private Transform birdCameraTarget;
    [SerializeField] private Vector3 birdCameraOffset = new Vector3(0f, 2f, -4f);
    [SerializeField] private int activePriority = 20;
    [SerializeField] private int defaultPriority = 0;
    private Coroutine birdCameraRoutine;
    private bool followBirdCamera;

    [Header("SFX Cenderawasih")]
    [SerializeField] private AudioSource birdAudioSource;
    [SerializeField] private AudioClip[] birdCallClips;
    [SerializeField] private AudioClip birdLoopClip;
    [SerializeField, Min(0f)] private float callVolume = 1f;

    [Header("Photo Capture Feedback")]
    [SerializeField] private AudioClip photoCaptureSfx;
    [Tooltip("Kosongkan jika pose foto pemain tidak diperlukan.")]
    [SerializeField] private Sprite playerPhotoPoseSprite;

    [Header("Setup Poin 10 (Ambil Foto)")]
    [SerializeField] private KeyCode photoKey = KeyCode.F;
    [SerializeField] private GameObject promptFotoUI; // UI tulisan "Tekan F"
    [SerializeField] private GameObject flashEffect;  // UI Canvas Putih untuk efek kilat kamera

    [Header("Journal & Photo Settings")]
    [Tooltip("ID foto pada database foto QuestJournalManager")]
    [SerializeField] private int photoID;
    [Tooltip("ID halaman jurnal yang dibuka saat foto diambil")]
    [SerializeField] private int pageIDToUnlock = 1;

    [Header("Quest Objective")]
    [Tooltip("ID Objective untuk diserahkan ke Pembisnis Foto")]
    [SerializeField] private string objectiveID = "serahkan_foto_pembisnis";

    [Header("Events")]
    [SerializeField] private UnityEvent onObjectiveEnd;

    private bool canTakePhoto = false;
    private bool isPhotoDone = false;

    private void Start()
    {
        // Pastikan UI Prompt dan Efek Flash mati di awal
        if (promptFotoUI != null) promptFotoUI.SetActive(false);
        if (flashEffect != null) flashEffect.SetActive(false);
        if (birdAnimator != null) birdAnimator.enabled = false;
        EnsureBirdAudioSource();
        if (birdShowcaseCamera != null)
        {
            birdShowcaseCamera.enabled = true;
            birdShowcaseCamera.Priority.Value = defaultPriority;
        }
    }

    private void Update()
    {
        // Poin 10: Player sudah dekat dan memencet tombol F
        if (InteractionInputLock.IsAnyModalBlockingWorldInteract || InteractionInputLock.IsSignboardOpen) return;
        if (canTakePhoto && !isPhotoDone && Input.GetKeyDown(photoKey))
        {
            AmbilFoto();
        }
    }

    private void LateUpdate()
    {
        if (!followBirdCamera || birdShowcaseCamera == null) return;

        Transform target = birdCameraTarget != null
            ? birdCameraTarget
            : birdAnimation != null ? birdAnimation.transform : null;
        if (target == null) return;

        birdShowcaseCamera.transform.position = target.position + birdCameraOffset;
        birdShowcaseCamera.transform.LookAt(target);
    }

    // --------------------------------------------------------
    // FUNGSI UNTUK DIPANGGIL OLEH SISTEM QTE (EVENT ON SUCCESS)
    // --------------------------------------------------------

    /// <summary>
    /// Panggil fungsi ini setiap kali Player berhasil melewati 1 tahapan QTE
    /// </summary>
    public void OnQTESuccess()
    {
        currentQTEProgress++;
        Debug.Log($"[Cenderawasih] Berhasil QTE! Progres: {currentQTEProgress}/3");
        PlayRandomBirdCall();

        if (currentQTEProgress >= 3)
        {
            // Jika sudah 3x sukses, izinkan ambil foto
            SiapAmbilFoto();
            return;
        }

        StartCoroutine(TriggerNextQTEAfterFade(currentQTEProgress));
    }

    private IEnumerator TriggerNextQTEAfterFade(int nextQTEIndex)
    {
        while (SequenceQTE.IsAnySequenceQTEActive)
            yield return null;

        if (qteTriggers == null || nextQTEIndex >= qteTriggers.Length || qteTriggers[nextQTEIndex] == null)
        {
            Debug.LogWarning($"[Cenderawasih] QTE berikutnya pada indeks {nextQTEIndex} tidak ditemukan.");
            yield break;
        }

        StealthQTEInteractable nextTrigger = qteTriggers[nextQTEIndex].GetComponent<StealthQTEInteractable>();
        if (nextTrigger == null)
        {
            Debug.LogWarning($"[Cenderawasih] QTE Trigger '{qteTriggers[nextQTEIndex].name}' tidak memiliki StealthQTEInteractable.");
            yield break;
        }

        nextTrigger.TriggerForPlayer(playerTarget);
    }

    // --------------------------------------------------------
    // FUNGSI UNTUK DIPANGGIL OLEH SISTEM QTE (EVENT ON FAIL)
    // --------------------------------------------------------

    /// <summary>
    /// Panggil fungsi ini jika Player GAGAL menekan QTE pada waktunya
    /// </summary>
    public void OnQTEFailed()
    {
        Debug.LogWarning("[Cenderawasih] GAGAL QTE! Mengulang dari awal titik mengendap.");

        currentQTEProgress = 0;
        canTakePhoto = false;
        isPhotoDone = false;
        if (promptFotoUI != null) promptFotoUI.SetActive(false);
        if (birdAnimation != null) birdAnimation.SetActive(true);
        TampilkanAnimasiBurungDenganKamera();

        // 1. Hukuman: Teleport player kembali ke titik awal (Reset Point)
        if (playerTarget != null && resetPoint != null)
        {
            playerTarget.position = resetPoint.position;
            Rigidbody2D rb = playerTarget.GetComponent<Rigidbody2D>();
            if (rb != null)
            {
                rb.linearVelocity = Vector2.zero;
            }
            Player p = playerTarget.GetComponent<Player>();
            if (p != null)
            {
                p.isMovementLocked = false;
            }
            Animator anim = playerTarget.GetComponentInChildren<Animator>();
            if (anim != null && anim.enabled && anim.HasState(0, Animator.StringToHash("Player_Idle")))
            {
                anim.Play("Player_Idle");
            }
        }

        // 2. Reset semua Trigger Area QTE agar aktif/muncul lagi
        if (qteTriggers == null || qteTriggers.Length == 0)
        {
            Debug.LogWarning("[Cenderawasih] Tidak ada QTE Trigger yang terdaftar untuk di-reset.");
            return;
        }

        int resetCount = 0;
        foreach (GameObject qte in qteTriggers)
        {
            if (qte == null)
            {
                Debug.LogWarning("[Cenderawasih] Ada referensi QTE Trigger yang kosong.");
                continue;
            }

            qte.SetActive(true);
            StealthQTEInteractable stealthTrigger = qte.GetComponent<StealthQTEInteractable>();
            if (stealthTrigger != null)
                stealthTrigger.ResetArea();

            QuestObjectiveTrigger objectiveTrigger = qte.GetComponent<QuestObjectiveTrigger>();
            if (objectiveTrigger != null)
                objectiveTrigger.ResetTrigger();

            resetCount++;
            Debug.Log($"[Cenderawasih] QTE Trigger '{qte.name}' diaktifkan kembali.");
        }

        Debug.Log($"[Cenderawasih] Reset QTE selesai. {resetCount}/{qteTriggers.Length} Trigger diaktifkan.");
    }

    private void TampilkanAnimasiBurungDenganKamera()
    {
        if (birdCameraRoutine != null)
            StopCoroutine(birdCameraRoutine);
        birdCameraRoutine = StartCoroutine(FollowBirdCamera());
    }

    private IEnumerator FollowBirdCamera()
    {
        if (birdShowcaseCamera != null)
            birdShowcaseCamera.Priority.Value = activePriority;
        followBirdCamera = birdShowcaseCamera != null;
        PlayBirdLoop();

        yield return new WaitForSeconds(Mathf.Max(0f, delayBeforeBirdAnimation));

        if (birdAnimator != null)
        {
            birdAnimator.enabled = true;
            if (!string.IsNullOrEmpty(birdAnimationTrigger))
                birdAnimator.SetTrigger(birdAnimationTrigger);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, delayAfterBirdAnimation));

        followBirdCamera = false;
        if (birdShowcaseCamera != null)
            birdShowcaseCamera.Priority.Value = defaultPriority;
        StopBirdLoop();
        ResetBirdToIdle();
        birdCameraRoutine = null;
    }

    private void ResetBirdToIdle()
    {
        if (birdAnimator == null || string.IsNullOrEmpty(birdIdleState)) return;

        int idleStateHash = Animator.StringToHash(birdIdleState);
        if (birdAnimator.HasState(0, idleStateHash))
            birdAnimator.Play(idleStateHash, 0, 0f);
        else
            Debug.LogWarning($"[Cenderawasih] Animator tidak memiliki state '{birdIdleState}'.");
    }

    // --------------------------------------------------------
    // LOGIKA INTERNAL POIN 10 (FOTO)
    // --------------------------------------------------------

    private void SiapAmbilFoto()
    {
        canTakePhoto = true;
        PlayRandomBirdCall();

        if (promptFotoUI != null)
            promptFotoUI.SetActive(true);

        Debug.Log("[Cenderawasih] Player berhasil mendekat! Tekan F untuk mengambil foto.");
    }

    private void AmbilFoto()
    {
        isPhotoDone = true;
        canTakePhoto = false;

        // Matikan tulisan "Tekan F"
        if (promptFotoUI != null) promptFotoUI.SetActive(false);

        if (birdAnimation != null)
        {
            Transform indikator = birdAnimation.transform.Find("IndikatorFoto");
            if (indikator != null) indikator.gameObject.SetActive(false);
        }

        if (flashEffect != null)
        {
            float delay = QuestJournalManager.Instance != null
                ? QuestJournalManager.Instance.PhotoCaptureFeedbackDelay
                : 0.4f;
            StartCoroutine(FlashAfterPhotoPose(delay));
        }

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.CaptureSpecificPhotoWithFade(
                photoID,
                photoCaptureSfx,
                playerPhotoPoseSprite,
                () => onObjectiveEnd?.Invoke());
            QuestJournalManager.Instance.UnlockNewPage(pageIDToUnlock);
            Debug.Log($"[Cenderawasih] Foto ID {photoID} diambil & halaman jurnal ID {pageIDToUnlock} dibuka.");
        }
        else
        {
            Debug.LogWarning("[Cenderawasih] QuestJournalManager.Instance tidak ditemukan di scene!");
            onObjectiveEnd?.Invoke();
        }

        if (QuestController.Instance != null && !string.IsNullOrEmpty(objectiveID))
        {
            QuestController.Instance.ProgressObjective(objectiveID, 1);
            Debug.Log($"[Cenderawasih] Objective '{objectiveID}' berhasil.");
        }

    }

    private void MatikanFlash()
    {
        if (flashEffect != null) flashEffect.SetActive(false);
    }

    private IEnumerator FlashAfterPhotoPose(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        if (flashEffect == null) yield break;

        flashEffect.SetActive(true);
        Invoke(nameof(MatikanFlash), 1f);
    }

    private void EnsureBirdAudioSource()
    {
        if (birdAudioSource == null)
            birdAudioSource = GetComponent<AudioSource>();
        if (birdAudioSource == null)
        {
            birdAudioSource = gameObject.AddComponent<AudioSource>();
            birdAudioSource.playOnAwake = false;
            birdAudioSource.spatialBlend = 0f;
        }
    }

    private void PlayRandomBirdCall()
    {
        EnsureBirdAudioSource();
        if (birdAudioSource == null || birdCallClips == null || birdCallClips.Length == 0)
            return;

        AudioClip clip = birdCallClips[Random.Range(0, birdCallClips.Length)];
        if (clip != null)
            birdAudioSource.PlayOneShot(clip, callVolume);
    }

    private void PlayBirdLoop()
    {
        EnsureBirdAudioSource();
        if (birdAudioSource == null || birdLoopClip == null)
            return;

        birdAudioSource.Stop();
        birdAudioSource.loop = true;
        birdAudioSource.clip = birdLoopClip;
        birdAudioSource.volume = callVolume;
        birdAudioSource.Play();
    }

    private void StopBirdLoop()
    {
        if (birdAudioSource == null)
            return;

        birdAudioSource.loop = false;
        birdAudioSource.Stop();
    }
}