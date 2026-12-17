using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Both echoes use the meshes and the two actual poses of the current shove.
public sealed class RushHourImpactEffects : MonoBehaviour
{
    public const int FireCombo = 5;
    const float EchoSeconds = .135f;
    static readonly int Tint = Shader.PropertyToID("_Tint");
    static readonly int Fade = Shader.PropertyToID("_Fade");
    static readonly int FireState = Shader.PropertyToID("_FireState");

    (Transform transform, Mesh mesh)[] silhouette;
    MeshFilter[] foreground;
    SkinnedMeshRenderer body;
    Mesh bodyEcho, bodyMask;
    Vector3[] windupPositions;
    Quaternion[] windupRotations;
    Matrix4x4[,] echoes;
    readonly Material[] fills = new Material[2];
    Material foregroundMask, flame;
    Mesh flameMesh;
    MeshRenderer flameRenderer;
    double echoStart = double.NegativeInfinity;
    float flameLevel, heat;

    public void Initialize()
    {
        var pieces = new List<(Transform, Mesh)>();
        body = GetComponentInChildren<SkinnedMeshRenderer>(true);
        if (body)
        {
            bodyEcho = new Mesh { name = "Elbow body pose" };
            bodyMask = new Mesh { name = "Live body mask" };
            bodyMask.MarkDynamic();
            pieces.Add((body.transform, bodyEcho));
        }
        // Includes the head, board and all five cake states. The flames are added afterwards.
        foreground = GetComponentsInChildren<MeshFilter>(true);
        foreach (var part in foreground)
        {
            if (part.name is "Head" or "Hair" or "Jacket" or "Sleeve" or "Forearm" or "Thigh" or "Shin" or "Shoe")
                pieces.Add((part.transform, part.sharedMesh));
        }
        silhouette = pieces.ToArray();
        windupPositions = new Vector3[pieces.Count];
        windupRotations = new Quaternion[pieces.Count];
        echoes = new Matrix4x4[2, pieces.Count];
        foregroundMask = new Material(Resources.Load<Shader>("ElbowForegroundMask"));
        var echoShader = Resources.Load<Shader>("ElbowEcho");
        for (int echo = 0; echo < fills.Length; echo++)
        {
            // Stencil bit 0 protects the live pose. Bits 1 and 2 prevent overlapping limbs
            // from darkening the flat fill more than once within each afterimage.
            int bit = 2 << echo;
            var fill = new Material(echoShader) { renderQueue = (int)RenderQueue.Transparent - 2 + echo };
            fill.SetInt("_ReadMask", 1 | bit);
            fill.SetInt("_WriteMask", bit);
            fills[echo] = fill;
        }
        flame = new Material(Resources.Load<Shader>("ComboFlame"));
        flameMesh = MakeFlames();
        var fire = new GameObject("Combo flames");
        fire.transform.SetParent(transform, false);
        fire.AddComponent<MeshFilter>().sharedMesh = flameMesh;
        flameRenderer = fire.AddComponent<MeshRenderer>();
        flameRenderer.sharedMaterial = flame;
        flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
        flameRenderer.receiveShadows = false;
        flameRenderer.enabled = false;
    }

    public void CaptureWindup()
    {
        for (int i = 0; i < silhouette.Length; i++)
        {
            windupPositions[i] = silhouette[i].transform.position;
            windupRotations[i] = silhouette[i].transform.rotation;
        }
    }

    public void ShowElbow(bool gold)
    {
        // Both echoes share the frozen local pose, with scale applied by their matrices.
        if (body) body.BakeMesh(bodyEcho, false);
        fills[0].SetColor(Tint, gold ? new Color32(255, 169, 24, 255) : new Color32(66, 160, 180, 255));
        fills[1].SetColor(Tint, gold ? new Color32(255, 232, 102, 255) : new Color32(155, 222, 231, 255));
        var carFromWorld = transform.parent.worldToLocalMatrix;
        for (int echo = 0; echo < 2; echo++)
        {
            float lag = echo == 0 ? .38f : .19f;
            for (int i = 0; i < silhouette.Length; i++)
            {
                var part = silhouette[i].transform;
                Vector3 offset = Vector3.ClampMagnitude((windupPositions[i] - part.position) * lag, .35f * lag);
                var rotation = Quaternion.Slerp(part.rotation, windupRotations[i], lag);
                echoes[echo, i] = carFromWorld * Matrix4x4.TRS(part.position + offset, rotation, part.lossyScale);
            }
        }
        echoStart = Time.unscaledTimeAsDouble;
    }

