using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class PauseMenuBinder : MonoBehaviour
{
    [Header("Speaker Icon Sprites")]
    public Sprite speakerOnSprite;
    public Sprite speakerMuteSprite;

    private Image muteButtonImage;
    private Sprite defaultSpeakerOnSprite;
    private Sprite cachedSpeakerMuteSprite;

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
        AudioManager.OnMuteStateChanged += HandleMuteStateChanged;
        BindButtons();
        RefreshMuteButtonIcon();
    }

    private void OnDisable()
    {
        AudioManager.OnMuteStateChanged -= HandleMuteStateChanged;
    }

    private void HandleMuteStateChanged(bool muted)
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
            else if (btnName.Contains("mainmenu") || btnName.Contains("menu"))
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

                Image iconImg = null;
                Transform iconTr = btn.transform.Find("AudioIcon");
                if (iconTr != null)
                {
                    iconImg = iconTr.GetComponent<Image>();
                }
                if (iconImg == null)
                {
                    Image[] childImages = btn.GetComponentsInChildren<Image>(true);
                    for (int i = 0; i < childImages.Length; i++)
                    {
                        if (childImages[i] != null && childImages[i].transform != btn.transform)
                        {
                            iconImg = childImages[i];
                            break;
                        }
                    }
                }
                if (iconImg == null)
                {
                    iconImg = btn.GetComponent<Image>();
                }

                if (iconImg != null && iconImg.gameObject != btn.gameObject)
                {
                    Image hitImg = btn.GetComponent<Image>();
                    if (hitImg != null)
                    {
                        hitImg.sprite = null;
                        hitImg.color = new Color(1f, 1f, 1f, 0f);
                        hitImg.raycastTarget = true;
                    }
                    iconImg.raycastTarget = false;
                    iconImg.type = Image.Type.Simple;
                    iconImg.preserveAspect = true;
                    btn.targetGraphic = iconImg;
                }

                TMPro.TMP_Text[] childTexts = btn.GetComponentsInChildren<TMPro.TMP_Text>(true);
                for (int i = 0; i < childTexts.Length; i++)
                {
                    if (childTexts[i] != null) childTexts[i].raycastTarget = false;
                }

                if (iconImg != null)
                {
                    muteButtonImage = iconImg;
                    if (defaultSpeakerOnSprite == null && iconImg.sprite != null &&
                        iconImg.sprite.name.IndexOf("mute", System.StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        defaultSpeakerOnSprite = iconImg.sprite;
                    }
                }
            }
        }

        RefreshMuteButtonIcon();
    }

    public void RefreshMuteButtonIcon()
    {
        if (muteButtonImage == null) return;

        bool isMuted = AudioManager.Instance != null
            ? AudioManager.Instance.IsMuted
            : (AudioManager.IsAudioMuted || AudioListener.volume <= 0.01f);
        ResolveSpeakerSprites(out Sprite onSprite, out Sprite muteSprite);

        Sprite targetSprite = isMuted ? muteSprite : onSprite;
        if (targetSprite != null)
        {
            muteButtonImage.sprite = targetSprite;
            muteButtonImage.type = Image.Type.Simple;
            muteButtonImage.preserveAspect = true;
        }
    }

    private void ResolveSpeakerSprites(out Sprite onSprite, out Sprite muteSprite)
    {
        onSprite = speakerOnSprite != null ? speakerOnSprite : defaultSpeakerOnSprite;
        muteSprite = speakerMuteSprite != null ? speakerMuteSprite : cachedSpeakerMuteSprite;

        if (AudioManager.Instance != null)
        {
            if (onSprite == null && AudioManager.Instance.speakerOnSprite != null)
                onSprite = AudioManager.Instance.speakerOnSprite;
            if (muteSprite == null && AudioManager.Instance.speakerMuteSprite != null)
                muteSprite = AudioManager.Instance.speakerMuteSprite;
        }

        if (onSprite == null || muteSprite == null)
        {
            Sprite[] loadedSprites = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < loadedSprites.Length; i++)
            {
                Sprite s = loadedSprites[i];
                if (s == null) continue;
                if (onSprite == null && s.name.IndexOf("speaker on", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    onSprite = s;
                }
                else if (muteSprite == null && s.name.IndexOf("speaker mute", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    muteSprite = s;
                }
            }
        }

        if (defaultSpeakerOnSprite == null && onSprite != null) defaultSpeakerOnSprite = onSprite;
        if (cachedSpeakerMuteSprite == null && muteSprite != null) cachedSpeakerMuteSprite = muteSprite;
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
}
