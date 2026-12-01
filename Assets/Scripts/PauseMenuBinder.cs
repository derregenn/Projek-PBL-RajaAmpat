using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenuBinder : MonoBehaviour
{
    private Image audioButtonImage;
    private Sprite cachedSpeakerOnSprite;
    private Sprite cachedSpeakerMuteSprite;

    private void Awake()
    {
        BindButtons();
    }

    private void Start()
    {
        BindButtons();
    }

    private void OnEnable()
    {
        AudioManager.OnMuteChanged -= HandleMuteChanged;
        AudioManager.OnMuteChanged += HandleMuteChanged;
        BindButtons();
        RefreshAudioIcon();
    }

    private void OnDisable()
    {
        AudioManager.OnMuteChanged -= HandleMuteChanged;
    }

    private void HandleMuteChanged(bool muted)
    {
        RefreshAudioIcon();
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
            string btnName = btn.gameObject.name.ToLower();

            if (btnName.Contains("resume"))
            {
                btn.onClick.RemoveListener(OnResumeClicked);
                btn.onClick.AddListener(OnResumeClicked);
            }
            else if (btnName.Contains("mainmenu") || btnName.Contains("menu") || btnName.Contains("exit") || btnName.Contains("quit"))
            {
                btn.onClick.RemoveListener(OnMainMenuClicked);
                btn.onClick.AddListener(OnMainMenuClicked);
            }
            else if (btnName.Contains("save"))
            {
                btn.onClick.RemoveListener(OnSaveClicked);
                btn.onClick.AddListener(OnSaveClicked);
            }
            else if (btnName.Contains("audio") || btnName.Contains("sound") || btnName.Contains("mute"))
            {
                audioButtonImage = btn.GetComponent<Image>();
                if (audioButtonImage != null && cachedSpeakerOnSprite == null && audioButtonImage.sprite != null)
                {
                    cachedSpeakerOnSprite = audioButtonImage.sprite;
                }

                // Cek apakah button sudah memiliki listener AudioManager.ToggleAudio() di Inspector
                // agar tidak terpanggil 2 kali (double toggle) saat diklik
                bool hasPersistentToggleAudio = false;
                int persistentCount = btn.onClick.GetPersistentEventCount();
                for (int i = 0; i < persistentCount; i++)
                {
                    if (btn.onClick.GetPersistentMethodName(i) == "ToggleAudio")
                    {
                        hasPersistentToggleAudio = true;
                        break;
                    }
                }

                btn.onClick.RemoveListener(OnToggleAudioClicked);
                if (!hasPersistentToggleAudio)
                {
                    btn.onClick.AddListener(OnToggleAudioClicked);
                }
            }
        }

        RefreshAudioIcon();
    }

    private void RefreshAudioIcon()
    {
        if (audioButtonImage == null) return;

        bool isMuted = AudioManager.Instance != null ? AudioManager.Instance.IsMuted : (AudioListener.volume <= 0.001f);

        if (cachedSpeakerOnSprite == null && AudioManager.Instance != null)
        {
            cachedSpeakerOnSprite = AudioManager.Instance.speakerOnSprite;
        }
        if (cachedSpeakerMuteSprite == null && AudioManager.Instance != null)
        {
            cachedSpeakerMuteSprite = AudioManager.Instance.speakerMuteSprite;
        }

        if (cachedSpeakerOnSprite == null || cachedSpeakerMuteSprite == null)
        {
            foreach (Sprite sp in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sp == null) continue;
                if (cachedSpeakerOnSprite == null && sp.name.StartsWith("speaker on")) cachedSpeakerOnSprite = sp;
                if (cachedSpeakerMuteSprite == null && sp.name.StartsWith("speaker mute")) cachedSpeakerMuteSprite = sp;
            }
        }

        Sprite targetSprite = isMuted ? cachedSpeakerMuteSprite : cachedSpeakerOnSprite;
        if (targetSprite != null)
        {
            audioButtonImage.sprite = targetSprite;
        }
    }

    public void OnResumeClicked()
    {
        Debug.Log("[PauseMenuBinder] Resume diklik - menutup pause menu.");
        if (PauseManager.Instance != null)
        {
            PauseManager.Instance.ResumeGame();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResumeGame();
        }

        Time.timeScale = 1f;

        // Tutup langsung GameObject ini atau parent Canvas_Pause jika masih aktif
        gameObject.SetActive(false);
        if (transform.parent != null && transform.parent.name.Contains("Canvas_Pause"))
        {
            transform.parent.gameObject.SetActive(false);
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
    }
}
