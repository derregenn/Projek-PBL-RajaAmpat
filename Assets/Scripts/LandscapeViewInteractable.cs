using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using Unity.Cinemachine; // Unity 6 Cinemachine

public class LandscapeViewInteractable : MonoBehaviour
{
    [Header("Camera Setup")]
    public CinemachineCamera camViewTambang; // Kamera tebing tambang
    public CinemachineCamera playerCamera;    // Kamera Player MC utama
    public int activePriority = 30;
    public float durasiLihat = 4.0f;         // Berapa detik kamera diam di tebing

    [Header("UI & Input")]
    public GameObject uiPrompt;              // Prompt tombol [F]

    [Header("Events")]
    public UnityEvent OnViewStarted;         // Dipanggil saat [F] ditekan
    public UnityEvent OnViewEnded;           // Dipanggil SETELAH kamera balik ke MC

    private bool isViewing = false;
    private bool isPlayerInArea = false;
    private bool isShowingPrompt = false;
    private bool hasCompletedFirstView = false;
    private Player cachedPlayer;

    private void SetPromptVisible(bool visible)
    {
        if (visible)
        {
            if (uiPrompt != null && !uiPrompt.activeSelf) uiPrompt.SetActive(true);
            isShowingPrompt = uiPrompt != null;
        }
        else
        {
            if (isShowingPrompt && uiPrompt != null && uiPrompt.activeSelf) uiPrompt.SetActive(false);
            isShowingPrompt = false;
        }
    }

    private void Update()
    {
        if (isPlayerInArea && !isViewing)
        {
            if (InteractionInputLock.IsAnyModalBlockingWorldInteract || InteractionInputLock.IsSignboardOpen)
            {
                SetPromptVisible(false);
                return;
            }
            SetPromptVisible(true);
            if (!InteractionInputLock.WasInteractKeyConsumedThisFrame && (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.F)))
            {
                InteractionInputLock.ConsumeInteractKeyThisFrame();
                StartCoroutine(RoutineViewing());
            }
        }
        else if (isShowingPrompt)
        {
            SetPromptVisible(false);
        }
    }

    private void SetPlayerLocked(bool locked)
    {
        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<Player>();
        if (cachedPlayer == null) return;

        cachedPlayer.isMovementLocked = locked;
        if (locked)
        {
            Rigidbody2D rb = cachedPlayer.GetComponent<Rigidbody2D>();
            if (rb != null && rb.bodyType != RigidbodyType2D.Kinematic)
            {
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            }
        }
    }

    private IEnumerator RoutineViewing()
    {
        isViewing = true;
        SetPromptVisible(false);
        SetPlayerLocked(true);

        // 1. Pan / Zoom ke Tebing Tambang
        if (camViewTambang != null) camViewTambang.Priority.Value = activePriority;
        OnViewStarted?.Invoke();

        SeamlessLoopCrossfade[] loops = FindObjectsByType<SeamlessLoopCrossfade>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < loops.Length; i++)
        {
            if (loops[i] != null && !loops[i].playOnStart && loops[i].audioClip != null)
            {
                loops[i].StartLoop();
            }
        }

        // 2. Tunggu player melihat pemandangan
        yield return new WaitForSeconds(durasiLihat);

        // 3. PAKSA KAMERA BALIK KE MC (Set Priority Player Camera ke 10)
        if (camViewTambang != null) camViewTambang.Priority.Value = 0;
        if (playerCamera != null) playerCamera.Priority.Value = 10;

        // 4. Tunggu transisi pergerakan kamera smooth kembali menyorot MC
        yield return new WaitForSeconds(1.5f);

        SetPlayerLocked(false);

        // 5. Jalankan event penutup hanya pada view pertama (setelah selesai tetap bisa dilihat ulang)
        bool shouldTriggerQuestEnd = !hasCompletedFirstView
            && !(QuestJournalManager.HasCompletedQuestIDPersistent("06_Gag")
                 || QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag));
        if (QuestController.Instance != null && QuestController.Instance.IsQuestActive("06_Gag"))
        {
            shouldTriggerQuestEnd = true;
        }

        if (shouldTriggerQuestEnd)
        {
            hasCompletedFirstView = true;
            if (QuestController.Instance != null)
            {
                QuestController.Instance.ProgressObjective("Lihat “pemandangan”", 1);
                QuestController.Instance.MarkQuestCompleted("06_Gag");
            }
            OnViewEnded?.Invoke();
        }

        isViewing = false;
        if (isPlayerInArea && !InteractionInputLock.IsAnyModalBlockingWorldInteract && !InteractionInputLock.IsSignboardOpen)
        {
            SetPromptVisible(true);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInArea = true;
            if (!isViewing && !InteractionInputLock.IsAnyModalBlockingWorldInteract && !InteractionInputLock.IsSignboardOpen)
            {
                SetPromptVisible(true);
            }
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInArea = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player"))
        {
            isPlayerInArea = false;
            SetPromptVisible(false);
        }
    }

    private void OnDisable()
    {
        isPlayerInArea = false;
        SetPromptVisible(false);
        if (isViewing)
        {
            isViewing = false;
            SetPlayerLocked(false);
        }
    }
}