using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// The inset follows the live head or tray. Render only its meshes, so a passing
// commuter can never block the shot and the ride camera never needs to move.
internal sealed class RushHourComicPanels
{
    enum Shot { Passenger, Streak, Cake }

    sealed class Subject
    {
        public readonly Transform focus;
        readonly Renderer[] parts;
        readonly int[] originalLayers;

        public Subject(Transform focus, Transform root)
        {
            this.focus = focus;
            parts = root.GetComponentsInChildren<Renderer>(true);
            originalLayers = new int[parts.Length];
        }

        // These runtime meshes have no colliders. The main camera sees both
        // layers, while the close-up sees only the selected actor's meshes.
        public void Select(bool selected)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                if (!parts[i]) continue;
                var part = parts[i].gameObject;
                if (selected) originalLayers[i] = part.layer;
                part.layer = selected ? InsetLayer : originalLayers[i];
            }
        }
    }

    const int InsetLayer = 2; // Ignore Raycast, unused by the carriage.
    const int PortraitLayer = 1; // TransparentFX is excluded by the passenger camera.
    const float Lifetime = 1.08f;
    static readonly int Panel = Shader.PropertyToID("_Panel");
    readonly Camera camera;
    readonly RenderTexture target;
    readonly Canvas canvas;
    readonly RawImage image;
    readonly Material material;
    readonly MeshRenderer streakHead;
    readonly Subject hero, dessert, left, right;
    Subject subject;
    Shot shot;
    int side;
    double start = double.NegativeInfinity;

    public RushHourComicPanels(MeshRenderer playerHead, Transform cakeModel, Transform leftHead, Transform rightHead)
    {
        // Only the hair is shared between cameras. Keep the round head in
        // the carriage, including during the streak and its afterimages.
        var head = playerHead.transform;
        hero = new Subject(head, head.parent.Find("Hair"));
        var portrait = new GameObject("Streak portrait") { layer = PortraitLayer };
        portrait.transform.SetParent(head, false);
        portrait.AddComponent<MeshFilter>().sharedMesh = Resources.Load<Mesh>("PlayerHead");
        streakHead = portrait.AddComponent<MeshRenderer>();
        streakHead.enabled = false;
        streakHead.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        streakHead.receiveShadows = false;
        streakHead.sharedMaterials = playerHead.sharedMaterials;
        var expression = new MaterialPropertyBlock();
        playerHead.GetPropertyBlock(expression, 1);
        expression.SetFloat("_UseFaceUV", 1f);
        streakHead.SetPropertyBlock(expression, 1);

        dessert = new Subject(cakeModel.parent, cakeModel);
        left = new Subject(leftHead, leftHead.parent.parent);
        right = new Subject(rightHead, rightHead.parent.parent);

        camera = new GameObject("Comic close-up").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.nearClipPlane = .04f;
        camera.farClipPlane = 2f;
        camera.cullingMask = (1 << InsetLayer) | (1 << PortraitLayer);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.useOcclusionCulling = false;
        camera.allowHDR = camera.allowMSAA = false;
        var settings = camera.GetUniversalAdditionalCameraData();
        settings.renderShadows = false;
        settings.requiresDepthTexture = settings.requiresColorTexture = false;
        target = new RenderTexture(576, 320, 24, RenderTextureFormat.ARGB32)
        {
            name = "Comic portrait", wrapMode = TextureWrapMode.Clamp
        };
        camera.targetTexture = target;

        canvas = new GameObject("Comic cut-in", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        image = new GameObject("Reaction", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        image.rectTransform.SetParent(canvas.transform, false);
        image.raycastTarget = false;
        image.texture = target;
        image.material = material = new Material(Resources.Load<Shader>("ComicPanel"));
        canvas.enabled = false;
    }

    public void SetHeroSkin(MaterialPropertyBlock skin) => streakHead.SetPropertyBlock(skin, 0);

    public void Shove(int direction, int combo)
    {
        bool streak = combo > 0 && combo % RushHourImpactEffects.FireCombo == 0;
        // Reserve the run-up to a streak for the hero's close-up.
        if (!streak && combo % RushHourImpactEffects.FireCombo > 2) return;
        Begin(streak ? Shot.Streak : Shot.Passenger, direction);
    }

    public void CakeSlipped(int direction) => Begin(Shot.Cake, direction);

    void Begin(Shot next, int direction)
    {
        // Leave quiet stretches between reactions, even during a packed rush.
        double now = Time.timeAsDouble;
        if (now - start < (next == Shot.Passenger ? 8.0 : 2.0)) return;
        start = now;
        side = direction;
        shot = next;
        subject?.Select(false);
        subject = shot == Shot.Cake ? dessert : shot == Shot.Streak ? hero : side < 0 ? left : right;
        streakHead.enabled = shot == Shot.Streak;
        subject.Select(true);
    }

    public void Draw()
    {
        if (subject == null) return;
        float age = (float)(Time.timeAsDouble - start);
        if (age >= Lifetime)
        {
            Hide();
            return;
        }

        float progress = age / Lifetime;
        // Read the impact first, then the face.
        float slide = Mathf.SmoothStep(0, 1, (age - .085f) / .14f) * Mathf.SmoothStep(0, 1, (Lifetime - age) / .16f);
        RectTransform rect = image.rectTransform;
        float width = Mathf.Min(Screen.width * .274f, Screen.height * .49f);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(side < 0 ? 0f : 1f, .5f);
        rect.sizeDelta = new Vector2(width, width / 1.8f);
        rect.anchoredPosition = new Vector2(side * width * (1 - slide), Screen.height * .007f);
        material.SetVector(Panel, new Vector4(side, (float)shot, progress, 0));

        Transform focus = subject.focus;
        bool cake = shot == Shot.Cake;
        bool streak = shot == Shot.Streak;
        // Hold the horizon on a tilting tray. Follow only part of a falling
        // passenger's roll so the expression stays legible through the tumble.
        Quaternion view = cake ? Quaternion.Euler(14, side * 12, 0)
            : Quaternion.Slerp(Quaternion.LookRotation(focus.forward, Vector3.up), focus.rotation, .68f)
              * Quaternion.Euler(0, -side * (streak ? 19 : 8), 0);
        // Leave room for the angular chin inside the sloping ink frame.
        float halfHeight = cake ? .298f : (streak ? .98f : .84f) * focus.lossyScale.x;
        camera.orthographicSize = halfHeight * (1 - .082f * progress);
        Vector3 center = cake ? focus.position + Vector3.up * .111f : focus.position;
        if (streak) center += view * Vector3.up * .004f;
        center += view * Vector3.right * (-side * camera.orthographicSize * (cake ? .28f : .38f));
        camera.transform.SetPositionAndRotation(center - view * Vector3.forward, view);
        camera.enabled = canvas.enabled = true;
    }

    void Hide()
    {
        if (subject == null) return;
        subject.Select(false);
        subject = null;
        if (streakHead) streakHead.enabled = false;
        if (camera) camera.enabled = false;
        if (canvas) canvas.enabled = false;
    }

    public void Clear()
    {
        Hide();
        start = double.NegativeInfinity;
    }

    public void Dispose()
    {
        subject?.Select(false);
        if (streakHead) Object.Destroy(streakHead.gameObject);
        if (camera)
        {
            camera.targetTexture = null;
            Object.Destroy(camera.gameObject);
        }
        if (canvas) Object.Destroy(canvas.gameObject);
        Object.Destroy(material);
        if (target)
        {
            target.Release();
            Object.Destroy(target);
        }
    }
}
