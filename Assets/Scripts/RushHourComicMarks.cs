using UnityEngine;
using UnityEngine.UI;

// Project the elbow and tray onto separate ink plates. They stay above the
// inset as it slides in, but below the lesson, score loss and closing doors.
internal sealed class RushHourComicMarks
{
    static readonly int Brush = Shader.PropertyToID("_Brush");
    readonly Transform parent;
    readonly Camera camera;
    readonly Canvas canvas;
    readonly RawImage impact, shiver;
    readonly Material impactInk, shiverInk;
    readonly RushHourInkPass ink;
    double strikeStart, rattleStart;
    Vector3 contact;
    int direction;
    bool landed, golden;

    public RushHourComicMarks(Transform parent, Camera camera)
    {
        this.parent = parent;
        this.camera = camera;
        canvas = new GameObject("Comic strokes", typeof(RectTransform), typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 21;
        var shader = Resources.Load<Shader>("ComicMarks");
        impact = Plate("Elbow");
        shiver = Plate("Shiver");
        impactInk = impact.material;
        shiverInk = shiver.material;
        ink = new RushHourInkPass(camera);
        Clear();

        RawImage Plate(string label)
        {
            var plate = new GameObject(label, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            plate.rectTransform.SetParent(canvas.transform, false);
            plate.material = new Material(shader);
            plate.raycastTarget = false;
            return plate;
        }
    }

    public void Strike(int side, Vector3 elbowWorld, bool hit, bool gold)
    {
        contact = parent.InverseTransformPoint(elbowWorld);
        direction = side;
        landed = hit;
        golden = gold;
        strikeStart = Time.timeAsDouble;
    }

    public void Rattle() => rattleStart = Time.timeAsDouble;

    public void Draw(Vector3 cakeWorld, float trayRisk, float size, float inkStrength)
    {
        if (!camera) return;
        double now = Time.timeAsDouble;
        float strike = (float)(now - strikeStart) / (landed ? .31f : .15f);
        // Keep the carriage exposure steady even on alternating rapid hits.
        ink.SetStrength(inkStrength);
        float rattle = (float)(now - rattleStart) / .32f;
        if (trayRisk > .25f) rattleStart = double.NegativeInfinity;
        shiver.enabled = rattle < 1f && trayRisk <= .25f;
        if (shiver.enabled) Paint(shiver, cakeWorld, new Vector4(0f, rattle, 0f, 0f), 1f);
        impact.enabled = strike < 1f;
        if (impact.enabled)
        {
            Vector3 point = parent.TransformPoint(contact);
            if (trayRisk > .25f) point += camera.transform.right * (direction * .14f);
            Paint(impact, point, new Vector4(direction, strike, landed ? 1f : 0f,
                golden ? 1f : 0f), landed ? size : 1f);
        }
    }

    void Paint(RawImage plate, Vector3 center, Vector4 brush, float scale)
    {
        Vector3 anchor = camera.WorldToViewportPoint(center);
        var rect = plate.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(anchor.x, anchor.y);
        rect.anchoredPosition = Vector2.zero;
        float unit = Screen.height / (2f * anchor.z * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f));
        rect.sizeDelta = (brush.z > 0f ? new Vector2(2.6f, 1.65f) : new Vector2(.92f, .56f)) * (unit * scale);
        plate.material.SetVector(Brush, brush);
    }

    public void Clear()
    {
        strikeStart = rattleStart = double.NegativeInfinity;
        ink.SetStrength(0f);
        if (impact) impact.enabled = false;
        if (shiver) shiver.enabled = false;
    }

    public void Dispose()
    {
        ink.Dispose();
        Object.Destroy(impactInk);
        Object.Destroy(shiverInk);
        if (canvas) Object.Destroy(canvas.gameObject);
    }
}
