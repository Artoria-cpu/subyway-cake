using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The windows and the open doorway look onto the same physical platform.
internal sealed class RushHourPlatform
{
    public Transform Root { get; }
    readonly List<Material> finishes = new List<Material>();
    readonly Mesh mesh;
    readonly Texture2D tile, paving;

    public RushHourPlatform(Transform parent, Shader lit)
    {
        Root = new GameObject("34 St – Penn Station").transform;
        Root.SetParent(parent, false);
        Root.gameObject.SetActive(false);

        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var faces = new Dictionary<Material, List<int>>();
        Material Finish(string name, Color tint, float glow, Texture texture = null)
        {
            var m = new Material(lit) { name = name };
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", .26f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", tint.linear * glow);
            if (texture)
            {
                m.SetTexture("_BaseMap", texture);
                m.SetTexture("_EmissionMap", texture);
            }
            finishes.Add(m);
            return m;
        }

        void Face(Material m, Vector3 p, Vector3 right, Vector3 up, Rect rect)
        {
            if (!faces.TryGetValue(m, out var tris)) faces.Add(m, tris = new List<int>());
            int i = vertices.Count;
            right *= .5f;
            up *= .5f;
            vertices.Add(p - right - up); uv.Add(rect.min);
            vertices.Add(p - right + up); uv.Add(new Vector2(rect.xMin, rect.yMax));
            vertices.Add(p + right + up); uv.Add(rect.max);
            vertices.Add(p + right - up); uv.Add(new Vector2(rect.xMax, rect.yMin));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        void Beam(Material m, float x, float y, float z, float width, float height, float depth)
        {
            var p = new Vector3(x, y, z);
            var a = Vector3.right * width;
            var b = Vector3.up * height;
            var c = Vector3.forward * depth;
            var r = new Rect(0, 0, 1, 1);
            Face(m, p - c * .5f, a, b, r);
            Face(m, p + a * .5f, c, b, r);
            Face(m, p - a * .5f, -c, b, r);
            Face(m, p + b * .5f, a, c, r);
            Face(m, p - b * .5f, a, -c, r);
        }

        tile = MakeSurface(false);
        paving = MakeSurface(true);
        var ceramic = Finish("Glazed subway tile", Color.white, .66f, tile);
        var edge = Finish("Raised warning dots", Color.white, .53f, paving);
        var stone = Finish("Platform stone", new Color32(135, 135, 129, 255), .37f);
        var iron = Finish("Station steel", new Color32(33, 53, 64, 255), .29f);
        var blue = Finish("Blue flanges", new Color32(32, 91, 151, 255), .59f);
        var black = Finish("Sign frame", new Color32(18, 24, 29, 255), .16f);
        var tube = Finish("Platform fluorescents", new Color32(255, 245, 220, 255), 2.4f);
        Face(ceramic, new Vector3(0, 1.4f, 4.5f), Vector3.right * 28, Vector3.up * 2.8f, new Rect(0, 0, 10, 1));
        Beam(stone, 0, -.056f, 2.82f, 28, .10f, 3.36f);
        Face(edge, new Vector3(0, .002f, 1.39f), Vector3.right * 28, Vector3.forward * .48f, new Rect(0, 0, 58, 1));
        Beam(iron, 0, .105f, 4.46f, 28, .21f, .08f);
        Beam(iron, 0, 2.62f, 2.84f, 28, .28f, 3.4f);

        // Reuse the train's printed artwork. Crop off its "Next stop" header.
        Transform panel = GameObject.Find("Passenger information")?.transform.Find("Next stop");
        Material artwork = panel ? panel.GetComponent<MeshRenderer>().sharedMaterial : null;
        void Print(float x, float y, float z, float width, float height, Rect pixels)
        {
            if (!artwork) return;
            // Source coordinates are in the 1944 by 256 NextStop artwork.
            var region = new Rect(pixels.x / 1944, pixels.y / 256, pixels.width / 1944, pixels.height / 256);
            Face(artwork, new Vector3(x, y, z), Vector3.right * width, Vector3.up * height, region);
        }

        for (int bay = -3; bay <= 3; bay++)
        {
            float x = .36f + bay * 4.16f;
            Beam(black, x, 1.88f, 4.45f, 2.18f, .35f, .08f);
            Beam(stone, x, 2.022f, 4.402f, 2.13f, .012f, .016f);
            Print(x - .91f, 1.865f, 4.398f, .275f, .275f, new Rect(11, 10, 238, 238));
            Print(x + .14f, 1.865f, 4.398f, 1.79f, .19f, new Rect(266, 14, 1428, 151));
            Beam(iron, x, 2.232f, 3.98f, 3.97f, .16f, .37f);
            Beam(tube, x, 2.125f, 3.97f, 3.81f, .06f, .19f);

            // Leave the centre sightline clear when the doors part.
            float post = x - 2.08f;
            Beam(iron, post, 1.25f, 2.47f, .16f, 2.5f, .31f);
            Beam(blue, post, 1.25f, 2.30f, .28f, 2.5f, .05f);
            Beam(blue, post, 1.25f, 2.64f, .28f, 2.5f, .05f);
            Beam(iron, post, .13f, 2.47f, .36f, .26f, .47f);
            Beam(iron, post, 2.38f, 2.47f, .55f, .20f, .5f);
            Beam(black, post, 1.68f, 2.25f, .36f, .212f, .06f);
            Print(post, 1.68f, 2.216f, .34f, .13f, new Rect(271, 20, 375, 144));
        }

        // One static mesh, one submesh per shared finish.
        mesh = new Mesh { name = "Penn Station platform" };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = faces.Count;
        var slots = new Material[faces.Count];
        int slot = 0;
        foreach (var pair in faces)
        {
            slots[slot] = pair.Key;
            mesh.SetTriangles(pair.Value, slot++);
        }
        mesh.RecalculateNormals();
        Root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = Root.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = slots;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static Texture2D MakeSurface(bool dots)
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Color tint;
            if (dots)
            {
                int u = x % 32 - 16, v = y % 32 - 16;
                tint = new Color32(247, 183, 36, 255);
                if (u * u + v * v < 56) tint *= 1f + (v - u) * .048f;
            }
            else
            {
                int row = y / 16, col = (x + row % 2 * 16) % size;
                tint = row switch
                {
                    7 or 8 => new Color32(34, 110, 185, 255),
                    6 or 9 => new Color32(21, 56, 99, 255),
                    _ => new Color32(225, 225, 211, 255)
                };
                tint *= .89f + ((row * 17 + col / 32 * 7) % 13) * .01f;
                if (col % 32 == 0 || y % 16 == 0) tint *= .54f;
            }
            pixels[y * size + x] = tint;
        }
        tex.SetPixels32(pixels);
        tex.Apply(true, true);
        return tex;
    }

    public void Dispose()
    {
        if (Root) Object.Destroy(Root.gameObject);
        Object.Destroy(mesh);
        Object.Destroy(tile);
        Object.Destroy(paving);
        foreach (var material in finishes) Object.Destroy(material);
    }
}
