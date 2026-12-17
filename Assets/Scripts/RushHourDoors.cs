using UnityEngine;
using UnityEngine.UI;

// A separate overlay stays above the menu canvas even when the camera changes.
// The first view starts sealed. Every subsequent change runs the entire cycle.
internal sealed class RushHourDoors
{
    public const float CloseSeconds = .34f, OpenSeconds = .46f;
    const float LatchSeconds = .23f;
    enum Phase { Clear, Closing, Latched, Opening }
    Phase phase = Phase.Latched;
    float time;
    bool firstReveal = true;

    readonly GameObject overlay;
    readonly RushHourDoorStage leaves;
    readonly RushHourMusic music;
    public bool Moving => phase != Phase.Clear;

    public RushHourDoors(RushHourMusic music, RushHourArrival station)
    {
        this.music = music;
        overlay = new GameObject("Subway doors", typeof(RectTransform), typeof(Canvas));
        var canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var panel = new GameObject("Sliding leaves", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        panel.rectTransform.SetParent(overlay.transform, false);
        panel.rectTransform.anchorMin = Vector2.zero;
        panel.rectTransform.anchorMax = Vector2.one;
        panel.rectTransform.offsetMin = panel.rectTransform.offsetMax = Vector2.zero;
        panel.raycastTarget = false;
        leaves = new RushHourDoorStage(panel, station?.DoorNotice, station?.CabinReflections);
        Draw();
    }

    public void Close()
    {
        phase = Phase.Closing;
        time = 0f;
        music.DoorClose();
        Draw();
    }

    // Report contact once. Give the latch its own frame even after a long frame
    // so the outgoing and incoming views can never show through the same gap.
    public bool Advance(float dt)
    {
        time += dt;
        bool contact = false;
        if (phase == Phase.Closing && time >= CloseSeconds)
        {
            phase = Phase.Latched;
            time = 0f;
            music.DoorSlam();
            contact = true;
        }
        else if (phase == Phase.Latched && time >= LatchSeconds)
        {
            phase = Phase.Opening;
            time = 0f;
            firstReveal = false;
            music.DoorOpen();
        }
        else if (phase == Phase.Opening && time >= OpenSeconds)
        {
            phase = Phase.Clear;
            Hide();
            return false;
        }
        Draw();
        return contact;
    }

    void Draw()
    {
        if (!overlay.activeSelf) overlay.SetActive(true);
        float gap = 0f, compression = 0f, kick = 0f;
        if (phase == Phase.Closing)
        {
            float t = time / CloseSeconds;
            gap = 1f - t * (.28f + .72f * t);
        }
        else if (phase == Phase.Latched)
        {
            // Compress the rubber against the centreline. Only the metal
            // rebounds, so even at maximum recoil the seal stays opaque.
            if (!firstReveal)
            {
                float decay = Mathf.Exp(-16f * time);
                compression = 12f * decay * Mathf.Cos(72f * time);
                kick = 11f * decay * Mathf.Sin(94f * time + .7f);
            }
        }
        else
        {
            gap = Mathf.SmoothStep(0f, 1f, time / OpenSeconds);
        }
        leaves.Pose(gap, compression, kick);
    }

    public void Hide()
    {
        // Unity may have unloaded this separate canvas before the game object.
        if (overlay) overlay.SetActive(false);
        leaves.Hide();
    }

    public void Dispose()
    {
        Object.Destroy(overlay);
        leaves.Dispose();
    }
}
