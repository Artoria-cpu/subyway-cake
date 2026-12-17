using UnityEngine;
using UnityEngine.UI;

// A single printed spread. Coordinates are measured from the top left of the
// 1920 x 1080 drawing. The camera moves over it without changing the ride camera.
internal sealed class RushHourPrologue
{
    const float Board = 1.64f, First = 3.48f, Second = 4.42f, Flush = 5.34f, Strike = 6.62f;
    const float End = 9.42f;
    static readonly int View = Shader.PropertyToID("_View");
    static readonly int Beats = Shader.PropertyToID("_Beats");
    static readonly int Finish = Shader.PropertyToID("_Finish");
    readonly GameObject page;
    readonly Material ink;
    float age;

    // Ignore any bounce or second edge belonging to the initial start gesture.
    public bool CanSkip => age >= .70f;

    public RushHourPrologue()
    {
        page = new GameObject("Birthday • wordless prologue", typeof(RectTransform), typeof(Canvas));
        var canvas = page.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70;
        var image = new GameObject("Six panels", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        var rect = image.rectTransform;
        rect.SetParent(page.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        image.raycastTarget = false;
        image.texture = Resources.Load<Texture2D>("Birthday");
        image.material = ink = new Material(Resources.Load<Shader>("BirthdayInk"));
        ink.SetVector(Beats, new Vector4(Board, First, Second, Flush));
        ink.SetFloat(Finish, Strike);
        Draw();
    }

    public bool Advance(float dt, RushHourMusic music, float fallVolume, float counterVolume)
    {
        float previous = age;
        age += dt;
        if (previous < First && age >= First) music.PlayLanding(-1, .38f * fallVolume);
        if (previous < Second && age >= Second) music.PlayLanding(1, .65f * fallVolume);
        if (previous < Strike && age >= Strike) music.PlayElbow(1, counterVolume);
        Draw();
        return age >= End;
    }

    void Draw()
    {
        float Ease(float start, float seconds) => Mathf.SmoothStep(0f, 1f, (age - start) / seconds);
        // Hold on the candles, then follow the carrier onto the platform.
        Vector3 frame = Vector3.Lerp(new Vector3(392, 269, 566), new Vector3(385, 273, 515), Ease(0, Board));
        frame = Vector3.Lerp(frame, new Vector3(1300, 251, 705), Ease(Board - .08f, .60f));
        frame = Vector3.Lerp(frame, new Vector3(1290, 259, 589), Ease(Board + .54f, 1.25f));

        // Cut back to the left margin at the row break. The two cake tilts
        // read in close succession, followed by a held reaction and the blow.
        if (age >= First)
        {
            frame = new Vector3(251, 658, 323);
            frame = Vector3.Lerp(frame, new Vector3(222, 916, 327), Ease(Second - .08f, .30f));
            frame = Vector3.Lerp(frame, new Vector3(665, 792, 462), Ease(Flush - .07f, .33f));
            frame = Vector3.Lerp(frame, new Vector3(678, 799, 320), Ease(Flush + .26f, .98f));
            if (age >= Strike)
                frame = Vector3.Lerp(new Vector3(1428, 736, 465), new Vector3(1383, 773, 599), Ease(Strike, .29f));
            frame = Vector3.Lerp(frame, new Vector3(960, 540, 1080), Ease(Strike + .94f, .73f));
        }
        ink.SetVector(View, new Vector4(frame.x, frame.y, frame.z, age));
    }

    public void Dispose()
    {
        if (page) Object.Destroy(page);
        if (ink) Object.Destroy(ink);
    }
}
