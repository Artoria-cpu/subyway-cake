using UnityEngine;
using UnityEngine.Rendering;

// One mesh shared by the rider, the station shadow and the seated guest.
// All joint targets are in the character's local space, including the tray.
internal sealed class CarrierBody
{
    readonly Transform[] joints = new Transform[13];
    readonly Quaternion[] rest = new Quaternion[13];
    static readonly string[] Names = { "Sleeve", "Forearm", "Hand", "Thigh", "Shin", "Shoe" };

    public CarrierBody(Transform parent, Transform torso = null, bool shadow = false)
    {
        var body = new GameObject("Tailored body").AddComponent<SkinnedMeshRenderer>();
        body.transform.SetParent(parent, false);
        body.sharedMesh = Resources.Load<Mesh>("CarrierBody");
        body.sharedMaterial = Resources.LoadAll<Material>("CarrierBody")[0];
        body.rootBone = parent;
        body.quality = SkinQuality.Bone4;
        if (shadow)
        {
            body.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            body.receiveShadows = false;
            body.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        joints[0] = torso ? torso : parent;
        var bind = body.sharedMesh.bindposes;
        for (int j = 1; j < joints.Length; j++)
        {
            var bone = new GameObject(Names[(j-1)%6] + (j <= 6 ? " R" : " L")).transform;
            bone.SetParent(body.transform, false);
            var frame = bind[j].inverse;
            rest[j] = Quaternion.LookRotation(frame.GetColumn(2), frame.GetColumn(1));
            bone.SetLocalPositionAndRotation(frame.GetColumn(3), rest[j]);
            bone.localScale = frame.lossyScale;
            joints[j] = bone;
        }
        body.bones = joints;
        body.localBounds = new Bounds(new Vector3(0, .79f, -.15f), new Vector3(1.56f, 1.94f, 1.46f));
    }

    void Segment(int joint, Vector3 start, Vector3 end)
    {
        var delta = end - start;
        var turn = Quaternion.FromToRotation(rest[joint] * Vector3.forward, delta);
        var bone = joints[joint];
        bone.SetLocalPositionAndRotation(start, turn * rest[joint]);
        bone.localScale = new Vector3(1, 1, delta.magnitude);
    }

    public void Arm(int i, Vector3 shoulder, Vector3 elbow, Vector3 wrist, Quaternion hand)
    {
        int j = 1 + i * 6;
        Segment(j, shoulder, elbow);
        Segment(j+1, elbow, wrist);
        joints[j+2].SetLocalPositionAndRotation(wrist, hand);
    }

    public void Leg(int i, Vector3 hip, Vector3 knee, Vector3 foot, Quaternion toe)
    {
        int j = 4 + i * 6;
        Segment(j, hip, knee);
        Segment(j+1, knee, foot + toe * (Vector3.up * .11f));
        joints[j+2].SetLocalPositionAndRotation(foot, toe);
    }

    public void PlantFoot(int i, Vector3 foot, Quaternion toe, Vector3 pole)
    {
        const float length = .378f;
        var hip = new Vector3((i*2-1)*.097f, .86f, .015f);
        var ankle = foot + toe * (Vector3.up * .11f);
        var reach = ankle - hip;
        float bend = Mathf.Sqrt(Mathf.Max(0, length*length - .25f*reach.sqrMagnitude));
        var knee = (hip+ankle)*.5f + Vector3.ProjectOnPlane(pole, reach).normalized * bend;
        Leg(i, hip, knee, foot, toe);
    }

    public Vector3 Carry(int i, Transform tray, float lift)
    {
        int sign = i*2-1;
        var shoulder = new Vector3(sign*.196f, 1.367f + .022f*lift, 0);
        // The hand mesh is bound at the wrist. Finger placement is fixed in
        // board space even for simultaneous tray tilt and counter-rotation.
        var wrist = tray.localPosition + tray.localRotation * new Vector3(sign*.246f, -.025f, .065f);
        var reach = wrist - shoulder;
        float distance = Mathf.Max(.001f, reach.magnitude);
        var axis = reach / distance;
        const float upper = .312f, fore = .293f;
        float along = (distance*distance + upper*upper - fore*fore) / (2*distance);
        float bend = Mathf.Sqrt(Mathf.Max(0, upper*upper - along*along));
        var pole = new Vector3(sign*Mathf.Lerp(.19f, 1, lift), Mathf.Lerp(-1, .95f, lift), .2f*(1-lift));
        var elbow = shoulder + axis*along + Vector3.ProjectOnPlane(pole, axis).normalized*bend;
        Arm(i, shoulder, elbow, wrist, tray.localRotation);
        return elbow;
    }
}
