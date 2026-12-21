using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(SphereCollider))]
[DisallowMultipleComponent]
public sealed class DesertAltar : MonoBehaviour
{
    [Header("Interaction in world units")]
    [SerializeField] private Renderer stoneRing;
    [SerializeField, Min(.1f)] private float rimRadius = 6f;
    [SerializeField, Min(.05f)] private float reachOutside = 2f;
    [SerializeField, Min(.1f)] private float heightTolerance = 4f;

    [Header("Golden sparks")]
    [SerializeField, Min(0)] private float symbolHeight = 2.4f;
    [SerializeField, Min(.1f)] private float symbolSize = 1.8f;
    [SerializeField] private UnityEvent onAwaken = new UnityEvent();

    private PlayerMovement player;
    private CharacterController body;
    private Transform sign;
    private readonly RawImage[] motes = new RawImage[16];
    private Camera view;
    private GUIStyle style;
    private bool near, used;
    private float nextSearch, brightness, fired;

    private Vector3 Centre
    {
        get
        {
            Vector3 p = transform.position;
            if (stoneRing)
            {
                Vector3 c = stoneRing.bounds.center;
                p.x = c.x;
                p.z = c.z;
            }
            return p;
        }
    }

    private float Radius
    {
        get
        {
            if (!stoneRing) return rimRadius;
            Vector3 e = stoneRing.bounds.extents;
            return Mathf.Max(.1f, Mathf.Max(e.x, e.z));
        }
    }

    private void Awake()
    {
        GetComponent<SphereCollider>().isTrigger = true;
        var go = new GameObject("Altar Sparks", typeof(RectTransform), typeof(Canvas));
        sign = go.transform;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        sign.localScale = Vector3.one * .01f;
        sign.position = Centre + Vector3.up * symbolHeight;
        for (int i = 0; i < motes.Length; i++)
        {
            motes[i] = MakeImage("Spark", Texture2D.whiteTexture);
            motes[i].rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
        }
        Debug.Log($"[Altar] Rim {Radius:F1}, F prompt within {Radius + reachOutside:F1} world units.", this);
    }

    private RawImage MakeImage(string label, Texture texture)
    {
        var go = new GameObject(label, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(sign, false);
        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        img.texture = texture;
        return img;
    }

    private void Update()
    {
        near = false;
        if (used) return;
        if (!player && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<PlayerMovement>();
            if (player) body = player.GetComponent<CharacterController>();
        }
        if (!player || !player.isActiveAndEnabled || Time.timeScale <= 0f) return;
        Vector3 delta = (body && body.enabled ? body.bounds.center : player.transform.position) - Centre;
        float range = Radius + reachOutside;
        near = Mathf.Abs(delta.y) <= heightTolerance && delta.x * delta.x + delta.z * delta.z <= range * range;
        var keyboard = Keyboard.current;
        if (!near || keyboard == null || keyboard.eKey.wasPressedThisFrame ||
            !keyboard.fKey.wasPressedThisFrame) return;
        used = true;
        near = false;
        fired = Time.time;
        Debug.Log("[Altar] Awaken requested.", this);
        onAwaken.Invoke();
    }

    private void LateUpdate()
    {
        if (!sign || !sign.gameObject.activeSelf) return;
        float burst = used ? Mathf.Clamp01((Time.time - fired) / .85f) : 0f;
        if (burst >= 1f) { sign.gameObject.SetActive(false); return; }
        if (!view || !view.isActiveAndEnabled)
        {
            view = Camera.main;
            if (!view) view = FindFirstObjectByType<Camera>();
            if (!view) return;
        }
        if ((view.cullingMask & (1 << sign.gameObject.layer)) == 0)
        {
            for (int i = 0; i < 32; i++)
                if ((view.cullingMask & (1 << i)) != 0)
                {
                    sign.gameObject.layer = i;
                    foreach (Transform t in sign) t.gameObject.layer = i;
                    break;
                }
        }
        brightness = Mathf.MoveTowards(brightness, near || used ? 1f : 0f, Time.deltaTime * 3f);
        Vector3 p = Centre;
        if (stoneRing) p.y = Mathf.Max(p.y, stoneRing.bounds.max.y);
        float t0 = Time.time;
        sign.SetPositionAndRotation(p + Vector3.up * (symbolHeight + .14f * Mathf.Sin(t0 * 2) + burst * .9f), view.transform.rotation);
        float size = symbolSize * 150f * (1f + .15f * brightness + burst * .85f);
        for (int i = 0; i < motes.Length; i++)
        {
            float f = Mathf.Repeat(.19f * t0 + i * .618f, 1f);
            float w = Mathf.Sin(f * Mathf.PI);
            motes[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(i * 9.7f + 1.7f * f) * .62f, f * 1.45f - .73f) * size;
            motes[i].rectTransform.sizeDelta = Vector2.one * (size * .023f * w);
            motes[i].color = new Color(1f, .79f, .14f, w * (1f - burst));
        }
    }

    private void OnDrawGizmosSelected()
    {
        DrawCircle(Radius, Color.yellow);
        DrawCircle(Radius + reachOutside, Color.cyan);
    }

    private void DrawCircle(float radius, Color colour)
    {
        Gizmos.color = colour;
        Vector3 c = Centre + Vector3.up * .12f;
        Vector3 last = c + Vector3.forward * radius;
        for (int i = 1; i <= 96; i++)
        {
            float a = i * Mathf.PI / 48f;
            Vector3 next = c + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius;
            Gizmos.DrawLine(last, next);
            last = next;
        }
    }

    private void OnEnable() { if (sign) sign.gameObject.SetActive(!used); }
    private void OnDisable() { if (sign) sign.gameObject.SetActive(false); near = false; }
    private void OnGUI()
    {
        if (!near || used || !player || !player.isActiveAndEnabled) return;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
            style.normal.textColor = new Color(1f, .86f, .48f);
        }
        style.fontSize = Mathf.Clamp(Screen.height / 45, 14, 26);
        float w = Mathf.Min(Screen.width - 12, style.fontSize * 19f);
        Rect r = new Rect((Screen.width - w) * .5f, Screen.height * .75f, w, style.fontSize * 2.3f);
        Color previous = GUI.color;
        GUI.color = new Color(.08f, .045f, .015f, .87f);
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(r, "[ F ]   Awaken the Desert Guardian", style);
        GUI.color = previous;
    }

    public void Rearm()
    {
        used = false;
        if (sign) sign.gameObject.SetActive(true);
    }

    private void OnDestroy()
    {
        if (sign) Destroy(sign.gameObject);
    }
}
