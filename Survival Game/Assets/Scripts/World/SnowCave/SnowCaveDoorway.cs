using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class SnowCaveDoorway : MonoBehaviour
{
    public const string SceneName = "IceBossCave";
    private Transform player;
    private ProceduralTerrainStreamer streamer;
    private SnowCaveExit exit;
    private Vector3 returnPoint;
    private Quaternion returnRotation;
    private bool busy;
    private bool resumeStreaming;

    private CanvasGroup loadingScreen;
    private TMP_Text loadingText;
    private float previousTimeScale;
    private bool transitionPaused;
    private float loadingStarted;

    private Scene outdoorScene;
    private Light outdoorSun;
    private bool sunWasEnabled;

    public void Configure(Transform actor, ProceduralTerrainStreamer terrain)
    {
        player = actor;
        streamer = terrain;

        GameObject screen = GameObject.Find("CaveLoadingScreen");

        if (screen != null)
        {
            loadingScreen = screen.GetComponent<CanvasGroup>();
            loadingText = screen.GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void LateUpdate()
    {
        if (exit == null || player == null || busy)
            return;

        if (SceneManager.GetActiveScene() != exit.gameObject.scene)
            return;

        exit.UpdateFog(player.position);
        if (Time.frameCount % 120 == 0)
        {
            Debug.Log($"Cave Fog | Start: {RenderSettings.fogStartDistance} | End: {RenderSettings.fogEndDistance}");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!busy && exit == null && IsPlayer(other))
        {
            StartCoroutine(Enter());
        }
    }

    public bool IsPlayer(Collider other)
    {
        return player != null && (other.transform == player || other.transform.IsChildOf(player));
    }

    private IEnumerator Enter()
    {
        if (!Application.CanStreamedLevelBeLoaded(SceneName))
        {
            yield break;
        }
        busy = true;
        returnPoint = player.position + transform.forward * 4f + Vector3.up * 0.25f;
        returnRotation = Quaternion.LookRotation(transform.forward);
        resumeStreaming = streamer != null && streamer.enabled;
        if (resumeStreaming)
            streamer.enabled = false;
        yield return ShowLoading("Entering Ice Cavern...");
        yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Additive);
        Scene scene = SceneManager.GetSceneByName(SceneName);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            exit = root.GetComponentInChildren<SnowCaveExit>();
            if (exit != null)
                break;
        }
        if (exit == null || exit.arrival == null)
        {
            yield return SceneManager.UnloadSceneAsync(scene);
            if (resumeStreaming)
                streamer.enabled = true;
            yield return HideLoading();
            busy = false;
            yield break;
        }
        exit.doorway = this;
        outdoorScene = SceneManager.GetActiveScene();
        outdoorSun = RenderSettings.sun;

        if (outdoorSun != null)
        {
            sunWasEnabled = outdoorSun.enabled;
            outdoorSun.enabled = false;
        }

        SceneManager.SetActiveScene(scene);
        if (streamer != null)
            streamer.SuspendOutdoorWorld();

        MovePlayer(exit.arrival.position, exit.arrival.rotation);
        yield return HideLoading();
        busy = false;
    }

    public void ReturnOutside()
    {
        if (!busy && exit != null)
            StartCoroutine(Leave());
    }

    private IEnumerator Leave()
    {
        busy = true;

        yield return ShowLoading("Returning to the surface...");

        Scene scene = exit.gameObject.scene;

        SceneManager.SetActiveScene(outdoorScene);

        if (outdoorSun != null)
        {
            outdoorSun.enabled = sunWasEnabled;
        }

        if (streamer != null)
            streamer.ResumeOutdoorWorld();

        MovePlayer(returnPoint, returnRotation);

        yield return SceneManager.UnloadSceneAsync(scene);

        exit = null;

        if (resumeStreaming)
            streamer.enabled = true;

        yield return HideLoading();

        busy = false;
    }

    private IEnumerator ShowLoading(string message)
    {
        previousTimeScale = Time.timeScale;
        transitionPaused = true;
        Time.timeScale = 0f;

        if (loadingScreen == null)
        {
            yield break;
        }

        if (loadingText != null)
            loadingText.text = message;

        loadingScreen.blocksRaycasts = true;

        while (loadingScreen.alpha < 1f)
        {
            loadingScreen.alpha = Mathf.MoveTowards(
                loadingScreen.alpha, 1f, Time.unscaledDeltaTime * 2f
            );

            yield return null;
        }

        loadingStarted = Time.realtimeSinceStartup;
        yield return null;
    }

    private IEnumerator HideLoading()
    {
        if (loadingScreen != null)
        {
            float remaining = 1.5f - (Time.realtimeSinceStartup - loadingStarted);

            if (remaining > 0f)
                yield return new WaitForSecondsRealtime(remaining);

            while (loadingScreen.alpha > 0f)
            {
                loadingScreen.alpha = Mathf.MoveTowards(
                    loadingScreen.alpha, 0f, Time.unscaledDeltaTime * 2f
                );

                yield return null;
            }

            loadingScreen.blocksRaycasts = false;
        }

        RestoreTime();
    }

    private void RestoreTime()
    {
        if (transitionPaused)
        {
            Time.timeScale = previousTimeScale;
            transitionPaused = false;
        }
    }

    private void OnDisable()
    {
        if (!transitionPaused)
            return;

        if (loadingScreen != null)
        {
            loadingScreen.alpha = 0f;
            loadingScreen.blocksRaycasts = false;
        }

        RestoreTime();
        busy = false;
    }

    private void MovePlayer(Vector3 point, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        bool restore = controller != null && controller.enabled;
        if (restore)
            controller.enabled = false;
        player.SetPositionAndRotation(point, rotation);
        if (player.TryGetComponent(out Rigidbody body))
        {
            body.position = point;
            body.rotation = rotation;
            if (!body.isKinematic)
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }
        Physics.SyncTransforms();
        if (restore)
            controller.enabled = true;
    }
}
