using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using EndlessBattle.Core;

namespace EndlessBattle.UI.HUD
{
    /// <summary>
    /// Lightweight 2-step first-run onboarding (FTUE) tooltip pointing toward BOOK then DUNGEONS.
    /// Persists completion in PlayerPrefs ("EndlessBattle_FTUE_Done"), uses smooth unscaledDeltaTime fade,
    /// and localizes cleanly in VI/EN via LocalizationManager.
    /// </summary>
    public class FtueOnboardingOverlay : MonoBehaviour
    {
        public const string PrefsKeyDone = "EndlessBattle_FTUE_Done";

        [Header("Optional Pre-Wired References (Auto-built if null)")]
        [SerializeField] private CanvasGroup rootCanvasGroup;
        [SerializeField] private RectTransform cardTransform;
        [SerializeField] private RectTransform pointerTransform;
        [SerializeField] private TextMeshProUGUI messageText;
        [SerializeField] private Button nextButton;
        [SerializeField] private TextMeshProUGUI nextButtonLabel;
        [SerializeField] private Button skipButton;
        [SerializeField] private TextMeshProUGUI skipButtonLabel;

        [Header("Target Buttons (Optional; auto-resolved by name if null)")]
        [SerializeField] private RectTransform bookButtonTarget;
        [SerializeField] private RectTransform dungeonButtonTarget;

        [Header("Timing")]
        [SerializeField] private float fadeDuration = 0.22f;

        private int currentStep;
        private bool isShowing;
        private Coroutine fadeRoutine;
        private float bobTimer;
        private Vector2 pointerBasePos;

        public int CurrentStep => currentStep;
        public bool IsShowing => isShowing;

        private void Awake()
        {
            if (PlayerPrefs.GetInt(PrefsKeyDone, 0) == 1)
            {
                if (rootCanvasGroup != null)
                {
                    rootCanvasGroup.alpha = 0f;
                    rootCanvasGroup.blocksRaycasts = false;
                    rootCanvasGroup.interactable = false;
                }
                return;
            }

            EnsureUI();
        }

        private void Start()
        {
            if (PlayerPrefs.GetInt(PrefsKeyDone, 0) == 1) return;
            ShowStep(0);
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += RefreshText;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshText;
        }

        private void Update()
        {
            if (!isShowing || pointerTransform == null) return;
            bobTimer += Time.unscaledDeltaTime * 5f;
            pointerTransform.anchoredPosition = pointerBasePos + new Vector2(0f, Mathf.Sin(bobTimer) * 7f);
        }

        public void ResetAndShow()
        {
            PlayerPrefs.DeleteKey(PrefsKeyDone);
            PlayerPrefs.Save();
            EnsureUI();
            ShowStep(0);
        }

        public void ShowStep(int stepIndex)
        {
            EnsureUI();
            currentStep = Mathf.Clamp(stepIndex, 0, 1);
            isShowing = true;
            RefreshText();
            PositionPointerForStep(currentStep);

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = true;
                rootCanvasGroup.interactable = true;
                StartFade(1f);
            }
        }

        public void OnClickNext()
        {
            if (!isShowing) return;
            if (currentStep == 0)
            {
                ShowStep(1);
            }
            else
            {
                CompleteAndHide();
            }
        }

        public void OnClickSkip()
        {
            if (!isShowing) return;
            CompleteAndHide();
        }

        private void CompleteAndHide()
        {
            isShowing = false;
            PlayerPrefs.SetInt(PrefsKeyDone, 1);
            PlayerPrefs.Save();

            if (rootCanvasGroup != null)
            {
                rootCanvasGroup.blocksRaycasts = false;
                rootCanvasGroup.interactable = false;
                StartFade(0f);
            }
        }

