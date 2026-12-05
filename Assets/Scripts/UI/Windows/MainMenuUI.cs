using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using EndlessBattle.Core;
using EndlessBattle.Visuals;

namespace EndlessBattle.UI.Windows
{
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Primary Actions")]
        [SerializeField] private Button playButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Save Slots (1-3)")]
        [SerializeField] private Button[] slotButtons = new Button[3];
        [SerializeField] private TextMeshProUGUI[] slotLabels = new TextMeshProUGUI[3];
        [SerializeField] private TextMeshProUGUI selectedSlotText;

        [Header("Settings Popup")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Button settingsCloseButton;
        [SerializeField] private Slider masterVolumeSlider;

        public int SelectedSlotIndex { get; private set; } = 0;

        public event Action<int> OnStartGameRequested;
        public event Action<int> OnSlotSelected;

        private void Awake()
        {
            if (playButton != null) playButton.onClick.AddListener(OnClickPlay);
            if (settingsButton != null) settingsButton.onClick.AddListener(() => SetSettingsVisible(true));
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(() => SetSettingsVisible(false));
            if (quitButton != null) quitButton.onClick.AddListener(OnClickQuit);

            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    int slotIdx = i;
                    if (slotButtons[i] != null)
                    {
                        slotButtons[i].onClick.AddListener(() => SelectSlot(slotIdx));
                    }
                }
            }

            if (masterVolumeSlider != null)
            {
                masterVolumeSlider.value = SaveSlotSelection.MasterVolume;
                masterVolumeSlider.onValueChanged.AddListener(val =>
                {
                    SaveSlotSelection.MasterVolume = val;
                    AudioListener.volume = val;
                });
            }

            SetSettingsVisible(false);
            SelectSlot(SaveSlotSelection.SelectedSlotIndex);
            var _ = ProceduralAudioService.Instance;
        }

        public void SelectSlot(int slotIndex)
        {
            SelectedSlotIndex = Mathf.Clamp(slotIndex, 0, 2);
            SaveSlotSelection.SelectedSlotIndex = SelectedSlotIndex;
            if (selectedSlotText != null)
            {
                selectedSlotText.text = $"Ô Lưu Đang Chọn: Slot {SelectedSlotIndex + 1}";
            }

            Color activeCol = new Color(1f, 0.90f, 0.58f, 1f);
            Color idleCol = new Color(0.84f, 0.78f, 0.68f, 0.92f);
            if (slotButtons != null)
            {
                for (int i = 0; i < slotButtons.Length; i++)
                {
                    if (slotButtons[i] == null) continue;
                    var img = slotButtons[i].GetComponent<Image>();
                    if (img != null) img.color = (i == SelectedSlotIndex) ? activeCol : idleCol;
                }
            }

            OnSlotSelected?.Invoke(SelectedSlotIndex);
        }

        public void SetSlotSummary(int slotIndex, string summary)
        {
            if (slotLabels != null && slotIndex >= 0 && slotIndex < slotLabels.Length && slotLabels[slotIndex] != null)
            {
                slotLabels[slotIndex].text = summary;
            }
        }

        public void SetSettingsVisible(bool visible)
        {
            if (settingsPanel == null) return;
            settingsPanel.SetActive(visible);
            if (visible && gameObject.activeInHierarchy)
            {
                ProceduralAudioService.Instance.PlayBookOpen();
                StartCoroutine(PopInPanel(settingsPanel));
            }
        }

        private static IEnumerator PopInPanel(GameObject panel)
        {
            var cg = panel.GetComponent<CanvasGroup>();
            if (cg == null) cg = panel.AddComponent<CanvasGroup>();
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / 0.18f);
                panel.transform.localScale = Vector3.one * Mathf.Lerp(0.90f, 1.0f, Mathf.Sin(p * Mathf.PI * 0.5f));
                cg.alpha = p;
                yield return null;
            }
            panel.transform.localScale = Vector3.one;
            cg.alpha = 1f;
        }

        private void OnClickPlay()
        {
            SaveSlotSelection.SelectedSlotIndex = SelectedSlotIndex;
            ProceduralAudioService.Instance.PlayClick();
            if (OnStartGameRequested != null)
            {
                OnStartGameRequested.Invoke(SelectedSlotIndex);
            }
            else
            {
                SceneManager.LoadScene("Gameplay");
            }
        }

        private void OnClickQuit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
        }
    }
}
