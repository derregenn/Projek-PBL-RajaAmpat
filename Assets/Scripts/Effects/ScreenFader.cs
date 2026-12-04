using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance;
    public static bool IsAnyFading { get; private set; }

    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeDuration = 1.0f;
    [SerializeField] private bool fadeInOnStart = true;

    private Coroutine currentFadeCoroutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        IsAnyFading = false;
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            IsAnyFading = false;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            IsAnyFading = false;
            Instance = null;
        }
    }

    public bool FadeInOnStart => fadeInOnStart;
    public float CurrentAlpha => canvasGroup != null ? canvasGroup.alpha : 0f;

    private void EnsureTopMostDuringFade()
    {
        if (canvasGroup == null) return;
        Canvas parentCanvas = canvasGroup.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            canvasGroup.transform.SetAsLastSibling();
        }
    }

    private void Start()
    {
        if (fadeInOnStart && canvasGroup != null)
        {
            EnsureGraphicOpaqueAlpha();
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = true;
            FadeIn();
        }
    }

    public void FadeOut()
    {
        EnsureGraphicOpaqueAlpha();
        StartFade(1f);
    }

    public void FadeIn()
    {
        EnsureGraphicOpaqueAlpha();
        StartFade(0f);
    }

    private void EnsureGraphicOpaqueAlpha()
    {
        if (canvasGroup == null) return;
        UnityEngine.UI.Graphic g = canvasGroup.GetComponent<UnityEngine.UI.Graphic>();
        if (g != null && g.color.a < 1f)
        {
            Color c = g.color;
            c.a = 1f;
            g.color = c;
        }
    }

    public void FadeOutAndLoadScene(string sceneName)
    {
        if (currentFadeCoroutine != null)
        {
            StopCoroutine(currentFadeCoroutine);
        }

        currentFadeCoroutine = StartCoroutine(FadeOutAndLoadSceneRoutine(sceneName));
    }

    private IEnumerator FadeOutAndLoadSceneRoutine(string sceneName)
    {
        yield return FadeRoutine(1f);
        SceneManager.LoadScene(sceneName);
    }

    // --- TAMBAHAN METHOD UNTUK COROUTINE INTERAL/EXTERNAL ---
    public IEnumerator FadeOutRoutine()
    {
        yield return FadeRoutine(1f);
    }

    public IEnumerator FadeInRoutine()
    {
        yield return FadeRoutine(0f);
    }

    private void StartFade(float targetAlpha)
    {
        if (currentFadeCoroutine != null)
        {
            StopCoroutine(currentFadeCoroutine);
        }

        currentFadeCoroutine = StartCoroutine(FadeRoutine(targetAlpha));
    }

    private IEnumerator FadeRoutine(float targetAlpha)
    {
        if (canvasGroup == null) yield break;

        IsAnyFading = true;

        if (targetAlpha > 0.5f)
        {
            EnsureTopMostDuringFade();
        }

        float startAlpha = canvasGroup.alpha;
        float elapsed = 0f;

        canvasGroup.blocksRaycasts = true;

        if (fadeDuration <= 0f)
        {
            canvasGroup.alpha = targetAlpha;
            if (targetAlpha >= 0.98f) QuestJournalManager.Instance?.HidePolaroidPopup();
            canvasGroup.blocksRaycasts = targetAlpha > 0.05f;
            IsAnyFading = targetAlpha > 0.05f;
            yield break;
        }

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01(elapsed / fadeDuration);
            canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.SmoothStep(0f, 1f, progress));
            yield return null;
        }

        canvasGroup.alpha = targetAlpha;
        if (targetAlpha >= 0.98f)
        {
            QuestJournalManager.Instance?.HidePolaroidPopup();
        }
        canvasGroup.blocksRaycasts = targetAlpha > 0.05f;
        IsAnyFading = targetAlpha > 0.05f;
    }
}