        private void RefreshText()
        {
            if (messageText != null)
            {
                messageText.text = currentStep == 0
                    ? LocalizationManager.Get("ftue.step1_book", "Mở Sổ Tay để nâng cấp Thiên Phú & lắp trang bị!")
                    : LocalizationManager.Get("ftue.step2_dungeon", "Thử sức Phụ Bản để săn Boss và nhận Rương!");
            }

            if (nextButtonLabel != null)
            {
                nextButtonLabel.text = currentStep == 0
                    ? LocalizationManager.Get("ftue.next", "Tiếp")
                    : LocalizationManager.Get("ftue.done", "Đã hiểu");
            }

            if (skipButtonLabel != null)
            {
                skipButtonLabel.text = LocalizationManager.Get("ftue.skip", "Bỏ qua");
            }
        }

        private void PositionPointerForStep(int step)
        {
            if (pointerTransform == null) return;
            ResolveTargets();

            // Anchor pointer proportionally along the bottom edge of the card
            float anchorX = step == 0 ? 0.72f : 0.28f;
            pointerTransform.anchorMin = new Vector2(anchorX, 0f);
            pointerTransform.anchorMax = new Vector2(anchorX, 0f);
            pointerBasePos = new Vector2(0f, -20f);
            pointerTransform.anchoredPosition = pointerBasePos;
        }

        private void ResolveTargets()
        {
            if (bookButtonTarget == null)
            {
                var t = FindSiblingByName("SingleMenuButton");
                if (t != null) bookButtonTarget = t.GetComponent<RectTransform>();
            }
            if (dungeonButtonTarget == null)
            {
                var t = FindSiblingByName("DungeonMenuButton");
                if (t != null) dungeonButtonTarget = t.GetComponent<RectTransform>();
            }
        }

        private Transform FindSiblingByName(string objName)
        {
            Transform parent = transform.parent != null ? transform.parent : transform;
            return parent.Find(objName);
        }

