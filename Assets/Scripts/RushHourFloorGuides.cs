using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

internal sealed class RushHourFloorGuides
{
    readonly Mesh mesh;
    readonly Texture2D stencil;
    readonly Material left, right;
    readonly GameObject root;
    const float Edge = .065f, Cap = .08f;
    const float ArrowCenter = .269f, ArrowHalf = .128f;
    int state = -1;

    public RushHourFloorGuides(Transform parent, Shader shader, float contactSpacing, float reachGap)
    {
        root = new GameObject("Elbow range");
        root.transform.SetParent(parent, false);
        mesh = MakeLane(reachGap);
        stencil = MakeStencil();
        left = AddSide("Left guide", -1);
        right = AddSide("Right guide", 1);

        Material AddSide(string name, int sign)
        {
            var paint = new Material(shader) { name = name };
            paint.EnableKeyword("_EMISSION");
            paint.SetFloat("_Smoothness", .24f);
            paint.SetTexture("_BaseMap", stencil);
            paint.SetTexture("_EmissionMap", stencil);
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform, false);
            obj.transform.localPosition = new Vector3(sign * contactSpacing, .006f, 0);
            obj.transform.localScale = new Vector3(sign, 1, 1);
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return paint;
        }
    }

    static Mesh MakeLane(float width)
    {
        var uv = new List<Vector2>(20);
        var triangles = new List<int>(30);
        void Piece(float inner, float near, float outer, float far)
        {
            int first = uv.Count;
            uv.Add(new Vector2(inner, near));
            uv.Add(new Vector2(inner, far));
            uv.Add(new Vector2(outer, far));
            uv.Add(new Vector2(outer, near));
            triangles.AddRange(new[] { first, first+1, first+2, first, first+2, first+3 });
        }
        Piece(0f, 0f, 1f, Cap);
        Piece(0f, 1f - Cap, 1f, 1f);
        Piece(0f, Cap, Edge, 1f - Cap);
        Piece(1f - Edge, Cap, 1f, 1f - Cap);
        Piece(.104f, ArrowCenter - ArrowHalf, .896f, ArrowCenter + ArrowHalf);
        var lane = new Mesh { name = "Boarding lane" };
        lane.SetVertices(uv.ConvertAll(point => new Vector3(point.x * width, 0, point.y * 1.61f - 1.16f)));
        lane.SetUVs(0, uv);
        lane.SetTriangles(triangles, 0);
        lane.RecalculateNormals();
        return lane;
    }

    public void Update(bool leftReady, bool rightReady, bool finished)
    {
        int next = finished ? 4 : (leftReady ? 1 : 0) | (rightReady ? 2 : 0);
        if (next == state) return;
        state = next;
        root.SetActive(!finished);
        SetLight(left, leftReady);
        SetLight(right, rightReady);
    }

    static void SetLight(Material paint, bool ready)
    {
        paint.SetColor("_BaseColor", ready ? new Color32(255, 202, 61, 255) : new Color32(139, 136, 115, 255));
        paint.SetColor("_EmissionColor", ready ? new Color(.74f, .40f, .037f) : Color.black);
    }

    static Texture2D MakeStencil()
    {
        const int width = 160, length = 640;
        var map = new Texture2D(width, length, TextureFormat.RGBA32, true)
        {
            name = "Worn safety tape", wrapMode = TextureWrapMode.Clamp, anisoLevel = 8
        };
        var pixels = new Color32[width * length];
        var random = new System.Random(3421);
        for (int row = 0; row < length; ++row)
        for (int col = 0; col < width; ++col)
        {
            float across = (col + .5f) / width;
            float along = (row + .5f) / length;
            float end = Mathf.Min(along, 1f - along);
            float offset = Mathf.Abs(along - ArrowCenter);
            bool ink = end <= Cap && Mathf.Repeat((across + end * 3.4f) * 4f, 1f) < .46f;
            if (offset < ArrowHalf)
            {
                float rise = offset / ArrowHalf;
                bool shaft = across > .20f && across < .688f && rise < .145f;
                float diagonal = across + rise * .45f;
                bool head = diagonal > .645f && diagonal < .827f && across - rise * .45f > .18f;
                ink = shaft || head;
            }

            float grain = (float)random.NextDouble();
            float wear = Mathf.PerlinNoise(col * .074f, row * .051f);
            if (grain + wear * .82f < .275f) ink = true;
            byte level = (byte)((ink ? 34 : 255) * (.69f + grain * .15f + wear * .16f));
            pixels[row * width + col] = new Color32(level, level, level, 255);
        }
        map.SetPixels32(pixels);
        map.Apply(true, true);
        return map;
    }

    public void Dispose()
    {
        Object.Destroy(root);
        Object.Destroy(mesh);
        Object.Destroy(left);
        Object.Destroy(right);
        Object.Destroy(stencil);
    }
}
