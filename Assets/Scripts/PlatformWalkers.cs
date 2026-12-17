using System.Collections.Generic;
using UnityEngine;

// Keep the same four silhouettes when other commuters gain fall rigs.
// Use their exact outfits and meshes; animate only the shadow copies.
internal sealed class PlatformWalkers
{
    const float HalfRun = 4.2f;
    static readonly (float start, float speed, float lane, float stride, int actor)[] Traffic =
    {
        (0f,     1.47f,  -.97f, 1.43f, 0),
        (7.45f, -1.28f, -1.12f, 1.34f, 3),
        (17.6f,  1.36f,  -.87f, 1.39f, 2),
        (24.4f,  1.43f, -1.05f, 1.35f, 1)
    };

    readonly List<Walker> cast = new List<Walker>(4);
    Walker active;

    public PlatformWalkers(Transform bay, params Transform[] passengers)
    {
        foreach (Transform person in passengers)
        {
            if (!person || !person.gameObject.activeSelf || !person.Find("Torso")) continue;
            cast.Add(new Walker(StationShadow.Copy(person, bay), person));
            if (cast.Count == Traffic.Length) break;
        }
    }

    public void Sample(float age)
    {
        if (cast.Count == 0) return;
        float time = Mathf.Repeat(age, 35f);
        Walker next = null;
        foreach (var route in Traffic)
        {
            float travel = (time - route.start) * Mathf.Abs(route.speed);
            if (travel <= 0f || travel >= HalfRun * 2f) continue;
            next = cast[route.actor % cast.Count];
            float direction = Mathf.Sign(route.speed);
            next.root.SetLocalPositionAndRotation(new Vector3((travel - HalfRun) * direction, 0, route.lane),
                Quaternion.Euler(0, -90f * direction, 0));
            next.Walk(travel / (route.stride * next.root.localScale.x), route.stride);
            break;
        }
        if (active == next) return;
        if (active != null) active.root.gameObject.SetActive(false);
        active = next;
        if (active != null) active.root.gameObject.SetActive(true);
    }

    public void Dispose()
    {
        foreach (var actor in cast)
            if (actor.root) Object.Destroy(actor.root.gameObject);
    }

    sealed class Walker
    {
        public readonly Transform root;
        readonly CommuterBody body;

        public Walker(Transform person, Transform original)
        {
            root = person;
            root.gameObject.SetActive(false);
            root.localScale = Vector3.one * root.localScale.x;
            body = CommuterBody.Shadow(person, original);
        }

        public void Walk(float phase, float stride)
        {
            float beat = phase * 2f * Mathf.PI;
            float reach = Mathf.Cos(beat);
            var pelvis = new Vector3(-.019f * Mathf.Sin(beat), .828f - .022f * Mathf.Cos(2f * beat - .08f), .015f);
            var lean = Quaternion.Euler(-3f, 8f * reach, 1.6f * Mathf.Sin(beat));
            body.Lean(pelvis, lean);

            for (int i = 0; i < 2; i++)
            {
                float side = i * 2 - 1;
                float swing = side * 24f * Mathf.Cos(beat - .22f);
                body.Swing(i, Quaternion.Euler(swing, 0, 0));
                var hip = pelvis + new Vector3(side * .097f, 0, side * .021f * reach);
                Step(i, hip, Mathf.Repeat(phase + i * .5f, 1f), stride);
            }
        }

        void Step(int i, Vector3 hip, float step, float stride)
        {
            // Local forward is -Z. The support shoe stays planted while the body advances.
            float swing = Mathf.Clamp01((step - .545f) / .455f);
            float pitch = swing > 0 ? Mathf.SmoothStep(-30f, 13f, (swing - .15f) / .76f)
                : Mathf.SmoothStep(13f, 0, step / .087f) - Mathf.SmoothStep(0, 30f, (step - .421f) / .124f);
            var roll = Quaternion.Euler(pitch, 0, 0);
            float lift = .08f * Mathf.Sin(Mathf.PI * swing) * (1.35f - swing);
            float z = (step - .25f - Mathf.SmoothStep(0, 1, swing)) * stride;
            // The foot pivot is on the floor, between heel and toe.
            float sole = Mathf.Abs(Mathf.Sin(pitch * Mathf.Deg2Rad)) * (pitch < 0 ? .18f : .079f);
            body.Step(i, hip, new Vector3(0, sole + lift, z), roll, Vector3.back);
        }
    }
}