    public void Clear()
    {
        echoStart = double.NegativeInfinity;
        flameLevel = heat = 0f;
        flameRenderer.enabled = false;
    }

    void DrawFire(int combo)
    {
        bool lit = combo >= FireCombo;
        if (!lit && flameLevel <= 0f) return;
        if (lit) heat = Mathf.InverseLerp(FireCombo, 10, combo);
        flameLevel = Mathf.MoveTowards(flameLevel, lit ? 1f : 0f, Time.deltaTime / (lit ? .115f : .19f));
        flameRenderer.enabled = flameLevel > 0f;
        // The roots follow the jacket. The tips lag behind the elbow and
        // settle with the player's return, including when the side changes.
        float drag = Mathf.Clamp(-transform.localPosition.x * 2.7f, -1f, 1f);
        float age = (float)(Time.unscaledTimeAsDouble - echoStart);
        float pulse = lit ? 1f - Mathf.SmoothStep(0f, 1f, age / .34f) : 0f;
        flame.SetVector(FireState, new Vector4(heat, flameLevel, pulse, drag));
    }

    public void Draw(int combo, bool failed)
    {
        if (failed) { Clear(); return; }
        DrawFire(combo);
        float life = 1f - (float)(Time.unscaledTimeAsDouble - echoStart) / EchoSeconds;
        if (life <= 0f) return;
        var worldFromCar = transform.parent.localToWorldMatrix;
        var draw = new RenderParams(foregroundMask)
        {
            layer = gameObject.layer,
            worldBounds = new Bounds(transform.position + Vector3.up * .85f, Vector3.one * 2.3f),
            shadowCastingMode = ShadowCastingMode.Off,
            receiveShadows = false
        };
        if (body && body.enabled && body.gameObject.activeInHierarchy)
        {
            body.BakeMesh(bodyMask, false);
            Graphics.RenderMesh(draw, bodyMask, 0, body.transform.localToWorldMatrix);
        }
        foreach (var part in foreground)
        {
            if (!part.gameObject.activeInHierarchy) continue;
            var mesh = part.sharedMesh;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
                Graphics.RenderMesh(draw, mesh, sub, part.transform.localToWorldMatrix);
        }
        for (int echo = 0; echo < fills.Length; echo++)
        {
            draw.material = fills[echo];
            fills[echo].SetFloat(Fade, Mathf.SmoothStep(0f, 1f, life));
            for (int i = 0; i < silhouette.Length; i++)
                Graphics.RenderMesh(draw, silhouette[i].mesh, 0, worldFromCar * echoes[echo, i]);
        }
    }

    static Mesh MakeFlames()
    {
        // Two continuous silhouettes and their sparks share a single draw.
        // Animate the small quads in the shader, with no spawning during play.
        const int sparks = 7;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var motion = new List<Vector2>();
        var triangles = new List<int>();
        void Card(int side, float seed)
        {
            int first = vertices.Count;
            for (int corner = 0; corner < 4; corner++)
            {
                int u = corner & 1, v = corner >> 1;
                vertices.Add(new Vector3(side * u * .62f, .76f + v * 1.18f, .16f));
                uv.Add(new Vector2(u, v));
                motion.Add(new Vector2(side, seed));
            }
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
            triangles.Add(first + 1); triangles.Add(first + 2); triangles.Add(first + 3);
        }
        Card(-1, -1f);
        Card(1, -1f);
        for (int i = 0; i < sparks; i++)
        {
            Card(-1, i / (float)sparks);
            Card(1, (i + .5f) / sparks);
        }
        var mesh = new Mesh { name = "Combo fire and embers" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.SetUVs(1, motion);
        mesh.SetTriangles(triangles, 0);
        mesh.bounds = new Bounds(new Vector3(0, 1.4f, .15f), new Vector3(2f, 1.36f, .3f));
        return mesh;
    }

    void OnDestroy()
    {
        if (bodyEcho) Destroy(bodyEcho);
        if (bodyMask) Destroy(bodyMask);
        if (foregroundMask) Destroy(foregroundMask);
        foreach (var fill in fills)
            if (fill) Destroy(fill);
        if (flame) Destroy(flame);
        if (flameMesh) Destroy(flameMesh);
    }
}
