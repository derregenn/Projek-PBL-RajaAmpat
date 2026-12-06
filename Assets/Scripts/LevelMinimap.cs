using UnityEngine;
using System.Collections.Generic;
using TMPro;
using UnityEngine.UI;

public class LevelMinimap : MonoBehaviour
{
    [System.Serializable]
    public class QuestMarker
    {
        public Transform target;
        public RectTransform iconUI;
        public int targetIndex;
        public bool isPassed = false;
    }

    [Header("World Boundaries")]
    public Transform startPoint;
    public Transform endPoint;
    public Transform player;

    [Header("UI Track Elements")]
    public RectTransform trackBar;
    public RectTransform playerIcon;
    public GameObject questIconPrefab;
    public Transform questContainer;
    [Tooltip("Opsional: Override tekstur latar Island Map (dari Assets/Assets/UI/HUD/Map Player per-pulau/).")]
    public Texture mapBackgroundTexture;

    [Header("Quest Targets")]
    public List<Transform> questTargets = new List<Transform>();
    public List<Sprite> questTargetIcons = new List<Sprite>();

    [Header("Smartphone Frame Padding (Normalized 0-0.45)")]
    [Tooltip("Margin kiri/kanan agar icon berada di dalam jalur jalan layar HP, bukan di bezel hitam HP.")]
    [SerializeField] private float phoneLeftMarginNormalized = 0.19f;
    [SerializeField] private float phoneRightMarginNormalized = 0.17f;

    private float trackWidth;
    private float lastMarkerLayoutWidth = -1f;
    private List<QuestMarker> questMarkers = new List<QuestMarker>();
    private bool hasSpawnedIcons = false;
    private RawImage cachedTrackRawImage;

    void Awake()
    {
        EnsureRequiredReferences();
        ApplyTrackTextureOverride();
        NormalizeMinimapLayout();
    }

    void OnEnable()
    {
        EnsureRequiredReferences();
        ApplyTrackTextureOverride();
        NormalizeMinimapLayout();
        if (!hasSpawnedIcons)
        {
            SpawnQuestIcons();
        }
        UpdatePlayerIconPosition();
    }

    void Start()
    {
        EnsureRequiredReferences();
        ApplyTrackTextureOverride();
        NormalizeMinimapLayout();

        if (trackBar != null)
        {
            trackWidth = trackBar.rect.width > 0 ? trackBar.rect.width : trackBar.sizeDelta.x;
        }

        if (playerIcon != null)
        {
            playerIcon.anchorMin = new Vector2(0f, 0.5f);
            playerIcon.anchorMax = new Vector2(0f, 0.5f);
        }

        SpawnQuestIcons();
        UpdatePlayerIconPosition();
    }

    private void ApplyTrackTextureOverride()
    {
        if (cachedTrackRawImage == null)
        {
            RectTransform targetRt = trackBar != null ? trackBar : GetComponent<RectTransform>();
            if (targetRt != null) cachedTrackRawImage = targetRt.GetComponent<RawImage>();
        }
        if (mapBackgroundTexture != null && cachedTrackRawImage != null && cachedTrackRawImage.texture != mapBackgroundTexture)
        {
            cachedTrackRawImage.texture = mapBackgroundTexture;
        }
    }

    public void NormalizeMinimapLayout()
    {
        ApplyTrackTextureOverride();
        RectTransform targetRt = trackBar != null ? trackBar : GetComponent<RectTransform>();
        if (targetRt == null) return;

        float refW = 800f;
        float refH = 600f;
        Canvas parentCanvas = targetRt.GetComponentInParent<Canvas>(true);
        if (parentCanvas != null)
        {
            CanvasScaler scaler = parentCanvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize &&
                scaler.referenceResolution.x > 1f && scaler.referenceResolution.y > 1f)
            {
                refW = scaler.referenceResolution.x;
                refH = scaler.referenceResolution.y;
            }
            else
            {
                RectTransform canvasRt = parentCanvas.GetComponent<RectTransform>();
                if (canvasRt != null && canvasRt.rect.width > 10f && canvasRt.rect.height > 10f)
                {
                    refW = canvasRt.rect.width;
                    refH = canvasRt.rect.height;
                }
            }
        }

        if (cachedTrackRawImage == null)
        {
            cachedTrackRawImage = targetRt.GetComponent<RawImage>();
        }

