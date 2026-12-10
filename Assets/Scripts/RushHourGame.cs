using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class RushHourGame : MonoBehaviour
{
    public float Integrity => ride.Integrity;
    public float LeftGap => ride.LeftGap;
    public float RightGap => ride.RightGap;
    public JourneyState State => ride.State;
    public int Combo => ride.Combo;
    public int BestCombo => ride.BestCombo;

    const int PassengerCount = 3;
    const float ContactSpacing = 0.51f;
    const double HitStopSeconds = 0.1;
    const float CameraShakeSeconds = 0.2f;
    const float CameraShakeDistance = 0.055f;
    readonly RushHourRide ride = new RushHourRide();
    readonly Transform[,] passengers = new Transform[2, PassengerCount];
    readonly float[] shownGap = new float[2];
    readonly Transform[] forearms = new Transform[2];
    readonly Transform[] palms = new Transform[2];
    readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
    Transform player, parcel;
    Mesh jacketMesh;
    Shader lit;
    float shoveTime, shoveDistance, shakeTime, clock, caseSag;
    int shoveSide, impactSide;
    double lastImpactTime = double.NegativeInfinity;
    Transform rideCamera;
    Vector3 cameraRestPosition;
    bool shakingCamera;

    bool InHitStop => Time.unscaledTimeAsDouble - lastImpactTime < HitStopSeconds;

    void Awake()
    {
        lit = Shader.Find("Universal Render Pipeline/Lit");
        jacketMesh = MakeJacketMesh();
        player = MakePerson("Player", 0, 0xbe7944);
        MakeCase();
        int[] coats = { 0x36535b, 0x766654, 0x5b626f, 0x625365, 0x69725f, 0x3f546d };
        for (int side = 0; side < 2; side++)
        for (int rank = 0; rank < PassengerCount; rank++)
        {
            int index = side * PassengerCount + rank;
            passengers[side, rank] = MakePerson((side == 0 ? "Left" : "Right") + " commuter " + (rank + 1), index + 1, coats[index]);
        }
        RestartRide();
    }

    public void RestartRide()
    {
        GetComponent<RushHourPiezo>()?.DiscardPendingInput();
        ride.Reset();
        ClearImpact();
        shownGap[0] = LeftGap;
        shownGap[1] = RightGap;
        shoveTime = shakeTime = clock = caseSag = 0f;
        if (player != null) Pose(0f);
    }

    public bool TryShove(int side)
    {
        if (InHitStop || !ride.Shove(side)) return false;
        shoveSide = side;
        bool hit = InHitStop;
        shoveDistance = hit ? Mathf.Max(0.22f, shownGap[side < 0 ? 0 : 1]) : 0.27f;
        shoveTime = hit ? 0.25f : 0.34f;
        if (hit) Pose(0f);
        return true;
    }

    public bool TryShake()
    {
        if (InHitStop || !ride.Shake()) return false;
        bool hit = InHitStop;
        shakeTime = hit ? 0.485f : 0.52f;
        if (hit) Pose(0f);
        return true;
    }

    void Update()
    {
        var keyboard = Keyboard.current;
        if (State == JourneyState.Riding)
        {
            if (keyboard != null)
            {
                if (keyboard.spaceKey.wasPressedThisFrame) TryShake();
                else if (keyboard.aKey.wasPressedThisFrame) TryShove(-1);
                else if (keyboard.dKey.wasPressedThisFrame) TryShove(1);
            }
        }
        else if (keyboard != null && keyboard.rKey.wasPressedThisFrame) RestartRide();

        // Only advance the part of this frame that falls after hit-stop.
        double liveTime = Time.unscaledTimeAsDouble - lastImpactTime - HitStopSeconds;
        if (liveTime <= 0) return;
        float dt = Time.deltaTime;
        if (liveTime < Time.unscaledDeltaTime)
            dt *= (float)(liveTime / Time.unscaledDeltaTime);

        ride.Advance(dt);
        Pose(dt);
    }

    void OnEnable() => ride.Impact += OnImpact;

    void OnDisable()
    {
        ride.Impact -= OnImpact;
        ClearImpact();
    }

    void OnImpact(int side)
    {
        lastImpactTime = Time.unscaledTimeAsDouble;
        impactSide = side;
        if (!rideCamera)
        {
            var mainCamera = Camera.main;
            if (mainCamera) rideCamera = mainCamera.transform;
        }
        if (!rideCamera || shakingCamera) return;
        cameraRestPosition = rideCamera.localPosition;
        shakingCamera = true;
    }

    void LateUpdate()
    {
        if (!shakingCamera) return;
        float elapsed = (float)(Time.unscaledTimeAsDouble - lastImpactTime);
        if (!rideCamera || elapsed >= CameraShakeSeconds)
        {
            RestoreCamera();
            return;
        }

        float fade = 1f - elapsed / CameraShakeSeconds;
        float horizontal = Mathf.Cos(2f * Mathf.PI * 16f * elapsed) * impactSide;
        float vertical = Mathf.Cos(2f * Mathf.PI * 11f * elapsed) * (impactSide == 0 ? 1f : 0.4f);
        Vector3 offset = new Vector3(horizontal, vertical, 0f) * (CameraShakeDistance * fade * fade);
        rideCamera.localPosition = cameraRestPosition + rideCamera.localRotation * offset;
    }

    void RestoreCamera()
    {
        if (shakingCamera && rideCamera) rideCamera.localPosition = cameraRestPosition;
        shakingCamera = false;
    }

    void ClearImpact()
    {
        lastImpactTime = double.NegativeInfinity;
        RestoreCamera();
    }

    void Pose(float dt)
    {
        clock += dt;
        if (State == JourneyState.Broken)
            caseSag = Mathf.MoveTowards(caseSag, 1f, 3f * dt);
        float sway = Mathf.Sin(clock * 1.64f);
        float thrust = Mathf.Sin(Mathf.PI * Mathf.Pow(1f - shoveTime / 0.34f, 0.62f)) * shoveSide;
        float rattle = Mathf.Sin((0.52f - shakeTime) * 45f) * shakeTime / 0.52f;
        player.localPosition = new Vector3(thrust * shoveDistance, -Mathf.Abs(thrust) * 0.026f, 0f);
        player.localRotation = Quaternion.Euler(0f, -thrust * 8f, sway * 0.5f - thrust * 10f);
        parcel.localPosition = new Vector3(rattle * 0.082f, 0.94f + Mathf.Abs(rattle) * 0.043f - caseSag * 0.16f, -0.265f);
        parcel.localRotation = Quaternion.Euler(rattle * 11f, rattle * 12f, rattle * 12f - caseSag * 18f);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            Vector3 elbow = new Vector3(sign * 0.253f, 1.035f, -0.071f);
            FitLimb(forearms[i], elbow, player.InverseTransformPoint(palms[i].position), 0.108f);

            float gap = i == 0 ? LeftGap : RightGap;
            shownGap[i] = Mathf.MoveTowards(shownGap[i], gap, dt * 5.8f);
            float recoil = Mathf.Clamp01((gap - shownGap[i]) * 2.9f);
            for (int rank = 0; rank < PassengerCount; rank++)
            {
                Transform commuter = passengers[i, rank];
                float rhythm = Mathf.Sin(clock * 3.1f + i * 2.8f + rank * 1.6f);
                float x = ContactSpacing + shownGap[i] + rank * 0.59f;
                float z = rank == 0 ? 0.01f : rank == 1 ? 0.15f : -0.13f;
                commuter.localPosition = new Vector3(sign * x, Mathf.Abs(rhythm) * 0.008f, z);
                commuter.localRotation = Quaternion.Euler(1f + rhythm, sign * (35f + rank * 9f), sway + rhythm - sign * recoil * 9f);
            }
        }
        shoveTime = Mathf.Max(0f, shoveTime - dt);
        shakeTime = Mathf.Max(0f, shakeTime - dt);
    }

    Transform MakePerson(string label, int variant, int jacketColor)
    {
        Transform person = Group(label, transform);
        bool holdingCase = variant == 0;
        float[] heights = { 1f, 1.01f, 0.945f, 1.055f, 0.96f, 1.035f, 0.985f };
        int[] skins = { 0xb98466, 0x9f725b, 0xc09073, 0x94634c, 0xc69a7a, 0x8b604c, 0xb38268 };
        Material skin = Surface(skins[variant], "Mannequin");
        Material cloth = Surface(jacketColor, "Jacket");
        Material trousers = Surface(variant % 2 == 0 ? 0x343943 : 0x42494c, "Twill");
        Material hair = Surface(variant % 3 == 0 ? 0x382e2b : 0x292b2b, "Hair");
        Material sole = Surface(0x272c30, "Rubber");
        person.localScale = Vector3.one * heights[variant];
        for (int i = 0; i < 2; i++)
        {
            int s = i == 0 ? -1 : 1;
            Vector3 shoe = new Vector3(s * 0.104f, 0.072f, -0.032f + s * 0.027f);
            Part(person, "Shoe", PrimitiveType.Sphere, shoe, new Vector3(0.137f, 0.139f, 0.269f), sole);
            Limb(person, "Trouser leg", shoe + new Vector3(0f, 0.025f, 0.042f), new Vector3(s * 0.097f, 0.86f, 0.015f), 0.173f, trousers);
            Vector3 shoulder = new Vector3(s * 0.19f, 1.33f, 0f);
            Vector3 elbow = holdingCase ? new Vector3(s * 0.253f, 1.035f, -0.071f) : new Vector3(s * 0.244f, 1.07f, 0.02f);
            Limb(person, "Sleeve", shoulder, elbow, 0.144f, cloth);
            if (holdingCase)
            {
                forearms[i] = Limb(person, "Forearm", elbow, new Vector3(s * 0.19f, 1.13f, -0.25f), 0.108f, cloth);
            }
            else
            {
                Vector3 wrist = new Vector3(s * 0.233f, 0.893f, -0.067f);
                Limb(person, "Cuff", elbow, wrist, 0.122f, cloth);
                Part(person, "Hand", PrimitiveType.Sphere, wrist + Vector3.down * 0.036f, new Vector3(0.082f, 0.132f, 0.075f), skin);
            }
        }
        var jacket = Group("Jacket", person);
        jacket.gameObject.AddComponent<MeshFilter>().sharedMesh = jacketMesh;
        jacket.gameObject.AddComponent<MeshRenderer>().sharedMaterial = cloth;
        Part(person, "Collar", PrimitiveType.Sphere, new Vector3(0f, 1.403f, 0f), new Vector3(0.223f, 0.105f, 0.195f), trousers);
        Part(person, "Neck", PrimitiveType.Capsule, new Vector3(0f, 1.445f, 0f), new Vector3(0.105f, 0.068f, 0.11f), skin);
        Part(person, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.577f, -0.002f), new Vector3(0.207f, 0.278f, 0.213f), skin);
        Part(person, "Hair", PrimitiveType.Sphere, new Vector3(0f, 1.664f, 0.013f), new Vector3(0.222f, 0.14f, 0.222f), hair);
        Part(person, "Nose", PrimitiveType.Sphere, new Vector3(0f, 1.565f, -0.104f), new Vector3(0.043f, 0.063f, 0.043f), skin);
        if (variant == 2 || variant == 4)
            Part(person, "Tied hair", PrimitiveType.Sphere, new Vector3(0f, 1.635f, 0.12f), Vector3.one * 0.12f, hair);
        if (holdingCase)
        {
            Part(person, "Jacket placket", PrimitiveType.Cube, new Vector3(0f, 1.13f, -0.149f), new Vector3(0.012f, 0.41f, 0.008f), trousers);
            Part(person, "Breast pocket", PrimitiveType.Cube, new Vector3(-0.106f, 1.234f, -0.128f), new Vector3(0.094f, 0.017f, 0.016f), trousers);
        }
        return person;
    }

    void MakeCase()
    {
        parcel = Group("Hand-carried case", player);
        Material shell = Surface(0xb16f2e, "Ochre moulded shell", 0.38f);
        Material rim = Surface(0x413d36, "Case trim", 0.34f);
        Material alloy = Surface(0x9da6a5, "Brushed clasp", 0.48f, 0.72f);
        Part(parcel, "Gasket", PrimitiveType.Cube, Vector3.zero, new Vector3(0.467f, 0.324f, 0.206f), rim);
        for (int i = 0; i < 2; i++)
        {
            int s = i == 0 ? -1 : 1;
            Part(parcel, "Case half", PrimitiveType.Cube, new Vector3(0f, 0f, s * 0.065f), new Vector3(0.464f, 0.318f, 0.113f), shell);
            Part(parcel, "Protective rail", PrimitiveType.Cube, new Vector3(s * 0.159f, 0f, -0.123f), new Vector3(0.024f, 0.284f, 0.019f), rim);
            Part(parcel, "Clasp", PrimitiveType.Cube, new Vector3(s * 0.159f, 0.136f, -0.132f), new Vector3(0.047f, 0.054f, 0.017f), alloy);
            Part(parcel, "Handle post", PrimitiveType.Cube, new Vector3(s * 0.095f, 0.184f, 0f), new Vector3(0.023f, 0.057f, 0.031f), alloy);
            palms[i] = Part(parcel, "Gripping hand", PrimitiveType.Sphere, new Vector3(s * 0.196f, 0.122f, -0.005f), new Vector3(0.099f, 0.104f, 0.107f), Surface(0xb98466, "Mannequin"));
        }
        Part(parcel, "Handle", PrimitiveType.Cube, new Vector3(0f, 0.215f, 0f), new Vector3(0.211f, 0.033f, 0.039f), rim);
    }

    static Transform Group(string label, Transform parent)
    {
        var node = new GameObject(label).transform;
        node.SetParent(parent, false);
        return node;
    }

    static Transform Part(Transform parent, string label, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = label;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }

    static Transform Limb(Transform parent, string label, Vector3 a, Vector3 b, float diameter, Material material)
    {
        var limb = Part(parent, label, PrimitiveType.Capsule, Vector3.zero, Vector3.one, material);
        FitLimb(limb, a, b, diameter);
        return limb;
    }

    static void FitLimb(Transform limb, Vector3 a, Vector3 b, float diameter)
    {
        Vector3 axis = b - a;
        limb.localPosition = (a + b) * 0.5f;
        limb.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
        limb.localScale = new Vector3(diameter, (axis.magnitude + diameter * 0.55f) * 0.5f, diameter);
    }

    Material Surface(int rgb, string label, float smoothness = 0.24f, float metallic = 0f)
    {
        if (materials.TryGetValue(rgb, out var material)) return material;
        material = new Material(lit) { name = label };
        material.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        materials.Add(rgb, material);
        return material;
    }

    static Mesh MakeJacketMesh()
    {
        // Horizontal elliptical sections make a shoulder seam and straight jacket hem.
        Vector3[] profile = {
            new Vector3(0.16f, 0.756f, 0.115f), new Vector3(0.21f, 0.785f, 0.146f),
            new Vector3(0.214f, 0.96f, 0.152f), new Vector3(0.227f, 1.235f, 0.151f),
            new Vector3(0.216f, 1.334f, 0.132f), new Vector3(0.114f, 1.399f, 0.087f),
            new Vector3(0.059f, 1.41f, 0.06f)
        };
        const int segments = 20;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int row = 0; row < profile.Length; row++)
        {
            for (int i = 0; i < segments; i++)
            {
                float angle = i * 2f * Mathf.PI / segments;
                Vector3 ring = profile[row];
                vertices.Add(new Vector3(Mathf.Sin(angle) * ring.x, ring.y, Mathf.Cos(angle) * ring.z));
                if (row == 0) continue;
                int lo = (row - 1) * segments + i;
                int next = (row - 1) * segments + (i + 1) % segments;
                triangles.Add(lo); triangles.Add(next); triangles.Add(lo + segments);
                triangles.Add(next); triangles.Add(next + segments); triangles.Add(lo + segments);
            }
        }
        var mesh = new Mesh { name = "Commuter jacket" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    void OnDestroy()
    {
        foreach (var material in materials.Values) Destroy(material);
        if (jacketMesh != null) Destroy(jacketMesh);
    }
}
