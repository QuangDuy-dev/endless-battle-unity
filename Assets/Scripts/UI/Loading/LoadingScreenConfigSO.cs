using TMPro;
using UnityEngine;

namespace EndlessBattle.UI.Loading
{
    /// <summary>
    /// Data-driven configuration for Startup Loading Screen and In-Game Scene Transitions.
    /// Zero hardcoded tips, timings, or sprite references in runtime logic.
    /// </summary>
    [CreateAssetMenu(fileName = "LoadingScreenConfig", menuName = "EndlessBattle/UI/Loading Screen Config")]
    public class LoadingScreenConfigSO : ScriptableObject
    {
        [Header("Timing & Animation (Unscaled Time)")]
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.25f;
        [SerializeField, Min(0.1f)] private float startupMinDisplayTime = 1.6f;
        [SerializeField, Min(0.1f)] private float transitionMinDisplayTime = 0.45f;
        [SerializeField, Min(1f)] private float indicatorFps = 8f;
        [SerializeField, Min(0.5f)] private float tipRotationInterval = 3.0f;
        [SerializeField] private bool requireTapToContinue = true;

        [Header("Text & Labels")]
        [SerializeField] private string startupTitle = "CHAINBOUND HERO";
        [SerializeField] private string startupSubtitle = "ENDLESS PIXEL";
        [SerializeField] private string loadingLabelFormat = "Đang tải... {0}%";
        [SerializeField] private string tapToContinuePrompt = "Nhấn bất kỳ để vào game";
        [SerializeField] private string transitionLabel = "Đang chuyển cảnh...";
        [SerializeField] private string[] tips =
        {
            "Mẹo: Kết hợp trang bị cùng hệ nguyên tố để kích hoạt Cộng Hưởng Nguyên Tố!",
            "Mẹo: Mở Sổ Tay để nâng cấp Thiên Phú và sắp xếp lại Túi Đồ chiến đấu.",
            "Mẹo: Boss Phụ Bản rơi Chìa Khóa và Rương báu theo độ khó bạn chọn.",
            "Mẹo: Vũ khí nặng có thời gian hồi chiêu dài hơn nhưng sát thương bùng nổ."
        };

        [Header("Visual Assets")]
        [SerializeField] private Sprite startupBackground;
        [SerializeField] private Material litBackdropMaterial;
        [SerializeField] private Sprite barFrameSprite;
        [SerializeField] private Sprite barFillSprite;
        [SerializeField] private Sprite[] indicatorFrames;
        [SerializeField] private TMP_FontAsset fontAsset;

        public float FadeDuration => Mathf.Max(0.05f, fadeDuration);
        public float StartupMinDisplayTime => Mathf.Max(0.1f, startupMinDisplayTime);
        public float TransitionMinDisplayTime => Mathf.Max(0.1f, transitionMinDisplayTime);
        public float IndicatorFps => Mathf.Max(1f, indicatorFps);
        public float TipRotationInterval => Mathf.Max(0.5f, tipRotationInterval);
        public bool RequireTapToContinue => requireTapToContinue;

        public string StartupTitle => startupTitle;
        public string StartupSubtitle => startupSubtitle;
        public string LoadingLabelFormat => string.IsNullOrEmpty(loadingLabelFormat) ? "{0}%" : loadingLabelFormat;
        public string TapToContinuePrompt => string.IsNullOrEmpty(tapToContinuePrompt) ? "Nhấn bất kỳ để vào game" : tapToContinuePrompt;
        public string TransitionLabel => transitionLabel;
        public string[] Tips => tips;

        public Sprite StartupBackground => startupBackground;
        public Material LitBackdropMaterial => litBackdropMaterial;
        public Sprite BarFrameSprite => barFrameSprite;
        public Sprite BarFillSprite => barFillSprite;
        public Sprite[] IndicatorFrames => indicatorFrames;
        public TMP_FontAsset FontAsset => fontAsset;

        public string GetRandomTip(ref int currentIndex)
        {
            if (tips == null || tips.Length == 0)
            {
                currentIndex = -1;
                return string.Empty;
            }

            if (tips.Length == 1)
            {
                currentIndex = 0;
                return tips[0];
            }

            int next = currentIndex < 0
                ? Random.Range(0, tips.Length)
                : (currentIndex + 1) % tips.Length;

            currentIndex = next;
            return tips[next];
        }
    }
}
