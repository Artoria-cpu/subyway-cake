using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Copy just the renderable geometry of a runtime character, never its behaviours,
// colliders, warning effects or property blocks. Mesh and material assets stay shared.
internal static class StationShadow
{
    public static Transform Copy(Transform source, Transform parent, Dictionary<Transform, Transform> copies = null)
    {
        if (!source || !source.gameObject.activeSelf) return null;
        var original = source.GetComponent<Renderer>();
        // The title carrier poses its own skin at the elevated tray.
        if (original is SkinnedMeshRenderer) return null;
        if (original && (original.shadowCastingMode == ShadowCastingMode.Off || !original.enabled))
            return null;

        var part = new GameObject(source.name).transform;
        if (copies != null) copies[source] = part;
        part.SetParent(parent, false);
        part.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
        part.localScale = source.localScale;

        if (original is MeshRenderer && source.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
        {
            var mesh = filter.sharedMesh;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var caster = part.gameObject.AddComponent<MeshRenderer>();
            // The head's extra ink pass has no submesh. Keep all the cake's real slots.
            var materials = original.sharedMaterials;
            if (materials.Length > mesh.subMeshCount) System.Array.Resize(ref materials, mesh.subMeshCount);
            caster.sharedMaterials = materials;
            caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            caster.receiveShadows = false;
            caster.lightProbeUsage = LightProbeUsage.Off;
            caster.reflectionProbeUsage = ReflectionProbeUsage.Off;
            caster.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        foreach (Transform child in source) Copy(child, part, copies);
        return part;
    }
}
