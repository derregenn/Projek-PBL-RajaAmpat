using UnityEngine;
using UnityEngine.Events;
using System.Collections;

public class SignboardInteractable : MonoBehaviour, IInteractable
{
    [Header("UI Reference")]
    [SerializeField] private GameObject infoPanel;

    [Header("Movement Lock")]
    [Tooltip("Assign the player's movement component to disable while this signboard is open.")]
    [SerializeField] private Behaviour playerMovement;
    [Tooltip("Optional Rigidbody fallback if no movement component is assigned.")]
    [SerializeField] private Rigidbody2D playerRigidbody;
    [SerializeField] private CharacterController playerCharacterController;
    private bool movementWasEnabled;
    private bool movementIsLocked;
    private RigidbodyConstraints2D previousRigidbodyConstraints;
    private bool previousRigidbodyWasSimulated;
    private bool characterControllerWasEnabled;
    private Player cachedPlayer;
    private PlayerSwim cachedPlayerSwim;

    [Header("Animation")]
    [SerializeField] private float animationDuration = 0.3f;
    [SerializeField] private float pushDistance = 80f;

    [Header("Quest Options")]
    [Tooltip("Jika dicentang, event onClose hanya akan dipanggil 1 kali (memicu NPC Warlok 2)")]
    [SerializeField] private bool triggerOnce = true;
    [SerializeField] private string objectiveID = "papan_informasi";
    [SerializeField] private string requiredCompletedQuestID = "";
    [Tooltip("Opsional: ID halaman Travel Journal yang otomatis terbuka saat papan edukasi selesai dibaca (-1 = nonaktif)")]
    [SerializeField] private int unlockJournalPageID = -1;
    private bool hasTriggered = false;

    [Header("Events")]
    [SerializeField] private UnityEvent onOpen;
    [SerializeField] private UnityEvent onClose;

    [Header("Popup SFX")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip popupSfx;

    [Header("Voice Over (VO) Settings")]
    [Tooltip("Slot Voice Over (VO) per poster/scene. Durasi auto-close mengikuti panjang klip VO.")]
    [SerializeField] private AudioClip voiceOverClip;
    [SerializeField] private AudioSource voiceOverAudioSource;
    [SerializeField] private bool autoCloseAfterVoiceOver = true;
    [Tooltip("Jika aktif dan ada Voice Over, pemain wajib mendengarkan VO hingga selesai sebelum papan tertutup (tidak dapat ditutup manual).")]
    [SerializeField] private bool requireVoiceOverToFinish = false;
    [SerializeField, Min(0f)] private float extraDelayAfterVoiceOver = 0.25f;

    private bool isOpen = false;
    private int openedFrame = -1;
    public bool IsQuestSignboard =>
        requireVoiceOverToFinish
        || !string.IsNullOrEmpty(requiredCompletedQuestID)
        || (onClose != null && onClose.GetPersistentEventCount() > 0)
        || ((objectiveID == "papan_friwen" || objectiveID == "interact_friwen") && QuestController.Instance != null && QuestController.Instance.IsQuestActive("02_Friwen"));
    public bool IsPendingQuestTrigger => IsQuestSignboard && (!triggerOnce || !hasTriggered);
    private bool IsWaitingForVoiceOver =>
        requireVoiceOverToFinish
        && IsQuestSignboard
        && voiceOverClip != null
        && (voAutoCloseCoroutine != null || (voiceOverAudioSource != null && voiceOverAudioSource.isPlaying));
    private static SignboardInteractable activeOpenSignboard;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeOpenSignboard = null;
    }

    public static SignboardInteractable ActiveOpenSignboard =>
        (activeOpenSignboard != null
         && activeOpenSignboard.isOpen
         && activeOpenSignboard.gameObject.activeInHierarchy
         && activeOpenSignboard.infoPanel != null
         && activeOpenSignboard.infoPanel.activeInHierarchy)
        ? activeOpenSignboard
        : null;
    public static bool IsAnySignboardOpen => ActiveOpenSignboard != null;
    public bool IsOpen => isOpen;
    private RectTransform panelRect;
    private Vector2 panelOpenPosition;
    private bool hasInitializedPanel = false;
    private Coroutine animationCoroutine;
    private Coroutine voAutoCloseCoroutine;
    private GameObject autoBackdropObj;
    private CanvasGroup autoBackdropGroup;

