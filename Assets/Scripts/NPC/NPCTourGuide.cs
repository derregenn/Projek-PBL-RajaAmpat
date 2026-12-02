using UnityEngine;
using UnityEngine.Events;
using System.Collections;

public class NPCTourGuide : MonoBehaviour
{
    [Header("Tour Guide Settings")]
    [SerializeField] private string tourGuideName = "Tour Guide";
    [SerializeField] private string objectiveID = "finish_trivia_quiz";

    [Header("Questions Setup")]
    [SerializeField] private TriviaQuestion[] quizQuestions;

    [Header("References")]
    [SerializeField] private Dialogue dialogueSystem;       // Script Dialogue Awal Warlok 2
    [SerializeField] private Dialogue postTriviaDialogue;   // Script Dialogue Post-Trivia (Canvas_PostTrivia)
    [SerializeField] private QuestGiver questGiver;         // Script QuestGiver (Quest Foto)
    [SerializeField] private TriviaQuizUI triviaQuizUI;     // Opsional: drag TriviaQuizUI langsung dari scene di Inspector

    [Header("Events")]
    public UnityEvent onQuizSuccessEvent;
    public UnityEvent onDialogueEndEvent;

    private bool isQuizFinished = false;

    private void Awake()
    {
        if (dialogueSystem == null) dialogueSystem = GetComponent<Dialogue>();
        if (questGiver == null) questGiver = GetComponent<QuestGiver>();

        if (postTriviaDialogue != null && postTriviaDialogue != dialogueSystem)
        {
            postTriviaDialogue.enabled = false;
            postTriviaDialogue.HideAllDialogueBoxesImmediate();
        }
    }

    /// <summary>
    /// Dipanggil oleh On Dialogue End milik Dialogue Awal Warlok 2
    /// </summary>
    public void StartQuizAfterDialogue()
    {
        if (isQuizFinished || (dialogueSystem != null && dialogueSystem.IsPostQuestLoop)) return;

        // Jika quest memiliki sub-objective pertama "temui/bicara dengan NPC" sebelum trivia, selesaikan sub-objective pertama
        if (QuestController.Instance != null)
        {
            if (objectiveID == "tour_guide_quest" && QuestController.Instance.IsQuestActive("02_Waisai"))
            {
                QuestController.Instance.ProgressObjective("tour_guide", 1);
            }
            else if (objectiveID == "trivia_arborek" && QuestController.Instance.IsQuestActive("04_Arborek"))
            {
                QuestController.Instance.ProgressObjective("tetua_adat", 1);
            }
        }

        StartCoroutine(RoutineStartQuiz());
    }

    private IEnumerator RoutineStartQuiz()
    {
        // Jeda 1 frame agar pencetan tombol [E] dari dialog tidak mengganggu kuis
        yield return null;

        TriviaQuizUI activeQuizUI = triviaQuizUI != null ? triviaQuizUI : TriviaQuizUI.FindOrActivateInstance();
        if (activeQuizUI != null && quizQuestions != null && quizQuestions.Length > 0)
        {
            activeQuizUI.StartQuiz(quizQuestions, OnQuizSuccess);
        }
        else
        {
            OnQuizSuccess();
        }
    }

    public void Interact()
    {
        if (isQuizFinished) return;

        if (dialogueSystem != null)
        {
            dialogueSystem.StartDialogue();
        }
    }

    private void OnQuizSuccess()
    {
        isQuizFinished = true;
        Debug.Log($"[{tourGuideName}] Kuis Trivia Berhasil!");

        if (QuestController.Instance != null && !string.IsNullOrEmpty(objectiveID))
        {
            QuestController.Instance.ProgressObjective(objectiveID, 1);
        }

        onQuizSuccessEvent?.Invoke();
        onDialogueEndEvent?.Invoke();

        if (postTriviaDialogue != null)
        {
            if (dialogueSystem != null && dialogueSystem != postTriviaDialogue)
            {
                dialogueSystem.HideInteractPrompt();
                dialogueSystem.enabled = false;
            }

            postTriviaDialogue.gameObject.SetActive(true);
            postTriviaDialogue.enabled = true;
            postTriviaDialogue.OnDialogueEndEvent.RemoveListener(HandlePostTriviaFinishedForLoop);
            postTriviaDialogue.OnDialogueEndEvent.AddListener(HandlePostTriviaFinishedForLoop);
            postTriviaDialogue.StartDialogueForced();
        }
        else
        {
            if (dialogueSystem != null && dialogueSystem.HasPostQuestLoopLines)
            {
                dialogueSystem.SwitchToLoopDialogue();
            }
            if (questGiver != null)
            {
                questGiver.GiveQuest();
            }
        }
    }

    private void HandlePostTriviaFinishedForLoop()
    {
        if (postTriviaDialogue != null)
        {
            postTriviaDialogue.OnDialogueEndEvent.RemoveListener(HandlePostTriviaFinishedForLoop);
            postTriviaDialogue.SwitchToLoopDialogue();
        }
    }

    /// <summary>
    /// Dipanggil saat dialog Post-Trivia selesai
    /// </summary>
    public void OnPostTriviaDialogueEnd()
    {
        if (questGiver != null)
        {
            questGiver.GiveQuest();
            Debug.Log($"[{tourGuideName}] Quest Foto Pasir Timbul Diberikan!");
        }
    }
}