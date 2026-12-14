using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.Core;
using EndlessBattle.Core.Enums;
using EndlessBattle.Data.Save;
using EndlessBattle.Data.ScriptableObjects.Progression;
using EndlessBattle.Persistence;
using EndlessBattle.Progression.Inventory;
using EndlessBattle.Progression.Player;
using EndlessBattle.Progression.Waves;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Windows
{
    /// <summary>
    /// In-game 'PHỤ BẢN' (Dungeon Banner Selector) modal anchored next to the Spellbook button.
    /// 2-View Data-Driven UX:
    /// - View 1 (bannerListSection): Dynamically spawns 1 clickable banner card per Dungeon RoundDataSO (N dungeons).
    /// - View 2 (populatedDetailsSection): Shows selected dungeon details, 4 Lv30/60/90/120 tiers,
    ///   prerequisites, rewards, 'VÀO PHỤ BẢN', and 'QUAY LẠI' button back to View 1.
    /// When 0 Dungeon assets exist, shows emptyStateText only.
    /// </summary>
    public class DungeonMenuUI : MonoBehaviour
    {
        [Header("Trigger & Modal Root")]
        [SerializeField] private Button openDungeonButton;
        [SerializeField] private GameObject modalRoot;
        [SerializeField] private Button closeButton;

        [Header("Section Containers (2-View Data-Driven)")]
        [SerializeField] private GameObject bannerListSection;
        [SerializeField] private GameObject populatedDetailsSection;
        [SerializeField] private TextMeshProUGUI emptyStateText;

        [Header("View 1: Dynamic N-Banner List")]
        [SerializeField] private Transform listContainer;
        [SerializeField] private Button bannerItemTemplate;

        [Header("View 2: Dungeon Details")]
        [SerializeField] private Button backToListButton;
        [SerializeField] private TextMeshProUGUI dungeonTitleText;
        [SerializeField] private TextMeshProUGUI dungeonDescText;
        [SerializeField] private TextMeshProUGUI conditionStatusText;
        [SerializeField] private TextMeshProUGUI rewardInfoText;
        [SerializeField] private TextMeshProUGUI feedbackText;

        [Header("4 Difficulty Tier Buttons (Lv30 / Lv60 / Lv90 / Lv120)")]
        [SerializeField] private Button[] difficultyButtons = new Button[4];
        [SerializeField] private TextMeshProUGUI[] difficultyLabels = new TextMeshProUGUI[4];

        [Header("Enter / Exit Actions")]
        [SerializeField] private Button enterDungeonButton;
        [SerializeField] private Button exitDungeonButton;

        private readonly List<RoundDataSO> dungeonRounds = new List<RoundDataSO>();
        private readonly List<Button> spawnedBanners = new List<Button>();
        private static Sprite cachedGradientScrimSprite;
        private static readonly Color[] TierAccentPalette =
        {
            new Color(0.788f, 0.592f, 0.298f, 1f), // Tier I: Warm Bronze #C9974C
            new Color(0.439f, 0.710f, 1.000f, 1f), // Tier II: Arcane Silver-Blue #70B5FF
            new Color(1.000f, 0.420f, 0.341f, 1f), // Tier III: Crimson-Gold #FF6B57
            new Color(0.720f, 0.520f, 1.000f, 1f)  // Tier IV+: Royal Amethyst
        };
        private int selectedDungeonIndex = 0;
        private DungeonDifficultyTier selectedDifficulty = DungeonDifficultyTier.Easy_Lv30;
        private ISaveService saveService;

        private EndlessBattleSceneController sceneController;
        private RoundManager roundManager;
        private PlayerProgression playerProgression;
        private InventoryManager inventoryManager;
        private bool pausedByModal = false;

        public IReadOnlyList<RoundDataSO> DungeonRounds => dungeonRounds;
        public IReadOnlyList<Button> SpawnedBanners => spawnedBanners;
        public bool IsBannerListVisible => bannerListSection != null && bannerListSection.activeSelf;
        public bool IsDetailsVisible => populatedDetailsSection != null && populatedDetailsSection.activeSelf;

        private void Awake()
        {
            saveService = new LocalJsonSaveService();
            LoadDungeonAssets();

            if (openDungeonButton != null) openDungeonButton.onClick.AddListener(OpenModal);
            if (closeButton != null) closeButton.onClick.AddListener(CloseModal);
            if (backToListButton != null) backToListButton.onClick.AddListener(ShowBannerListView);
            if (enterDungeonButton != null) enterDungeonButton.onClick.AddListener(OnClickEnterDungeon);
            if (exitDungeonButton != null) exitDungeonButton.onClick.AddListener(OnClickExitDungeon);

            if (bannerItemTemplate != null)
            {
                bannerItemTemplate.gameObject.SetActive(false);
            }

            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                int tierIdx = i;
                if (difficultyButtons[i] != null)
                {
                    difficultyButtons[i].onClick.AddListener(() => SelectDifficulty((DungeonDifficultyTier)tierIdx));
                }
            }

            if (modalRoot != null) modalRoot.SetActive(false);
        }

        public void Bind(
            EndlessBattleSceneController controller,
            RoundManager rm,
            PlayerProgression progression,
            InventoryManager inventory)
        {
            sceneController = controller;
            roundManager = rm;
            playerProgression = progression;
            inventoryManager = inventory;
        }

        /// <summary>
        /// Allows EditMode tests or custom callers to inject a list of Dungeon RoundDataSO assets directly.
        /// </summary>
        public void SetDungeonRoundsForTesting(IReadOnlyList<RoundDataSO> rounds)
        {
            dungeonRounds.Clear();
            if (rounds != null)
            {
                for (int i = 0; i < rounds.Count; i++)
                {
                    if (rounds[i] != null) dungeonRounds.Add(rounds[i]);
                }
            }
        }

        private void LoadDungeonAssets()
        {
            dungeonRounds.Clear();
            var allRounds = Resources.LoadAll<RoundDataSO>("GameData");
            if (allRounds != null)
            {
                for (int i = 0; i < allRounds.Length; i++)
                {
                    if (allRounds[i] != null && allRounds[i].RoundMode == RoundModeType.Dungeon)
                    {
                        dungeonRounds.Add(allRounds[i]);
                    }
                }
            }
            dungeonRounds.Sort((a, b) => string.Compare(a.RoundId, b.RoundId, StringComparison.Ordinal));
        }

        public void OpenModal(bool reloadFromResources = true)
        {
            if (reloadFromResources)
            {
                LoadDungeonAssets();
            }
            if (modalRoot != null) modalRoot.SetActive(true);
            if (feedbackText != null) feedbackText.text = string.Empty;

            if (Time.timeScale > 0f)
            {
                Time.timeScale = 0f;
                pausedByModal = true;
            }

            if (Application.isPlaying)
            {
                ProceduralAudioService.Instance.PlayBookOpen();
                ProceduralAudioService.Instance.SetModalDuck(true);
            }

            RebuildBannerList();
            ShowBannerListView();
        }

        public void OpenModal() => OpenModal(true);

        public void CloseModal()
        {
            if (modalRoot != null) modalRoot.SetActive(false);
            if (pausedByModal)
            {
                Time.timeScale = 1f;
                pausedByModal = false;
            }
            if (Application.isPlaying)
            {
                ProceduralAudioService.Instance.SetModalDuck(false);
                ProceduralAudioService.Instance.PlayClick();
            }
        }

        private void OnEnable()
        {
            LocalizationManager.OnLanguageChanged += ApplyLocalization;
            ApplyLocalization();
        }

        private void OnDisable()
        {
            LocalizationManager.OnLanguageChanged -= ApplyLocalization;
            if (Application.isPlaying && ProceduralAudioService.HasInstance)
            {
                ProceduralAudioService.Instance.SetModalDuck(false);
            }
        }

        public void ApplyLocalization()
        {
            ApplyObsidianModalTheme();

            if (modalRoot != null)
            {
                var header = modalRoot.transform.Find("DungeonPopupFrame/DungeonHeaderTitle") ?? modalRoot.transform.Find("DungeonHeaderTitle");
                if (header != null)
                {
                    var tmp = header.GetComponent<TextMeshProUGUI>() ?? header.GetComponentInChildren<TextMeshProUGUI>(true);
                    if (tmp != null) tmp.text = LocalizationManager.Get("dungeon.title", "CHỌN PHỤ BẢN");
                }
            }

            SetButtonLabel(backToListButton, LocalizationManager.Get("dungeon.back_button", "QUAY LẠI"));
            SetButtonLabel(enterDungeonButton, LocalizationManager.Get("dungeon.enter_button", "VÀO PHỤ BẢN"));
            SetButtonLabel(exitDungeonButton, LocalizationManager.Get("dungeon.exit_button", "THOÁT PHỤ BẢN"));

            if (modalRoot != null && modalRoot.activeSelf)
            {
                RebuildBannerList();
                if (IsDetailsVisible) RefreshDetails();
            }
        }

        private void ApplyObsidianModalTheme()
        {
            if (modalRoot == null) return;

            var cardTransform = modalRoot.transform.Find("DungeonPopupFrame") ?? modalRoot.transform;
            var cardImg = cardTransform.GetComponent<Image>();
            if (cardImg != null)
            {
                cardImg.sprite = null;
                cardImg.type = Image.Type.Simple;
                cardImg.color = new Color(0.078f, 0.082f, 0.110f, 0.97f); // #14151C Obsidian matching Top HUD
                var cardOutline = cardTransform.GetComponent<Outline>() ?? cardTransform.gameObject.AddComponent<Outline>();
                cardOutline.effectColor = new Color(0.80f, 0.62f, 0.28f, 0.96f);
                cardOutline.effectDistance = new Vector2(3f, -3f);
            }

            var header = modalRoot.transform.Find("DungeonPopupFrame/DungeonHeaderTitle") ?? modalRoot.transform.Find("DungeonHeaderTitle");
            if (header != null)
            {
                var tmp = header.GetComponent<TextMeshProUGUI>() ?? header.GetComponentInChildren<TextMeshProUGUI>(true);
                if (tmp != null)
                {
                    tmp.color = new Color(1f, 0.925f, 0.706f, 1f);
                    tmp.fontStyle = FontStyles.Bold;
                    if (tmp.isActiveAndEnabled && tmp.font != null && tmp.font.material != null)
                    {
                        try
                        {
                            tmp.outlineWidth = 0.24f;
                            tmp.outlineColor = new Color32(10, 8, 12, 255);
                        }
                        catch (System.NullReferenceException) { }
                    }
                }
            }

            if (closeButton != null)
            {
                var closeImg = closeButton.GetComponent<Image>();
                if (closeImg != null)
                {
                    closeImg.sprite = null;
                    closeImg.type = Image.Type.Simple;
                    closeImg.color = new Color(0.169f, 0.094f, 0.110f, 0.96f); // #2B181C dark crimson-obsidian
                }
                var closeOutline = closeButton.GetComponent<Outline>() ?? closeButton.gameObject.AddComponent<Outline>();
                closeOutline.effectColor = new Color(0.82f, 0.64f, 0.28f, 0.95f);
                closeOutline.effectDistance = new Vector2(2f, -2f);

                // Remove any nested white backing frame behind the red X icon
                for (int i = 0; i < closeButton.transform.childCount; i++)
                {
                    var childImg = closeButton.transform.GetChild(i).GetComponent<Image>();
                    if (childImg != null && childImg.name.ToLowerInvariant().Contains("bg"))
                    {
                        childImg.color = new Color(0.169f, 0.094f, 0.110f, 0.96f);
                    }
                }

                // Ensure visible X glyph since sprite was replaced by dark obsidian styling
                var closeTmp = closeButton.GetComponentInChildren<TextMeshProUGUI>(true);
                if (closeTmp == null)
                {
                    var xGo = new GameObject("CloseGlyph", typeof(RectTransform), typeof(TextMeshProUGUI));
                    xGo.transform.SetParent(closeButton.transform, false);
                    var xRect = xGo.GetComponent<RectTransform>();
                    xRect.anchorMin = Vector2.zero;
                    xRect.anchorMax = Vector2.one;
                    xRect.offsetMin = Vector2.zero;
                    xRect.offsetMax = Vector2.zero;
                    closeTmp = xGo.GetComponent<TextMeshProUGUI>();
                    var headerTmp = modalRoot != null ? modalRoot.GetComponentInChildren<TextMeshProUGUI>(true) : null;
                    if (headerTmp != null && headerTmp.font != null) closeTmp.font = headerTmp.font;
                    closeTmp.alignment = TextAlignmentOptions.Center;
                    closeTmp.fontSize = 34f;
                    closeTmp.fontStyle = FontStyles.Bold;
                    closeTmp.raycastTarget = false;
                }
                closeTmp.text = "X";
                closeTmp.color = new Color(1f, 0.94f, 0.80f, 1f);
                closeTmp.gameObject.SetActive(true);
            }

            if (listContainer != null)
            {
                var vlg = listContainer.GetComponent<VerticalLayoutGroup>();
                if (vlg != null)
                {
                    vlg.spacing = 14f;
                    vlg.padding = new RectOffset(8, 8, 8, 8);
                }
            }
        }

        private static void SetButtonLabel(Button btn, string text)
        {
            if (btn == null) return;
            var tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null) tmp.text = text;
        }

        public void ShowBannerListView()
        {
            bool hasDungeons = dungeonRounds.Count > 0;
            if (bannerListSection != null) bannerListSection.SetActive(hasDungeons);
            if (populatedDetailsSection != null) populatedDetailsSection.SetActive(false);
            if (emptyStateText != null) emptyStateText.gameObject.SetActive(!hasDungeons);

            if (exitDungeonButton != null)
            {
                exitDungeonButton.gameObject.SetActive(roundManager != null && roundManager.IsDungeonMode);
            }
        }

        private void RebuildBannerList()
        {
            for (int i = spawnedBanners.Count - 1; i >= 0; i--)
            {
                if (spawnedBanners[i] != null)
                {
                    if (Application.isPlaying) Destroy(spawnedBanners[i].gameObject);
                    else DestroyImmediate(spawnedBanners[i].gameObject);
                }
            }
            spawnedBanners.Clear();

            if (listContainer == null) return;
            if (bannerItemTemplate != null) bannerItemTemplate.gameObject.SetActive(false);

            for (int i = 0; i < dungeonRounds.Count; i++)
            {
                int idx = i;
                RoundDataSO d = dungeonRounds[i];
                Button btn = CreateBannerButton(d, idx);
                if (btn == null) continue;

                btn.onClick.AddListener(() => OpenDungeonDetails(idx));
                spawnedBanners.Add(btn);
            }

            if (listContainer is RectTransform listRt)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(listRt);
            }
        }

        private Button CreateBannerButton(RoundDataSO d, int index)
        {
            Button btn;
            TMP_FontAsset templateFont = null;

            if (bannerItemTemplate != null)
            {
                btn = Instantiate(bannerItemTemplate, listContainer);
                btn.name = $"DungeonBanner_{index}_{d.RoundId}";
                btn.gameObject.SetActive(true);
                var oldLbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                if (oldLbl != null)
                {
                    templateFont = oldLbl.font;
                    oldLbl.gameObject.SetActive(false);
                }
            }
            else
            {
                var go = new GameObject($"DungeonBanner_{index}", typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(listContainer, false);
                btn = go.GetComponent<Button>();
            }

            // Remove any previous generated content if template was reused
            var oldClip = btn.transform.Find("BannerClipContainer");
            if (oldClip != null)
            {
                if (Application.isPlaying) Destroy(oldClip.gameObject);
                else DestroyImmediate(oldClip.gameObject);
            }

            // Sizing & Obsidian-Gold bevel border with distinct tier accent
            Color tierAccent = TierAccentPalette[index % TierAccentPalette.Length];
            const float bannerHeight = 156f;

            var rootRt = btn.GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.sizeDelta = new Vector2(rootRt.sizeDelta.x, bannerHeight);
            }

            var layoutElem = btn.GetComponent<LayoutElement>() ?? btn.gameObject.AddComponent<LayoutElement>();
            layoutElem.minHeight = bannerHeight;
            layoutElem.preferredHeight = bannerHeight;
            layoutElem.flexibleWidth = 1f;

            var rootImg = btn.GetComponent<Image>() ?? btn.gameObject.AddComponent<Image>();
            rootImg.sprite = null;
            rootImg.type = Image.Type.Simple;
            rootImg.color = new Color(0.086f, 0.078f, 0.114f, 0.98f);
            rootImg.raycastTarget = true;
            btn.targetGraphic = rootImg;
            btn.transition = Selectable.Transition.ColorTint;
            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.08f, 1.04f, 0.95f, 1f);
            colors.pressedColor = new Color(0.84f, 0.80f, 0.72f, 1f);
            colors.selectedColor = colors.highlightedColor;
            btn.colors = colors;

            var bevel = btn.GetComponent<Outline>() ?? btn.gameObject.AddComponent<Outline>();
            bevel.effectColor = Color.Lerp(tierAccent, new Color(0.75f, 0.58f, 0.28f, 1f), 0.35f);
            bevel.effectDistance = new Vector2(2.5f, -2.5f);

            int uiLayer = btn.gameObject.layer;

            // Inner clipped container inside gold trim
            var clipGo = CreateBannerChild("BannerClipContainer", btn.transform, uiLayer);
            var clipRt = clipGo.GetComponent<RectTransform>();
            clipRt.anchorMin = Vector2.zero;
            clipRt.anchorMax = Vector2.one;
            clipRt.offsetMin = new Vector2(3f, 3f);
            clipRt.offsetMax = new Vector2(-3f, -3f);
            clipGo.AddComponent<RectMask2D>();

            // 1. Vivid Map Background Layer (brightened for clear cathedral/biome visibility)
            Sprite bgSprite = ResolveMapBackgroundSprite(d);
            if (bgSprite != null)
            {
                var bgGo = CreateBannerChild("MapBackground", clipGo.transform, uiLayer);
                StretchBannerRect(bgGo.GetComponent<RectTransform>());
                var bgImg = bgGo.AddComponent<Image>();
                bgImg.sprite = bgSprite;
                bgImg.color = new Color(1f, 0.96f, 0.92f, 1f);
                bgImg.raycastTarget = false;

                var fitter = bgGo.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = bgSprite.rect.height > 0f
                    ? bgSprite.rect.width / bgSprite.rect.height
                    : 16f / 9f;
            }

            // 2. Left-to-Right Gradient Scrim (dark left 0..0.46, smooth fade to 0.0 at 0.78)
            var scrimGo = CreateBannerChild("GradientScrim", clipGo.transform, uiLayer);
            StretchBannerRect(scrimGo.GetComponent<RectTransform>());
            var scrimImg = scrimGo.AddComponent<Image>();
            scrimImg.sprite = GetOrCreateGradientScrimSprite();
            scrimImg.type = Image.Type.Simple;
            scrimImg.color = Color.white;
            scrimImg.raycastTarget = false;

            // 3. Dramatic Close-Up Final Boss Portrait (Right side, head/horns/torso framed)
            Sprite bossSprite = ResolveFinalBossSprite(d);
            if (bossSprite != null)
            {
                var bossClipGo = CreateBannerChild("BossPortraitClip", clipGo.transform, uiLayer);
                var bcRt = bossClipGo.GetComponent<RectTransform>();
                bcRt.anchorMin = new Vector2(0.62f, 0f);
                bcRt.anchorMax = new Vector2(1f, 1f);
                bcRt.offsetMin = Vector2.zero;
                bcRt.offsetMax = Vector2.zero;
                bossClipGo.AddComponent<RectMask2D>();

                // Subtle tier-colored atmospheric glow behind boss silhouette
                var glowGo = CreateBannerChild("BossTierGlow", bossClipGo.transform, uiLayer);
                StretchBannerRect(glowGo.GetComponent<RectTransform>());
                var glowImg = glowGo.AddComponent<Image>();
                glowImg.color = new Color(tierAccent.r, tierAccent.g, tierAccent.b, 0.14f);
                glowImg.raycastTarget = false;

                var bossGo = CreateBannerChild("BossPortrait", bossClipGo.transform, uiLayer);
                var bossRt = bossGo.GetComponent<RectTransform>();
                float aspect = bossSprite.rect.width / Mathf.Max(1f, bossSprite.rect.height);
                // Dramatic ~2.35x close-up zoomed toward head & upper torso (no tiny feet)
                if (aspect < 0.85f)
                {
                    bossRt.anchorMin = new Vector2(-0.28f, -1.10f);
                    bossRt.anchorMax = new Vector2(1.22f, 1.38f);
                }
                else
                {
                    bossRt.anchorMin = new Vector2(-0.35f, -0.92f);
                    bossRt.anchorMax = new Vector2(1.30f, 1.32f);
                }
                bossRt.offsetMin = Vector2.zero;
                bossRt.offsetMax = Vector2.zero;
                bossRt.pivot = new Vector2(0.5f, 0.72f);

                var bossImg = bossGo.AddComponent<Image>();
                bossImg.sprite = bossSprite;
                bossImg.preserveAspect = true;
                bossImg.color = Color.white;
                bossImg.raycastTarget = false;
            }

            // Tier-colored right accent stripe so Boss Rush I/II/III feel unmistakably distinct
            var accentBarGo = CreateBannerChild("TierAccentBar", clipGo.transform, uiLayer);
            var abRt = accentBarGo.GetComponent<RectTransform>();
            abRt.anchorMin = new Vector2(1f, 0f);
            abRt.anchorMax = new Vector2(1f, 1f);
            abRt.pivot = new Vector2(1f, 0.5f);
            abRt.anchoredPosition = Vector2.zero;
            abRt.sizeDelta = new Vector2(7f, 0f);
            var abImg = accentBarGo.AddComponent<Image>();
            abImg.color = tierAccent;
            abImg.raycastTarget = false;

            // 4. Left Text Block (constrained to 0.04..0.58 so title never touches Dragon wing)
            var textBlockGo = CreateBannerChild("LeftTextBlock", clipGo.transform, uiLayer);
            var tbRt = textBlockGo.GetComponent<RectTransform>();
            tbRt.anchorMin = new Vector2(0.04f, 0.08f);
            tbRt.anchorMax = new Vector2(0.58f, 0.92f);
            tbRt.offsetMin = Vector2.zero;
            tbRt.offsetMax = Vector2.zero;

            string rawTitle = !string.IsNullOrEmpty(d.RoundDisplayName) ? d.RoundDisplayName : d.RoundId;
            string title = LocalizationManager.TranslateDynamic(rawTitle);
            string rawBg = d.BackgroundTheme != null ? d.BackgroundTheme.ThemeName : LocalizationManager.Get("common.default", "Mặc định");
            string bgName = LocalizationManager.TranslateDynamic(rawBg);
            int recLv = d.RecommendedHeroLevel > 1 ? d.RecommendedHeroLevel : d.DungeonBaseLevel;

            var titleTmp = CreateBannerTmp("BannerTitle", textBlockGo.transform, title, templateFont, uiLayer,
                new Color(1f, 0.953f, 0.839f, 1f), 26f, FontStyles.Bold, TextAlignmentOptions.MidlineLeft, 0.16f);
            titleTmp.textWrappingMode = TextWrappingModes.Normal;
            SetBannerAnchored(titleTmp.rectTransform, 0f, 0.52f, 1f, 1f);

            string subtitleFmt = LocalizationManager.Get("dungeon.banner_meta", "{0}  |  Lv.{1}");
            string subtitleText = subtitleFmt.Contains("{0}") && subtitleFmt.Contains("{1}")
                ? string.Format(subtitleFmt, bgName, recLv)
                : $"{bgName}  |  Lv.{recLv}";
            var subTmp = CreateBannerTmp("BannerSubtitle", textBlockGo.transform, subtitleText, templateFont, uiLayer,
                new Color(0.910f, 0.898f, 0.871f, 1f), 22f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft, 0.12f);
            SetBannerAnchored(subTmp.rectTransform, 0f, 0.27f, 1f, 0.53f);

            // Snug Gold Reward Pill (#18141E dark obsidian fill + crisp 1px gold outline + 22pt bright gold text)
            var pillGo = CreateBannerChild("GoldRewardPill", textBlockGo.transform, uiLayer);
            var pillRt = pillGo.GetComponent<RectTransform>();
            pillRt.anchorMin = new Vector2(0f, 0f);
            pillRt.anchorMax = new Vector2(0f, 0f);
            pillRt.pivot = new Vector2(0f, 0f);
            pillRt.anchoredPosition = new Vector2(0f, 2f);
            var pillImg = pillGo.AddComponent<Image>();
            pillImg.sprite = null;
            pillImg.color = new Color(0.094f, 0.078f, 0.118f, 0.96f); // #18141E
            pillImg.raycastTarget = false;
            var pillOutline = pillGo.AddComponent<Outline>();
            pillOutline.effectColor = new Color(0.898f, 0.722f, 0.294f, 0.95f); // #E5B84B
            pillOutline.effectDistance = new Vector2(1f, -1f);
            var pillHlg = pillGo.AddComponent<HorizontalLayoutGroup>();
            pillHlg.padding = new RectOffset(14, 14, 5, 5);
            pillHlg.childAlignment = TextAnchor.MiddleCenter;
            pillHlg.childControlWidth = true;
            pillHlg.childControlHeight = true;
            pillHlg.childForceExpandWidth = false;
            pillHlg.childForceExpandHeight = false;
            var pillCsf = pillGo.AddComponent<ContentSizeFitter>();
            pillCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            pillCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            string goldWord = LocalizationManager.Get("hud.gold", "Vàng");
            CreateBannerTmp("GoldRewardText", pillGo.transform, $"+{d.CompletionBonusGold:N0} {goldWord}",
                templateFont, uiLayer, new Color(1f, 0.839f, 0.420f, 1f), 22f, FontStyles.Bold, TextAlignmentOptions.Center, 0.08f);

            return btn;
        }

        private static Sprite ResolveMapBackgroundSprite(RoundDataSO round)
        {
            if (round == null || round.BackgroundTheme == null) return null;
            if (round.BackgroundTheme.PreviewThumbnail != null) return round.BackgroundTheme.PreviewThumbnail;

            var layers = round.BackgroundTheme.Layers;
            if (layers == null || layers.Count == 0) return null;

            Sprite fallback = null;
            int bestOrder = int.MaxValue;
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                if (layer == null || layer.Sprite == null) continue;
                if (layer.SortingOrder < bestOrder)
                {
                    bestOrder = layer.SortingOrder;
                    fallback = layer.Sprite;
                }
            }
            return fallback;
        }

        private static Sprite ResolveFinalBossSprite(RoundDataSO round)
        {
            if (round == null) return null;
            if (round.BossData != null && round.BossData.Sprite != null) return round.BossData.Sprite;

            var waves = round.Waves;
            if (waves == null || waves.Count == 0) return null;

            Sprite fallbackAny = null;
            for (int w = waves.Count - 1; w >= 0; w--)
            {
                var wave = waves[w];
                if (wave == null || wave.SubWaves == null) continue;
                for (int s = wave.SubWaves.Count - 1; s >= 0; s--)
                {
                    var sub = wave.SubWaves[s];
                    if (sub == null) continue;

                    if (sub.ReinforcementSpawns != null)
                    {
                        for (int e = sub.ReinforcementSpawns.Count - 1; e >= 0; e--)
                        {
                            var mon = sub.ReinforcementSpawns[e]?.Monster;
                            if (mon == null || mon.Sprite == null) continue;
                            if (mon.IsBoss) return mon.Sprite;
                            if (fallbackAny == null) fallbackAny = mon.Sprite;
                        }
                    }

                    if (sub.Spawns != null)
                    {
                        for (int e = sub.Spawns.Count - 1; e >= 0; e--)
                        {
                            var mon = sub.Spawns[e]?.Monster;
                            if (mon == null || mon.Sprite == null) continue;
                            if (mon.IsBoss) return mon.Sprite;
                            if (fallbackAny == null) fallbackAny = mon.Sprite;
                        }
                    }
                }
            }

            return fallbackAny;
        }

        private static Sprite GetOrCreateGradientScrimSprite()
        {
            if (cachedGradientScrimSprite != null) return cachedGradientScrimSprite;

            const int width = 64;
            var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                name = "DungeonBannerGradientScrim",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width];
            Color baseColor = new Color(0.043f, 0.039f, 0.063f, 1f); // #0B0A10
            for (int x = 0; x < width; x++)
            {
                float u = x / (float)(width - 1);
                float alpha;
                if (u <= 0.46f)
                {
                    alpha = 0.88f;
                }
                else if (u >= 0.78f)
                {
                    alpha = 0f;
                }
                else
                {
                    float t = (u - 0.46f) / 0.32f;
                    alpha = 0.88f * (1f - t * t * (3f - 2f * t));
                }
                pixels[x] = new Color(baseColor.r, baseColor.g, baseColor.b, alpha);
            }

            tex.SetPixels(pixels);
            tex.Apply();
            cachedGradientScrimSprite = Sprite.Create(tex, new Rect(0, 0, width, 1), new Vector2(0.5f, 0.5f), 100f);
            return cachedGradientScrimSprite;
        }

        private static GameObject CreateBannerChild(string name, Transform parent, int layer)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = layer;
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateBannerTmp(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            int layer,
            Color color,
            float fontSize,
            FontStyles style,
            TextAlignmentOptions alignment,
            float outlineWidth)
        {
            var go = CreateBannerChild(name, parent, layer);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.color = color;
            tmp.fontStyle = style;
            tmp.alignment = alignment;
            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            if (tmp.font != null && tmp.fontSharedMaterial != null)
            {
                tmp.outlineWidth = outlineWidth;
                tmp.outlineColor = new Color32(8, 6, 10, 255);
            }
            tmp.raycastTarget = false;
            tmp.rectTransform.localScale = Vector3.one;
            return tmp;
        }

        private static void StretchBannerRect(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetBannerAnchored(RectTransform rt, float minX, float minY, float maxX, float maxY)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public void OpenDungeonDetails(int index)
        {
            if (dungeonRounds.Count == 0)
            {
                ShowBannerListView();
                return;
            }

            selectedDungeonIndex = Mathf.Clamp(index, 0, dungeonRounds.Count - 1);
            if (bannerListSection != null) bannerListSection.SetActive(false);
            if (populatedDetailsSection != null) populatedDetailsSection.SetActive(true);
            if (emptyStateText != null) emptyStateText.gameObject.SetActive(false);

            SelectDifficulty(selectedDifficulty);
        }

        public void SelectDungeon(int index) => OpenDungeonDetails(index);

        public void SelectDifficulty(DungeonDifficultyTier tier)
        {
            selectedDifficulty = tier;
            Color activeCol = new Color(0.95f, 0.56f, 0.22f, 1f);
            Color idleCol = new Color(0.30f, 0.25f, 0.22f, 1f);
            for (int i = 0; i < difficultyButtons.Length; i++)
            {
                if (difficultyButtons[i] == null) continue;
                var img = difficultyButtons[i].GetComponent<Image>();
                if (img != null) img.color = ((int)tier == i) ? activeCol : idleCol;
            }
            RefreshDetails();
        }

        public void RefreshDetails()
        {
            bool hasDungeons = dungeonRounds.Count > 0;
            if (emptyStateText != null) emptyStateText.gameObject.SetActive(!hasDungeons);

            if (!hasDungeons)
            {
                if (populatedDetailsSection != null) populatedDetailsSection.SetActive(false);
                if (dungeonTitleText != null) dungeonTitleText.text = string.Empty;
                if (dungeonDescText != null) dungeonDescText.text = string.Empty;
                if (conditionStatusText != null) conditionStatusText.text = string.Empty;
                if (rewardInfoText != null) rewardInfoText.text = string.Empty;
                if (enterDungeonButton != null) enterDungeonButton.interactable = false;
                return;
            }

            var d = dungeonRounds[Mathf.Clamp(selectedDungeonIndex, 0, dungeonRounds.Count - 1)];
            if (dungeonTitleText != null) dungeonTitleText.text = LocalizationManager.TranslateDynamic(d.RoundDisplayName);
            if (dungeonDescText != null)
            {
                string rawBg = d.BackgroundTheme != null ? d.BackgroundTheme.ThemeName : LocalizationManager.Get("common.default", "Mặc định");
                string bgName = LocalizationManager.TranslateDynamic(rawBg);
                string descBody = !string.IsNullOrEmpty(d.DungeonDescription) ? d.DungeonDescription : d.Description;
                int recLv = d.RecommendedHeroLevel > 1 ? d.RecommendedHeroLevel : d.DungeonBaseLevel;
                dungeonDescText.text = LocalizationManager.Format(
                    "dungeon.detail_meta",
                    "{0}\nBối cảnh: {1} | Đề xuất: Lv.{2} (Quái thiết kế Lv.{3})",
                    descBody,
                    bgName,
                    recLv,
                    d.DungeonBaseLevel);
            }

            if (rewardInfoText != null)
            {
                string chestName = d.CompletionChest != null
                    ? LocalizationManager.TranslateDynamic(d.CompletionChest.ChestName)
                    : LocalizationManager.Get("dungeon.default_chest", "Trang bị");
                rewardInfoText.text = LocalizationManager.Format(
                    "dungeon.reward_info",
                    "Thưởng thắng: {0}x {1} + {2} Vàng",
                    d.CompletionChestCount,
                    chestName,
                    d.CompletionBonusGold);
            }

            bool canEnter = CheckSlotPrerequisites(d, out string statusMsg);
            if (conditionStatusText != null)
            {
                conditionStatusText.text = statusMsg;
                conditionStatusText.color = canEnter ? new Color(0.15f, 0.52f, 0.18f, 1f) : new Color(0.75f, 0.15f, 0.15f, 1f);
            }
            if (enterDungeonButton != null)
            {
                enterDungeonButton.interactable = canEnter;
            }
            if (exitDungeonButton != null)
            {
                exitDungeonButton.gameObject.SetActive(roundManager != null && roundManager.IsDungeonMode);
            }
        }

        private bool CheckSlotPrerequisites(RoundDataSO dungeon, out string message)
        {
            var cond = dungeon.EntryCondition;
            int heroLvl = 1;
            int mainRound = 1;
            int ownedKeys = 0;

            string reqKeyId = cond != null && cond.RequiredKey != null ? cond.RequiredKey.KeyId : "";
            string reqKeyName = cond != null && cond.RequiredKey != null ? cond.RequiredKey.KeyName : "";
            int reqKeyCount = cond != null && cond.RequiredKey != null ? Mathf.Max(0, cond.RequiredKeyCount) : 0;

            if (playerProgression != null && inventoryManager != null && roundManager != null)
            {
                heroLvl = playerProgression.CurrentLevel;
                mainRound = Mathf.Max(roundManager.HighestMainRoundReached, roundManager.CurrentRound);
                if (!string.IsNullOrEmpty(reqKeyId))
                {
                    ownedKeys = inventoryManager.GetKeyCount(reqKeyId);
                }
            }
            else
            {
                int slot = SaveSlotSelection.SelectedSlotIndex;
                if (saveService == null) saveService = new LocalJsonSaveService();
                SaveDataDTO save = saveService.HasSave(slot) ? saveService.Load(slot) : null;
                heroLvl = save != null && save.PlayerStats != null ? save.PlayerStats.Level : 1;
                mainRound = save != null && save.Progression != null ? Mathf.Max(save.Progression.HighestRoundReached, save.Progression.CurrentRound) : 1;

                if (!string.IsNullOrEmpty(reqKeyId) && save != null && save.Inventory != null)
                {
                    for (int i = 0; i < save.Inventory.Count; i++)
                    {
                        var item = save.Inventory[i];
                        if (item != null && item.ItemKind == (int)InventoryItemKind.DungeonKey &&
                            item.ItemAssetId == reqKeyId)
                        {
                            ownedKeys += item.Quantity ?? 1;
                        }
                    }
                }
            }

            int minLvl = cond != null ? Mathf.Max(1, cond.MinHeroLevel) : 1;
            int reqRound = cond != null ? Mathf.Max(0, cond.RequiredClearedMainRound) : 0;

            bool levelOk = heroLvl >= minLvl;
            bool roundOk = reqRound <= 0 || mainRound > reqRound;
            bool keyOk = string.IsNullOrEmpty(reqKeyId) || ownedKeys >= reqKeyCount;

            string parts = LocalizationManager.Format("dungeon.req_level", "Cấp yêu cầu: Lv.{0} (Bạn: Lv.{1})", minLvl, heroLvl);
            if (reqRound > 0) parts += LocalizationManager.Format("dungeon.req_round", " | Qua Vòng {0} (Hiện: Vòng {1})", reqRound, mainRound);
            if (!string.IsNullOrEmpty(reqKeyId)) parts += LocalizationManager.Format("dungeon.req_key", "\nChìa khóa: {0} ({1}/{2})", LocalizationManager.TranslateDynamic(reqKeyName), ownedKeys, reqKeyCount);
            if (cond != null && cond.ConsumeKeyOnEntry && !string.IsNullOrEmpty(reqKeyId))
            {
                parts += LocalizationManager.Get("dungeon.req_key_consume", " [Thua sẽ mất chìa]");
            }

            message = parts;
            return levelOk && roundOk && keyOk;
        }

        private void OnClickEnterDungeon()
        {
            if (dungeonRounds.Count == 0) return;
            var d = dungeonRounds[Mathf.Clamp(selectedDungeonIndex, 0, dungeonRounds.Count - 1)];

            if (!CheckSlotPrerequisites(d, out string msg))
            {
                if (feedbackText != null) feedbackText.text = LocalizationManager.Get("dungeon.req_not_met", "Chưa đủ điều kiện vào Phụ Bản!\n") + msg;
                return;
            }

            bool keyConsumed = false;
            var cond = d.EntryCondition;
            if (cond != null && cond.ConsumeKeyOnEntry && cond.RequiredKey != null && cond.RequiredKeyCount > 0)
            {
                if (inventoryManager != null)
                {
                    keyConsumed = inventoryManager.ConsumeKey(cond.RequiredKey.KeyId, cond.RequiredKeyCount);
                }
                else
                {
                    int slot = SaveSlotSelection.SelectedSlotIndex;
                    var save = saveService.Load(slot);
                    if (save != null && save.Inventory != null)
                    {
                        int need = cond.RequiredKeyCount;
                        for (int i = save.Inventory.Count - 1; i >= 0 && need > 0; i--)
                        {
                            var it = save.Inventory[i];
                            if (it != null && it.ItemKind == (int)InventoryItemKind.DungeonKey && it.ItemAssetId == cond.RequiredKey.KeyId)
                            {
                                int cur = it.Quantity ?? 1;
                                int take = Mathf.Min(need, cur);
                                cur -= take;
                                need -= take;
                                if (cur <= 0) save.Inventory.RemoveAt(i);
                                else it.Quantity = cur;
                            }
                        }
                        saveService.Save(slot, save);
                        keyConsumed = true;
                    }
                }
            }

            CloseModal();
            if (Application.isPlaying) ProceduralAudioService.Instance.PlayClick();

            if (sceneController != null)
            {
                sceneController.EnterDungeonFromGameplay(d, selectedDifficulty, keyConsumed);
            }
            else
            {
                SaveSlotSelection.LaunchMode = RoundModeType.Dungeon;
                SaveSlotSelection.SelectedDungeonRoundId = d.RoundId;
                SaveSlotSelection.SelectedDungeonDifficulty = selectedDifficulty;
                SaveSlotSelection.DungeonKeyConsumedOnEntry = keyConsumed;
                SaveSlotSelection.IsNewGame = false;
                SceneTransitionManager.LoadScene("Gameplay");
            }
        }

        private void OnClickExitDungeon()
        {
            CloseModal();
            sceneController?.ExitDungeonToMainWave();
        }
    }
}
