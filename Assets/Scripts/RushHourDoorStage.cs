using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Render the two stainless-steel leaves over both the world and the lettering.
// The window glass is opaque so a closed pair completely conceals the scene cut.
internal sealed class RushHourDoorStage
{
    const float Distance = 1.86f;
    const float Jamb = .7366f; // Half the 58-inch opening
    readonly GameObject stage = new GameObject("Transfer • sliding doors");
    readonly Camera lens;
    readonly Transform left, right;
    readonly RawImage panel;
    readonly Material glass, notice;
    RenderTexture target;

    public RushHourDoorStage(RawImage panel, Texture decal, Texture cabin)
    {
        this.panel = panel;
        stage.SetActive(false);
        stage.transform.position = new Vector3(0,-104,0);
        var pair = Object.Instantiate(Resources.Load<GameObject>("SlidingLeaves"),stage.transform,false);
        pair.transform.localRotation = Quaternion.Euler(0,180,0);
        var platform = Resources.Load<GameObject>("Station/PennBay");
        var reflections = platform ? platform.GetComponentInChildren<ReflectionProbe>(true).customBakedTexture : cabin;
        glass = new Material(Resources.Load<Shader>("Station/TransferGlass")) { name="Laminated glass" };
        glass.SetTexture("_Station",reflections);
        glass.SetTexture("_Cabin",cabin ? cabin : reflections);
        foreach (var leaf in pair.GetComponentsInChildren<MeshRenderer>())
        {
            if (leaf.name.StartsWith("10")) left = leaf.transform;
            else if (leaf.name.StartsWith("11")) right = leaf.transform;
            var mats = leaf.sharedMaterials;
            for (int i=0; i<mats.Length; i++)
            {
                if (mats[i].name=="DoorSteel") glass.SetTexture("_Wear",mats[i].GetTexture("_MetallicGlossMap"));
                if (mats[i].name=="DoorGlass") mats[i] = glass;
                if (mats[i].name=="DoorNotice")
                {
                    if (!notice)
                    {
                        notice = new Material(mats[i]) {name="Safety label"};
                        notice.SetTexture("_BaseMap",decal ? decal : Texture2D.blackTexture);
                    }
                    mats[i] = notice;
                }
            }
            leaf.sharedMaterials = mats;
        }

        lens = new GameObject("Transfer camera").AddComponent<Camera>();
        lens.transform.SetParent(stage.transform,false);
        lens.depth = -30;
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = Color.clear;
        lens.nearClipPlane = .05f;
        lens.farClipPlane = 2.1f;
        lens.allowHDR = false;
        lens.useOcclusionCulling = false;

        var probe = new GameObject("Station reflected in the doors").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(stage.transform,false);
        probe.transform.localPosition = new Vector3(0,1.26f,-.64f);
        probe.size = new Vector3(6,3,3);
        probe.mode = ReflectionProbeMode.Custom;
        probe.customBakedTexture = reflections;
        probe.intensity = 1.64f;
        probe.boxProjection = true;

        void Bounce(string label, Vector3 pos, float intensity)
        {
            var source = new GameObject(label).AddComponent<Light>();
            source.transform.SetParent(stage.transform,false);
            source.transform.localPosition = pos;
            source.type = LightType.Point;
            source.range = 3.65f;
            source.intensity = intensity;
            source.color = new Color32(255,253,249,255);
        }
        Bounce("Vestibule overhead",new Vector3(-.68f,2.80f,-.67f),1.45f);
        Bounce("Platform spill",new Vector3(.98f,2.86f,-.86f),1.1f);
        Bounce("Floor return",new Vector3(.42f,-.32f,-.75f),2.15f);
    }

    public void Pose(float gap, float compression, float kick)
    {
        if (!stage.activeSelf) stage.SetActive(true);
        int w = Mathf.Max(1,Screen.width), h = Mathf.Max(1,Screen.height);
        float fit = Mathf.Min(1f,2560f/Mathf.Max(w,h));
        w = Mathf.Max(1,Mathf.RoundToInt(w*fit));
        h = Mathf.Max(1,Mathf.RoundToInt(h*fit));
        if (!target || target.width != w || target.height != h)
        {
            Release();
            target = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32) {name="Sliding door view"};
            lens.targetTexture = target;
            panel.texture = target;
        }
        float aspect = (float)w/h;
        // Move through the fixed jambs as the leaves disappear into their pockets.
        // Limit the closed gate to the extent of the steel even on tall displays.
        float halfHeight = Mathf.Min(.68f,1.21f/aspect);
        // The rear skin is 42 mm behind the visible face and needs extra travel
        // at the wider back of the camera frustum.
        float travel = Mathf.Min(1f,(Jamb-.035f)/(aspect*halfHeight));
        float dolly = Mathf.Lerp(1f,travel,gap);
        lens.aspect = aspect;
        lens.fieldOfView = 2f*Mathf.Rad2Deg*Mathf.Atan(halfHeight/Distance);
        lens.transform.localPosition = new Vector3(0,1.359f+kick*.00068f,-Distance*dolly);
        float slide = gap*Mathf.Min(Jamb+.015f,halfHeight*aspect+.04f) - .0024f - compression*.00018f;
        left.position = stage.transform.position + Vector3.left*slide;
        right.position = stage.transform.position + Vector3.right*slide;
    }

    void Release()
    {
        if (!target) return;
        if (lens) lens.targetTexture = null;
        if (panel) panel.texture = null;
        target.Release();
        Object.Destroy(target);
    }

    public void Hide()
    {
        if (stage) stage.SetActive(false);
        Release();
    }

    public void Dispose()
    {
        Release();
        Object.Destroy(glass);
        Object.Destroy(notice);
        Object.Destroy(stage);
    }
}
