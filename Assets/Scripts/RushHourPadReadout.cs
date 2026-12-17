#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Diagnostics;
using System.Globalization;
using UnityEngine;

// In both Windows targets the T stream retains both walls, even when the
// firmware's shared cooldown reports only one winner for the in-game elbow.
internal sealed class RushHourPadReadout
{
    const int TogetherMs = 160;

    struct Pad
    {
        public string State;
        public int Threshold, Low, High, Baseline, Peak;
        public bool HasBaseline;
        public bool Ready => HasBaseline && State == "READY" && Threshold > 0;
        public long PressStamp;
        public uint PressMs;
        int quietWindows;
        bool armed;
        long peakTime;

        public void ResetPress()
        {
            PressStamp = 0;
            quietWindows = 0;
            armed = false;
        }

        public void SetBaseline(int value)
        {
            if (!HasBaseline || value != Baseline) peakTime = 0;
            Baseline = value;
            HasBaseline = true;
        }

        public bool Sample(int low, int high, long stamp, uint elapsedMs, bool listen)
        {
            Low = low;
            High = high;
            if (!HasBaseline) return false;
            int delta = Math.Max(Math.Abs(low - Baseline), Math.Abs(high - Baseline));
            if (peakTime == 0 || delta >= Peak || stamp - peakTime >= Stopwatch.Frequency)
            {
                Peak = delta;
                peakTime = stamp;
            }
            if (!listen) return false;

            // Arm on two quiet windows, then count only a new rising edge.
            if (delta <= Threshold * .8f)
            {
                if (++quietWindows >= 2) armed = true;
                return false;
            }
            quietWindows = 0;
            if (!armed || delta < Threshold) return false;
            armed = false;
            PressStamp = stamp;
            PressMs = elapsedMs;
            return true;
        }

        public bool HasPeak => peakTime != 0;
    }

    readonly object gate = new object();
    Pad left, right;
    long lastSample;
    bool listening;
    uint previousMs;
    long pairStamp;

#if UNITY_EDITOR_WIN
    struct Acceleration
    {
        public Vector3 AxesG;
        public int MotionPeakMg;
        public long Stamp;
    }

    Pad shownLeft, shownRight;
    Acceleration cake, shownCake;
    long shownSample, nextRefresh;
#endif

    void ResetPresses()
    {
        left.ResetPress();
        right.ResetPress();
        pairStamp = 0;
    }

    public void StopListening()
    {
        lock (gate)
        {
            listening = false;
            ResetPresses();
        }
    }

    public bool TakeStart(bool waiting, long now, out bool ready, out bool leftLit, out bool rightLit)
    {
        lock (gate)
        {
            long oldest = now - Stopwatch.Frequency / 4;
            ready = left.Ready && right.Ready && lastSample != 0 && lastSample >= oldest;
            if (waiting != listening || !ready) ResetPresses();
            listening = waiting;
            leftLit = left.PressStamp != 0 && left.PressStamp >= oldest;
            rightLit = right.PressStamp != 0 && right.PressStamp >= oldest;
            bool start = pairStamp != 0 && pairStamp >= oldest;
            pairStamp = 0;
            return start;
        }
    }

    public void Reset()
    {
        lock (gate)
        {
            left = right = default;
#if UNITY_EDITOR_WIN
            cake = default;
#endif
            lastSample = 0;
            pairStamp = 0;
            listening = false;
        }
    }

    static bool Adc(string field, out int value) => int.TryParse(field, out value) && value >= 0 && value <= 16383;

#if UNITY_EDITOR_WIN
    public void ClearAcceleration()
    {
        lock (gate) cake = default;
    }

    public void ReadAcceleration(string message, long stamp)
    {
        if (RushHourPiezo.TryParseAcceleration(message, out Vector3 axesG, out int peakMg))
            SetAcceleration(axesG, peakMg, stamp);
    }

    public void SetAcceleration(Vector3 axesG, int peakMg, long stamp)
    {
        lock (gate)
        {
            cake.AxesG = axesG;
            cake.MotionPeakMg = peakMg;
            cake.Stamp = stamp;
        }
    }
#endif

    public void SetStatus(bool isLeft, string state, int threshold)
    {
        lock (gate)
        {
            ref Pad pad = ref (isLeft ? ref left : ref right);
            if (pad.State != state || pad.Threshold != threshold)
            {
                pad.HasBaseline = false;
                ResetPresses();
            }
            pad.State = state;
            pad.Threshold = threshold;
        }
    }

    public void ReadBaseline(string message)
    {
        var f = message.Split(' ');
        if (f.Length != 3 || !Adc(f[1], out int a) || !Adc(f[2], out int b)) return;
        lock (gate)
        {
            if (right.Baseline != a || left.Baseline != b) ResetPresses();
            right.SetBaseline(a);
            left.SetBaseline(b);
        }
    }

