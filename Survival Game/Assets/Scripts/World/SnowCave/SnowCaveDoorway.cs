using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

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

    public void Configure(Transform actor, ProceduralTerrainStreamer terrain)
    {
        player = actor;
        streamer = terrain;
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
            Debug.LogError("Create the ice cave using Tools > Snow Cave > Create Test Interior.", this);
            yield break;
        }
        busy = true;
        returnPoint = player.position + transform.forward * 4f + Vector3.up * 0.25f;
        returnRotation = Quaternion.LookRotation(transform.forward);
        resumeStreaming = streamer != null && streamer.enabled;
        if (resumeStreaming)
            streamer.enabled = false;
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
            Debug.LogError("IceBossCave needs an exit with an arrival marker.", this);
            yield return SceneManager.UnloadSceneAsync(scene);
            if (resumeStreaming)
                streamer.enabled = true;
            busy = false;
            yield break;
        }
        exit.doorway = this;
        MovePlayer(exit.arrival.position, exit.arrival.rotation);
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
        Scene scene = exit.gameObject.scene;
        MovePlayer(returnPoint, returnRotation);
        yield return SceneManager.UnloadSceneAsync(scene);
        exit = null;
        if (resumeStreaming)
            streamer.enabled = true;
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
