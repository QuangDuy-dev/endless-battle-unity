using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.UI.Loading;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Persistent singleton handling asynchronous scene transitions and the initial startup loading screen.
    /// Uses Time.unscaledDeltaTime for all fades and indicator animations per Ironclad Rule #1.
    /// </summary>
    public class SceneTransitionManager : MonoBehaviour
    {
        private const string ResourcesOverlayPath = "UI/LoadingOverlay";

        public static SceneTransitionManager Instance { get; private set; }
        public static bool IsTransitioning => Instance != null && Instance.isTransitioning;

        private static bool hasShownStartupScreen;

        [Header("Configuration")]
        [SerializeField] private LoadingScreenConfigSO config;

        [Header("Overlay Root")]
        [SerializeField] private CanvasGroup overlayCanvasGroup;
        [SerializeField] private GameObject startupRoot;
        [SerializeField] private GameObject transitionRoot;

        [Header("Startup Loading UI")]
        [SerializeField] private CampfireBackdropRig campfireBackdropRig;
        [SerializeField] private RawImage startupBackgroundRawImage;
        [SerializeField] private AspectRatioFitter startupBackgroundAspectFitter;
        [SerializeField] private TextMeshProUGUI startupTitleText;
        [SerializeField] private TextMeshProUGUI startupSubtitleText;
        [SerializeField] private Image progressBarFrameImage;
        [SerializeField] private Image progressBarFillImage;
        [SerializeField] private TextMeshProUGUI progressPercentText;
        [SerializeField] private TextMeshProUGUI tipText;

        [Header("In-Game Transition UI")]
        [SerializeField] private Image transitionBackdropImage;
        [SerializeField] private Image transitionIndicatorImage;
        [SerializeField] private TextMeshProUGUI transitionLabelText;

        private Coroutine activeRoutine;
        private bool isTransitioning;
        private float indicatorTimer;
        private int indicatorFrameIndex;
        private int currentTipIndex = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            hasShownStartupScreen = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnInitialSceneLoaded()
        {
            var manager = EnsureInstance();
            if (!hasShownStartupScreen && manager != null)
            {
                hasShownStartupScreen = true;
                manager.PlayStartupLoading();
            }
        }

        public static SceneTransitionManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            var existing = FindAnyObjectByType<SceneTransitionManager>();
            if (existing != null)
            {
                Instance = existing;
                DontDestroyOnLoad(Instance.gameObject);
                return Instance;
            }

            var prefab = Resources.Load<GameObject>(ResourcesOverlayPath);
            if (prefab != null)
            {
                var go = Instantiate(prefab);
                go.name = "LoadingOverlay";
                Instance = go.GetComponent<SceneTransitionManager>();
                if (Instance == null)
                {
                    Instance = go.AddComponent<SceneTransitionManager>();
                }
                DontDestroyOnLoad(go);
                return Instance;
            }

            return CreateFallbackInstance();
        }

        public static void LoadScene(string sceneName)
        {
            var manager = EnsureInstance();
            if (manager == null)
            {
                Debug.LogWarning($"[SceneTransitionManager] Could not initialize manager; falling back to direct load for '{sceneName}'.");
                Time.timeScale = 1f;
                SceneManager.LoadScene(sceneName);
                return;
            }

            manager.StartSceneTransition(sceneName);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (overlayCanvasGroup != null)
            {
                overlayCanvasGroup.alpha = 0f;
                overlayCanvasGroup.blocksRaycasts = false;
                overlayCanvasGroup.interactable = false;
            }
            if (startupRoot != null) startupRoot.SetActive(false);
            if (transitionRoot != null) transitionRoot.SetActive(false);
            if (campfireBackdropRig != null) campfireBackdropRig.SetRigActive(false);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += ApplyLocalization;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= ApplyLocalization;
        }

        private void ApplyLocalization()
        {
            if (startupTitleText != null)
            {
                startupTitleText.text = LocalizationManager.Get("loading.title", config != null && !string.IsNullOrEmpty(config.StartupTitle) ? config.StartupTitle : "ENDLESS BATTLE");
            }
            if (startupSubtitleText != null)
            {
                startupSubtitleText.text = LocalizationManager.Get("loading.subtitle", config != null && !string.IsNullOrEmpty(config.StartupSubtitle) ? config.StartupSubtitle : "ENDLESS PIXEL");
            }
            if (transitionLabelText != null)
            {
                transitionLabelText.text = LocalizationManager.Get("loading.transition_label", config != null && !string.IsNullOrEmpty(config.TransitionLabel) ? config.TransitionLabel : "Đang chuyển cảnh...");
            }
        }

        public void PlayStartupLoading()
        {
            if (isTransitioning) return;
            if (activeRoutine != null) StopCoroutine(activeRoutine);
            activeRoutine = StartCoroutine(StartupLoadingRoutine());
        }

        public void StartSceneTransition(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName))
            {
                Debug.LogWarning("[SceneTransitionManager] LoadScene called with empty scene name.");
                return;
            }

            if (isTransitioning && activeRoutine != null)
            {
                // Allow interrupting startup screen if user/test triggers immediate scene load,
                // otherwise ignore duplicate transition requests.
                if (startupRoot != null && startupRoot.activeSelf)
                {
                    StopCoroutine(activeRoutine);
                    if (campfireBackdropRig != null) campfireBackdropRig.SetRigActive(false);
                    isTransitioning = false;
                }
                else
                {
                    return;
                }
            }

            Time.timeScale = 1f;
            activeRoutine = StartCoroutine(LoadSceneAsyncRoutine(sceneName));
        }

        private IEnumerator StartupLoadingRoutine()
        {
            isTransitioning = true;
            ApplyConfigVisuals();

            if (startupRoot != null) startupRoot.SetActive(true);
            if (transitionRoot != null) transitionRoot.SetActive(false);
            if (campfireBackdropRig != null) campfireBackdropRig.SetRigActive(true);

            SetOverlayBlocking(true, 1f);

            float minTime = config != null ? config.StartupMinDisplayTime : 1.5f;
            float fadeDuration = config != null ? config.FadeDuration : 0.25f;
            float tipInterval = config != null ? config.TipRotationInterval : 3.0f;
            string defaultLabelFmt = config != null ? config.LoadingLabelFormat : "{0}%";
            string labelFmt = LocalizationManager.Get("loading.percent_format", defaultLabelFmt);

            RefreshTipText();

            float elapsed = 0f;
            float tipTimer = 0f;

            while (elapsed < minTime)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                tipTimer += dt;

                if (tipTimer >= tipInterval)
                {
                    tipTimer = 0f;
                    RefreshTipText();
                }

                float t = Mathf.Clamp01(elapsed / minTime);
                float visualProgress = Mathf.SmoothStep(0f, 1f, t);
                SetStartupProgress(visualProgress, labelFmt);

                yield return null;
            }

            SetStartupProgress(1f, labelFmt);

            bool requireTap = config == null || config.RequireTapToContinue;
            if (requireTap)
            {
                if (progressPercentText != null)
                {
                    string fallbackPrompt = config != null ? config.TapToContinuePrompt : "Nhấn bất kỳ để vào game";
                    progressPercentText.text = LocalizationManager.Get("loading.tap_to_continue", fallbackPrompt);
                }

                float holdGuard = 0.15f;
                float pulseTime = 0f;
                while (true)
                {
                    float dt = Time.unscaledDeltaTime;
                    holdGuard -= dt;
                    pulseTime += dt;
                    tipTimer += dt;

                    if (tipTimer >= tipInterval)
                    {
                        tipTimer = 0f;
                        RefreshTipText();
                    }

                    if (progressPercentText != null)
                    {
                        float pulse = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(pulseTime * 3.5f));
                        progressPercentText.alpha = pulse;
                    }

                    if (holdGuard <= 0f && WasAnyContinueInputPressed())
                    {
                        break;
                    }

                    yield return null;
                }

                if (progressPercentText != null)
                {
                    progressPercentText.alpha = 1f;
                }
            }

            yield return FadeCanvasGroup(1f, 0f, fadeDuration, animateIndicator: false);

            SetOverlayBlocking(false, 0f);
            if (campfireBackdropRig != null) campfireBackdropRig.SetRigActive(false);
            if (startupRoot != null) startupRoot.SetActive(false);
            isTransitioning = false;
            activeRoutine = null;
        }

        private static bool WasAnyContinueInputPressed()
        {
            if (Pointer.current != null && Pointer.current.press.wasPressedThisFrame)
                return true;

            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                return true;

            if (Gamepad.current != null &&
                (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.startButton.wasPressedThisFrame))
                return true;

            return false;
        }

        private IEnumerator LoadSceneAsyncRoutine(string sceneName)
        {
            isTransitioning = true;
            Time.timeScale = 1f;
            ApplyConfigVisuals();

            if (startupRoot != null) startupRoot.SetActive(false);
            if (transitionRoot != null) transitionRoot.SetActive(true);

            indicatorTimer = 0f;
            indicatorFrameIndex = 0;
            ApplyCurrentIndicatorFrame();

            float fadeDuration = config != null ? config.FadeDuration : 0.25f;
            float minTime = config != null ? config.TransitionMinDisplayTime : 0.45f;

            float startAlpha = overlayCanvasGroup != null ? overlayCanvasGroup.alpha : 0f;
            SetOverlayBlocking(true, startAlpha);
            yield return FadeCanvasGroup(startAlpha, 1f, fadeDuration, animateIndicator: true);

            AsyncOperation loadOp = SceneManager.LoadSceneAsync(sceneName);
            if (loadOp == null)
            {
                Debug.LogError($"[SceneTransitionManager] SceneManager.LoadSceneAsync failed for '{sceneName}'.");
                yield return FadeCanvasGroup(1f, 0f, fadeDuration, animateIndicator: false);
                SetOverlayBlocking(false, 0f);
                if (transitionRoot != null) transitionRoot.SetActive(false);
                isTransitioning = false;
                activeRoutine = null;
                yield break;
            }

            loadOp.allowSceneActivation = false;
            float elapsed = 0f;

            while (!loadOp.isDone)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                UpdateIndicatorAnimation(dt);

                if (loadOp.progress >= 0.9f && elapsed >= minTime)
                {
                    loadOp.allowSceneActivation = true;
                }

                yield return null;
            }

            Time.timeScale = 1f;

            yield return FadeCanvasGroup(1f, 0f, fadeDuration, animateIndicator: true);

            SetOverlayBlocking(false, 0f);
            if (transitionRoot != null) transitionRoot.SetActive(false);
            isTransitioning = false;
            activeRoutine = null;
        }

        private IEnumerator FadeCanvasGroup(float fromAlpha, float toAlpha, float duration, bool animateIndicator)
        {
            if (overlayCanvasGroup == null) yield break;

            float safeDuration = Mathf.Max(0.01f, duration);
            float elapsed = 0f;
            overlayCanvasGroup.alpha = fromAlpha;

            while (elapsed < safeDuration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                if (animateIndicator)
                {
                    UpdateIndicatorAnimation(dt);
                }

                overlayCanvasGroup.alpha = Mathf.Lerp(fromAlpha, toAlpha, Mathf.Clamp01(elapsed / safeDuration));
                yield return null;
            }

            overlayCanvasGroup.alpha = toAlpha;
        }

        private void ApplyConfigVisuals()
        {
            if (config == null) return;

            if (campfireBackdropRig != null)
            {
                campfireBackdropRig.Configure(
                    startupBackgroundRawImage,
                    startupBackgroundAspectFitter,
                    config.StartupBackground,
                    config.LitBackdropMaterial);
            }

            if (progressBarFrameImage != null && config.BarFrameSprite != null)
            {
                progressBarFrameImage.sprite = config.BarFrameSprite;
            }

            if (progressBarFillImage != null && config.BarFillSprite != null)
            {
                progressBarFillImage.sprite = config.BarFillSprite;
            }

            ApplyLocalization();

            if (config.FontAsset != null)
            {
                ApplyFontIfSet(startupTitleText, config.FontAsset);
                ApplyFontIfSet(startupSubtitleText, config.FontAsset);
                ApplyFontIfSet(progressPercentText, config.FontAsset);
                ApplyFontIfSet(tipText, config.FontAsset);
                ApplyFontIfSet(transitionLabelText, config.FontAsset);
            }
        }

        private static void ApplyFontIfSet(TextMeshProUGUI label, TMP_FontAsset font)
        {
            if (label != null && font != null && label.font != font)
            {
                label.font = font;
            }
        }

        private void SetStartupProgress(float progress01, string labelFmt)
        {
            if (progressBarFillImage != null)
            {
                progressBarFillImage.fillAmount = Mathf.Clamp01(progress01);
            }

            if (progressPercentText != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(progress01) * 100f);
                progressPercentText.text = string.Format(labelFmt, pct);
            }
        }

        private void RefreshTipText()
        {
            if (tipText == null || config == null) return;
            tipText.text = config.GetRandomTip(ref currentTipIndex);
        }

        private void UpdateIndicatorAnimation(float unscaledDt)
        {
            if (config == null || config.IndicatorFrames == null || config.IndicatorFrames.Length == 0)
            {
                return;
            }

            float frameDuration = 1f / config.IndicatorFps;
            indicatorTimer += unscaledDt;
            while (indicatorTimer >= frameDuration)
            {
                indicatorTimer -= frameDuration;
                indicatorFrameIndex = (indicatorFrameIndex + 1) % config.IndicatorFrames.Length;
                ApplyCurrentIndicatorFrame();
            }
        }

        private void ApplyCurrentIndicatorFrame()
        {
            if (transitionIndicatorImage == null || config == null || config.IndicatorFrames == null || config.IndicatorFrames.Length == 0)
            {
                return;
            }

            int idx = Mathf.Clamp(indicatorFrameIndex, 0, config.IndicatorFrames.Length - 1);
            transitionIndicatorImage.sprite = config.IndicatorFrames[idx];
        }

        private void SetOverlayBlocking(bool blocking, float alpha)
        {
            if (overlayCanvasGroup == null) return;
            overlayCanvasGroup.alpha = alpha;
            overlayCanvasGroup.blocksRaycasts = blocking;
            overlayCanvasGroup.interactable = blocking;
        }

        private static SceneTransitionManager CreateFallbackInstance()
        {
            var go = new GameObject("LoadingOverlay_Fallback");
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 1f;

            go.AddComponent<GraphicRaycaster>();

            var cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            cg.interactable = false;

            var bgGo = new GameObject("FallbackFade");
            bgGo.transform.SetParent(go.transform, false);
            var rt = bgGo.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = bgGo.AddComponent<Image>();
            img.color = new Color(0.04f, 0.04f, 0.06f, 1f);

            var mgr = go.AddComponent<SceneTransitionManager>();
            mgr.overlayCanvasGroup = cg;
            mgr.transitionRoot = bgGo;
            mgr.transitionBackdropImage = img;
            Instance = mgr;
            DontDestroyOnLoad(go);
            return mgr;
        }
    }
}