    public bool ReadWindow(string message, long stamp)
    {
        var f = message.Split(' ');
        if (f.Length != 6 || !uint.TryParse(f[1], out uint elapsedMs) ||
            !Adc(f[2], out int aMin) || !Adc(f[3], out int aMax) || aMin > aMax ||
            !Adc(f[4], out int bMin) || !Adc(f[5], out int bMax) || bMin > bMax) return false;
        lock (gate)
        {
            // The trace restarts every 30 s. Never pair samples across a
            // restart or a stalled serial connection.
            if (elapsedMs < previousMs || stamp - lastSample > Stopwatch.Frequency / 4) ResetPresses();
            bool listen = listening && left.Ready && right.Ready;
            bool a = right.Sample(aMin, aMax, stamp, elapsedMs, listen);
            bool b = left.Sample(bMin, bMax, stamp, elapsedMs, listen);
            if ((a || b) && left.PressStamp != 0 && right.PressStamp != 0 &&
                Math.Abs((long)left.PressMs - right.PressMs) <= TogetherMs)
                pairStamp = stamp;
            previousMs = elapsedMs;
            lastSample = stamp;
        }
        return true;
    }

#if UNITY_EDITOR_WIN
    void RefreshView(long now)
    {
        if (now < nextRefresh) return;
        nextRefresh = now + Stopwatch.Frequency / 10;
        lock (gate)
        {
            shownLeft = left;
            shownRight = right;
            shownCake = cake;
            shownSample = lastSample;
        }
    }

    static readonly Color Ink = new Color32(238, 243, 244, 255);
    static readonly Color Muted = new Color32(182, 196, 202, 255);
    static readonly Color Ready = new Color32(146, 229, 189, 255);
    static readonly Color Warning = new Color32(255, 195, 112, 255);
    static GUIStyle label;

    public static void Draw(RushHourPadReadout data, bool connected, string port, string status, string lastAction, string cakeStatus, int triggerMg)
    {
        long now = Stopwatch.GetTimestamp();
        data?.RefreshView(now);
        bool live = connected && data != null && data.shownSample != 0 &&
                    now - data.shownSample < 2 * Stopwatch.Frequency;
        const float width = 430, height = 171;
        float scale = Mathf.Min((Screen.width - 12f) / width, Mathf.Clamp(Screen.height / 680f, .75f, 2.4f));
        if (scale <= 0) return;
        var matrix = GUI.matrix;
        var color = GUI.color;
        int depth = GUI.depth;
        GUI.depth = -100;
        GUI.matrix = matrix * Matrix4x4.TRS(new Vector3(6 * scale, Screen.height - (height + 6) * scale, 0),
            Quaternion.identity, new Vector3(scale, scale, 1));
        label ??= new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(), normal = { textColor = Color.white } };
        GUI.color = new Color32(14, 21, 25, 235);
        GUI.DrawTexture(new Rect(0, 0, width, height), Texture2D.whiteTexture);
        Text(10, 3, width - 20, "PIEZO  " + port + "   /   " + (connected && !live ? "Waiting for samples" : status), Ink);
        if (live) Text(223, 3, 204, "Last: " + lastAction, Ink);
        Text(10, 27, 65, "Input", Muted);
        Text(83, 27, 110, "Raw min–max", Muted);
        Text(208, 27, 70, "Peak Δ", Muted);
        Text(279, 27, 73, "Trigger", Muted);
        Text(355, 27, 72, "State", Muted);
        Row(49, "Left  A1", connected && data != null ? data.shownLeft : default, live);
        Row(72, "Right  A0", connected && data != null ? data.shownRight : default, live);
        Acceleration sample = connected && data != null ? data.shownCake : default;
        bool cakeLive = cakeStatus != "Disconnected" && sample.Stamp != 0 && now - sample.Stamp < Stopwatch.Frequency;
        string cakeState = connected ? cakeStatus ?? "Waiting for samples" : "Disconnected";
        if (!cakeLive && (cakeState == "Ready" || cakeState == "Cooldown")) cakeState += " / awaiting data";
        GUI.color = new Color32(99, 115, 121, 255);
        GUI.DrawTexture(new Rect(10, 98, width - 20, 1), Texture2D.whiteTexture);
        Text(10, 101, 200, "CAKE ACCELERATION (g)", Ink);
        Text(212, 101, 208, cakeState, cakeLive && cakeStatus == "Ready" ? Ready : Warning);
        AccelColumn(10, 59, "X", sample.AxesG.x, cakeLive);
        AccelColumn(70, 59, "Y", sample.AxesG.y, cakeLive);
        AccelColumn(130, 59, "Z", sample.AxesG.z, cakeLive);
        AccelColumn(190, 59, "Total", sample.AxesG.magnitude, cakeLive);
        Text(250, 125, 94, "Motion peak", Muted);
        Text(250, 146, 94, cakeLive ? $"{sample.MotionPeakMg} mg" : "—",
            cakeLive && sample.MotionPeakMg >= triggerMg ? Warning : Ink);
        Text(350, 125, 75, "Trigger", Muted);
        Text(350, 146, 75, $"{triggerMg} mg", Ink);
        GUI.matrix = matrix;
        GUI.color = color;
        GUI.depth = depth;
    }

    static void AccelColumn(float x, float width, string title, float g, bool live)
    {
        Text(x, 125, width, title, Muted);
        Text(x, 146, width, live ? g.ToString("0.000", CultureInfo.InvariantCulture) : "—", Ink);
    }

    static void Row(float y, string name, Pad pad, bool live)
    {
        Text(10, y, 72, name, Ink);
        Text(83, y, 122, live ? $"{pad.Low}–{pad.High}" : "—", Ink);
        Text(208, y, 68, live && pad.HasPeak ? pad.Peak.ToString() : "—", Ink);
        Text(279, y, 72, pad.State != null ? pad.Threshold.ToString() : "—", Ink);
        Text(355, y, 72, pad.State ?? "—", pad.State == "READY" ? Ready : Warning);
    }

    static void Text(float x, float y, float w, string value, Color color)
    {
        GUI.color = color;
        GUI.Label(new Rect(x, y, w, 21), value, label);
    }
#endif
}
#endif