        private void StartFade(float targetAlpha)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha));
        }

        private IEnumerator FadeRoutine(float targetAlpha)
        {
            if (rootCanvasGroup == null) yield break;
            float startAlpha = rootCanvasGroup.alpha;
            float dur = Mathf.Max(0.05f, fadeDuration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                rootCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, Mathf.Clamp01(t / dur));
                yield return null;
            }
            rootCanvasGroup.alpha = targetAlpha;
            fadeRoutine = null;
        }

        private void EnsureUI()
        {
            if (rootCanvasGroup != null && cardTransform != null && messageText != null)
            {
                WireButtons();
                return;
            }

            // Inherit font from any existing HUD TMP text so Vietnamese diacritics always render cleanly
            TMP_FontAsset sharedFont = null;
            var rootCanvas = GetComponentInParent<Canvas>();
            if (rootCanvas != null)
            {
                var anyTmp = rootCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
                if (anyTmp != null) sharedFont = anyTmp.font;
            }

            // IMPORTANT: Never use HUDCanvas's own CanvasGroup for fading FTUE,
            // otherwise dismissing FTUE hides the entire game HUD (Top bar, Chain, BOOK, DUNGEONS)!
            var hostCg = GetComponent<CanvasGroup>();
            if (hostCg != null)
            {
                hostCg.alpha = 1f;
                hostCg.blocksRaycasts = true;
                hostCg.interactable = true;
            }

            var containerGo = new GameObject("FtueOverlayContainer", typeof(RectTransform), typeof(CanvasGroup));
            containerGo.transform.SetParent(transform, false);
            containerGo.transform.SetAsLastSibling();
            var containerRt = containerGo.GetComponent<RectTransform>();
            containerRt.anchorMin = Vector2.zero;
            containerRt.anchorMax = Vector2.one;
            containerRt.offsetMin = Vector2.zero;
            containerRt.offsetMax = Vector2.zero;

            rootCanvasGroup = containerGo.GetComponent<CanvasGroup>();
            rootCanvasGroup.alpha = 0f;
            rootCanvasGroup.blocksRaycasts = false;
            rootCanvasGroup.interactable = false;

            // Responsive portrait card anchored cleanly above the bottom BOOK / DUNGEONS bar
            var cardGo = new GameObject("FtueTooltipCard", typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(containerGo.transform, false);
            cardTransform = cardGo.GetComponent<RectTransform>();
            cardTransform.anchorMin = new Vector2(0.06f, 0.13f);
            cardTransform.anchorMax = new Vector2(0.94f, 0.27f);
            cardTransform.offsetMin = Vector2.zero;
            cardTransform.offsetMax = Vector2.zero;

            var cardImg = cardGo.GetComponent<Image>();
            cardImg.color = new Color(0.08f, 0.08f, 0.11f, 0.94f);
            var outline = cardGo.GetComponent<Outline>();
            outline.effectColor = new Color(0.90f, 0.72f, 0.29f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);

            // Message text
            var msgGo = new GameObject("MessageText", typeof(RectTransform), typeof(TextMeshProUGUI));
            msgGo.transform.SetParent(cardGo.transform, false);
            var msgRt = msgGo.GetComponent<RectTransform>();
            msgRt.anchorMin = new Vector2(0.05f, 0.40f);
            msgRt.anchorMax = new Vector2(0.95f, 0.92f);
            msgRt.offsetMin = Vector2.zero;
            msgRt.offsetMax = Vector2.zero;
            messageText = msgGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) messageText.font = sharedFont;
            messageText.fontSize = 26f;
            messageText.color = new Color(1f, 0.95f, 0.84f, 1f);
            messageText.alignment = TextAlignmentOptions.MidlineLeft;
            messageText.textWrappingMode = TextWrappingModes.Normal;

            // Skip button (left)
            skipButton = CreateSmallButton("SkipButton", cardGo.transform, sharedFont,
                new Vector2(0.05f, 0.08f), new Vector2(0.42f, 0.34f),
                new Color(0.20f, 0.20f, 0.25f, 1f), new Color(0.82f, 0.80f, 0.76f, 1f), out skipButtonLabel);

            // Next / Got it button (right)
            nextButton = CreateSmallButton("NextButton", cardGo.transform, sharedFont,
                new Vector2(0.58f, 0.08f), new Vector2(0.95f, 0.34f),
                new Color(0.85f, 0.65f, 0.20f, 1f), new Color(0.12f, 0.08f, 0.03f, 1f), out nextButtonLabel);

            // Downward pointer arrow beneath the card
            var ptrGo = new GameObject("PointerArrow", typeof(RectTransform), typeof(TextMeshProUGUI));
            ptrGo.transform.SetParent(cardGo.transform, false);
            pointerTransform = ptrGo.GetComponent<RectTransform>();
            pointerTransform.anchorMin = new Vector2(0.72f, 0f);
            pointerTransform.anchorMax = new Vector2(0.72f, 0f);
            pointerTransform.pivot = new Vector2(0.5f, 0.5f);
            pointerTransform.sizeDelta = new Vector2(64f, 44f);
            pointerBasePos = new Vector2(0f, -20f);
            pointerTransform.anchoredPosition = pointerBasePos;

            var ptrTmp = ptrGo.GetComponent<TextMeshProUGUI>();
            if (sharedFont != null) ptrTmp.font = sharedFont;
            ptrTmp.text = "▼";
            ptrTmp.fontSize = 36f;
            ptrTmp.color = new Color(1f, 0.82f, 0.34f, 1f);
            ptrTmp.alignment = TextAlignmentOptions.Center;
            ptrTmp.raycastTarget = false;

            WireButtons();
        }

        private static Button CreateSmallButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color bgColor,
            Color txtColor,
            out TextMeshProUGUI label)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var img = go.GetComponent<Image>();
            img.color = bgColor;
            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.92f, 0.76f, 0.34f, 0.65f);
            outline.effectDistance = new Vector2(1f, -1f);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(6f, 2f);
            lrt.offsetMax = new Vector2(-6f, -2f);

            label = lblGo.GetComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = 22f;
            label.fontStyle = FontStyles.Bold;
            label.color = txtColor;
            label.alignment = TextAlignmentOptions.Center;

            return go.GetComponent<Button>();
        }

        private void WireButtons()
        {
            if (nextButton != null)
            {
                nextButton.onClick.RemoveListener(OnClickNext);
                nextButton.onClick.AddListener(OnClickNext);
            }
            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(OnClickSkip);
                skipButton.onClick.AddListener(OnClickSkip);
            }
        }
    }
}
