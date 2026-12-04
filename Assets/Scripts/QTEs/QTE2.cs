using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Events;

public class QTE2 : MonoBehaviour
{
    [Header("UI Elements")]
    public Image holdFillImage;
    public TMP_Text keyText;
    public TMP_Text countText;

    [Header("QTE Settings")]
    public KeyCode targetKey = KeyCode.E;
    public float holdDuration = 1.5f;
    public int requiredHolds = 3;

    [Header("Failure Settings")]
    [Tooltip("Batas waktu total (detik) untuk menyelesaikan seluruh QTE. Set 0 jika tidak ingin pakai batas waktu.")]
    public float timeLimit = 7f;
    [Tooltip("Jika DICENTANG, melepas tombol E sebelum melingkar penuh akan LANGSUNG memicu OnFail. Jika UNCHECK, bar akan berkurang perlahan.")]
    public bool failOnRelease = false;

    [Header("Quest Objective")]
    [SerializeField] private string objectiveID = "perahu_friwen";

    [Header("Audio SFX")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip successSfx;
    [SerializeField] private AudioClip failSfx;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;

    [Header("Events")]
    public UnityEvent onSuccess;
    public UnityEvent onFail;

    private float currentHoldTimer = 0f;
    private int currentHoldCount = 0;
    private float timeRemaining = 0f;
    private bool isActive = false;
    private bool isCompleted = false;
    private static QTE2 activeQTEInstance;
    private static int lastActiveFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        activeQTEInstance = null;
        lastActiveFrame = -1;
    }

    public static bool IsAnyQTE2Active =>
        (activeQTEInstance != null && activeQTEInstance.isActive && activeQTEInstance.gameObject.activeInHierarchy)
        || (lastActiveFrame >= 0 && Time.frameCount <= lastActiveFrame + 1);

    // Otomatis running saat GameObject di-SetActive(true)
    private void OnEnable()
    {
        InitQTE();
    }

    private void OnDisable()
    {
        if (isActive)
        {
            lastActiveFrame = Time.frameCount;
            isActive = false;
        }
        if (activeQTEInstance == this) activeQTEInstance = null;
    }

    private void Update()
    {
        if (!isActive || isCompleted) return;
        lastActiveFrame = Time.frameCount;

        // 1. Cek Batas Waktu Total QTE
        if (timeLimit > 0f)
        {
            timeRemaining -= Time.deltaTime;
            if (timeRemaining <= 0f)
            {
                FailQTE("Batas waktu QTE habis!");
                return;
            }
        }

        // 2. Logika Menahan Tombol
        if (Input.GetKey(targetKey))
        {
            currentHoldTimer += Time.deltaTime;

            if (holdFillImage != null)
            {
                holdFillImage.fillAmount = Mathf.Clamp01(currentHoldTimer / holdDuration);
            }

            if (currentHoldTimer >= holdDuration)
            {
                CompleteOneHold();
            }
        }
        else
        {
            // Jika tombol dilepas dan opsi failOnRelease diaktifkan
            if (failOnRelease && currentHoldTimer > 0f)
            {
                FailQTE("Tombol dilepas sebelum lingkaran penuh!");
                return;
            }

            // Jika failOnRelease mati, bar progress berkurang pelan-pelan
            if (currentHoldTimer > 0f)
            {
                currentHoldTimer -= Time.deltaTime * 2f;
                currentHoldTimer = Mathf.Max(currentHoldTimer, 0f);

                if (holdFillImage != null)
                {
                    holdFillImage.fillAmount = Mathf.Clamp01(currentHoldTimer / holdDuration);
                }
            }
        }
    }

    public void BeginQTE() => InitQTE();

    public void ResetQTE()
    {
        AutoBindIfNeeded();

        currentHoldCount = 0;
        currentHoldTimer = 0f;
        timeRemaining = timeLimit;
        isCompleted = false;

        if (keyText != null) keyText.text = targetKey.ToString();
        if (holdFillImage != null) holdFillImage.fillAmount = 0f;

        UpdateCountText();
    }

    public void InitQTE()
    {
        ResetQTE();
        isActive = true;
        activeQTEInstance = this;
        lastActiveFrame = Time.frameCount;
        MapController.CloseActiveMinimapImmediate();
    }

    private void AutoBindIfNeeded()
    {
        if (holdFillImage == null)
        {
            Transform ringTr = transform.Find("Inner_Ring/Outer_Ring");
            if (ringTr == null) ringTr = transform.Find("Outer_Ring");
            if (ringTr != null) holdFillImage = ringTr.GetComponent<Image>();
        }

        if (keyText == null)
        {
            Transform keyTr = transform.Find("Inner_Ring/Key");
            if (keyTr == null) keyTr = transform.Find("Outer_Ring/Inner_Ring/Key");
            if (keyTr == null) keyTr = transform.Find("Key");
            if (keyTr != null) keyText = keyTr.GetComponent<TMP_Text>();
        }
    }

    private void CompleteOneHold()
    {
        currentHoldCount++;
        currentHoldTimer = 0f;

        if (holdFillImage != null) holdFillImage.fillAmount = 0f;

        UpdateCountText();
        Debug.Log($"Hold {currentHoldCount}/{requiredHolds} Selesai!");

        if (currentHoldCount >= requiredHolds)
        {
            FinishQTE();
        }
    }

    private void UpdateCountText()
    {
        if (countText != null)
        {
            countText.text = $"{currentHoldCount}/{requiredHolds}";
        }
    }

    private void FinishQTE()
    {
        isActive = false;
        lastActiveFrame = Time.frameCount;
        if (activeQTEInstance == this) activeQTEInstance = null;
        isCompleted = true;

        PlayQteSfx(successSfx);

        if (QuestController.Instance != null && !string.IsNullOrEmpty(objectiveID))
        {
            QuestController.Instance.ProgressObjective(objectiveID, 1);
        }

        onSuccess?.Invoke();
        gameObject.SetActive(false);
    }

    public void FailQTE(string reason = "")
    {
        if (!isActive || isCompleted) return;

        isActive = false;
        lastActiveFrame = Time.frameCount;
        if (activeQTEInstance == this) activeQTEInstance = null;
        isCompleted = false;

        Debug.Log($"[QTE2] GAGAL! Alasan: {reason}");

        PlayQteSfx(failSfx);
        onFail?.Invoke();
        gameObject.SetActive(false);
    }

    private void PlayQteSfx(AudioClip clip)
    {
        if (clip == null) return;
        GameObject tempGo = new GameObject("QTE2_OneShotSFX");
        AudioSource src = tempGo.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = sfxVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(tempGo, clip.length + 0.1f);
    }
}