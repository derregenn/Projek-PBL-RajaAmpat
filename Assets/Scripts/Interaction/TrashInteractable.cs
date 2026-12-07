using UnityEngine;
using TMPro;
using UnityEngine.Events;

public class TrashInteractable : MonoBehaviour, IInteractable
{
    [Header("Quest Integration")]
    [SerializeField] private string objectiveID = "collect_trash";
    [SerializeField] private int amountToAdd = 1;
    [SerializeField] private string requiredActiveObjectiveID = "";
    [SerializeField] private string requiredCompletedQuestID = "";
    [Tooltip("Centang hanya jika objek lama ini benar-benar sampah global (item quest seperti Sagu, Kerang, Umpan, Pohon, Bulu Seribu harus FALSE).")]
    [SerializeField] private bool countsAsGlobalTrash = false;

    [Header("Audio & FX (Opsional)")]
    [SerializeField] private AudioClip collectSound;
    [SerializeField, Range(0f, 2f)] private float collectVolume = 1.25f;

    [Header("QTE Hold E")]
    [Tooltip("Hubungkan komponen QTE2 di Inspector. Sampah diambil setelah QTE berhasil.")]
    [SerializeField] private QTE2 holdQTE;
    [SerializeField] private bool crouchWhileHolding;

    [Header("UI Collectibles (Dari Kamu)")]
    [Tooltip("Tarik teks 'Progress' dari papan cokelat ke kolom ini")]
    public TextMeshProUGUI collectibleUIText;

    [Tooltip("Isi ID Jurnal jika sampah ini ngebuka cerita baru. Biarkan -1 jika tidak.")]
    public int unlockJournalID = -1;

    [Tooltip("Opsional: tampilkan prompt objective berikutnya di QuestHUDPanel setelah item non-sampah diambil (mis. Item_Sagu).")]
    [SerializeField] private string nextStandaloneObjectivePrompt = "";

    // Total sampah global yang sudah diambil pemain
    public static int totalCollected = 0;

    // Sesuaikan dengan total sampah mentok yang ada di game kalian
    private int maxTrash = 20;
    private bool collectionInProgress;
    private bool collected;
    private bool isCollectionCrouching;
    private Player collectionPlayer;
    public UnityEvent onInteractComplete; // Akan muncul di Inspector

    private void Awake()
    {
        totalCollected = PlayerPrefs.GetInt("TotalTrashCollected", 0);
    }

    private void Start()
    {
        if (QuestJournalManager.IsCurrentSceneIslandCompletedPersistent())
        {
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!crouchWhileHolding || !collectionInProgress || holdQTE == null || collectionPlayer == null) return;

        SetCollectionCrouch(Input.GetKey(holdQTE.targetKey));
    }

    public void Interact()
    {
        if (collected || collectionInProgress) return;
        if (!QuestProgressionGate.Passes(requiredActiveObjectiveID, string.Empty, requiredCompletedQuestID)) return;

        if (holdQTE != null)
        {
            if (crouchWhileHolding)
            {
                collectionPlayer = FindFirstObjectByType<Player>();
                if (collectionPlayer == null)
                {
                    Debug.LogWarning("[TrashInteractable] Player tidak ditemukan untuk animasi jongkok.", this);
                }
            }

            collectionInProgress = true;
            holdQTE.onSuccess.RemoveListener(CompleteCollection);
            holdQTE.onSuccess.AddListener(CompleteCollection);

            holdQTE.onFail.RemoveListener(CancelCollection);
            holdQTE.onFail.AddListener(CancelCollection);

            if (!holdQTE.gameObject.activeInHierarchy)
            {
                holdQTE.gameObject.SetActive(true);
            }

            holdQTE.BeginQTE();
            return;
        }

        CompleteCollection();
    }

    private void CancelCollection()
    {
        if (holdQTE != null)
        {
            holdQTE.onSuccess.RemoveListener(CompleteCollection);
            holdQTE.onFail.RemoveListener(CancelCollection);
        }
        collectionInProgress = false;
        RestoreCollectionPose();
        Debug.Log("[TrashInteractable] QTE Gagal/Dibatalkan. Interaksi siap dicoba kembali.");
    }

