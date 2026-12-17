using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// A separate platform bay for the entrance and both end screens. It is outside the
// train's light volumes, so the passing tunnel and cabin lights can't flash on it.
internal sealed class RushHourStationBackdrop
{
    readonly GameObject bay = new GameObject("34 St – Penn Station • Sign bay");
    readonly List<Material> finishes = new List<Material>();
    readonly Mesh mesh;
    readonly GameObject titlePlate = new GameObject("Entrance enamel");
    readonly Mesh titleMesh;
    const float FaceDepth = .078f;
    const float Distance = 3.85f;
    const float EyeHeight = 1.335f;
    const float SignHalfHeight = 1.54f * (Distance - FaceDepth) / Distance;
    readonly Texture2D grain, relief;
    readonly PlatformWalkers walkers;

    public RushHourStationBackdrop(RushHourGame game)
    {
        bay.SetActive(false);
        bay.transform.position = Vector3.down * 60f;
        titlePlate.transform.SetParent(bay.transform, false);
        // The authored bay contains the station, practical lights and its own HDR
        // reflection. Keep the procedural layout available if the asset is absent.
        var model = Resources.Load<GameObject>("Station/PennBay");
        if (model)
        {
            var platform = Object.Instantiate(model, bay.transform, false);
            platform.name = model.name;
            foreach (var part in platform.GetComponentsInChildren<MeshRenderer>(true))
            {
                var panelFinish = System.Array.Find(part.sharedMaterials, m => m && m.name == "Porcelain");
                if (!panelFinish) continue;
                titleMesh = MakeTitlePlate(panelFinish);
                break;
            }
            var cast = new GameObject("Platform shadows").transform;
            cast.SetParent(bay.transform, false);
            walkers = game.CreateStationCast(cast);
            return;
        }

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var random = new System.Random(34);
        grain = SurfaceGrain(random);
        relief = SurfaceNormals();
        Material Finish(string name, Color32 color, float gloss, float metal = 0, float glow = 0f, bool worn = false, float bump = 0f)
        {
            var m = new Material(lit) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", gloss);
            m.SetFloat("_Metallic", metal);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", ((Color)color).linear * glow);
            }
            if (worn) m.SetTexture("_BaseMap", grain);
            if (bump > 0)
            {
                m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_BumpMap", relief);
                m.SetFloat("_BumpScale", bump);
            }
            finishes.Add(m);
            return m;
        }

        var grout = Finish("Mortar", new Color32(125, 117, 98, 255), .12f);
        var tile = new[] {
            Finish("Ivory glaze", new Color32(222, 218, 198, 255), .68f, bump:.16f),
            Finish("Bone glaze", new Color32(217, 207, 188, 255), .61f, bump:.15f),
            Finish("Chalk glaze", new Color32(230, 224, 207, 255), .66f, bump:.18f)
        };
        var cobalt = Finish("Cobalt mosaic", new Color32(35, 91, 161, 255), .63f, bump:.08f);
        var indigo = Finish("Mosaic border", new Color32(23, 45, 73, 255), .59f, bump:.07f);
        var paving = Finish("Terrazzo", new Color32(140, 137, 127, 255), .42f, worn:true, bump:.27f);
        var skirt = Finish("Granite base", new Color32(79, 83, 81, 255), .27f, worn:true);
        var enamel = Finish("Painted steel", new Color32(43, 87, 91, 255), .60f, .34f, worn:true, bump:.23f);
        var seam = Finish("Girder recess", new Color32(26, 48, 53, 255), .35f, .22f);
        var black = Finish("Cast iron", new Color32(25, 32, 36, 255), .27f, .25f);
        var steel = Finish("Satin steel", new Color32(191, 197, 205, 255), .86f, .91f);
        var tube = Finish("Warm white tubes", new Color32(255, 245, 213, 255), .18f, glow:3.7f);
        var geo = new Geometry();
        var porcelain = Finish("Porcelain enamel", new Color32(248, 245, 229, 255), .39f, bump:.042f);
        titleMesh = MakeTitlePlate(porcelain);
        var ink = Finish("Black enamel", new Color32(15, 18, 20, 255), .235f, bump:.045f);
        var lip = Finish("Rolled edge", new Color32(44, 46, 46, 255), .65f, .57f);

