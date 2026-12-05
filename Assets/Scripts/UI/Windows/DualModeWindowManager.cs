using System;
using UnityEngine;

namespace EndlessBattle.UI.Windows
{
    public class DualModeWindowManager : MonoBehaviour
    {
        public static DualModeWindowManager Instance { get; private set; }

        [SerializeField] private Vector2Int standardResolution = new Vector2Int(1920, 1080);
        [SerializeField] private Vector2Int miniBarResolution = new Vector2Int(1920, 240);
        [SerializeField] private bool startInMiniBarMode = false;

        public bool IsMiniBarMode { get; private set; }
        public Vector2Int StandardResolution => standardResolution;
        public Vector2Int MiniBarResolution => miniBarResolution;

        public event Action<bool> OnDisplayModeChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            IsMiniBarMode = startInMiniBarMode;
        }

        public void SetMiniBarMode(bool miniBar)
        {
            if (IsMiniBarMode == miniBar) return;
            IsMiniBarMode = miniBar;

            Vector2Int targetRes = IsMiniBarMode ? miniBarResolution : standardResolution;
            #if !UNITY_EDITOR
            Screen.SetResolution(targetRes.x, targetRes.y, FullScreenMode.Windowed);
            #endif

            OnDisplayModeChanged?.Invoke(IsMiniBarMode);
        }

        public void ToggleMode()
        {
            SetMiniBarMode(!IsMiniBarMode);
        }
    }
}