    private void SetCollectionCrouch(bool crouching)
    {
        if (isCollectionCrouching == crouching) return;

        collectionPlayer.SetCrouching(crouching, false);
        if (crouching)
        {
            collectionPlayer.FaceTowards(transform.position);
        }
        isCollectionCrouching = crouching;
    }

    private void RestoreCollectionPose()
    {
        if (isCollectionCrouching && collectionPlayer != null)
        {
            collectionPlayer.SetCrouching(false, false);
        }

        isCollectionCrouching = false;
        collectionPlayer = null;
    }

    private void PlayCollectSound()
    {
        if (collectSound == null) return;

        GameObject audioObject = new GameObject("Trash Collect SFX");
        audioObject.transform.position = transform.position;
        AudioSource audioSource = audioObject.AddComponent<AudioSource>();
        audioSource.clip = collectSound;
        audioSource.spatialBlend = 0f;
        audioSource.volume = collectVolume;
        audioSource.Play();
        Destroy(audioObject, collectSound.length + 0.1f);
    }

    // Dipanggil otomatis saat QTE2 berhasil.
    private void CompleteCollection()
    {
        if (collected) return;
        collected = true;

        if (holdQTE != null)
        {
            holdQTE.onSuccess.RemoveListener(CompleteCollection);
            holdQTE.onFail.RemoveListener(CancelCollection);
        }

        collectionInProgress = false;
        RestoreCollectionPose();

        // 1. Jalankan Logika Quest di QuestController jika ada
        if (QuestController.Instance != null && !string.IsNullOrEmpty(objectiveID))
        {
            QuestController.Instance.ProgressObjective(objectiveID, amountToAdd);
        }

        // 2. Integrasi MasterQuestManager (Bulu Seribu / Hama Misool)
        if (objectiveID == "collect_buluseribu")
        {
            if (MasterQuestManager.Instance != null)
            {
                MasterQuestManager.Instance.AddBuluSeribu();
            }
        }

        // 3. Putar Suara
        if (collectSound != null)
        {
            PlayCollectSound();
        }

        // 4. Perbarui progress sampah lokal hanya jika objek ini dihitung sebagai sampah global
        if (countsAsGlobalTrash)
        {
            totalCollected += amountToAdd;
            PlayerPrefs.SetInt("TotalTrashCollected", totalCollected);
            PlayerPrefs.Save();

            if (QuestJournalManager.Instance != null)
            {
                QuestJournalManager.Instance.UpdateAwardsUI();
            }

            if (collectibleUIText != null)
            {
                float persentase = ((float)totalCollected / maxTrash) * 100f;
                collectibleUIText.text = "Progress: " + persentase.ToString("F0") + "%";
            }
        }

        // 5. Buka halaman jurnal baru jika sampah ini punya cerita (Integrasi UI Kanan)
        if (unlockJournalID != -1 && QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.TakeSpecificPhoto(unlockJournalID);
        }

        // 6. Panggil Event Inspector jika ada
        onInteractComplete?.Invoke();

        // Panggil QuestObjectiveTrigger jika ada pada GameObject ini agar objective ter-update sebelum hancur
        QuestObjectiveTrigger objectiveTrigger = GetComponent<QuestObjectiveTrigger>();
        if (objectiveTrigger != null)
        {
            objectiveTrigger.ForceTrigger();
        }

        if (!string.IsNullOrWhiteSpace(nextStandaloneObjectivePrompt))
        {
            QuestUI qui = FindFirstObjectByType<QuestUI>(FindObjectsInactive.Include);
            if (qui != null)
            {
                qui.ShowStandalonePrompt(nextStandaloneObjectivePrompt);
            }
        }

        // 7. Hapus sampah/hama dari layar
        Destroy(gameObject);
    }

    public void SelesaiInteraksi()
    {
        Debug.Log("[TrashInteractable] Interaksi Selesai!");
        onInteractComplete?.Invoke();
    }

    [Header("Prompt Settings")]
    [Tooltip("Teks prompt saat didekati pemain. Biarkan kosong jika ingin default 'Ambil Sampah'")]
    [SerializeField] private string customPrompt = "";

    public string GetPromptText()
    {
        if (collectionInProgress || !QuestProgressionGate.Passes(requiredActiveObjectiveID, string.Empty, requiredCompletedQuestID)) return "";
        return string.IsNullOrEmpty(customPrompt) ? "Ambil Sampah" : customPrompt;
    }
}
