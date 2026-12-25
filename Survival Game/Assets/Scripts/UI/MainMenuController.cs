using UnityEngine;
using UnityEngine.UI;
using Stranded.Core;
using Stranded.Character;
using Stranded.Loading;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Stranded.UI
{
    /// Title screen + panel switching. CONTINUE / NEW GAME / SETTINGS / QUIT.
    public class MainMenuController : MonoBehaviour
    {
        [Header("Panels")]
        [SerializeField] private GameObject titlePanel;
        [SerializeField] private GameObject creatorPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("3D stage (pedestal + preview character)")]
        [SerializeField] private GameObject creatorStage;

        [Header("Title buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Creator")]
        [SerializeField] private CharacterCreatorUI creatorUI;
        [SerializeField] private Button creatorBackButton;

        [Header("Settings")]
        [SerializeField] private Slider volumeSlider;
        [SerializeField] private Button settingsBackButton;

        [Header("Loading")]
        [SerializeField] private SceneLoader loader;

        private const string VolumeKey = "Stranded.Volume";

        private enum MenuScreen { Title, Creator, Settings }
        private MenuScreen screen;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (continueButton != null) continueButton.onClick.AddListener(OnContinue);
            if (newGameButton != null) newGameButton.onClick.AddListener(OnNewGame);
            if (settingsButton != null) settingsButton.onClick.AddListener(() => Show(MenuScreen.Settings));
            if (quitButton != null) quitButton.onClick.AddListener(OnQuit);
            if (creatorBackButton != null) creatorBackButton.onClick.AddListener(() => Show(MenuScreen.Title));
            if (settingsBackButton != null) settingsBackButton.onClick.AddListener(() => Show(MenuScreen.Title));
            if (creatorUI != null) creatorUI.BeginRequested += OnBegin;

            float volume = PlayerPrefs.GetFloat(VolumeKey, 1f);
            AudioListener.volume = volume;
            if (volumeSlider != null)
            {
                volumeSlider.minValue = 0f;
                volumeSlider.maxValue = 1f;
                volumeSlider.SetValueWithoutNotify(volume);
                volumeSlider.onValueChanged.AddListener(v =>
                {
                    AudioListener.volume = v;
                    PlayerPrefs.SetFloat(VolumeKey, v);
                });
            }
        }

        private void Start() { Show(MenuScreen.Title); }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape) && screen != MenuScreen.Title)
                Show(MenuScreen.Title);
        }

        private void Show(MenuScreen target)
        {
            screen = target;
            if (titlePanel != null) titlePanel.SetActive(target == MenuScreen.Title);
            if (creatorPanel != null) creatorPanel.SetActive(target == MenuScreen.Creator);
            if (settingsPanel != null) settingsPanel.SetActive(target == MenuScreen.Settings);
            if (creatorStage != null) creatorStage.SetActive(target == MenuScreen.Creator);

            if (target == MenuScreen.Title && continueButton != null)
                continueButton.interactable = GameSession.HasContinue;

            if (target == MenuScreen.Creator && creatorUI != null)
                creatorUI.Open(new PlayerAppearanceData());
        }

        private void OnNewGame() { Show(MenuScreen.Creator); }

        // Called after the creator has already saved the appearance.
        private void OnBegin()
        {
            GameSession.StartNew();
            loader.LoadGameplay();
        }

        private void OnContinue()
        {
            PlayerAppearanceStore.Current = PlayerAppearanceStore.Load() ?? new PlayerAppearanceData();
            GameSession.Continue();
            loader.LoadGameplay();
        }

        private void OnQuit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
