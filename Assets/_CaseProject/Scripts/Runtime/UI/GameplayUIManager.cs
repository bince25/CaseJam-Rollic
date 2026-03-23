using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaseJam.Runtime
{
    public class GameplayUIManager : MonoBehaviour
    {
        [Header("Timer")]
        [SerializeField] private TMP_Text timerText;

        [Header("Result Overlays")]
        [SerializeField] private GameObject winOverlay;
        [SerializeField] private GameObject failOverlay;

        [Header("Buttons")]
        [SerializeField] private Button retryButton;
        [SerializeField] private Button nextLevelButton;
        [SerializeField] private TMP_Text nextLevelButtonText;
        [Header("Level Name")]
        [SerializeField] private TMP_Text levelNameText;

        private string nextLevelDefaultText = "Continue";
        private string nextLevelMenuText = "Menu";

        public event Action OnRetryPressed;
        public event Action OnNextLevelPressed;

        private bool hasTimeLimit;
        private bool hasTimerStarted;
        private float remainingTimeSeconds;
        private int lastDisplayedTimerSeconds = -1;

        private void Awake()
        {
            retryButton.onClick.AddListener(HandleRetryPressed);
            nextLevelButton.onClick.AddListener(HandleNextLevelPressed);
        }

        private void OnDestroy()
        {
            retryButton.onClick.RemoveListener(HandleRetryPressed);
            nextLevelButton.onClick.RemoveListener(HandleNextLevelPressed);
        }

        private void HandleRetryPressed()
        {
            OnRetryPressed?.Invoke();
        }

        private void HandleNextLevelPressed()
        {
            OnNextLevelPressed?.Invoke();
        }

        public void ResetOverlays()
        {
            SetResultOverlaysVisible(false, false);
        }

        public void ShowWin()
        {
            SetResultOverlaysVisible(true, false);
        }

        public void ShowLose()
        {
            SetResultOverlaysVisible(false, true);
        }

        public void UpdateNextLevelButtonState(bool hasNextLevel)
        {
            nextLevelButton.interactable = true;
            nextLevelButtonText.text = hasNextLevel ? nextLevelDefaultText : nextLevelMenuText;
        }

        public void UpdateLevelName(int levelIndex)
        {
            int displayNumber = levelIndex >= 0 ? levelIndex + 1 : 1;
            levelNameText.text = $"Level {displayNumber}";
        }

        public void ConfigureTimer(bool useTimeLimit, float timeLimit)
        {
            hasTimeLimit = useTimeLimit;
            hasTimerStarted = false;
            remainingTimeSeconds = hasTimeLimit ? Mathf.Max(0, timeLimit) : 0f;
            lastDisplayedTimerSeconds = -1;

            timerText.gameObject.SetActive(hasTimeLimit);
            if (hasTimeLimit)
            {
                UpdateTimerText(force: true);
            }
        }

        public void StartTimerIfNeeded()
        {
            if (!hasTimeLimit || hasTimerStarted)
            {
                return;
            }

            hasTimerStarted = true;
        }

        /// <summary>
        /// Ticks the timer by deltaTime. Returns true if time has expired.
        /// </summary>
        public bool TickTimer(float deltaTime)
        {
            if (!hasTimeLimit || !hasTimerStarted)
            {
                return false;
            }

            remainingTimeSeconds = Mathf.Max(0f, remainingTimeSeconds - deltaTime);
            UpdateTimerText();

            return remainingTimeSeconds <= 0f;
        }

        private void SetResultOverlaysVisible(bool isWinVisible, bool isFailVisible)
        {
            winOverlay.SetActive(isWinVisible);
            failOverlay.SetActive(isFailVisible);
        }

        private void UpdateTimerText(bool force = false)
        {
            if (!hasTimeLimit)
            {
                return;
            }

            int displaySeconds = Mathf.CeilToInt(remainingTimeSeconds);
            if (!force && displaySeconds == lastDisplayedTimerSeconds)
            {
                return;
            }

            lastDisplayedTimerSeconds = displaySeconds;
            int minutes = displaySeconds / 60;
            int seconds = displaySeconds % 60;
            string timerValue = $"{minutes:00}:{seconds:00}";
            timerText.text = timerValue;
        }
    }
}
