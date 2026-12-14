using System;
using System.Collections;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace EndlessBattle.Core
{
    /// <summary>
    /// Lightweight app update checker for Android APK / standalone PC builds (e.g., itch.io).
    /// Queries a JSON endpoint once on MainMenu launch (supports itch.io wharf API `{"latest":"1.1.0"}`
    /// or custom `version.json` `{"latest":"1.1.0","url":"https://..."}`).
    /// Silently ignores empty URLs, offline states, or network errors.
    /// </summary>
    public class UpdateChecker : MonoBehaviour
    {
        private static bool hasCheckedThisSession;

        [Header("Update Endpoint (Leave empty until published)")]
        [Tooltip("e.g. https://itch.io/api/1/x/wharf/latest?target=user/game&channel_name=android OR https://raw.githubusercontent.com/.../version.json")]
        [SerializeField] private string versionCheckUrl = "";
        [SerializeField] private string defaultDownloadUrl = "";
        [SerializeField, Min(1)] private int requestTimeoutSeconds = 5;

        [Header("UI Transition")]
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.2f;

        private CanvasGroup popupGroup;
        private TextMeshProUGUI titleText;
        private TextMeshProUGUI bodyText;
        private TextMeshProUGUI downloadLabel;
        private TextMeshProUGUI laterLabel;
        private string resolvedVersion = "";
        private string resolvedUrl = "";
        private Coroutine fadeRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            hasCheckedThisSession = false;
        }

        private void Start()
        {
            if (hasCheckedThisSession) return;
            if (string.IsNullOrWhiteSpace(versionCheckUrl)) return;

            hasCheckedThisSession = true;
            StartCoroutine(CheckForUpdateRoutine());
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += RefreshLocalizedTexts;
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= RefreshLocalizedTexts;
        }

        private IEnumerator CheckForUpdateRoutine()
        {
            using (var req = UnityWebRequest.Get(versionCheckUrl.Trim()))
            {
                req.timeout = Mathf.Max(1, requestTimeoutSeconds);
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    yield break; // Silently ignore offline / network failures
                }

                string json = req.downloadHandler != null ? req.downloadHandler.text : null;
                if (string.IsNullOrWhiteSpace(json)) yield break;

                try
                {
                    var obj = JObject.Parse(json);
                    string latest = obj["latest"]?.ToString() ?? obj["version"]?.ToString();
                    string url = obj["url"]?.ToString() ?? obj["downloadUrl"]?.ToString();

                    if (!string.IsNullOrWhiteSpace(latest) && IsNewerVersion(latest, Application.version))
                    {
                        resolvedVersion = latest.Trim();
                        resolvedUrl = !string.IsNullOrWhiteSpace(url) ? url.Trim() : defaultDownloadUrl;
                        ShowPopup();
                    }
                }
                catch (Exception)
                {
                    // Silently ignore malformed remote JSON
                }
            }
        }

        public static bool IsNewerVersion(string remoteVersion, string currentVersion)
        {
            if (string.IsNullOrWhiteSpace(remoteVersion)) return false;

            string rClean = remoteVersion.Trim().TrimStart('v', 'V');
            string cClean = string.IsNullOrWhiteSpace(currentVersion) ? "0.0.0" : currentVersion.Trim().TrimStart('v', 'V');

            string[] rParts = rClean.Split('.');
            string[] cParts = cClean.Split('.');
            int maxLen = Mathf.Max(rParts.Length, cParts.Length);

            for (int i = 0; i < maxLen; i++)
            {
                int rVal = i < rParts.Length && int.TryParse(rParts[i], out int rv) ? rv : 0;
                int cVal = i < cParts.Length && int.TryParse(cParts[i], out int cv) ? cv : 0;
                if (rVal != cVal) return rVal > cVal;
            }
            return false;
        }

        private void ShowPopup()
        {
            EnsurePopupUI();
            RefreshLocalizedTexts();

            popupGroup.gameObject.SetActive(true);
            popupGroup.blocksRaycasts = true;
            popupGroup.interactable = true;
            StartFade(1f, deactivateAtEnd: false);
        }

        private void HidePopup()
        {
            if (popupGroup == null) return;
            popupGroup.blocksRaycasts = false;
            popupGroup.interactable = false;
            StartFade(0f, deactivateAtEnd: true);
        }

        private void OnDownloadClicked()
        {
            if (!string.IsNullOrWhiteSpace(resolvedUrl))
            {
                Application.OpenURL(resolvedUrl);
            }
            HidePopup();
        }

        private void RefreshLocalizedTexts()
        {
            if (popupGroup == null) return;
            if (titleText != null)
                titleText.text = LocalizationManager.Get("update.title", "CẬP NHẬT MỚI");
            if (bodyText != null)
                bodyText.text = LocalizationManager.Format("update.body", "Đã có phiên bản mới v{0}!\nTải bản mới để cài đè (giữ nguyên dữ liệu lưu).", resolvedVersion);
            if (downloadLabel != null)
                downloadLabel.text = LocalizationManager.Get("update.download", "Tải cập nhật");
            if (laterLabel != null)
                laterLabel.text = LocalizationManager.Get("update.later", "Để sau");
        }

        private void StartFade(float targetAlpha, bool deactivateAtEnd)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(targetAlpha, deactivateAtEnd));
        }

        private IEnumerator FadeRoutine(float targetAlpha, bool deactivateAtEnd)
        {
            float start = popupGroup.alpha;
            float dur = Mathf.Max(0.05f, fadeDuration);
            float t = 0f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                popupGroup.alpha = Mathf.Lerp(start, targetAlpha, Mathf.Clamp01(t / dur));
                yield return null;
            }
            popupGroup.alpha = targetAlpha;
            if (deactivateAtEnd) popupGroup.gameObject.SetActive(false);
            fadeRoutine = null;
        }

        private void EnsurePopupUI()
        {
            if (popupGroup != null) return;

            var canvas = FindAnyObjectByType<Canvas>();
            TMP_FontAsset sharedFont = canvas != null
                ? canvas.GetComponentInChildren<TextMeshProUGUI>(true)?.font
                : null;

            var root = new GameObject("UpdateCheckerPopup", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            if (canvas != null) root.transform.SetParent(canvas.transform, false);
            else root.transform.SetParent(transform, false);

            var rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            root.GetComponent<Image>().color = new Color(0.04f, 0.04f, 0.06f, 0.72f);

            popupGroup = root.GetComponent<CanvasGroup>();
            popupGroup.alpha = 0f;

            // Obsidian & Gold Card
            var card = new GameObject("Card", typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(root.transform, false);
            var cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(560f, 320f);
            card.GetComponent<Image>().color = new Color(0.086f, 0.078f, 0.110f, 0.98f);
            var cardOutline = card.GetComponent<Outline>();
            cardOutline.effectColor = new Color(0.82f, 0.64f, 0.28f, 0.95f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            titleText = CreateLabel(card.transform, "Title", sharedFont, 32f, FontStyles.Bold,
                new Color(1f, 0.90f, 0.62f, 1f), new Vector2(0f, 92f), new Vector2(500f, 52f));

            bodyText = CreateLabel(card.transform, "Body", sharedFont, 22f, FontStyles.Normal,
                new Color(0.90f, 0.88f, 0.84f, 1f), new Vector2(0f, 12f), new Vector2(490f, 96f));

            downloadLabel = CreateButton(card.transform, "DownloadBtn", sharedFont,
                new Color(0.68f, 0.45f, 0.14f, 1f), new Color(1f, 0.84f, 0.42f, 1f),
                new Vector2(-115f, -92f), new Vector2(210f, 64f), OnDownloadClicked);

            laterLabel = CreateButton(card.transform, "LaterBtn", sharedFont,
                new Color(0.18f, 0.16f, 0.22f, 1f), new Color(0.55f, 0.48f, 0.36f, 1f),
                new Vector2(115f, -92f), new Vector2(190f, 64f), HidePopup);
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string name, TMP_FontAsset font,
            float size, FontStyles style, Color color, Vector2 pos, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static TextMeshProUGUI CreateButton(Transform parent, string name, TMP_FontAsset font,
            Color bg, Color border, Vector2 pos, Vector2 sizeDelta, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sizeDelta;
            go.GetComponent<Image>().color = bg;
            var ol = go.GetComponent<Outline>();
            ol.effectColor = border;
            ol.effectDistance = new Vector2(2f, -2f);
            go.GetComponent<Button>().onClick.AddListener(onClick);

            var lbl = CreateLabel(go.transform, "Label", font, 22f, FontStyles.Bold,
                new Color(1f, 0.96f, 0.88f, 1f), Vector2.zero, sizeDelta - new Vector2(16f, 8f));
            return lbl;
        }
    }
}