        float aspect = 2.038f;
        if (cachedTrackRawImage != null && cachedTrackRawImage.texture != null && cachedTrackRawImage.texture.height > 0)
        {
            aspect = (float)cachedTrackRawImage.texture.width / cachedTrackRawImage.texture.height;
        }
        else if (targetRt.sizeDelta.x > 1f && targetRt.sizeDelta.y > 1f)
        {
            aspect = targetRt.sizeDelta.x / targetRt.sizeDelta.y;
        }

        aspect = Mathf.Clamp(aspect, 1.4f, 6f);
        float targetW = Mathf.Clamp(refW * 0.30f, 200f, 620f);
        float targetH = targetW / aspect;

        targetRt.anchorMin = Vector2.zero;
        targetRt.anchorMax = Vector2.zero;
        targetRt.pivot = Vector2.zero;
        targetRt.localScale = Vector3.one;
        targetRt.sizeDelta = new Vector2(targetW, targetH);
        targetRt.anchoredPosition = new Vector2(refW * 0.02f, refH * 0.025f);
        trackWidth = targetW;

        if (questContainer != null && questContainer != targetRt)
        {
            if (!questContainer.gameObject.activeSelf)
            {
                questContainer.gameObject.SetActive(true);
            }
            RectTransform qcRt = questContainer as RectTransform;
            if (qcRt != null)
            {
                qcRt.anchorMin = Vector2.zero;
                qcRt.anchorMax = Vector2.one;
                qcRt.pivot = new Vector2(0.5f, 0.5f);
                qcRt.offsetMin = Vector2.zero;
                qcRt.offsetMax = Vector2.zero;
                qcRt.localScale = Vector3.one;
            }
        }

