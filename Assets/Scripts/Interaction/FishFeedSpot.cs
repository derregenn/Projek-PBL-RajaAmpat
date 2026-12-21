using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class FishFeedSpot : MonoBehaviour
{
    [Header("Target Ikan untuk Titik Ini")]
    [Tooltip("Tarik objek ikan (BiotaMovement) yang akan datang ke titik ini")]
    public BiotaMovement targetFish;

    [Tooltip("Opsional: titik spesifik spawn umpan (jika kosong, memakai posisi objek ini)")]
    public Transform baitSpawnPoint;

    [Header("Indikator Blink Lingkaran")]
    [SerializeField] private bool showBlinkIndicator = true;
    [SerializeField] private Color indicatorColor = new Color(1f, 0.92f, 0.35f, 1f);
    [SerializeField] private string indicatorSortingLayer = "Environment";
    [SerializeField] private int indicatorSortingOrder = 95;
    [SerializeField, Min(0.1f)] private float pulseDuration = 1.4f;
    [SerializeField, Min(0.1f)] private float minRingScale = 0.8f;
    [SerializeField, Min(0.2f)] private float maxRingScale = 3.2f;
    [SerializeField, Min(0.1f)] private float coreScale = 1.15f;
    [SerializeField, Min(0.1f)] private float coreBlinkSpeed = 4.5f;

    public bool IsFed { get; private set; } = false;
    private FishFeedZone parentZone;

    private GameObject indicatorRoot;
    private SpriteRenderer ringRenderer;
    private SpriteRenderer coreRenderer;
    private float pulseTimer;

    private static Sprite cachedRingSprite;
    private static Sprite cachedCoreSprite;

    public void Initialize(FishFeedZone zone)
    {
        parentZone = zone;
        if (showBlinkIndicator && !IsFed)
        {
            EnsureIndicatorCreated();
            UpdateIndicatorVisibility();
        }
    }

    private void Start()
    {
        if (showBlinkIndicator && !IsFed)
        {
            EnsureIndicatorCreated();
            // Beri offset awal kecil agar animasi ketiga titik tidak terlalu seragam
            pulseTimer = Mathf.Abs(transform.position.x * 0.13f + transform.position.y * 0.07f) % pulseDuration;
        }
        UpdateIndicatorVisibility();
    }

    private void Update()
    {
        if (!showBlinkIndicator || IsFed || indicatorRoot == null || !indicatorRoot.activeSelf) return;

        // Sinkronkan posisi jika baitSpawnPoint bergerak
        indicatorRoot.transform.position = GetBaitPosition();

        // 1. Efek expanding ripple ring (sonar ping)
        pulseTimer += Time.deltaTime;
        float t = (pulseTimer % pulseDuration) / pulseDuration;
        float easedT = 1f - (1f - t) * (1f - t);

        if (ringRenderer != null)
        {
            float scale = Mathf.Lerp(minRingScale, maxRingScale, easedT);
            ringRenderer.transform.localScale = new Vector3(scale, scale, 1f);

            Color rc = indicatorColor;
            rc.a = (1f - t) * 0.9f;
            ringRenderer.color = rc;
        }

        // 2. Efek blink lembut pada lingkaran tengah
        if (coreRenderer != null)
        {
            float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * coreBlinkSpeed);
            float s = coreScale * Mathf.Lerp(0.85f, 1.15f, blink);
            coreRenderer.transform.localScale = new Vector3(s, s, 1f);

            Color cc = indicatorColor;
            cc.a = Mathf.Lerp(0.25f, 0.85f, blink);
            coreRenderer.color = cc;
        }
    }

    public Vector3 GetBaitPosition()
    {
        return baitSpawnPoint != null ? baitSpawnPoint.position : transform.position;
    }

    public void MarkAsFed()
    {
        IsFed = true;
        UpdateIndicatorVisibility();
    }

    private void OnEnable()
    {
        UpdateIndicatorVisibility();
    }

    private void OnDisable()
    {
        if (parentZone != null)
        {
            parentZone.NotifyPlayerExitedSpot(this);
        }
        if (indicatorRoot != null)
        {
            indicatorRoot.SetActive(false);
        }
    }

    private void UpdateIndicatorVisibility()
    {
        if (indicatorRoot != null)
        {
            indicatorRoot.SetActive(showBlinkIndicator && !IsFed && gameObject.activeInHierarchy);
        }
    }

    private void EnsureIndicatorCreated()
    {
        if (indicatorRoot != null) return;

        indicatorRoot = new GameObject("BaitBlinkIndicator");
        indicatorRoot.transform.SetParent(transform, false);
        indicatorRoot.transform.position = GetBaitPosition();

        // Layer 1: Lingkaran luar (expanding ring)
        GameObject ringObj = new GameObject("PulseRing");
        ringObj.transform.SetParent(indicatorRoot.transform, false);
        ringRenderer = ringObj.AddComponent<SpriteRenderer>();
        ringRenderer.sprite = GetOrCreateRingSprite();
        ringRenderer.sortingLayerName = indicatorSortingLayer;
        ringRenderer.sortingOrder = indicatorSortingOrder;
        ringRenderer.color = indicatorColor;

        // Layer 2: Titik lingkaran tengah (blinking core)
        GameObject coreObj = new GameObject("BlinkCore");
        coreObj.transform.SetParent(indicatorRoot.transform, false);
        coreRenderer = coreObj.AddComponent<SpriteRenderer>();
        coreRenderer.sprite = GetOrCreateCoreSprite();
        coreRenderer.sortingLayerName = indicatorSortingLayer;
        coreRenderer.sortingOrder = indicatorSortingOrder + 1;
        coreRenderer.color = indicatorColor;
    }

    private static Sprite GetOrCreateRingSprite()
    {
        if (cachedRingSprite != null) return cachedRingSprite;

        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        float outerRadius = size * 0.46f;
        float thickness = 8f;
        float innerRadius = outerRadius - thickness;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float outerAlpha = Mathf.Clamp01((outerRadius + 1.5f) - dist);
                float innerAlpha = Mathf.Clamp01(dist - (innerRadius - 1.5f));
                float alpha = outerAlpha * innerAlpha;
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        cachedRingSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedRingSprite;
    }

    private static Sprite GetOrCreateCoreSprite()
    {
        if (cachedCoreSprite != null) return cachedCoreSprite;

        const int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        Color[] pixels = new Color[size * size];
        float center = (size - 1) * 0.5f;
        float maxRadius = size * 0.45f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float t = Mathf.Clamp01(1f - dist / maxRadius);
                float alpha = t * t; // Falloff lembut ke tepi
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        cachedCoreSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return cachedCoreSprite;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !IsFed && parentZone != null)
        {
            parentZone.NotifyPlayerEnteredSpot(this);
        }
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.CompareTag("Player") && !IsFed && parentZone != null)
        {
            parentZone.NotifyPlayerEnteredSpot(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Player") && parentZone != null)
        {
            parentZone.NotifyPlayerExitedSpot(this);
        }
    }
}