    private bool PassesQuestGate()
    {
        if (QuestProgressionGate.Passes(string.Empty, string.Empty, requiredCompletedQuestID))
        {
            return true;
        }

        if (requiredCompletedQuestID == "01_Friwen")
        {
            if (QuestController.Instance != null &&
                (QuestController.Instance.IsQuestActive("04_Friwen")
                 || QuestController.Instance.IsQuestActive("02_Friwen")
                 || QuestController.Instance.IsQuestCompleted("04_Friwen")
                 || QuestController.Instance.IsQuestCompleted("02_Friwen")))
            {
                return true;
            }

            if (MasterQuestManager.Instance != null && MasterQuestManager.Instance.CurrentStage >= 2)
            {
                return true;
            }
        }

        return false;
    }

    private void EnsurePanelInitialized()
    {
        if (hasInitializedPanel || infoPanel == null) return;
        hasInitializedPanel = true;

        panelRect = infoPanel.GetComponent<RectTransform>();
        if (panelRect != null)
        {
            EnsurePosterReadableSizeAndBackdrop();
            panelOpenPosition = panelRect.anchoredPosition;
            panelRect.anchoredPosition = panelOpenPosition - Vector2.up * pushDistance;
        }

        infoPanel.SetActive(false);
        if (autoBackdropObj != null) autoBackdropObj.SetActive(false);
    }

