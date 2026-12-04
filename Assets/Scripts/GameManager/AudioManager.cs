using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    [System.Serializable]
    public class AudioLayer
    {
        public string layerName;
        public AudioSource source;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        public bool playOnStart;
    }

    public static AudioManager Instance;

    [Header("Audio Sources")]
    public AudioSource bgmSource;

    [Header("Audio Clips")]
    public AudioClip defaultBGM;
    [Range(0f, 1f)] public float bgmVolume = 1f;

    [Header("Additional Audio Layers")]
    public List<AudioLayer> audioLayers = new List<AudioLayer>();

    [Header("Pause Menu Speaker Icons")]
    public Sprite speakerOnSprite;
    public Sprite speakerMuteSprite;

    public static bool IsAudioMuted { get; private set; }
    public static event System.Action<bool> OnMuteStateChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticMuteState()
    {
        IsAudioMuted = false;
        OnMuteStateChanged = null;
    }

    private bool isMuted = false;
    public bool IsMuted => isMuted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            if (Instance.speakerOnSprite == null && speakerOnSprite != null) Instance.speakerOnSprite = speakerOnSprite;
            if (Instance.speakerMuteSprite == null && speakerMuteSprite != null) Instance.speakerMuteSprite = speakerMuteSprite;

            if (GetComponent<SeamlessLoopCrossfade>() != null)
            {
                enabled = false;
                return;
            }
            Destroy(this);
            return;
        }

        Instance = this;
        isMuted = IsAudioMuted;
        AudioListener.volume = isMuted ? 0f : 1f;
    }

    private void Start()
    {
        bool hasSeamlessBgm = false;
        SeamlessLoopCrossfade[] crossfaders = FindObjectsByType<SeamlessLoopCrossfade>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < crossfaders.Length; i++)
        {
            if (crossfaders[i] != null && crossfaders[i].enabled && crossfaders[i].audioClip != null &&
                (crossfaders[i].playOnStart || crossfaders[i].gameObject == gameObject))
            {
                hasSeamlessBgm = true;
                break;
            }
        }

        if (!hasSeamlessBgm && bgmSource != null && defaultBGM != null)
        {
            if (defaultBGM.loadState == AudioDataLoadState.Unloaded)
            {
                defaultBGM.LoadAudioData();
            }
            bgmSource.clip = defaultBGM;
            ApplyBGMVolume();
            bgmSource.Play();
        }

        foreach (AudioLayer layer in audioLayers)
        {
            if (layer == null || layer.source == null)
                continue;

            if (layer.clip != null)
                layer.source.clip = layer.clip;

            ApplyLayerVolume(layer);
            if (layer.playOnStart)
                layer.source.Play();
        }
    }

    public void SetLayerVolume(string layerName, float volume)
    {
        AudioLayer layer = audioLayers.Find(item => item != null && item.layerName == layerName);
        if (layer == null || layer.source == null)
            return;

        layer.volume = Mathf.Clamp01(volume);
        ApplyLayerVolume(layer);
    }

    public void SetBGMVolume(float volume)
    {
        bgmVolume = Mathf.Clamp01(volume);
        ApplyBGMVolume();
    }

    public void PlayLayer(string layerName)
    {
        AudioLayer layer = audioLayers.Find(item => item != null && item.layerName == layerName);
        if (layer == null || layer.source == null)
            return;

        if (layer.clip != null)
            layer.source.clip = layer.clip;

        ApplyLayerVolume(layer);
        layer.source.Play();
    }

    public void StopLayer(string layerName)
    {
        AudioLayer layer = audioLayers.Find(item => item != null && item.layerName == layerName);
        if (layer != null && layer.source != null)
            layer.source.Stop();
    }

    private void ApplyLayerVolume(AudioLayer layer)
    {
        layer.source.volume = Mathf.Clamp01(layer.volume);
    }

    private void ApplyBGMVolume()
    {
        if (bgmSource != null)
            bgmSource.volume = Mathf.Clamp01(bgmVolume);
    }

    public void StopBGM()
    {
        if (bgmSource != null && bgmSource.isPlaying)
        {
            bgmSource.Stop();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public static void ToggleAudioStatic()
    {
        if (Instance != null)
        {
            Instance.ToggleAudio();
            return;
        }

        IsAudioMuted = !IsAudioMuted;
        AudioListener.volume = IsAudioMuted ? 0f : 1f;
        OnMuteStateChanged?.Invoke(IsAudioMuted);
    }

    public void ToggleAudio()
    {
        isMuted = !isMuted;
        IsAudioMuted = isMuted;
        AudioListener.volume = isMuted ? 0f : 1f;
        OnMuteStateChanged?.Invoke(isMuted);
    }
}