        if (playerIcon != null)
        {
            if (!playerIcon.gameObject.activeSelf)
            {
                playerIcon.gameObject.SetActive(true);
            }
            float iconHeight = Mathf.Clamp(targetH * 0.16f, 16f, 34f);
            float iconAspect = 1f;
            RawImage playerRaw = playerIcon.GetComponent<RawImage>();
            Image playerImg = playerIcon.GetComponent<Image>();
            if (playerRaw != null && playerRaw.texture != null && playerRaw.texture.height > 0)
            {
                iconAspect = (float)playerRaw.texture.width / playerRaw.texture.height;
                if (playerRaw.texture.name.IndexOf("Kepala", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    playerRaw.color = Color.white;
                }
            }
            else if (playerImg != null && playerImg.sprite != null && playerImg.sprite.rect.height > 0f)
            {
                iconAspect = playerImg.sprite.rect.width / playerImg.sprite.rect.height;
                if (playerImg.sprite.name.IndexOf("Kepala", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    playerImg.color = Color.white;
                }
            }

            playerIcon.anchorMin = new Vector2(0f, 0.5f);
            playerIcon.anchorMax = new Vector2(0f, 0.5f);
            playerIcon.pivot = new Vector2(0.5f, 0.5f);
            playerIcon.localScale = Vector3.one;
            playerIcon.sizeDelta = new Vector2(iconHeight * iconAspect, iconHeight);
            playerIcon.anchoredPosition = new Vector2(playerIcon.anchoredPosition.x, 0f);
            playerIcon.SetAsLastSibling();
        }
    }

    void Update()
    {
        // 1. Auto-healing jika referensi player, startPoint, atau endPoint hilang / belum terpasang di Inspector
        if (player == null || startPoint == null || endPoint == null)
        {
            EnsureRequiredReferences();
            if (player == null || startPoint == null || endPoint == null) return;
        }

        if (trackBar == null || playerIcon == null) return;

        // 2. Pastikan lebar track selalu responsif terhadap layout Canvas / resolusi
        float currentTrackWidth = trackBar.rect.width > 0 ? trackBar.rect.width : trackBar.sizeDelta.x;
        if (currentTrackWidth <= 0.01f) currentTrackWidth = trackWidth;
        if (currentTrackWidth <= 0.01f) return;
        trackWidth = currentTrackWidth;

        // 3. Jika quest icon belum ter-spawn karena startPoint/endPoint baru ditemukan di runtime
        if (!hasSpawnedIcons)
        {
            SpawnQuestIcons();
        }

        float totalDistance = endPoint.position.x - startPoint.position.x;
        if (Mathf.Abs(totalDistance) <= 0.01f) return;

        UpdatePlayerIconPosition();

        if (Mathf.Abs(trackWidth - lastMarkerLayoutWidth) > 0.5f)
        {
            RefreshQuestMarkerPositions(trackWidth, totalDistance);
        }

        CheckPassedQuests();
    }

    private void UpdatePlayerIconPosition()
    {
        if (player == null || startPoint == null || endPoint == null || trackBar == null || playerIcon == null)
            return;

        float currentTrackWidth = trackBar.rect.width > 0 ? trackBar.rect.width : trackBar.sizeDelta.x;
        if (currentTrackWidth <= 0.01f) currentTrackWidth = trackWidth;
        if (currentTrackWidth <= 0.01f) return;
        trackWidth = currentTrackWidth;

        float totalDistance = endPoint.position.x - startPoint.position.x;
        if (Mathf.Abs(totalDistance) <= 0.01f) return;

        // Progresi pergerakan player: mengikuti arah fisik pulau (totalDistance < 0 berarti Kanan -> Kiri seperti Friwen)
        float playerProgress = (player.position.x - startPoint.position.x) / totalDistance;
        playerProgress = Mathf.Clamp01(playerProgress);

        GetUsableTrackRangeX(trackWidth, out float usableStartX, out float usableEndX);
        float iconWidth = playerIcon.rect.width > 0.01f ? playerIcon.rect.width : playerIcon.sizeDelta.x;
        float iconHalfWidth = iconWidth * Mathf.Abs(playerIcon.localScale.x) * 0.5f;
        float maxInset = Mathf.Max(0f, (usableEndX - usableStartX) * 0.45f);
        float iconOffset = Mathf.Min(iconHalfWidth, maxInset);
        float uiPlayerProgress = totalDistance >= 0f ? playerProgress : (1f - playerProgress);
        float playerX = Mathf.Lerp(usableStartX + iconOffset, usableEndX - iconOffset, uiPlayerProgress);

        if (Mathf.Abs(playerIcon.anchoredPosition.x - playerX) > 0.01f)
        {
            playerIcon.anchoredPosition = new Vector2(playerX, playerIcon.anchoredPosition.y);
        }
    }

    private void GetUsableTrackRangeX(float fullTrackWidth, out float usableStartX, out float usableEndX)
    {
        if (cachedTrackRawImage == null && trackBar != null)
        {
            cachedTrackRawImage = trackBar.GetComponent<RawImage>();
        }

        bool isPhoneFrameTexture = cachedTrackRawImage != null
            && cachedTrackRawImage.texture != null
            && cachedTrackRawImage.texture.name.IndexOf("Map Player", System.StringComparison.OrdinalIgnoreCase) >= 0;

        float leftRatio = isPhoneFrameTexture ? Mathf.Clamp(phoneLeftMarginNormalized, 0f, 0.45f) : 0f;
        float rightRatio = isPhoneFrameTexture ? Mathf.Clamp(phoneRightMarginNormalized, 0f, 0.45f) : 0f;

        usableStartX = fullTrackWidth * leftRatio;
        usableEndX = fullTrackWidth * (1f - rightRatio);
        if (usableEndX < usableStartX + 1f)
        {
            usableStartX = 0f;
            usableEndX = fullTrackWidth;
        }
    }

    private void EnsureRequiredReferences()
    {
        // Cari Player
        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p == null) p = GameObject.Find("Player");
            if (p != null) player = p.transform;
        }

        // Cari StartPoint
        if (startPoint == null)
        {
            GameObject sp = GameObject.Find("StartPoint");
            if (sp == null) sp = GameObject.Find("Starting point");
            if (sp == null) sp = GameObject.Find("Start_Point");
            if (sp == null) sp = GameObject.Find("Start Point");
            if (sp != null) startPoint = sp.transform;
        }

        // Cari EndPoint
        if (endPoint == null)
        {
            GameObject ep = GameObject.Find("EndPoint");
            if (ep == null) ep = GameObject.Find("Ending point");
            if (ep == null) ep = GameObject.Find("End_Point");
            if (ep == null) ep = GameObject.Find("End Point");
            if (ep != null) endPoint = ep.transform;
        }

        // Cari elemen UI track jika belum terhubung
        if (trackBar == null)
        {
            Transform tb = transform.Find("TrackBar");
            if (tb == null) tb = transform.Find("Track");
            if (tb != null) trackBar = tb.GetComponent<RectTransform>();
            if (trackBar == null) trackBar = GetComponent<RectTransform>();
        }

        if (playerIcon == null && trackBar != null)
        {
            Transform pi = trackBar.Find("PlayerIcon");
            if (pi == null) pi = transform.Find("PlayerIcon");
            if (pi != null) playerIcon = pi.GetComponent<RectTransform>();
        }