    private void EnsurePosterReadableSizeAndBackdrop()
    {
        if (panelRect == null) return;

        Canvas parentCanvas = infoPanel.GetComponentInParent<Canvas>(true);
        RectTransform canvasRect = parentCanvas != null ? parentCanvas.GetComponent<RectTransform>() : null;
        float canvasH = (canvasRect != null && canvasRect.rect.height > 100f) ? canvasRect.rect.height : 1080f;
        float canvasW = (canvasRect != null && canvasRect.rect.width > 100f) ? canvasRect.rect.width : 1920f;

        UnityEngine.UI.Image panelImg = infoPanel.GetComponent<UnityEngine.UI.Image>();
        if (panelImg != null && panelImg.sprite != null)
        {
            panelImg.preserveAspect = true;
            float renderedW = panelRect.rect.width * Mathf.Abs(panelRect.localScale.x);
            float renderedH = panelRect.rect.height * Mathf.Abs(panelRect.localScale.y);
            float maxAllowedH = canvasH * 0.80f;
            float maxAllowedW = canvasW * 0.72f;

            if (renderedH > maxAllowedH || renderedW > maxAllowedW)
            {
                float ratio = Mathf.Min(maxAllowedH / Mathf.Max(1f, renderedH), maxAllowedW / Mathf.Max(1f, renderedW));
                panelRect.localScale *= ratio;
            }
        }

        // Buat backdrop gelap otomatis tepat di belakang infoPanel jika belum ada overlay gelap penuh
        if (autoBackdropObj == null && infoPanel.transform.parent != null)
        {
            bool parentAlreadyFullBackdrop = false;
            UnityEngine.UI.Image parentImg = infoPanel.transform.parent.GetComponent<UnityEngine.UI.Image>();
            if (parentImg != null && parentImg.enabled && parentImg.color.a > 0.35f && parentImg.sprite == null)
            {
                parentAlreadyFullBackdrop = true;
            }

            if (!parentAlreadyFullBackdrop)
            {
                autoBackdropObj = new GameObject("SignboardDarkBackdrop_" + infoPanel.name, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image), typeof(CanvasGroup));
                autoBackdropObj.transform.SetParent(infoPanel.transform.parent, false);
                int idx = infoPanel.transform.GetSiblingIndex();
                autoBackdropObj.transform.SetSiblingIndex(idx);

                RectTransform bgRt = autoBackdropObj.GetComponent<RectTransform>();
                bgRt.anchorMin = Vector2.zero;
                bgRt.anchorMax = Vector2.one;
                bgRt.offsetMin = new Vector2(-200f, -200f);
                bgRt.offsetMax = new Vector2(200f, 200f);
                bgRt.localScale = Vector3.one;

                UnityEngine.UI.Image bgImg = autoBackdropObj.GetComponent<UnityEngine.UI.Image>();
                bgImg.color = new Color(0f, 0f, 0f, 0.72f);
                bgImg.raycastTarget = true;

                autoBackdropGroup = autoBackdropObj.GetComponent<CanvasGroup>();
                autoBackdropGroup.alpha = 0f;
                autoBackdropObj.SetActive(false);
            }
        }
    }

    private void Awake()
    {
        EnsurePanelInitialized();
    }

    public void Interact()
    {
        EnsurePanelInitialized();
        if (isOpen && IsWaitingForVoiceOver)
        {
            InteractionInputLock.ConsumeInteractKeyThisFrame();
            return;
        }
        if (!isOpen)
        {
            if (InteractionInputLock.IsAnyModalBlockingWorldInteract || InteractionInputLock.WasInteractKeyConsumedThisFrame) return;
            if (!PassesQuestGate()) return;

            if (infoPanel == null)
            {
                Debug.LogWarning($"[SignboardInteractable] '{name}' belum memiliki referensi infoPanel.", this);
                InteractionInputLock.ConsumeInteractKeyThisFrame();
                onOpen?.Invoke();
                CloseSignboard();
                return;
            }
        }
        isOpen = !isOpen;
        InteractionInputLock.ConsumeInteractKeyThisFrame();
        AnimatePanel(isOpen);

        if (isOpen)
        {
            openedFrame = Time.frameCount;
            activeOpenSignboard = this;
            LockPlayerMovement();
            if (audioSource != null && popupSfx != null)
            {
                audioSource.PlayOneShot(popupSfx);
            }

            StartVoiceOverAndAutoClose();
            onOpen?.Invoke();
        }
        else
        {
            if (activeOpenSignboard == this) activeOpenSignboard = null;
            UnlockPlayerMovement();
            StopVoiceOverAndAutoClose();
            CloseSignboard();
        }
    }

    private void LockPlayerMovement()
    {
        if (movementIsLocked) return;
        movementIsLocked = true;

        if (playerMovement != null)
        {
            movementWasEnabled = playerMovement.enabled;
            playerMovement.enabled = false;
        }

        GameObject foundPlayerObj = GameObject.FindGameObjectWithTag("Player");
        if (foundPlayerObj == null) foundPlayerObj = GameObject.Find("Player");

        if (foundPlayerObj != null)
        {
            cachedPlayer = foundPlayerObj.GetComponent<Player>() ?? foundPlayerObj.GetComponentInChildren<Player>();
            cachedPlayerSwim = foundPlayerObj.GetComponent<PlayerSwim>() ?? foundPlayerObj.GetComponentInChildren<PlayerSwim>();

            if (cachedPlayer != null)
            {
                cachedPlayer.isMovementLocked = true;
            }
            if (cachedPlayerSwim != null)
            {
                cachedPlayerSwim.isMovementLocked = true;
            }

            Animator anim = foundPlayerObj.GetComponent<Animator>() ?? foundPlayerObj.GetComponentInChildren<Animator>();
            if (anim != null && anim.enabled)
            {
                if (cachedPlayer != null && cachedPlayer.isSwimming)
                    anim.Play("Player_swim");
                else
                    anim.Play("Player_Idle");
            }
        }

        if (playerRigidbody == null)
        {
            if (playerMovement != null)
            {
                playerRigidbody = playerMovement.GetComponentInParent<Rigidbody2D>();
            }

            if (playerRigidbody == null)
            {
                GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
                if (playerObject != null)
                {
                    playerRigidbody = playerObject.GetComponentInChildren<Rigidbody2D>();
                    if (playerCharacterController == null)
                        playerCharacterController = playerObject.GetComponentInChildren<CharacterController>();
                }
            }
        }

        if (playerRigidbody != null)
        {
            previousRigidbodyConstraints = playerRigidbody.constraints;
            previousRigidbodyWasSimulated = playerRigidbody.simulated;
            playerRigidbody.linearVelocity = Vector2.zero;
            playerRigidbody.angularVelocity = 0f;
            playerRigidbody.constraints = RigidbodyConstraints2D.FreezePositionX
                                        | RigidbodyConstraints2D.FreezePositionY
                                        | RigidbodyConstraints2D.FreezeRotation;
            playerRigidbody.simulated = true;
        }

        if (playerCharacterController == null && playerMovement == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
                playerCharacterController = playerObject.GetComponentInChildren<CharacterController>();
        }

        if (playerCharacterController != null)
        {
            characterControllerWasEnabled = playerCharacterController.enabled;
            playerCharacterController.enabled = false;
        }
    }

    private void UnlockPlayerMovement()
    {
        if (!movementIsLocked) return;

        if (playerMovement != null)
        {
            playerMovement.enabled = movementWasEnabled;
        }

        if (cachedPlayer != null)
        {
            cachedPlayer.isMovementLocked = false;
        }
        if (cachedPlayerSwim != null)
        {
            cachedPlayerSwim.isMovementLocked = false;
        }

        if (playerRigidbody != null)
        {
            playerRigidbody.constraints = previousRigidbodyConstraints;
            playerRigidbody.simulated = previousRigidbodyWasSimulated;
        }

        if (playerCharacterController != null)
        {
            playerCharacterController.enabled = characterControllerWasEnabled;
        }

        movementIsLocked = false;
    }

    private void StartVoiceOverAndAutoClose()
    {
        StopVoiceOverAndAutoClose();
        if (voiceOverClip == null) return;

        if (voiceOverAudioSource == null)
        {
            voiceOverAudioSource = audioSource != null ? audioSource : GetComponent<AudioSource>();
            if (voiceOverAudioSource == null)
            {
                voiceOverAudioSource = gameObject.AddComponent<AudioSource>();
                voiceOverAudioSource.playOnAwake = false;
                voiceOverAudioSource.spatialBlend = 0f;
            }
        }

        if (voiceOverClip.loadState == AudioDataLoadState.Unloaded)
        {
            voiceOverClip.LoadAudioData();
        }

        voiceOverAudioSource.Stop();
        voiceOverAudioSource.clip = voiceOverClip;
        voiceOverAudioSource.Play();

        if (autoCloseAfterVoiceOver || (requireVoiceOverToFinish && IsQuestSignboard))
        {
            float delay = voiceOverClip.length + Mathf.Max(0f, extraDelayAfterVoiceOver);
            voAutoCloseCoroutine = StartCoroutine(AutoCloseAfterVoiceOverRoutine(delay));
        }
    }

    private void Update()
    {
        if (!isOpen || IsWaitingForVoiceOver || IsQuestSignboard || Time.frameCount <= openedFrame) return;
        if (InteractionInputLock.IsAnyModalBlockingWorldInteract) return;

        if (Input.GetMouseButtonDown(0) && !IsPointerOverHudControl())
        {
            Interact();
        }
    }

    private static bool IsPointerOverHudControl()
    {
        if (UnityEngine.EventSystems.EventSystem.current == null) return false;
        var eventData = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
        {
            position = Input.mousePosition
        };
        var results = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        UnityEngine.EventSystems.EventSystem.current.RaycastAll(eventData, results);
        for (int i = 0; i < results.Count; i++)
        {
            GameObject hitGo = results[i].gameObject;
            if (hitGo == null) continue;
            UnityEngine.UI.Button hitBtn = hitGo.GetComponentInParent<UnityEngine.UI.Button>();
            if (hitBtn == null || !hitBtn.interactable) continue;
            string n = hitBtn.gameObject.name.ToLower();
            if (n.Contains("pause") || n.Contains("journal") || n.Contains("audio") || n.Contains("sound") || n.Contains("mute") || n.Contains("resume") || n.Contains("menu"))
            {
                return true;
            }
            Canvas parentCanvas = hitBtn.GetComponentInParent<Canvas>();
            if (parentCanvas != null && (parentCanvas.name.Contains("Canvas_HUD") || parentCanvas.name.Contains("Canvas_Pause")))
            {
                return true;
            }
        }
        return false;
    }

    private void StopVoiceOverAndAutoClose()
    {
        if (voAutoCloseCoroutine != null)
        {
            StopCoroutine(voAutoCloseCoroutine);
            voAutoCloseCoroutine = null;
        }
        if (voiceOverAudioSource != null && voiceOverAudioSource.isPlaying)
        {
            voiceOverAudioSource.Stop();
        }
    }

    private IEnumerator AutoCloseAfterVoiceOverRoutine(float delay)
    {
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, delay));
        while (voiceOverAudioSource != null && voiceOverAudioSource.isPlaying)
        {
            yield return null;
        }

        voAutoCloseCoroutine = null;
        if (isOpen)
        {
            isOpen = false;
            if (activeOpenSignboard == this) activeOpenSignboard = null;
            UnlockPlayerMovement();
            AnimatePanel(false);
            CloseSignboard();
        }
    }

    private void CloseSignboard()
    {
        if (unlockJournalPageID > 0 && QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.UnlockNewPage(unlockJournalPageID);
        }

        if (!hasTriggered || !triggerOnce)
        {
            if (QuestController.Instance != null)
            {
                if (QuestController.Instance.IsQuestActive("02_Friwen"))
                {
                    QuestController.Instance.ProgressObjective("papan_friwen", 1);
                }
                else if (!string.IsNullOrEmpty(objectiveID))
                {
                    QuestController.Instance.ProgressObjective(objectiveID, 1);
                }
            }

            onClose?.Invoke();
            if (triggerOnce) hasTriggered = true;
        }
    }

    public string GetPromptText()
    {
        if (isOpen && IsWaitingForVoiceOver) return "";
        if (!isOpen && (InteractionInputLock.IsAnyModalBlockingWorldInteract || !PassesQuestGate())) return "";
        return isOpen ? "Tutup Info" : "Baca Informasi";
    }

    private void AnimatePanel(bool opening)
    {
        if (infoPanel == null) return;

        if (animationCoroutine != null) StopCoroutine(animationCoroutine);

        if (opening)
        {
            if (autoBackdropObj != null)
            {
                autoBackdropObj.SetActive(true);
                int panelIdx = infoPanel.transform.GetSiblingIndex();
                if (autoBackdropObj.transform.GetSiblingIndex() > panelIdx)
                {
                    autoBackdropObj.transform.SetSiblingIndex(panelIdx);
                }
            }
            infoPanel.SetActive(true);
        }

        if (panelRect == null)
        {
            infoPanel.SetActive(opening);
            if (autoBackdropObj != null) autoBackdropObj.SetActive(opening);
            return;
        }

        animationCoroutine = StartCoroutine(AnimatePanelRoutine(opening));
    }

    private IEnumerator AnimatePanelRoutine(bool opening)
    {
        Vector2 startPosition = panelRect.anchoredPosition;
        Vector2 targetPosition = opening
            ? panelOpenPosition
            : panelOpenPosition - Vector2.up * pushDistance;
        float startBgAlpha = autoBackdropGroup != null ? autoBackdropGroup.alpha : (opening ? 0f : 1f);
        float targetBgAlpha = opening ? 1f : 0f;
        float elapsed = 0f;
        float duration = Mathf.Max(0.01f, animationDuration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float easedProgress = progress * progress * (3f - 2f * progress);
            panelRect.anchoredPosition = Vector2.LerpUnclamped(startPosition, targetPosition, easedProgress);
            if (autoBackdropGroup != null)
            {
                autoBackdropGroup.alpha = Mathf.Lerp(startBgAlpha, targetBgAlpha, easedProgress);
            }
            yield return null;
        }

        panelRect.anchoredPosition = targetPosition;
        if (autoBackdropGroup != null) autoBackdropGroup.alpha = targetBgAlpha;
        if (!opening)
        {
            infoPanel.SetActive(false);
            if (autoBackdropObj != null) autoBackdropObj.SetActive(false);
        }
        animationCoroutine = null;
    }

    private void OnDisable()
    {
        UnlockPlayerMovement();
        isOpen = false;
        if (activeOpenSignboard == this) activeOpenSignboard = null;
        if (autoBackdropObj != null) autoBackdropObj.SetActive(false);
        StopVoiceOverAndAutoClose();
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player") && isOpen)
        {
            if (IsWaitingForVoiceOver) return;
            isOpen = false;
            if (activeOpenSignboard == this) activeOpenSignboard = null;
            UnlockPlayerMovement();
            StopVoiceOverAndAutoClose();
            AnimatePanel(false);
            CloseSignboard();
        }
    }
}