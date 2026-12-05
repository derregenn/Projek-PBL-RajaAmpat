using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenuBinder : MonoBehaviour
{
    [Header("Speaker Icons")]
    public Sprite speakerOnSprite;
    public Sprite speakerMuteSprite;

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
                DisablePersistentListeners(btn);
                btn.onClick.RemoveAllListeners();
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
        AudioManager.ToggleAudioStatic();
        RefreshMuteButtonIcon();
    }

    private Image FindVisibleAudioIconImage(Button btn)
    {
        if (btn == null) return null;

        Transform explicitIcon = btn.transform.Find("AudioIcon");
        if (explicitIcon != null)
        {
            Image explicitImg = explicitIcon.GetComponent<Image>();
            if (explicitImg != null) return explicitImg;
        }

        Image[] images = btn.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < images.Length; i++)
        {
            Image img = images[i];
            if (img == null || img.gameObject == btn.gameObject) continue;
            if (img.gameObject.name.ToLower().Contains("icon") || img.color.a > 0.05f || img.sprite != null)
            {
                return img;
            }
        }

        if (btn.targetGraphic is Image targetImg && targetImg != null && (targetImg.color.a > 0.05f || targetImg.gameObject != btn.gameObject))
        {
            return targetImg;
        }

        return btn.GetComponent<Image>();
    }

    private Sprite ResolveSpeakerSprite(bool isMuted)
    {
        if (AudioManager.Instance != null)
        {
            Sprite s = isMuted ? AudioManager.Instance.speakerMuteSprite : AudioManager.Instance.speakerOnSprite;
            if (s != null) return s;
        }

        Sprite local = isMuted ? speakerMuteSprite : speakerOnSprite;
        if (local != null) return local;

        foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
        {
            if (sp == null) continue;
            string n = sp.name.ToLower();
            if (isMuted && n.Contains("speaker") && n.Contains("mute")) return sp;
            if (!isMuted && n.Contains("speaker") && n.Contains("on")) return sp;
        }

        return null;
    }

    public void RefreshMuteButtonIcon()
    {
        bool isMuted = AudioManager.Instance != null
            ? AudioManager.Instance.IsMuted
            : AudioManager.IsAudioMuted;
        Sprite iconSprite = ResolveSpeakerSprite(isMuted);
        if (iconSprite == null) return;

        Button[] buttons = GetComponentsInChildren<Button>(true);
        if (buttons == null || buttons.Length == 0)
        {
            Canvas canvas = GetComponentInParent<Canvas>(true);
            if (canvas != null) buttons = canvas.GetComponentsInChildren<Button>(true);
        }
        if (buttons == null) return;

        foreach (Button btn in buttons)
        {
            if (btn == null) continue;

            string btnName = btn.gameObject.name.ToLower();
            if (!btnName.Contains("audio") && !btnName.Contains("sound") && !btnName.Contains("mute")) continue;

            Image icon = FindVisibleAudioIconImage(btn);
            if (icon != null)
            {
                icon.sprite = iconSprite;
                icon.enabled = true;
                icon.preserveAspect = true;
                if (icon.color.a < 0.1f) icon.color = Color.white;
            }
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