        // Dimensions follow the same 1080-line reference frame as the printed lettering.
        const float unit = 2 * SignHalfHeight / 1080;
        const float mid = EyeHeight - 25 * unit;
        const float front = -FaceDepth;
        geo.Box(black, 0, mid, front * .5f, 1338 * unit, 752 * unit, FaceDepth - .005f);
        geo.Face(ink, new Vector3(0, mid, front + .001f), Vector3.right * (1334 * unit), Vector3.up * (748 * unit), new Rect(0, 0, 1, 1));
        geo.Face(porcelain, new Vector3(0, mid, front), Vector3.right * (1334 * unit), Vector3.up * (502 * unit),
            new Rect(0, 0, 7, 3));
        geo.Face(porcelain, new Vector3(0, mid + 358 * unit, front), Vector3.right * (1322 * unit), Vector3.up * (6 * unit), new Rect(0, 0, 1, 1));
        for (int i = -1; i <= 1; i += 2)
        {
            geo.Pipe(lip, new Vector3(-666 * unit, mid + i * 373 * unit, front), Vector3.right * (1332 * unit), 4 * unit);
            geo.Pipe(lip, new Vector3(i * 666 * unit, mid - 373 * unit, front), Vector3.up * (746 * unit), 4 * unit);
            for (int j = -1; j <= 1; j += 2)
            {
                var screw = new Vector3(i * 645 * unit, mid + j * 342 * unit, front);
                geo.Pipe(lip, screw, Vector3.back * .004f, 8 * unit);
                geo.Pipe(steel, screw, Vector3.back * .009f, 5.5f * unit);
                geo.Face(black, screw + Vector3.back * .010f, new Vector3(.022f, .013f, 0), new Vector3(-.002f, .004f, 0), new Rect(0, 0, 1, 1));
            }
        }

        // Stagger the joints and model the four slopes of every glazed edge.
        geo.Box(grout, 0, 1.37f, .06f, 16, 2.74f, .12f);
        for (int row = 0; row < 24; row++)
        {
            if (row == 16 || row == 17) continue;
            for (int col = -40; col <= 40; col++)
            {
                float x = .2f * col + (row % 2) * .1f;
                geo.Tile(tile[random.Next(tile.Length)], x, .15f + row * .1f, .196f, .096f, .004f);
            }
        }
        for (int row = 0; row < 5; row++)
        for (int col = -200; col <= 200; col++)
            geo.Tile(row == 0 || row == 4 ? indigo : cobalt, col * .04f, 1.72f + row * .04f, .037f, .037f, .002f);

        geo.Box(black, 0, -.066f, -2, 16, .1f, 4);
        for (int col = -13; col <= 13; col++)
        {
            geo.Box(skirt, col * .6f, .05f, -.021f, .596f, .1f, .042f);
            for (int row = 0; row < 7; row++)
                geo.Box(paving, col * .6f, -.015f, -.3f - row * .6f, .596f, .03f, .596f);
        }

        // I-beams, conduits and the lower lip of the ceiling joists.
        geo.Box(black, 0, 2.84f, -2, 16, .1f, 4);
        geo.Box(seam, 0, 2.56f, -.15f, 16, .205f, .28f);
        for (int i = -24; i <= 24; i++)
        {
            geo.Box(black, i * .34f, 2.705f, -2, .052f, .18f, 4);
            geo.Box(seam, i * .34f, 2.606f, -2, .105f, .02f, 4);
        }
        for (int i = 0; i < 2; i++)
        {
            geo.Box(enamel, 0, 2.462f + i * .15f, -.18f, 16, .024f, .30f);
            geo.Pipe(black, new Vector3(-8, 2.55f, -.91f - i * .08f), Vector3.right * 16, .029f);
        }

