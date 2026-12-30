// Lunyx ESP add-on for the community-restored GILLA V82 project.
// This is an ordinary in-process Unity gameplay modification. It contains no
// process injection, memory editing, anti-cheat bypass, or concealment logic.
// Preserve the original GILLA project attribution when redistributing the project.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using GorillaLocomotion;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class GillaMonsterESP : MonoBehaviour
{
    private const float RayLength = 1.25f;
    private const float BoxWidthScale = 0.004f;
    private static readonly Color MonsterRed = new Color(1f, 0.08f, 0.06f, 1f);
    private static readonly Color MenuPurple = new Color(0.42f, 0.12f, 0.78f, 0.96f);
    private static readonly Color MenuPurpleBright = new Color(0.68f, 0.34f, 1f, 1f);

    private readonly Dictionary<MonsterBrain, LineRenderer> boxes = new Dictionary<MonsterBrain, LineRenderer>();
    private readonly List<MonsterBrain> remove = new List<MonsterBrain>();
    private readonly Vector3[] corners = new Vector3[16];

    private Player player;
    private Transform leftHand;
    private Transform rightHand;
    private Transform head;
    private Canvas canvas;
    private Text espButtonText;
    private BoxCollider espButtonCollider;
    private Material lineMaterial;
    private bool menuVisible;
    private bool espEnabled;
    private bool yWasPressed;
    private bool triggerWasPressed;
    private bool shaderWarningShown;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        const string bootstrapName = "Lunyx ESP Bootstrap";
        GameObject host = GameObject.Find(bootstrapName);
        if (host == null)
        {
            host = new GameObject(bootstrapName);
            Object.DontDestroyOnLoad(host);
        }

        if (host.GetComponent<GillaMonsterESPBootstrap>() == null)
            host.AddComponent<GillaMonsterESPBootstrap>();

        EnsureAttached();
    }

    internal static void EnsureAttached()
    {
        Player p = Player.Instance != null ? Player.Instance : FindObjectOfType<Player>();
        if (p == null) return;
        if (p.GetComponent<GillaMonsterESP>() == null)
            p.gameObject.AddComponent<GillaMonsterESP>();
    }

    private void Start()
    {
        BindPlayer();
        BuildMenu();
    }

    private void BindPlayer()
    {
        player = Player.Instance != null ? Player.Instance : FindObjectOfType<Player>();
        if (player == null) return;

        leftHand = player.leftHandFollower;
        rightHand = player.rightHandFollower;
        head = player.headCollider != null
            ? player.headCollider.transform
            : Camera.main != null ? Camera.main.transform : null;
    }

    private void Update()
    {
        if (player == null || leftHand == null || head == null)
        {
            BindPlayer();
            if (player == null || leftHand == null || head == null) return;
        }

        bool yPressed = ReadButton(XRNode.LeftHand, CommonUsages.secondaryButton);
        if (yPressed && !yWasPressed)
        {
            menuVisible = !menuVisible;
            if (canvas != null) canvas.gameObject.SetActive(menuVisible);
        }
        yWasPressed = yPressed;

        bool triggerPressed = rightHand != null && ReadTrigger(XRNode.RightHand);
        if (triggerPressed && !triggerWasPressed && menuVisible && espButtonCollider != null && rightHand != null)
        {
            Ray ray = new Ray(rightHand.position, rightHand.forward);
            RaycastHit hit;
            if (espButtonCollider.Raycast(ray, out hit, RayLength))
                SetEsp(!espEnabled);
        }
        triggerWasPressed = triggerPressed;

        if (menuVisible && canvas != null)
        {
            canvas.transform.SetPositionAndRotation(
                leftHand.position + leftHand.forward * 0.12f + leftHand.up * 0.10f,
                leftHand.rotation * Quaternion.Euler(0f, 180f, 0f));
        }

        if (espEnabled) UpdateBoxes();
        else if (boxes.Count != 0) ClearBoxes();
    }

    private static bool ReadButton(XRNode node, InputFeatureUsage<bool> feature)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        bool value;
        return device.isValid && device.TryGetFeatureValue(feature, out value) && value;
    }

    private static bool ReadTrigger(XRNode node)
    {
        InputDevice device = InputDevices.GetDeviceAtXRNode(node);
        if (!device.isValid) return false;

        bool pressed;
        if (device.TryGetFeatureValue(CommonUsages.triggerButton, out pressed) && pressed)
            return true;

        float value;
        return device.TryGetFeatureValue(CommonUsages.trigger, out value) && value > 0.75f;
    }

    private void BuildMenu()
    {
        if (canvas != null) return;

        GameObject root = new GameObject("Lunyx ESP Menu");
        root.transform.SetParent(transform, false);
        canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 10f;
        root.AddComponent<GraphicRaycaster>();

        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(360f, 190f);
        canvasRect.localScale = Vector3.one * 0.0015f;

        GameObject panel = new GameObject("Purple Panel");
        panel.transform.SetParent(root.transform, false);
        RectTransform panelRect = panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        Image panelImage = panel.AddComponent<Image>();
        panelImage.color = new Color(0.075f, 0.035f, 0.13f, 0.96f);

        Text title = MakeText(panel.transform, "LUNYX  /  MONSTER ESP", 22, MenuPurpleBright);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0.05f, 0.62f);
        titleRect.anchorMax = new Vector2(0.95f, 0.92f);
        titleRect.offsetMin = titleRect.offsetMax = Vector2.zero;

        GameObject button = new GameObject("ESP Toggle");
        button.transform.SetParent(panel.transform, false);
        RectTransform buttonRect = button.AddComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(0.12f, 0.16f);
        buttonRect.anchorMax = new Vector2(0.88f, 0.58f);
        buttonRect.offsetMin = buttonRect.offsetMax = Vector2.zero;
        Image buttonImage = button.AddComponent<Image>();
        buttonImage.color = MenuPurple;

        // The collider is sized in canvas-local units and inherits the canvas scale.
        espButtonCollider = button.AddComponent<BoxCollider>();
        espButtonCollider.size = new Vector3(300f, 75f, 20f);
        espButtonCollider.center = Vector3.zero;

        espButtonText = MakeText(button.transform, "ESP  OFF", 24, Color.white);
        RectTransform textRect = espButtonText.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        Text hint = MakeText(panel.transform, "Y: SHOW / HIDE     RIGHT TRIGGER: TOGGLE", 12,
            new Color(0.82f, 0.75f, 0.92f, 1f));
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = new Vector2(0.03f, 0.02f);
        hintRect.anchorMax = new Vector2(0.97f, 0.14f);
        hintRect.offsetMin = hintRect.offsetMax = Vector2.zero;

        root.SetActive(false);
        menuVisible = false;
    }

    private static Text MakeText(Transform parent, string value, int size, Color color)
    {
        GameObject go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private void SetEsp(bool enabled)
    {
        espEnabled = enabled;
        if (espButtonText != null)
            espButtonText.text = enabled ? "ESP  ON" : "ESP  OFF";
        if (!enabled) ClearBoxes();
    }

    private void UpdateBoxes()
    {
        remove.Clear();

        // MonsterBrain.All is the V82 runtime registry maintained by MonsterBrain.OnEnable/OnDisable.
        foreach (MonsterBrain brain in MonsterBrain.All)
        {
            if (brain == null || !brain.isActiveAndEnabled)
                continue;

            LineRenderer line;
            if (!boxes.TryGetValue(brain, out line) || line == null)
            {
                line = CreateBox(brain.name);
                boxes[brain] = line;
            }

            CharacterController controller = brain.GetComponent<CharacterController>();
            Bounds bounds = controller != null && controller.enabled
                ? controller.bounds
                : new Bounds(brain.transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.8f));
            DrawBox(line, bounds);
        }

        foreach (KeyValuePair<MonsterBrain, LineRenderer> pair in boxes)
        {
            if (pair.Key == null || !pair.Key.isActiveAndEnabled)
                remove.Add(pair.Key);
        }

        for (int i = 0; i < remove.Count; i++)
        {
            LineRenderer line;
            if (boxes.TryGetValue(remove[i], out line) && line != null)
                Destroy(line.gameObject);
            boxes.Remove(remove[i]);
        }
    }

    private LineRenderer CreateBox(string monsterName)
    {
        GameObject go = new GameObject("Lunyx ESP Box - " + monsterName);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = corners.Length;
        line.loop = false;
        line.startWidth = 0.025f;
        line.endWidth = 0.025f;
        line.startColor = MonsterRed;
        line.endColor = MonsterRed;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;

        Material material = GetLineMaterial();
        if (material != null)
            line.sharedMaterial = material;
        return line;
    }

    private Material GetLineMaterial()
    {
        if (lineMaterial != null) return lineMaterial;

        // Resources.Load keeps the custom shader referenced in the player build; Shader.Find alone
        // is vulnerable to shader stripping when no material references the shader at build time.
        Shader shader = Resources.Load<Shader>("LunyxESPAlwaysVisible");
        if (shader == null) shader = Shader.Find("Hidden/Lunyx/ESPAlwaysVisible");

        // This fallback remains visible in front of ordinary geometry but is not guaranteed through walls.
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            if (!shaderWarningShown)
            {
                Debug.LogError("[Lunyx ESP] No compatible line shader was found. ESP boxes cannot be rendered.");
                shaderWarningShown = true;
            }
            return null;
        }

        lineMaterial = new Material(shader);
        lineMaterial.name = "Lunyx ESP Lines";
        return lineMaterial;
    }

    private void DrawBox(LineRenderer line, Bounds bounds)
    {
        Vector3 c = bounds.center;
        Vector3 e = bounds.extents;
        float x0 = c.x - e.x, x1 = c.x + e.x;
        float y0 = c.y - e.y, y1 = c.y + e.y;
        float z0 = c.z - e.z, z1 = c.z + e.z;

        corners[0] = new Vector3(x0, y0, z0);
        corners[1] = new Vector3(x1, y0, z0);
        corners[2] = new Vector3(x1, y0, z1);
        corners[3] = new Vector3(x0, y0, z1);
        corners[4] = new Vector3(x0, y0, z0);
        corners[5] = new Vector3(x0, y1, z0);
        corners[6] = new Vector3(x1, y1, z0);
        corners[7] = new Vector3(x1, y0, z0);
        corners[8] = new Vector3(x1, y1, z0);
        corners[9] = new Vector3(x1, y1, z1);
        corners[10] = new Vector3(x1, y0, z1);
        corners[11] = new Vector3(x1, y1, z1);
        corners[12] = new Vector3(x0, y1, z1);
        corners[13] = new Vector3(x0, y0, z1);
        corners[14] = new Vector3(x0, y1, z1);
        corners[15] = new Vector3(x0, y1, z0);

        line.SetPositions(corners);
        float distance = head != null ? Vector3.Distance(head.position, bounds.center) : 5f;
        line.widthMultiplier = Mathf.Clamp(distance * BoxWidthScale, 0.008f, 0.08f);
    }

    private void ClearBoxes()
    {
        foreach (LineRenderer line in boxes.Values)
        {
            if (line != null) Destroy(line.gameObject);
        }
        boxes.Clear();
    }

    private void OnDisable()
    {
        ClearBoxes();
        menuVisible = false;
        if (canvas != null) canvas.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        ClearBoxes();
        if (lineMaterial != null) Destroy(lineMaterial);
        if (canvas != null) Destroy(canvas.gameObject);
    }
}

// This persistent helper retries attachment because the GorillaLocomotion Player can be
// instantiated after Unity's initial AfterSceneLoad callback on some startup paths.
[AddComponentMenu("")]
internal sealed class GillaMonsterESPBootstrap : MonoBehaviour
{
    private float nextAttempt;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        nextAttempt = 0f;
        GillaMonsterESP.EnsureAttached();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextAttempt) return;
        nextAttempt = Time.unscaledTime + 0.5f;
        GillaMonsterESP.EnsureAttached();
    }
}
