using UnityEngine;
using UnityEngine.Rendering;

// Only the front three passengers on each side and the station shadows need
// deforming clothes. The rest share the same two meshes in their rest pose.
internal sealed class CommuterBody
{
    static readonly int Map = Shader.PropertyToID("_BaseMap_ST");
    static readonly float[] Widths = {
        1.02f,.91f,.96f,.94f,1.13f,1.07f,.98f,.89f,1.09f,1.04f,1.06f,.93f,
        .92f,1.08f,1.03f,.90f,1.09f,1.05f,.98f,.93f,.91f,1.10f,1.03f,1.07f
    };
    readonly Transform torso;
    readonly SkinnedMeshRenderer coat;
    readonly Transform[] bones = new Transform[9];
    readonly Quaternion[] rest = new Quaternion[9];
    readonly float stance;

    public static CommuterBody Dress(Transform person, Transform torso, int variant)
    {
        bool coat = variant is 1 or 4 or 7 or 9 or 11 or 12 or 13 or 14 or 17 or 19 or 21 or 23;
        string name = coat ? "CommuterCoat" : "CommuterBomber";
        var mesh = Resources.Load<Mesh>(name);
        var mat = Resources.LoadAll<Material>(name)[0];
        var node = new GameObject(name).transform;
        node.SetParent(person,false);
        float width = Widths[variant-1];
        node.localScale = new Vector3(width,1,Mathf.LerpUnclamped(1,width,.8f));
        var dyes = new MaterialPropertyBlock();
        dyes.SetVector(Map,new Vector4(1,1f/Widths.Length,0,(variant-1f)/Widths.Length));
        Renderer renderer;
        CommuterBody rig = null;
        if (torso == person)
        {
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = node.gameObject.AddComponent<MeshRenderer>();
        }
        else
        {
            var skin = node.gameObject.AddComponent<SkinnedMeshRenderer>();
            rig = new CommuterBody(torso,skin,mesh);
            renderer = skin;
        }
        renderer.sharedMaterial = mat;
        renderer.SetPropertyBlock(dyes);
        return rig;
    }

    public static CommuterBody Shadow(Transform person, Transform original)
    {
        var source = original.GetComponentInChildren<SkinnedMeshRenderer>(true);
        var skin = new GameObject(source.name).AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(person,false);
        skin.transform.localScale = source.transform.localScale;
        skin.sharedMaterial = source.sharedMaterial;
        skin.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        skin.receiveShadows = false;
        skin.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        return new CommuterBody(person.Find("Torso"),skin,source.sharedMesh);
    }

    CommuterBody(Transform torso, SkinnedMeshRenderer skin, Mesh mesh)
    {
        this.torso = torso;
        var bind = mesh.bindposes;
        for (int i=0;i<bones.Length;i++)
        {
            var bone = new GameObject(i switch {
                0 => "Coat", 1 or 2 => "Shoulder", 3 or 5 => "Thigh", 4 or 6 => "Shin", _ => "Shoe"
            }).transform;
            bone.SetParent(i == 1 || i == 2 ? bones[0] : skin.transform,false);
            var frame = bind[i].inverse;
            rest[i] = Quaternion.LookRotation(frame.GetColumn(2),frame.GetColumn(1));
            bone.SetLocalPositionAndRotation(frame.GetColumn(3),rest[i]);
            bone.localScale = frame.lossyScale;
            bones[i] = bone;
        }
        stance = bones[8].localPosition.x;
        skin.sharedMesh = mesh;
        skin.rootBone = skin.transform;
        skin.bones = bones;
        if (mesh.blendShapeCount>0) coat = skin;
        skin.localBounds = new Bounds(new Vector3(0,.77f,0),new Vector3(1.95f,1.95f,1.92f));
    }

    public void Lean(Vector3 pelvis, Quaternion tilt)
    {
        var offset = pelvis - tilt * new Vector3(0,.86f,.015f);
        // Keep the unscaled original head on the same pivot as the clothing.
        torso.SetLocalPositionAndRotation(offset,tilt);
        bones[0].SetLocalPositionAndRotation(Vector3.Scale(offset,InverseWidth()),tilt);
        if (coat) coat.SetBlendShapeWeight(0,100f*Mathf.InverseLerp(.86f,.24f,pelvis.y));
    }

    Vector3 InverseWidth()
    {
        var size = bones[0].parent.localScale;
        return new Vector3(1/size.x,1,1/size.z);
    }

    public void Swing(int i, Quaternion turn) => bones[1+i].localRotation = turn;

    void Segment(int j,Vector3 from,Vector3 to)
    {
        var axis = to-from;
        var turn = Quaternion.FromToRotation(rest[j]*Vector3.forward,axis);
        bones[j].SetLocalPositionAndRotation(from,turn*rest[j]);
        bones[j].localScale = new Vector3(1,1,axis.magnitude);
    }

    public void Step(int i, Vector3 hip, Vector3 travel, Quaternion roll, Vector3 pole)
    {
        int sign = i*2-1;
        var foot = Vector3.right*(stance*sign) + travel;
        bones[7+i].SetLocalPositionAndRotation(foot,roll);
        var ankle = foot+roll*(Vector3.up*.108f);
        var axis = ankle-hip;
        float bend = Mathf.Sqrt(Mathf.Max(0,.378f*.378f-axis.sqrMagnitude*.25f));
        var knee = (hip+ankle)*.5f+Vector3.ProjectOnPlane(pole,axis).normalized*bend;
        Segment(3+2*i,hip,knee);
        Segment(4+2*i,knee,ankle);
    }
}
