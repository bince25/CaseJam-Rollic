using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CaseJam.Runtime
{
    public class MainMenuController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Button playButton;

        [Header("Scene")]
        [SerializeField] private string gameSceneName = "Game";
        [SerializeField] private int fallbackBuildIndex = 1;

        private void Awake()
        {
            playButton.onClick.AddListener(OnPlayButtonPressed);
        }

        private void OnDestroy()
        {
            playButton.onClick.RemoveListener(OnPlayButtonPressed);
        }

        public void OnPlayButtonPressed()
        {
            if (!string.IsNullOrWhiteSpace(gameSceneName) && Application.CanStreamedLevelBeLoaded(gameSceneName))
            {
                SceneManager.LoadScene(gameSceneName);
                return;
            }

            SceneManager.LoadScene(fallbackBuildIndex);
        }
    }
}