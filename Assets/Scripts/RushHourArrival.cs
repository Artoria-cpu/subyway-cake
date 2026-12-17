using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Runtime changes stay on the platform side. The model and its shared materials
// are left intact, including the hidden cutaway wall behind the camera.
internal sealed class RushHourArrival
{
    const float BrakeTime = .90f;
    readonly RushHourPlatform platform;
    readonly Light spill;
    readonly List<(Transform part, Vector3 closed, Vector3 recess, Vector3 slide)> doors = new();
    readonly List<(MeshRenderer renderer, Material[] original, Material[] station)> surfaces = new();
    readonly MeshRenderer wear;
    readonly bool wearEnabled;
    Material glass, indicators;
    float brakeStart, speed;
    bool active;
    public Texture DoorNotice { get; }
    public Texture CabinReflections { get; }

    public RushHourArrival(Transform suspension, Shader lit)
    {
        var cabin = suspension.Find("Metro cabin");
        var wall = cabin ? cabin.Find("MetroInterior/Wall_PosZ") : null;
        if (!wall) return;
        var probe = cabin.GetComponentInChildren<ReflectionProbe>(true);
        if (probe) CabinReflections = probe.customBakedTexture;
        platform = new RushHourPlatform(suspension, lit);
        var lamp = new GameObject("Platform light through doors");
        lamp.transform.SetParent(platform.Root, false);
        lamp.transform.localPosition = new Vector3(0f, 1.86f, 1.25f);
        spill = lamp.AddComponent<Light>();
        spill.type = LightType.Point;
        spill.range = 3.5f;
        spill.color = new Color32(255, 238, 201, 255);
        spill.shadows = LightShadows.None;

        var grime = cabin.Find("Daily service wear/Platform-side door and window wear");
        if (grime)
        {
            wear = grime.GetComponent<MeshRenderer>();
            wearEnabled = wear && wear.enabled;
        }
        foreach (var r in wall.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.name.Contains("door leaf")) AddDoorPart(r, suspension);
            var original = r.sharedMaterials;
            Material[] atStation = null;
            for (int i = 0; i < original.Length; i++)
            {
                var slot = original[i];
                if (!slot) continue;
                if (slot.name == "Passing tunnel window")
                {
                    if (!glass)
                    {
                        glass = new Material(slot) { renderQueue = (int)RenderQueue.Transparent - 10 };
                        glass.SetFloat("_DepthWrite", 0f);
                        speed = glass.GetFloat("_Speed");
                    }
                    atStation ??= (Material[])original.Clone();
                    atStation[i] = glass;
                }
                else if (slot.name == "Door_Indicator")
                {
                    if (!indicators)
                    {
                        indicators = new Material(slot);
                        indicators.EnableKeyword("_EMISSION");
                    }
                    atStation ??= (Material[])original.Clone();
                    atStation[i] = indicators;
                }
            }
            if (atStation != null) surfaces.Add((r, original, atStation));
        }
        var signs = cabin.Find("Passenger information");
        if (signs)
            foreach (var r in signs.GetComponentsInChildren<MeshRenderer>())
                if (r.name == "Door safety label")
                {
                    DoorNotice ??= r.sharedMaterial.GetTexture("_BaseMap");
                    AddDoorPart(r, suspension);
                }
    }

    void AddDoorPart(MeshRenderer r, Transform suspension)
    {
        // The six FBX leaf pivots are shared, so use the actual centre of each
        // leaf and label relative to the nearest of the three doorways.
        float x = suspension.InverseTransformPoint(r.bounds.center).x;
        float sign = Mathf.Sign(x - Mathf.Round(x / 4.16f) * 4.16f);
        var part = r.transform;
        Vector3 Local(Vector3 offset) => part.parent.InverseTransformVector(suspension.TransformVector(offset));
        doors.Add((part, part.localPosition, Local(Vector3.forward * .073f), Local(Vector3.right * (sign * .738f))));
    }

    public void Pose(float time)
    {
        if (platform == null) return;
        if (!active)
        {
            active = true;
            brakeStart = Time.time - time;
            platform.Root.gameObject.SetActive(true);
            foreach (var s in surfaces) s.renderer.sharedMaterials = s.station;
        }

        // Integrate the same linear deceleration for the tunnel and the platform.
        float coast = 1f - Mathf.Clamp01(time / BrakeTime);
        float remaining = .5f * BrakeTime * speed * coast * coast;
        float reveal = Mathf.SmoothStep(0f, 1f, time / .52f);
        platform.Root.localPosition = Vector3.right * remaining;
        if (glass)
            glass.SetVector("_Station", new Vector4((brakeStart + .5f * BrakeTime) * speed - remaining, reveal, 1f, 0f));

        float release = Mathf.SmoothStep(0f, 1f, (time - .76f) / .23f);
        float open = Mathf.SmoothStep(0f, 1f, (time - 1f) / .85f);
        if (wear) wear.enabled = wearEnabled && release == 0f;
        foreach (var d in doors)
            d.part.localPosition = d.closed + d.recess * release + d.slide * open;

        spill.intensity = reveal * .35f + open * 1.65f;
        if (indicators)
        {
            float ready = Mathf.SmoothStep(0f, 1f, (time - .33f) / .26f);
            Color mint = new Color32(66, 255, 187, 255);
            indicators.SetColor("_EmissionColor", mint.linear * (ready * (2.8f - 1.45f * open)));
        }
    }

    public void Reset()
    {
        if (!active) return;
        active = false;
        foreach (var d in doors)
            if (d.part) d.part.localPosition = d.closed;
        foreach (var s in surfaces)
            if (s.renderer) s.renderer.sharedMaterials = s.original;
        if (wear) wear.enabled = wearEnabled;
        if (platform.Root) platform.Root.gameObject.SetActive(false);
    }

    public void Dispose()
    {
        Reset();
        platform?.Dispose();
        if (glass) Object.Destroy(glass);
        if (indicators) Object.Destroy(indicators);
    }
}
