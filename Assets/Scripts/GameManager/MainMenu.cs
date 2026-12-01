using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    [Header("Cutscene Assets")]
    public Sprite[] arrivalPortraits; // Gambar portrait pesawat

    [TextArea(2, 5)]
    public string[] arrivalDialogues; // Teks cerita/dialogue untuk masing-masing gambar

    [Header("UI Buttons")]
    public Button continueButton;

    void Start()
    {
        Time.timeScale = 1f;
        RefreshContinueButtonState();
    }

    public void RefreshContinueButtonState()
    {
        FreeRoamManager.ApplyButtonUnlockVisual(continueButton, PlayerPrefs.HasKey("SavedScene"));
    }

    public void StartNewGame()
    {
        PlayerPrefs.DeleteAll();
        QuestJournalManager.InvalidatePersistentQuestCache();

        if (QuestJournalManager.Instance != null)
        {
            QuestJournalManager.Instance.ResetAllProgress(false);
        }

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.ResetAllProgress();
        }

        if (StoryManager.Instance != null)
        {
            StoryManager.Instance.ResetProgress();
        }

        if (MasterQuestManager.Instance != null)
        {
            MasterQuestManager.Instance.ResetAllProgress();
        }

        if (QuestController.Instance != null)
        {
            QuestController.Instance.ActiveQuests.Clear();
        }

        // Reset sistem sampah global
        if (GlobalTrashManager.Instance != null)
        {
            GlobalTrashManager.Instance.ResetAll();
        }

        PlayerPrefs.SetString("SavedScene", "02_CutsceneAirstrip");
        PlayerPrefs.Save();

        if (CutsceneTransitionManager.Instance != null && arrivalPortraits != null && arrivalPortraits.Length > 0)
        {
            CutsceneTransitionManager.Instance.StartPortraitCutscene(arrivalPortraits, arrivalDialogues, "02_CutsceneAirstrip");
        }
        else
        {
            Debug.Log("[MainMenu] Memuat 02_CutsceneAirstrip langsung.");
            SceneManager.LoadScene("02_CutsceneAirstrip");
        }
    }

    public void ContinueGame()
    {
        string sceneToLoad = PlayerPrefs.GetString("SavedScene", "02_Waisai");
        bool shouldRestorePos = true;

        if (FreeRoamManager.IsFreeRoamUnlocked() &&
            (string.IsNullOrEmpty(sceneToLoad) ||
             sceneToLoad == "11_Waisai Ending" ||
             sceneToLoad == "12_CutsceneAirstripEnding" ||
             sceneToLoad == "02_CutsceneAirstrip"))
        {
            sceneToLoad = "02_Waisai";
            shouldRestorePos = false;
            PlayerPrefs.SetString("SavedScene", "02_Waisai");
            PlayerPrefs.DeleteKey("PlayerX");
            PlayerPrefs.DeleteKey("PlayerY");
            PlayerPrefs.DeleteKey("PlayerZ");
        }

        if (StoryManager.Instance != null)
        {
            StoryManager.Instance.LoadProgress();
        }

        if (GamePhaseManager.Instance != null)
        {
            GamePhaseManager.Instance.CalculatePercentage();
        }

        PlayerPrefs.SetInt("ShouldRestoreSavedPosition", shouldRestorePos ? 1 : 0);
        PlayerPrefs.Save();

        Time.timeScale = 1f;
        Debug.Log($"[MainMenu] Melanjutkan game ke scene: {sceneToLoad}");
        SceneManager.LoadScene(sceneToLoad);
    }

    public void QuitGame()
    {
        Debug.Log("Game Quit!");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
        ShowWebGLExitOverlay();
#else
        Application.Quit();
#endif
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    private GameObject webglExitOverlay;

    private void ShowWebGLExitOverlay()
    {
        if (webglExitOverlay != null)
        {
            webglExitOverlay.SetActive(true);
            return;
        }

        Canvas targetCanvas = FindFirstObjectByType<Canvas>();
        if (targetCanvas == null) return;

        webglExitOverlay = new GameObject("WebGLExitOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        webglExitOverlay.transform.SetParent(targetCanvas.transform, false);
        webglExitOverlay.transform.SetAsLastSibling();

        RectTransform overlayRt = webglExitOverlay.GetComponent<RectTransform>();
        overlayRt.anchorMin = Vector2.zero;
        overlayRt.anchorMax = Vector2.one;
        overlayRt.offsetMin = Vector2.zero;
        overlayRt.offsetMax = Vector2.zero;
        overlayRt.localScale = Vector3.one;

        Image overlayImg = webglExitOverlay.GetComponent<Image>();
        overlayImg.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);
        overlayImg.raycastTarget = true;

        GameObject boxGo = new GameObject("ExitBox", typeof(RectTransform), typeof(CanvasRenderer), typeof(ProceduralRoundedRect));
        boxGo.transform.SetParent(webglExitOverlay.transform, false);
        RectTransform boxRt = boxGo.GetComponent<RectTransform>();
        boxRt.anchorMin = new Vector2(0.5f, 0.5f);
        boxRt.anchorMax = new Vector2(0.5f, 0.5f);
        boxRt.pivot = new Vector2(0.5f, 0.5f);
        boxRt.sizeDelta = new Vector2(680f, 300f);
        boxRt.anchoredPosition = Vector2.zero;

        ProceduralRoundedRect boxBg = boxGo.GetComponent<ProceduralRoundedRect>();
        boxBg.cornerRadius = 28f;
        boxBg.cornerSegments = 16;
        boxBg.color = new Color(0.11f, 0.14f, 0.20f, 0.98f);
        boxBg.outlineThickness = 3f;
        boxBg.outlineColor = new Color(1f, 0.82f, 0.35f, 0.9f);

        GameObject textGo = new GameObject("ExitMessage", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        textGo.transform.SetParent(boxGo.transform, false);
        RectTransform textRt = textGo.GetComponent<RectTransform>();
        textRt.anchorMin = new Vector2(0.5f, 0.5f);
        textRt.anchorMax = new Vector2(0.5f, 0.5f);
        textRt.pivot = new Vector2(0.5f, 0.5f);
        textRt.sizeDelta = new Vector2(600f, 150f);
        textRt.anchoredPosition = new Vector2(0f, 45f);

        TMPro.TextMeshProUGUI msgTmp = textGo.GetComponent<TMPro.TextMeshProUGUI>();
        TMPro.TMP_Text fontRef = FindFirstObjectByType<TMPro.TMP_Text>(FindObjectsInactive.Include);
        if (fontRef != null && fontRef.font != null) msgTmp.font = fontRef.font;
        msgTmp.text = "Terima kasih sudah bermain!\nAnda dapat menutup tab browser ini.";
        msgTmp.fontSize = 28f;
        msgTmp.color = Color.white;
        msgTmp.alignment = TMPro.TextAlignmentOptions.Center;

        GameObject btnGo = new GameObject("Btn_BackToMenu", typeof(RectTransform), typeof(CanvasRenderer), typeof(ProceduralRoundedRect), typeof(Button));
        btnGo.transform.SetParent(boxGo.transform, false);
        RectTransform btnRt = btnGo.GetComponent<RectTransform>();
        btnRt.anchorMin = new Vector2(0.5f, 0.5f);
        btnRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnRt.pivot = new Vector2(0.5f, 0.5f);
        btnRt.sizeDelta = new Vector2(280f, 64f);
        btnRt.anchoredPosition = new Vector2(0f, -78f);

        ProceduralRoundedRect btnBg = btnGo.GetComponent<ProceduralRoundedRect>();
        btnBg.cornerRadius = 16f;
        btnBg.cornerSegments = 12;
        btnBg.color = new Color(0.88f, 0.62f, 0.16f, 1f);

        Button btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(() =>
        {
            if (webglExitOverlay != null) webglExitOverlay.SetActive(false);
        });

        GameObject btnTextGo = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TMPro.TextMeshProUGUI));
        btnTextGo.transform.SetParent(btnGo.transform, false);
        RectTransform btnTextRt = btnTextGo.GetComponent<RectTransform>();
        btnTextRt.anchorMin = Vector2.zero;
        btnTextRt.anchorMax = Vector2.one;
        btnTextRt.offsetMin = Vector2.zero;
        btnTextRt.offsetMax = Vector2.zero;

        TMPro.TextMeshProUGUI btnTmp = btnTextGo.GetComponent<TMPro.TextMeshProUGUI>();
        if (msgTmp.font != null) btnTmp.font = msgTmp.font;
        btnTmp.text = "Kembali ke Menu";
        btnTmp.fontSize = 24f;
        btnTmp.fontStyle = TMPro.FontStyles.Bold;
        btnTmp.color = Color.white;
        btnTmp.alignment = TMPro.TextAlignmentOptions.Center;
    }
#endif
}
