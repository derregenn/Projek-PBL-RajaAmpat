using UnityEngine;

public interface IInteractable
{
    void Interact();
    string GetPromptText(); // Pesan bantuan (misal: "Baca Papan", "Ambil Sampah")
}

public static class InteractionInputLock
{
    private static int lastInteractKeyConsumedFrame = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        lastInteractKeyConsumedFrame = -1;
    }

    public static bool IsDialogueActive => Dialogue.IsAnyDialogueActive || Dialogue2.IsAnyDialogueActive;
    public static bool IsSignboardOpen => SignboardInteractable.IsAnySignboardOpen;
    public static bool IsInfographicOpen => InfographicUI.IsAnyInfographicOpen;
    public static bool IsTriviaActive => TriviaQuizUI.IsAnyQuizActive;
    public static bool IsWorldMapOpen => NPCMapTrigger.IsAnyMapOpen;
    public static bool IsCutscenePlaying => CutsceneTransitionManager.IsCutsceneActive || IslandSceneTransition.IsAnyEpilogPlaying;
    public static bool IsHoldQTEActive => QTE2.IsAnyQTE2Active || SasiInteractable.IsAnySasiQTEActive;
    public static bool IsSceneTransitioning => ArborekFaderManager.IsAnyTransitioning;

    public static bool IsAnyModalBlockingWorldInteract =>
        IsDialogueActive || IsTriviaActive || IsInfographicOpen || IsWorldMapOpen || IsCutscenePlaying || IsHoldQTEActive || IsSceneTransitioning;

    public static bool IsAnyOverlayBlockingDialogue =>
        IsSignboardOpen || IsInfographicOpen || IsTriviaActive || IsWorldMapOpen || IsCutscenePlaying || IsHoldQTEActive || IsSceneTransitioning;

    public static void ConsumeInteractKeyThisFrame()
    {
        lastInteractKeyConsumedFrame = Time.frameCount;
    }

    public static bool WasInteractKeyConsumedThisFrame =>
        lastInteractKeyConsumedFrame == Time.frameCount;
}