        // Reuse the station lettering printed inside the car.
        var panel = GameObject.Find("Passenger information")?.transform.Find("Next stop");
        var artwork = panel ? panel.GetComponent<MeshRenderer>().sharedMaterial : null;
        for (int side = -1; side <= 1; side += 2)
        {
            float x = 2.259f * side;
            geo.Box(seam, x, 1.25f, -.186f, .105f, 2.5f, .308f);
            geo.Box(enamel, x, 1.25f, -.322f, .26f, 2.5f, .045f);
            geo.Box(enamel, x, 1.25f, -.038f, .24f, 2.5f, .05f);
            geo.Box(seam, x, .112f, -.19f, .295f, .224f, .38f);
            geo.Box(enamel, x, .214f, -.19f, .311f, .03f, .403f);
            geo.Box(enamel, x, .03f, -.19f, .33f, .06f, .414f);
            geo.Box(enamel, x, 2.41f, -.20f, .37f, .14f, .399f);
            for (int j = -1; j <= 1; j += 2)
            {
                geo.Box(enamel, x + j * .116f, 1.26f, -.351f, .027f, 2.18f, .018f);
                for (int k = 0; k < 16; k++)
                {
                    float y = .29f + k * .133f;
                    geo.Pipe(seam, new Vector3(x + j * .077f, y, -.344f), Vector3.back * .014f, .016f);
                    geo.Pipe(enamel, new Vector3(x + j * .077f, y, -.358f), Vector3.back * .006f, .012f);
                }
            }
            if (artwork)
            {
                geo.Box(black, x, 1.78f, -.381f, .282f, .151f, .048f);
                geo.Box(tile[2], x, 1.836f, -.406f, .255f, .006f, .002f);
                geo.Face(artwork, new Vector3(x, 1.771f, -.407f), Vector3.right * .238f, Vector3.up * .091f,
                    new Rect(271f / 1944, 20f / 256, 375f / 1944, 144f / 256));
            }

            // Rail with a circular wall plate, end post and two collars.
            var socket = new Vector3(side * 2.038f, .735f, -.003f);
            geo.Pipe(black, socket, Vector3.back * .012f, .083f);
            geo.Pipe(steel, socket, Vector3.back * .031f, .076f);
            for (int i = 0; i < 4; i++)
            {
                float angle = (i + .5f) * Mathf.PI * .5f;
                var bolt = socket + new Vector3(Mathf.Cos(angle) * .058f, Mathf.Sin(angle) * .058f, -.029f);
                geo.Pipe(lip, bolt, Vector3.back * .009f, .009f);
            }
            geo.Pipe(steel, socket, Vector3.back * 1.5f, .032f);
            geo.Pipe(steel, socket + Vector3.back * .08f, Vector3.back * .04f, .041f);
            geo.Pipe(steel, socket + Vector3.back * 1.5f, Vector3.down * .74f, .032f);

            // Suspended twin-tube fixture. The steel clips cast a dark break in the diffuser.
            float lampX = side * 1.52f;
            geo.Box(black, lampX, 2.50f, -.65f, 1.07f, .073f, .175f);
            geo.Box(steel, lampX, 2.467f, -.651f, 1.08f, .018f, .185f);
            for (int j = -1; j <= 1; j += 2)
            {
                float clip = lampX + j * .49f;
                geo.Box(steel, clip, 2.559f, -.65f, .032f, .15f, .04f);
                geo.Box(black, clip, 2.449f, -.65f, .047f, .087f, .175f);
                geo.Pipe(tube, new Vector3(lampX - .47f, 2.432f, -.65f + j * .048f), Vector3.right * .94f, .021f);
            }
            var lamp = new GameObject("Platform light").AddComponent<Light>();
            lamp.transform.SetParent(bay.transform, false);
            lamp.transform.localPosition = new Vector3(lampX, 2.394f, -.805f);
            lamp.type = LightType.Spot;
            lamp.transform.rotation = Quaternion.LookRotation(new Vector3(.08f * side, -1, .87f));
            lamp.spotAngle = 137f;
            lamp.innerSpotAngle = 75f;
            lamp.color = new Color32(255, 235, 201, 255);
            lamp.range = 4.5f;
            lamp.intensity = 1.55f;
            lamp.shadows = LightShadows.Soft;
            lamp.shadowBias = .018f;
            lamp.shadowNormalBias = .16f;
        }
        // Reflected light from the opposite platform and its overhead fixture.
        geo.Face(seam, new Vector3(0, 1.46f, -4.84f), Vector3.left * 16, Vector3.up * 3, new Rect(0, 0, 1, 1));
        geo.Box(tube, 0, 2.54f, -3.26f, 3.4f, .044f, .16f);
        var fill = new GameObject("Platform bounce").AddComponent<Light>();
        fill.transform.SetParent(bay.transform, false);
        fill.transform.localPosition = new Vector3(0, 1.72f, -3.26f);
        fill.type = LightType.Point;
        fill.color = new Color32(255, 243, 223, 255);
        fill.range = 5.4f;
        fill.intensity = 8.6f;
        mesh = geo.Build(bay);

