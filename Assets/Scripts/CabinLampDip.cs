using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CabinLampDip : MonoBehaviour
{
    [SerializeField] Light[] keyLights = Array.Empty<Light>();
    [SerializeField] Light[] fillLights = Array.Empty<Light>();
    [SerializeField] Renderer[] diffuserRenderers = Array.Empty<Renderer>();
    [SerializeField] int[] diffuserSlots = Array.Empty<int>();

    const float DipDuration = 1.05f;
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    readonly System.Random schedule = new System.Random();
    float[] keyIntensities, fillIntensities;
    Material originalLens, liveLens;
    Color fullEmission;
    float elapsed, depth;

    void OnEnable()
    {
        keyIntensities = Array.ConvertAll(keyLights, lamp => lamp.intensity);
        fillIntensities = Array.ConvertAll(fillLights, lamp => lamp.intensity);
        if (diffuserRenderers.Length > 0)
        {
            originalLens = diffuserRenderers[0].sharedMaterials[diffuserSlots[0]];
            fullEmission = originalLens.GetColor(EmissionColor);
            liveLens = new Material(originalLens);
            AssignLens(liveLens);
        }
        ScheduleDip(5f, 9f);
    }

    void ScheduleDip(float earliest, float latest)
    {
        elapsed = -Mathf.Lerp(earliest, latest, (float)schedule.NextDouble());
        depth = Mathf.Lerp(0.27f, 0.36f, (float)schedule.NextDouble());
    }

    void Update() => Advance(Time.deltaTime);

    void Advance(float dt)
    {
        if (dt <= 0f) return;
        elapsed += dt;
        if (elapsed < 0f) return;
        if (elapsed >= DipDuration)
        {
            ApplyDip(0f);
            ScheduleDip(8f, 16f);
            return;
        }

        // A short sag followed by a gentler recovery; the opposite bank retains more fill.
        float envelope = Mathf.Min(elapsed / 0.24f, (DipDuration - elapsed) / 0.62f);
        ApplyDip(depth * Mathf.SmoothStep(0f, 1f, envelope));
    }

    void ApplyDip(float amount)
    {
        SetLevels(keyLights, keyIntensities, 1f - amount);
        SetLevels(fillLights, fillIntensities, 1f - amount * 0.64f);
        if (liveLens) liveLens.SetColor(EmissionColor, fullEmission * (1f - amount * 1.3f));
    }

    static void SetLevels(Light[] lamps, float[] baseline, float multiplier)
    {
        for (int i = 0; i < lamps.Length; i++)
            if (lamps[i]) lamps[i].intensity = baseline[i] * multiplier;
    }

    void AssignLens(Material material)
    {
        for (int i = 0; i < diffuserRenderers.Length; i++)
        {
            var lens = diffuserRenderers[i];
            if (!lens) continue;
            var slots = lens.sharedMaterials;
            slots[diffuserSlots[i]] = material;
            lens.sharedMaterials = slots;
        }
    }

    void OnDisable()
    {
        ApplyDip(0f);
        if (liveLens)
        {
            AssignLens(originalLens);
            Destroy(liveLens);
            liveLens = null;
        }
    }
}
