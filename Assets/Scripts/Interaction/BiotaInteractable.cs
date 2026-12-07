using System.Collections;
using UnityEngine;
using Unity.Cinemachine; // Namespace Cinemachine untuk Unity 6
using UnityEngine.Events;

public class BiotaInteractable : MonoBehaviour, IInteractable
{
    [Header("Behavior")]
    [SerializeField] private string biotaName = "Penyu Laut";
    [SerializeField] private SequenceQTE qteToTrigger;
    [SerializeField] private string objectiveID = "inspect_turtle";
    [SerializeField] private bool autoTriggerOnApproach;

    [Header("Animation & Camera")]
    [SerializeField] private Animator startAnimator;
    [SerializeField] private Animator animator;
    [SerializeField] private string animationTrigger = "SelesaiInteraksi";

    [Header("Cinemachine Settings")]
    [SerializeField] private CinemachineCamera dialogueCamera; // Komponen Cinemachine Camera di Unity 6
    [SerializeField] private int activePriority = 20;   // Priority saat Zoom In
    [SerializeField] private int defaultPriority = 0;   // Priority normal (Standby)
    [SerializeField] private float delayBeforeAnim = 1f;
    [SerializeField] private float delayAfterAnim = 2f;

    // 2. TAMBAHKAN EVENT INI DI SINI
    [Header("Events")]
    [SerializeField] private UnityEvent onSequenceComplete;

    public UnityEvent onInteractComplete; // Akan muncul di Inspector

    private bool isDone = false;
    private bool isQTEStarted;

    private void Awake()
    {
        if (qteToTrigger != null)
        {
            qteToTrigger.onFail.RemoveListener(OnQTEFailed);
            qteToTrigger.onFail.AddListener(OnQTEFailed);
            qteToTrigger.onSuccess.AddListener(OnQTESuccess);
        }
    }

    private void OnDestroy()
    {
        if (qteToTrigger != null)
        {
            qteToTrigger.onFail.RemoveListener(OnQTEFailed);
            qteToTrigger.onSuccess.RemoveListener(OnQTESuccess);
        }
    }

    private void Start()
    {
        // Animator ini memainkan animasi awal secara mandiri, tanpa menunggu QTE.
        if (startAnimator != null)
        {
            startAnimator.enabled = true;
        }

        // Animator ini hanya digunakan untuk animasi setelah QTE berhasil.
        if (animator != null)
        {
            animator.enabled = false;
        }

        // Pastikan priority awal berada di posisi standby
        if (dialogueCamera != null)
        {
            dialogueCamera.Priority.Value = defaultPriority;
        }
    }

    public void Interact()
    {
        if (isDone || isQTEStarted) return;

        if (qteToTrigger != null)
        {
            isQTEStarted = true;
            qteToTrigger.StartQTE();
            return;
        }

        OnQTESuccess();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!autoTriggerOnApproach || isDone || isQTEStarted || !IsPlayer(other)
            || InteractionInputLock.IsAnyModalBlockingWorldInteract
            || SequenceQTE.IsAnySequenceQTEActive)
        {
            return;
        }

        Interact();
    }

    private static bool IsPlayer(Collider2D other)
    {
        return other != null
            && (other.CompareTag("Player")
                || (other.transform.root != null && other.transform.root.CompareTag("Player")));
    }

    private void OnQTEFailed()
    {
        isQTEStarted = false;
    }

    private void OnQTESuccess()
    {
        if (isDone) return;

        isDone = true;
        StartCoroutine(CinematicSequence());
    }

    private IEnumerator CinematicSequence()
    {
        // 1. Zoom In: Naikkan Priority agar Cinemachine beralih ke kamera ini
        if (dialogueCamera != null)
        {
            dialogueCamera.Priority.Value = activePriority;
        }

        // 2. Jeda sebelum animasi berjalan
        yield return new WaitForSeconds(delayBeforeAnim);

        // 3. Mainkan Animasi Penyu
        if (animator != null && !string.IsNullOrEmpty(animationTrigger))
        {
            animator.enabled = true;
            animator.SetTrigger(animationTrigger);
        }

        // 4. Jeda menikmati animasi
        yield return new WaitForSeconds(delayAfterAnim);

        // 5. Zoom Out: Kembalikan Priority ke semula
        if (dialogueCamera != null)
        {
            dialogueCamera.Priority.Value = defaultPriority;
        }

        // 6. Update Quest
        if (QuestController.Instance != null && !string.IsNullOrEmpty(objectiveID))
        {
            QuestController.Instance.ProgressObjective(objectiveID, 1);
        }

        Debug.Log($"Interaksi dengan {biotaName} selesai!");

        // 7. Panggil event jika ada listener
        onSequenceComplete?.Invoke();
    }

    public void SelesaiInteraksi()
    {
        // Lakukan animasi atau efek selesai
        Debug.Log("Interaksi Selesai!");

        // Berikan sinyal bahwa interaksi ini sudah selesai
        onInteractComplete?.Invoke();
    }

    public string GetPromptText()
    {
        if (isDone || isQTEStarted || autoTriggerOnApproach) return string.Empty;
        return $"Bantu {biotaName}";
    }
}