using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Stranded.Loading
{
    /// Put on the root of a dedicated Canvas (Sort Order 999) that also has a CanvasGroup.
    /// LoadGameplay() fades the overlay in, loads the gameplay scene asynchronously, then keeps
    /// the overlay up until PlayerSpawnFreeze reports that terrain and NavMesh are ready.
    public class SceneLoader : MonoBehaviour
    {
        [SerializeField] private string gameplaySceneName = "ProceduralWorldTest";

        [Header("UI")]
        [SerializeField] private CanvasGroup overlay;
        [Tooltip("A child Image of the bar background, stretched to fill it. Its right edge is moved to show progress.")]
        [SerializeField] private RectTransform progressFill;
        [SerializeField] private TMP_Text percentText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text tipText;

        [Header("Timing")]
        [SerializeField] private float fadeTime = 0.4f;
        [SerializeField] private float minimumShowTime = 3f;
        [SerializeField] private float worldReadyTimeout = 60f;
        [SerializeField] private float tipInterval = 6f;

        [Header("Survival tips")]
        [SerializeField]
        private string[] tips =
        {
            "Hunting animals drops food. Eat to restore health and hunger.",
            "Stamina stops regenerating when your hunger is low. Keep eating.",
            "Blocking massively reduces damage, but drains stamina while you hold it.",
            "Ice creatures take double damage from fire weapons.",
            "Defeating a mini-boss makes the whole world more dangerous.",
            "Sprinting and blocking both drain stamina. Pick your moments.",
            "Distant pickups vanish. Collect what you need before you wander off."
        };

        private bool loading;
        private float targetProgress;
        private float shownProgress;

        private void Awake()
        {
            if (overlay != null)
            {
                overlay.alpha = 0f;
                overlay.blocksRaycasts = false;
                overlay.interactable = false;
            }
        }

        public void LoadGameplay()
        {
            if (loading) return;
            StartCoroutine(LoadRoutine());
        }

        private void Update()
        {
            shownProgress = Mathf.MoveTowards(shownProgress, targetProgress, 0.7f * Time.unscaledDeltaTime);
            if (progressFill != null) progressFill.anchorMax = new Vector2(shownProgress, 1f);
            if (percentText != null) percentText.text = Mathf.RoundToInt(shownProgress * 100f) + "%";
        }

        private IEnumerator LoadRoutine()
        {
            loading = true;
            DontDestroyOnLoad(transform.root.gameObject);   // survive the scene change
            float startTime = Time.unscaledTime;

            overlay.blocksRaycasts = true;
            SetProgress(0f, "Preparing");
            yield return Fade(1f);
            StartCoroutine(CycleTips());

            AsyncOperation op = SceneManager.LoadSceneAsync(gameplaySceneName);
            op.allowSceneActivation = false;
            while (op.progress < 0.9f)
            {
                SetProgress(op.progress / 0.9f * 0.4f, "Loading scene");
                yield return null;
            }

            SetProgress(0.4f, "Starting world");
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            yield return null;   // let Awake/Start in the new scene run

            bool hasGate = FindFirstObjectByType<PlayerSpawnFreeze>() != null;
            if (!hasGate)
                Debug.LogWarning("SceneLoader: no PlayerSpawnFreeze in the gameplay scene, so I can't tell when the world is ready.");

            float waitStart = Time.unscaledTime;
            while (hasGate && !PlayerSpawnFreeze.WorldReady &&
                   Time.unscaledTime - waitStart < worldReadyTimeout)
            {
                SetProgress(0.4f + 0.6f * PlayerSpawnFreeze.Progress, PlayerSpawnFreeze.Status);
                yield return null;
            }

            while (Time.unscaledTime - startTime < minimumShowTime) yield return null;

            SetProgress(1f, "Ready");
            while (shownProgress < 0.999f) yield return null;
            yield return new WaitForSecondsRealtime(0.25f);

            yield return Fade(0f);
            overlay.blocksRaycasts = false;
            Destroy(transform.root.gameObject);
        }

        private void SetProgress(float value, string status)
        {
            targetProgress = Mathf.Max(targetProgress, value);
            if (statusText != null) statusText.text = status;
        }

        private IEnumerator Fade(float target)
        {
            float from = overlay.alpha;
            float t = 0f;
            while (t < fadeTime)
            {
                t += Time.unscaledDeltaTime;
                overlay.alpha = Mathf.Lerp(from, target, t / fadeTime);
                yield return null;
            }
            overlay.alpha = target;
        }

        private IEnumerator CycleTips()
        {
            if (tipText == null || tips == null || tips.Length == 0) yield break;
            int i = Random.Range(0, tips.Length);
            while (true)
            {
                tipText.text = tips[i];
                i = (i + 1) % tips.Length;
                yield return new WaitForSecondsRealtime(tipInterval);
            }
        }
    }
}