        // The static bay was captured in Unity with its own lights. A box-projected
        // probe reuses that HDR capture without enabling realtime probes for the ride.
        var probe = new GameObject("Platform reflections").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(bay.transform, false);
        probe.transform.localPosition = new Vector3(0, 1.36f, -1.52f);
        probe.size = new Vector3(16f, 3f, 5.3f);
        probe.center = new Vector3(0, 0, -.88f);
        probe.boxProjection = true;
        probe.intensity = 1.12f;
        probe.mode = ReflectionProbeMode.Custom;
        probe.customBakedTexture = Resources.Load<Cubemap>("Station/PlatformReflections");
    }

    // The entrance has no route header. Fit a taller sheet just inside the
    // existing rolled rim so it receives the same light and moving shadows.
    Mesh MakeTitlePlate(Material enamel)
    {
        const float unit = 2 * SignHalfHeight / 1080;
        var face = new Geometry();
        face.Face(enamel, new Vector3(0, EyeHeight + 13 * unit, -FaceDepth - .001f),
            Vector3.right * (1326 * unit), Vector3.up * (578 * unit), new Rect(0, 0, 7, 3.5f));
        return face.Build(titlePlate);
    }

    // Keep the sign face aligned with its printed text during the short settling
    // move. The pillars, handrails and overhead fittings have real parallax.
    public void Show(Camera camera, float age, bool home)
    {
        if (titlePlate.activeSelf != home) titlePlate.SetActive(home);
        if (!bay.activeSelf) bay.SetActive(true);
        walkers?.Sample(age);
        float distance = Mathf.SmoothStep(Distance + .21f, Distance, age / 1.3f);
        float halfHeight = SignHalfHeight * Mathf.Max(1f, (16f / 9f) / camera.aspect);
        camera.fieldOfView = 2 * Mathf.Rad2Deg * Mathf.Atan(halfHeight / (distance - FaceDepth));
        camera.transform.SetPositionAndRotation(bay.transform.position + new Vector3(0, EyeHeight, -distance), Quaternion.identity);
    }

    public void Hide()
    {
        if (bay) bay.SetActive(false);
    }

    public void Dispose()
    {
        walkers?.Dispose();
        if (bay) Object.Destroy(bay);
        Object.Destroy(mesh);
        Object.Destroy(titleMesh);
        Object.Destroy(grain);
        Object.Destroy(relief);
        foreach (var finish in finishes) Object.Destroy(finish);
    }

    // Low-amplitude surface distortion breaks up the reflection of the
    // lamps. Normal strength is lower for fired enamel than rough paint or stone.
    static Texture2D SurfaceNormals()
    {
        const int size = 128;
        var map = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Glaze ripple" };
        var pixels = new Color32[size * size];
        var height = new float[pixels.Length];
        int At(int x, int y) => (x + size) % size + (y + size) % size * size;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            height[At(x,y)] = Mathf.PerlinNoise(x * .085f, y * .085f) + .15f * Mathf.PerlinNoise(x * .4f, y * .4f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = height[At(x-1,y)] - height[At(x+1,y)];
            float v = height[At(x,y-1)] - height[At(x,y+1)];
            var n = new Vector3(u, v, .36f).normalized;
            pixels[At(x,y)] = new Color(.5f + .5f * n.x, .5f + .5f * n.y, .5f + .5f * n.z);
        }
        map.SetPixels32(pixels);
        map.Apply(true, true);
        return map;
    }

    static Texture2D SurfaceGrain(System.Random random)
    {
        const int size = 192;
        var map = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Station aggregate" };
        var pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte value = (byte)random.Next(random.Next(14) == 0 ? 94 : 198, 256);
            pixels[i] = new Color32(value, value, value, 255);
        }
        map.SetPixels32(pixels);
        map.Apply(true, true);
        return map;
    }

    // Bake the bay once, batching all the parts with the same finish together.
    sealed class Geometry
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly Dictionary<Material, List<int>> faces = new Dictionary<Material, List<int>>();
        static readonly Rect Full = new Rect(0, 0, 1, 1);

        void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Rect region)
        {
            if (!faces.TryGetValue(m, out var indices)) faces.Add(m, indices = new List<int>());
            int first = vertices.Count;
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            for (int i = 0; i < 4; i++) normals.Add(n);
            vertices.Add(a); uv.Add(region.min);
            vertices.Add(b); uv.Add(new Vector2(region.xMin, region.yMax));
            vertices.Add(c); uv.Add(region.max);
            vertices.Add(d); uv.Add(new Vector2(region.xMax, region.yMin));
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
        }

        public void Face(Material m, Vector3 center, Vector3 width, Vector3 height, Rect region)
        {
            Vector3 a = width * .5f, b = height * .5f;
            Quad(m, center - a - b, center - a + b, center + a + b, center + a - b, region);
        }

        public void Box(Material m, float x, float y, float z, float width, float height, float depth)
        {
            var p = new Vector3(x, y, z);
            var a = Vector3.right * width;
            var b = Vector3.up * height;
            var c = Vector3.forward * depth;
            Face(m, p - c * .5f, a, b, new Rect(0, 0, Mathf.Max(1, width * 2), Mathf.Max(1, height * 2)));
            Face(m, p + a * .5f, c, b, Full);
            Face(m, p - a * .5f, -c, b, Full);
            Face(m, p + b * .5f, a, c, Full);
            Face(m, p - b * .5f, a, -c, Full);
        }

        public void Tile(Material m, float x, float y, float w, float h, float bevel)
        {
            var a = new Vector3(x - w/2, y - h/2, 0);
            var b = new Vector3(x - w/2, y + h/2, 0);
            var c = new Vector3(x + w/2, y + h/2, 0);
            var d = new Vector3(x + w/2, y - h/2, 0);
            var e = a + new Vector3(1, 1, -.65f) * bevel;
            var f = b + new Vector3(1, -1, -.65f) * bevel;
            var g = c + new Vector3(-1, -1, -.65f) * bevel;
            var k = d + new Vector3(-1, 1, -.65f) * bevel;
            Quad(m, e, f, g, k, Full);
            Quad(m, a, b, f, e, Full);
            Quad(m, b, c, g, f, Full);
            Quad(m, c, d, k, g, Full);
            Quad(m, d, a, e, k, Full);
        }

        public void Pipe(Material m, Vector3 start, Vector3 axis, float radius)
        {
            var u = axis.x == 0 ? Vector3.right : Vector3.up;
            var v = Vector3.Cross(axis.normalized, u);
            Vector3 a = start + radius * u;
            for (int i = 1; i <= 16; i++)
            {
                float angle = i * Mathf.PI / 8;
                var b = start + radius * (Mathf.Cos(angle) * u + Mathf.Sin(angle) * v);
                int first = vertices.Count;
                Quad(m, a, b, b + axis, a + axis, Full);
                normals[first] = normals[first + 3] = (a - start).normalized;
                normals[first + 1] = normals[first + 2] = (b - start).normalized;
                Quad(m, start + axis, a + axis, b + axis, start + axis, Full);
                a = b;
            }
        }

        public Mesh Build(GameObject root)
        {
            var result = new Mesh { name = "Penn Station sign bay", indexFormat = IndexFormat.UInt32 };
            result.SetVertices(vertices);
            result.SetUVs(0, uv);
            result.subMeshCount = faces.Count;
            int index = 0;
            var materials = new Material[faces.Count];
            foreach (var face in faces)
            {
                materials[index] = face.Key;
                result.SetTriangles(face.Value, index++, false);
            }
            result.RecalculateBounds();
            result.SetNormals(normals);
            result.RecalculateTangents();
            result.UploadMeshData(true);
            root.AddComponent<MeshFilter>().sharedMesh = result;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return result;
        }
    }
}
