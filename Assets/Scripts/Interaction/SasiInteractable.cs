using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

public class SasiInteractable : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("Drag PromptPanel (Tombol E di atas kepala MC) ke sini")]
    public GameObject uiPrompt;

    [Tooltip("Drag QTE Panel (Lingkaran QTE Biru / QTE1 / QTE2) ke sini")]
    public GameObject qtePanel;

    [Header("Animation Setup")]
    [Tooltip("Drag GameObject Player atau Animator MC ke sini (Boleh kosong, script akan auto-find tag Player)")]
    public Animator playerAnimator;
    [Tooltip("Nama parameter Bool di Animator Player untuk jongkok")]
    public string crouchBoolName = "isCrouching";

    [Header("Events")]
    public UnityEvent OnSasiCompleted; // Dipanggil saat QTE sukses

    [Header("Quest Progression Gate (Opsional)")]
    [SerializeField] private string requiredActiveObjectiveID = "";
    [SerializeField] private string requiredCompletedQuestID = "";

    private bool isPlayerInArea = false;
    private bool isQTEActive = false;
    private bool isCompleted = false;
    private bool isShowingPrompt = false;
    private Collider2D ownCollider;
    private Collider2D cachedPlayerCollider;
    private Transform childIndicator;
    private Vector3 childIndicatorBaseLocalPos;
    private static SasiInteractable activeSasiInstance;
    private static readonly System.Collections.Generic.HashSet<SasiInteractable> activePromptInstances = new System.Collections.Generic.HashSet<SasiInteractable>();
    private static readonly System.Collections.Generic.HashSet<SasiInteractable> activeInRangeQuestInstances = new System.Collections.Generic.HashSet<SasiInteractable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeSasiInstance = null;
        activePromptInstances.Clear();
        activeInRangeQuestInstances.Clear();
    }

    public static bool IsAnySasiQTEActive =>
        activeSasiInstance != null
        && activeSasiInstance.isQTEActive
        && activeSasiInstance.gameObject.activeInHierarchy;

    public static bool IsAnySasiPromptActive => activePromptInstances.Count > 0;

    public static bool IsAnyActiveQuestSasiInRange
    {
        get
        {
            foreach (SasiInteractable s in activeInRangeQuestInstances)
            {
                if (s != null && s.gameObject.activeInHierarchy && !s.isCompleted && !s.isQTEActive
                    && s.isPlayerInArea
                    && QuestProgressionGate.Passes(s.requiredActiveObjectiveID, string.Empty, s.requiredCompletedQuestID))
                {
                    return true;
                }
            }
            return false;
        }
    }

    public bool IsCompleted => isCompleted;

    private void EnsurePromptReference()
    {
        if (uiPrompt != null) return;
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.isLoaded) return;
        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            if (roots[r] == null) continue;
            Transform[] all = roots[r].GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == "PromptPanel")
                {
                    uiPrompt = all[i].gameObject;
                    return;
                }
            }
        }
    }

    private void SetPromptVisible(bool visible)
    {
        if (visible)
        {
            EnsurePromptReference();
            if (uiPrompt != null)
            {
                if (!uiPrompt.activeSelf) uiPrompt.SetActive(true);
                activePromptInstances.Add(this);
                isShowingPrompt = true;
            }
            else
            {
                activePromptInstances.Remove(this);
                isShowingPrompt = false;
            }
        }
        else
        {
            activePromptInstances.Remove(this);
            if (isShowingPrompt && uiPrompt != null && uiPrompt.activeSelf && activePromptInstances.Count == 0)
            {
                uiPrompt.SetActive(false);
            }
            isShowingPrompt = false;
        }
    }

    private void EnsureQTEPanelReference()
    {
        if (qtePanel != null) return;
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.isLoaded) return;
        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int r = 0; r < roots.Length; r++)
        {
            if (roots[r] == null) continue;
            QTE2[] qte2s = roots[r].GetComponentsInChildren<QTE2>(true);
            if (qte2s != null && qte2s.Length > 0 && qte2s[0] != null)
            {
                qtePanel = qte2s[0].gameObject;
                return;
            }
        }
    }

    private void CacheChildIndicator()
    {
        if (childIndicator != null) return;
        childIndicator = transform.Find("WaterIndicator");
        if (childIndicator == null) childIndicator = transform.Find("InteractIndicator");
        if (childIndicator != null)
        {
            childIndicatorBaseLocalPos = childIndicator.localPosition;
        }
    }

    private void SetChildIndicatorVisible(bool visible)
    {
        CacheChildIndicator();
        if (childIndicator == null) return;
        string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool isGagScene = activeSceneName.IndexOf("Gag", System.StringComparison.OrdinalIgnoreCase) >= 0;
        if (isGagScene || childIndicator.name == "WaterIndicator")
        {
            if (childIndicator.gameObject.activeSelf)
            {
                childIndicator.gameObject.SetActive(false);
            }
            return;
        }
        if (childIndicator.gameObject.activeSelf != visible)
        {
            childIndicator.gameObject.SetActive(visible);
        }
        if (visible)
        {
            float bobOffset = Mathf.Sin(Time.time * 3f) * 0.15f;
            childIndicator.localPosition = new Vector3(
                childIndicatorBaseLocalPos.x,
                childIndicatorBaseLocalPos.y + bobOffset,
                childIndicatorBaseLocalPos.z);
        }
        else
        {
            childIndicator.localPosition = childIndicatorBaseLocalPos;
        }
    }

    private void Start()
    {
        ownCollider = GetComponent<Collider2D>();
        EnsureQTEPanelReference();
        // Pastikan QTE mati di awal
        if (qtePanel != null) qtePanel.SetActive(false);
        EnsurePromptReference();
        ResolvePlayerAnimator();
        SetChildIndicatorVisible(false);
    }

    private void RefreshPlayerOverlap()
    {
        if (ownCollider == null) ownCollider = GetComponent<Collider2D>();
        if (ownCollider == null || !ownCollider.enabled)
        {
            isPlayerInArea = false;
            return;
        }

        if (cachedPlayerCollider == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null) cachedPlayerCollider = playerObj.GetComponent<Collider2D>();
        }

        if (cachedPlayerCollider != null && cachedPlayerCollider.enabled)
        {
            Bounds a = ownCollider.bounds;
            Bounds b = cachedPlayerCollider.bounds;
            isPlayerInArea = a.min.x <= b.max.x && a.max.x >= b.min.x
                && a.min.y <= b.max.y && a.max.y >= b.min.y;
        }
    }

    private void ResolvePlayerAnimator()
    {
        if (playerAnimator != null) return;
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerAnimator = playerObj.GetComponentInChildren<Animator>();
        }
    }

    private void Update()
    {
        if (!isQTEActive && !isCompleted)
        {
            RefreshPlayerOverlap();
        }

        bool showIndicator = !isCompleted
            && !isQTEActive
            && QuestProgressionGate.Passes(requiredActiveObjectiveID, string.Empty, requiredCompletedQuestID);
        SetChildIndicatorVisible(showIndicator);

        bool isActiveQuestSasiInRange = isPlayerInArea
            && !isCompleted
            && !isQTEActive
            && !InteractionInputLock.IsAnyModalBlockingWorldInteract
            && !InteractionInputLock.IsSignboardOpen
            && QuestProgressionGate.Passes(requiredActiveObjectiveID, string.Empty, requiredCompletedQuestID);

        if (isActiveQuestSasiInRange)
        {
            activeInRangeQuestInstances.Add(this);
            SetPromptVisible(true);
            if (!InteractionInputLock.WasInteractKeyConsumedThisFrame && Input.GetKeyDown(KeyCode.E))
            {
                InteractionInputLock.ConsumeInteractKeyThisFrame();
                MulaiQTE();
            }
        }
        else
        {
            activeInRangeQuestInstances.Remove(this);
            if (isShowingPrompt)
            {
                SetPromptVisible(false);
            }
        }
    }

    private void MulaiQTE()
    {
        isQTEActive = true;
        activeSasiInstance = this;

        // 1. Sembunyikan prompt tombol E di atas kepala
        SetPromptVisible(false);
        SetChildIndicatorVisible(false);

        // 2. Pemicu Animasi Jongkok MC
        SetPlayerCrouch(true);

        // 3. Tampilkan UI QTE (mendukung QTE2 maupun QTE1) & sambungkan callback secara dinamis
        EnsureQTEPanelReference();
        if (qtePanel != null)
        {
            QTE2 qte2 = qtePanel.GetComponent<QTE2>();
            QTE1 qte1 = qte2 == null ? qtePanel.GetComponent<QTE1>() : null;

            if (qte2 != null)
            {
                qte2.onSuccess.RemoveListener(FinishQTE);
                qte2.onSuccess.AddListener(FinishQTE);
                qte2.onFail.RemoveListener(CancelQTE);
                qte2.onFail.AddListener(CancelQTE);
            }
            else if (qte1 != null)
            {
                qte1.onSuccess.RemoveListener(FinishQTE);
                qte1.onSuccess.AddListener(FinishQTE);
                qte1.onFail.RemoveListener(CancelQTE);
                qte1.onFail.AddListener(CancelQTE);
            }

            qtePanel.SetActive(true);

            if (qte2 != null)
            {
                qte2.BeginQTE();
            }
            else if (qte1 != null)
            {
                qte1.InitQTE();
            }
        }
        else
        {
            Debug.LogWarning($"[SasiInteractable] qtePanel belum di-assign di Inspector pada '{gameObject.name}'!", this);
        }
    }

    public void CancelQTE()
    {
        if (qtePanel != null)
        {
            QTE2 qte2 = qtePanel.GetComponent<QTE2>();
            if (qte2 != null)
            {
                qte2.onSuccess.RemoveListener(FinishQTE);
                qte2.onFail.RemoveListener(CancelQTE);
            }
            QTE1 qte1 = qtePanel.GetComponent<QTE1>();
            if (qte1 != null)
            {
                qte1.onSuccess.RemoveListener(FinishQTE);
                qte1.onFail.RemoveListener(CancelQTE);
            }
            qtePanel.SetActive(false);
        }

        isQTEActive = false;
        if (activeSasiInstance == this) activeSasiInstance = null;
        SetPlayerCrouch(false);

        if (isPlayerInArea)
        {
            SetPromptVisible(true);
        }
    }

    // Panggil fungsi ini dari Event / Manager QTE saat QTE Selesai / Berhasil
    public void FinishQTE()
    {
        if (isCompleted) return;
        isCompleted = true;
        isQTEActive = false;
        if (activeSasiInstance == this) activeSasiInstance = null;
        isPlayerInArea = false;

        QTE2 qte2 = qtePanel != null ? qtePanel.GetComponent<QTE2>() : null;
        if (qte2 != null)
        {
            qte2.onSuccess.RemoveListener(FinishQTE);
            qte2.onFail.RemoveListener(CancelQTE);
        }
        QTE1 qte1 = qtePanel != null ? qtePanel.GetComponent<QTE1>() : null;
        if (qte1 != null)
        {
            qte1.onSuccess.RemoveListener(FinishQTE);
            qte1.onFail.RemoveListener(CancelQTE);
        }

        // 1. Kembalikan Animasi MC ke berdiri
        SetPlayerCrouch(false);

        // 2. Sembunyikan QTE Biru & Prompt
        if (qtePanel != null) qtePanel.SetActive(false);
        SetPromptVisible(false);

        // 3. Matikan Collider2D saja (JANGAN matikan gameObject parent karena Batu Sasi & Sasi Laut1_Quest Item_Midground_0 adalah child dari TitikSasi!)
        Collider2D col = GetComponent<Collider2D>();
        if (col != null) col.enabled = false;

        // 4. Aktifkan seluruh child objek visual Sasi (Batu Sasi & Sasi Laut1_Quest Item_Midground_0)
        CacheChildIndicator();
        foreach (Transform child in transform)
        {
            if (child != null && child != childIndicator)
            {
                child.gameObject.SetActive(true);
            }
        }
        SetChildIndicatorVisible(false);

        // 5. Jalankan event sukses & objective trigger
        QuestObjectiveTrigger trig = GetComponent<QuestObjectiveTrigger>();
        if (trig != null)
        {
            trig.OnObjectiveTriggered?.Invoke();
            if (qte2 == null && QuestController.Instance != null && !string.IsNullOrEmpty(trig.objectiveID))
            {
                QuestController.Instance.ProgressObjective(trig.objectiveID, trig.amountToAdd);
            }
            trig.OnObjectiveCompleted?.Invoke();
        }

        OnSasiCompleted?.Invoke();

        // Pastikan ulang child tetap aktif jika ada event Inspector yang tidak sengaja mematikan parent
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        foreach (Transform child in transform)
        {
            if (child != null) child.gameObject.SetActive(true);
        }

        // 6. Cek apakah semua titik Sasi di scene sudah selesai
        SasiInteractable[] allSasi = FindObjectsByType<SasiInteractable>(FindObjectsSortMode.None);
        bool allSasiDone = true;
        if (allSasi != null && allSasi.Length > 0)
        {
            foreach (var s in allSasi)
            {
                if (s != null && !s.IsCompleted)
                {
                    allSasiDone = false;
                    break;
                }
            }
        }

        if (allSasiDone)
        {
            // Cari QuestGiver pada TitikSasi ini atau TitikSasi lainnya untuk memberikan Quest06_Arborek
            QuestGiver giver = GetComponent<QuestGiver>();
            if (giver == null && allSasi != null)
            {
                foreach (var s in allSasi)
                {
                    if (s != null)
                    {
                        giver = s.GetComponent<QuestGiver>();
                        if (giver != null) break;
                    }
                }
            }
            if (giver != null)
            {
                giver.GiveQuest();
            }

            ArborekFaderManager fader = FindFirstObjectByType<ArborekFaderManager>();
            if (fader != null)
            {
                fader.CompleteSasiImmediateAndTransition();
            }
        }
    }

    private void SetPlayerCrouch(bool isCrouching)
    {
        GameObject playerObj = playerAnimator != null ? playerAnimator.gameObject : GameObject.FindGameObjectWithTag("Player");
        Player playerScript = playerObj != null ? playerObj.GetComponentInParent<Player>() : null;
        if (playerScript == null) playerScript = FindFirstObjectByType<Player>();

        string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool isGagScene = activeSceneName.IndexOf("Gag", System.StringComparison.OrdinalIgnoreCase) >= 0;

        if (playerScript != null)
        {
            playerScript.enabled = true;
            playerScript.isMovementLocked = isCrouching;
            playerScript.SetCrouching(isCrouching, isGagScene);
            if (isCrouching)
            {
                Rigidbody2D rb = playerScript.GetComponent<Rigidbody2D>();
                if (rb != null && rb.bodyType != RigidbodyType2D.Kinematic)
                {
                    rb.linearVelocity = Vector2.zero;
                }
            }
        }

        if (playerAnimator == null && playerObj != null)
        {
            playerAnimator = playerObj.GetComponentInChildren<Animator>();
        }

        if (playerAnimator != null)
        {
            if (isGagScene)
            {
                if (HasAnimatorBoolParameter(playerAnimator, "isCrouchingGag"))
                {
                    playerAnimator.SetBool("isCrouchingGag", isCrouching);
                }

                if (crouchBoolName != "isCrouchingGag" && HasAnimatorBoolParameter(playerAnimator, crouchBoolName))
                {
                    playerAnimator.SetBool(crouchBoolName, false);
                }

                if (isCrouching)
                {
                    int gagHash = Animator.StringToHash("Player_Crouch_Gag");
                    if (playerAnimator.HasState(0, gagHash))
                    {
                        playerAnimator.Play("Player_Crouch_Gag");
                    }
                }
                else
                {
                    playerAnimator.Play("Player_Idle");
                }
                return;
            }

            if (HasAnimatorBoolParameter(playerAnimator, crouchBoolName))
            {
                playerAnimator.SetBool(crouchBoolName, isCrouching);
            }
            playerAnimator.Play(isCrouching ? "Player_Crouch" : "Player_Idle");
        }
    }

    private static bool HasAnimatorBoolParameter(Animator anim, string paramName)
    {
        if (anim == null || string.IsNullOrEmpty(paramName)) return false;

        AnimatorControllerParameter[] parameters = anim.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].type == AnimatorControllerParameterType.Bool &&
                parameters[i].name == paramName)
            {
                return true;
            }
        }

        return false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !isQTEActive && !isCompleted)
        {
            isPlayerInArea = true;
            if (InteractionInputLock.IsAnyModalBlockingWorldInteract
                || InteractionInputLock.IsSignboardOpen
                || !QuestProgressionGate.Passes(requiredActiveObjectiveID, string.Empty, requiredCompletedQuestID))
            {
                SetPromptVisible(false);
                return;
            }
            SetPromptVisible(true);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !isQTEActive && !isCompleted)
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
        SetChildIndicatorVisible(false);
    }
}