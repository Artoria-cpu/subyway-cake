using UnityEngine;

// A second pose of the player. The room owns its hierarchy, while the rider owns
// the meshes and materials. No gameplay scripts or transient effects are cloned.
internal sealed class RoomGuest
{
    readonly Transform torso, head;
    readonly MeshRenderer face;
    readonly MaterialPropertyBlock smile, tears;
    MaterialPropertyBlock current;
    readonly CarrierBody body;

    public RoomGuest(Transform parent, Transform player, MaterialPropertyBlock smile, MaterialPropertyBlock tears)
    {
        this.smile = smile;
        this.tears = tears;
        var seat = Node("Seated player", parent);
        seat.SetLocalPositionAndRotation(new Vector3(.47f, 0f, .64f), Quaternion.Euler(0, 32, 0));
        torso = Node("Seated torso", seat);
        body = new CarrierBody(seat, torso);
        var pivot = player.Find("Head turn");
        head = Node(pivot.name, torso);
        head.localPosition = pivot.localPosition;
        face = Copy(pivot.Find("Head"), head).GetComponent<MeshRenderer>();
        Copy(pivot.Find("Hair"), head);

        // Soles stay on the floor while the torso breathes above the seat.
        for (int i = 0; i < 2; i++)
        {
            int side = i * 2 - 1;
            var toe = Quaternion.Euler(0, -side * 10f, 0);
            var foot = new Vector3(side * .136f, 0, -.363f + side * .044f);
            var hip = new Vector3(side * .097f, .545f, .034f);
            var knee = new Vector3(side * .124f, .492f, -.349f);
            body.Leg(i, hip, knee, foot, toe);
        }
    }

    public void Sample(bool won, float age)
    {
        var expression = won ? smile : tears;
        if (expression != current)
        {
            face.SetPropertyBlock(expression, 1);
            current = expression;
        }

        float settle = Mathf.SmoothStep(0, 1, age / 1.3f);
        float breath = Mathf.Sin(age * (won ? 1.9f : 1.48f));
        float slump = won ? 0 : .64f + .36f * settle;
        float lift = won ? settle : 0;
        var lean = Quaternion.Euler(-7 + 3 * lift - 8 * slump + .45f * breath, 0, -1.5f * slump);
        var pelvis = new Vector3(0, .551f + breath * .003f, .037f + .013f * slump);
        torso.SetLocalPositionAndRotation(pelvis - lean * new Vector3(0, .86f, .015f), lean);
        head.localRotation = Quaternion.Euler(-6 + 5 * lift - 5 * slump + breath * .65f,
            2 - 6 * lift + 2 * Mathf.Sin(age * .69f), 3 * lift - 5 * slump);

        for (int i = 0; i < 2; i++)
        {
            int side = 2 * i - 1;
            var shoulder = torso.localPosition + lean * new Vector3(side * .196f, 1.367f - .016f * slump, 0);
            var elbow = new Vector3(side * (.25f + slump * .03f), .827f - .004f * slump, -.17f - .127f * slump);
            var wrist = new Vector3(side * (.17f - .052f * slump), .8f, -.419f - slump * .066f + side * .013f);
            var turn = Quaternion.Euler(0, side * (18 + 11 * slump), 0);
            body.Arm(i, shoulder, elbow, wrist, turn);
        }
    }

    static Transform Node(string name, Transform parent)
    {
        var part = new GameObject(name).transform;
        part.SetParent(parent, false);
        return part;
    }

    static Transform Copy(Transform original, Transform parent)
    {
        var part = Node(original.name, parent);
        part.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
        part.localScale = original.localScale;
        part.gameObject.AddComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
        part.gameObject.AddComponent<MeshRenderer>().sharedMaterials = original.GetComponent<MeshRenderer>().sharedMaterials;
        return part;
    }

}