        if (questContainer == null && trackBar != null)
        {
            Transform qc = trackBar.Find("QuestContainer");
            if (qc == null) qc = trackBar.Find("QuestTrack");
            if (qc == null) qc = transform.Find("QuestContainer");
            if (qc != null) questContainer = qc;
        }
    }

    void SpawnQuestIcons()
    {
        if (startPoint == null || endPoint == null) return;
        if (questIconPrefab == null || questContainer == null) return;
        if (hasSpawnedIcons) return;

        float totalDistance = endPoint.position.x - startPoint.position.x;
        if (Mathf.Abs(totalDistance) <= 0.01f) return;

        float currentTrackWidth = trackBar != null && trackBar.rect.width > 0 ? trackBar.rect.width : trackWidth;
        if (currentTrackWidth <= 0.01f && trackBar != null) currentTrackWidth = trackBar.sizeDelta.x;
        if (currentTrackWidth <= 0.01f) return;

        hasSpawnedIcons = true;
        GetUsableTrackRangeX(currentTrackWidth, out float usableStartX, out float usableEndX);

        RectTransform containerRt = questContainer as RectTransform;
        float containerLeftOffsetInTrack = GetContainerLeftOffsetInTrack(containerRt, currentTrackWidth);

        for (int i = 0; i < questTargets.Count; i++)
        {
            if (questTargets[i] == null) continue;

            float questProgress = (questTargets[i].position.x - startPoint.position.x) / totalDistance;
            questProgress = Mathf.Clamp01(questProgress);

            GameObject iconObj = Instantiate(questIconPrefab, questContainer);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();

            if (i < questTargetIcons.Count && questTargetIcons[i] != null)
            {
                Image iconImage = iconObj.GetComponentInChildren<Image>();
                if (iconImage != null)
                {
                    iconImage.sprite = questTargetIcons[i];
                    iconImage.preserveAspect = true;
                }
            }

            iconRect.anchorMin = new Vector2(0, 0.5f);
            iconRect.anchorMax = new Vector2(0, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.localScale = Vector3.one;

            float trackHeight = trackBar != null && trackBar.sizeDelta.y > 0f ? trackBar.sizeDelta.y : currentTrackWidth * 0.49f;
            float questIconSize = Mathf.Clamp(trackHeight * 0.22f, 18f, 56f);
            iconRect.sizeDelta = new Vector2(questIconSize, questIconSize);

            float uiQuestProgress = totalDistance >= 0f ? questProgress : (1f - questProgress);
            float trackX = Mathf.Lerp(usableStartX, usableEndX, uiQuestProgress);
            float offsetY = (i % 2 == 0) ? trackHeight * 0.13f : -trackHeight * 0.13f;
            iconRect.anchoredPosition = new Vector2(containerLeftOffsetInTrack + trackX, offsetY);

            // Set teks abjad (0 = 'A', 1 = 'B', 2 = 'C', dst.)
            TMP_Text label = iconObj.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                char letter = (char)('A' + i);
                label.text = letter.ToString();
            }

            questMarkers.Add(new QuestMarker
            {
                target = questTargets[i],
                iconUI = iconRect,
                targetIndex = i,
                isPassed = false
            });
        }

        lastMarkerLayoutWidth = currentTrackWidth;
        RefreshQuestMarkerPositions(currentTrackWidth, totalDistance);
    }

    private float GetContainerLeftOffsetInTrack(RectTransform containerRt, float currentTrackWidth)
    {
        if (containerRt == null || trackBar == null || containerRt == trackBar || containerRt.parent == trackBar)
        {
            return 0f;
        }

        // Fallback jika questContainer berada di luar hierarki trackBar
        float trackLeftLocalX = -trackBar.pivot.x * currentTrackWidth;
        Vector3 trackLeftWorld = trackBar.TransformPoint(new Vector3(trackLeftLocalX, 0f, 0f));
        Vector3 trackLeftInContainer = containerRt.InverseTransformPoint(trackLeftWorld);
        float containerLeftInContainer = -containerRt.pivot.x * containerRt.rect.width;
        return trackLeftInContainer.x - containerLeftInContainer;
    }

    private void RefreshQuestMarkerPositions(float currentTrackWidth, float totalDistance)
    {
        if (startPoint == null || endPoint == null || Mathf.Abs(totalDistance) <= 0.01f) return;

        lastMarkerLayoutWidth = currentTrackWidth;
        GetUsableTrackRangeX(currentTrackWidth, out float usableStartX, out float usableEndX);

        RectTransform containerRt = questContainer as RectTransform;
        float containerLeftOffsetInTrack = GetContainerLeftOffsetInTrack(containerRt, currentTrackWidth);
        float trackHeight = trackBar != null && trackBar.sizeDelta.y > 0f ? trackBar.sizeDelta.y : currentTrackWidth * 0.49f;
        float questIconSize = Mathf.Clamp(trackHeight * 0.22f, 18f, 56f);

        for (int i = 0; i < questMarkers.Count; i++)
        {
            QuestMarker marker = questMarkers[i];
            if (marker == null || marker.isPassed || marker.iconUI == null || marker.target == null) continue;

            float questProgress = Mathf.Clamp01((marker.target.position.x - startPoint.position.x) / totalDistance);
            float uiQuestProgress = totalDistance >= 0f ? questProgress : (1f - questProgress);
            float trackX = Mathf.Lerp(usableStartX, usableEndX, uiQuestProgress);
            float offsetY = (marker.targetIndex % 2 == 0) ? trackHeight * 0.13f : -trackHeight * 0.13f;

            marker.iconUI.sizeDelta = new Vector2(questIconSize, questIconSize);
            marker.iconUI.anchoredPosition = new Vector2(containerLeftOffsetInTrack + trackX, offsetY);
        }
    }

    private static bool IsSlotQuestCompleted(string sceneName, int targetIndex)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;

        switch (sceneName)
        {
            case "03_Pianemo":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Piaynemo)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("02_Piaynemo");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("04_Piaynemo");
                if (targetIndex == 2) return QuestJournalManager.HasCompletedQuestIDPersistent("05_Piaynemo");
                return false;

            case "04_Misool":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Misool)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("01_Misool");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("05_Misool");
                if (targetIndex == 2) return QuestJournalManager.HasCompletedQuestIDPersistent("08_Misool");
                return false;

            case "05_Arborek":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Arborek)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("02_Arborek");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("04_Arborek");
                if (targetIndex == 2) return QuestJournalManager.HasCompletedQuestIDPersistent("05_Arborek");
                return false;

            case "06_Sawinggrai":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Sawinggrai)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("01_Sawinggrai");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("03_Sawinggrai")
                    || QuestJournalManager.HasCompletedQuestIDPersistent("02_SawinggraiKembali");
                if (targetIndex == 2) return QuestJournalManager.HasCompletedQuestIDPersistent("05_Sawinggrai");
                return false;

            case "07_Friwen":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Friwen)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("01_Friwen");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("02_Friwen");
                if (targetIndex == 2) return QuestJournalManager.HasCompletedQuestIDPersistent("03_Friwen");
                return false;

            case "10_Gag":
                if (QuestJournalManager.IsIslandCompletedPersistent(IslandName.Gag)) return true;
                if (targetIndex == 0) return QuestJournalManager.HasCompletedQuestIDPersistent("01_Gag");
                if (targetIndex == 1) return QuestJournalManager.HasCompletedQuestIDPersistent("05_Gag")
                    || QuestJournalManager.HasCompletedQuestIDPersistent("07_Gag");
                return false;

            default:
                return false;
        }
    }

    private static bool IsMappedIslandScene(string sceneName)
    {
        return sceneName == "03_Pianemo"
            || sceneName == "04_Misool"
            || sceneName == "05_Arborek"
            || sceneName == "06_Sawinggrai"
            || sceneName == "07_Friwen"
            || sceneName == "10_Gag";
    }

    void CheckPassedQuests()
    {
        if (player == null || startPoint == null || endPoint == null) return;

        string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        bool useQuestCompletion = IsMappedIslandScene(activeSceneName);
        bool isMovingRight = endPoint.position.x >= startPoint.position.x;

        foreach (var marker in questMarkers)
        {
            if (marker.iconUI == null) continue;

            if (useQuestCompletion)
            {
                bool completed = IsSlotQuestCompleted(activeSceneName, marker.targetIndex);
                marker.isPassed = completed;
                if (marker.iconUI.gameObject.activeSelf == completed)
                {
                    marker.iconUI.gameObject.SetActive(!completed);
                }
                continue;
            }

            if (marker.isPassed) continue;

            bool passed = false;
            if (marker.target == null)
            {
                passed = true;
            }
            else if (isMovingRight)
            {
                passed = player.position.x >= marker.target.position.x;
            }
            else
            {
                passed = player.position.x <= marker.target.position.x;
            }

            if (passed)
            {
                marker.isPassed = true;
                if (marker.iconUI != null)
                {
                    Destroy(marker.iconUI.gameObject);
                }
            }
        }
    }
}
