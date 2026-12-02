using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenuBinder : MonoBehaviour
{
    private void Awake()
    {
        BindButtons();
        RefreshMuteButtonIcon();
    }

    private void Start()
    {
        BindButtons();
        RefreshMuteButtonIcon();
    }

    private void OnEnable()
    {
        BindButtons();
        AudioManager.OnMuteStateChanged += HandleMuteStateChanged;
        RefreshMuteButtonIcon();
    }

    private void OnDisable()
    {
        AudioManager.OnMuteStateChanged -= HandleMuteStateChanged;
    }

    public void BindButtons()
    {
        // Cari semua Button di dalam hierarchy menu pause ini
        Button[] buttons = GetComponentsInChildren<Button>(true);
        if (buttons == null || buttons.Length == 0)
        {
            // Jika script terpasang di child, coba cari dari root canvas
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                buttons = canvas.GetComponentsInChildren<Button>(true);
            }
        }

        if (buttons == null) return;

        foreach (Button btn in buttons)
        {
            if (btn == null) continue;
            string btnName = btn.gameObject.name.ToLower();

            if (btnName.Contains("resume"))
            {
                DisablePersistentListeners(btn);
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OnResumeClicked);
            }
            else if (btnName.Contains("mainmenu") || btnName.Contains("menu") || btnName.Contains("exit") || btnName.Contains("quit"))
            {
                DisablePersistentListeners(btn);
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OnMainMenuClicked);
            }
            else if (btnName.Contains("save"))
            {
                DisablePersistentListeners(btn);
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OnSaveClicked);
            }
            else if (btnName.Contains("audio") || btnName.Contains("sound") || btnName.Contains("mute"))
            {
                btn.onClick.RemoveListener(OnToggleAudioClicked);
                btn.onClick.AddListener(OnToggleAudioClicked);
            }
        }
    }

    public void OnResumeClicked()
    {
        Debug.Log("[PauseMenuBinder] Resume diklik - menutup pause menu.");
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResumeGame();
        }
        if (PauseManager.Instance != null)
        {
            PauseManager.Instance.ResumeGame();
        }

        Time.timeScale = 1f;

        if (GameManager.Instance == null && PauseManager.Instance == null)
        {
            gameObject.SetActive(false);
            if (transform.parent != null && transform.parent.name.Contains("Canvas_Pause"))
            {
                transform.parent.gameObject.SetActive(false);
            }
        }
    }

    public void OnMainMenuClicked()
    {
        Debug.Log("[PauseMenuBinder] Main Menu diklik.");
        Time.timeScale = 1f;
        if (GameManager.Instance != null)
        {
            GameManager.Instance.BackToMainMenu();
        }
        else
        {
            SceneManager.LoadScene("01_MainMenu");
        }
    }

    public void OnSaveClicked()
    {
        Debug.Log("[PauseMenuBinder] Save Game diklik.");
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SaveGame();
        }
    }

    public void OnToggleAudioClicked()
    {
        Debug.Log("[PauseMenuBinder] Toggle Audio diklik.");
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.ToggleAudio();
        }
        else
        {
            AudioListener.volume = AudioListener.volume > 0.01f ? 0f : 1f;
        }
        RefreshMuteButtonIcon();
    }

    public void RefreshMuteButtonIcon()
    {
        bool isMuted = AudioManager.Instance != null
            ? AudioManager.Instance.IsMuted
            : AudioListener.volume <= 0.01f;
        Sprite iconSprite = AudioManager.Instance != null
            ? (isMuted ? AudioManager.Instance.speakerMuteSprite : AudioManager.Instance.speakerOnSprite)
            : null;
        if (iconSprite == null) return;

        Button[] buttons = GetComponentsInChildren<Button>(true);
        foreach (Button btn in buttons)
        {
            if (btn == null) continue;

            string btnName = btn.gameObject.name.ToLower();
            if (!btnName.Contains("audio") && !btnName.Contains("sound") && !btnName.Contains("mute")) continue;

            Image icon = btn.GetComponent<Image>();
            if (icon == null) icon = btn.GetComponentInChildren<Image>(true);
            if (icon != null) icon.sprite = iconSprite;
        }
    }

    private void HandleMuteStateChanged(bool isMuted)
    {
        RefreshMuteButtonIcon();
    }

    private static void DisablePersistentListeners(Button btn)
    {
        if (btn == null) return;

        int persistentCount = btn.onClick.GetPersistentEventCount();
        for (int i = 0; i < persistentCount; i++)
        {
            btn.onClick.SetPersistentListenerState(i, UnityEngine.Events.UnityEventCallState.Off);
        }
    }
}
