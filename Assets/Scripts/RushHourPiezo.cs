using System;
using UnityEngine;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Threading;
#endif

// Handle pad presses against the same positions the player saw on the previous frame.
[DefaultExecutionOrder(-50), DisallowMultipleComponent, RequireComponent(typeof(RushHourGame))]
public sealed class RushHourPiezo : MonoBehaviour
{
    const string PortPreference = "Subway.Piezo.Port";
    const string MatOffline = "Connect the board to test the right pad (A0).";
    [SerializeField, Tooltip("Windows serial port to use until a port is selected. Leave empty for keyboard-only play.")]
    string defaultPort = "COM4";
    const int DefaultCakeTriggerMg = 2000;
    [SerializeField, Range(500, 5000), Tooltip("Tray motion after gravity removal, in mg. Higher values require a stronger shake.")]
    int cakeTriggerMg = DefaultCakeTriggerMg;
    [SerializeField, Range(-180f, 180f), Tooltip("Rotate the tilt axes to match the sensor's mounting direction.")]
    float trayAxisRotation;
    public Quaternion TrayTilt { get; private set; } = Quaternion.identity;
    public bool TrackingTray { get; private set; }
    public float TrayWarning { get; private set; }
    Vector3 levelUp, levelRight, levelForward;

    public void ZeroTrayTilt()
    {
        levelUp = Vector3.zero;
        TrayTilt = Quaternion.identity;
        TrackingTray = false;
    }

    public string SelectedPort { get; private set; } = "";
    public int LastHitSide { get; private set; }
    public float LastHitTime { get; private set; } = float.NegativeInfinity;
    public string LastPadAction { get; private set; } = "—";
    public bool BothPadsReady => IsConnected && bothPadsReady;
    public bool LeftWallLit => BothPadsReady && leftWallLit;
    public bool RightWallLit => BothPadsReady && rightWallLit;
    bool bothPadsReady, leftWallLit, rightWallLit;
#if UNITY_EDITOR_WIN
    public bool ShowPadReadings { get; set; } = true;

    void OnGUI()
    {
        if (ShowPadReadings && game && game.IsPlaying && Event.current.type == EventType.Repaint)
            RushHourPadReadout.Draw(session?.Readout, IsConnected, SelectedPort, Status, LastPadAction, CakeSensorStatus, cakeTriggerMg);
    }
#endif
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    public bool IsConnected => session != null && session.Connected;
    public string Status => session?.Status ?? "Disconnected";
    public string MatTestStatus => IsConnected ? session.MatStatus : MatOffline;
    public void RequestMatTest() => session?.RequestMatTest();
    public string LeftPadStatus => IsConnected ? session.LeftPadStatus : null;
    public string RightPadStatus => IsConnected ? session.RightPadStatus : null;
    public string CakeSensorStatus => IsConnected ? session.CakeSensorStatus : null;
    public float LastCakeHitTime => session?.LastCakeHitTime ?? float.NegativeInfinity;
    public bool CanRecalibrate => session != null && session.CanRecalibrate;
    public void RequestCalibration() => session?.RequestCalibration();
    PortSession session;
    long warningHoldUntil, ignoreThrough;
    RushHourGame game;
    const int MaxPendingHits = 32;
    readonly SensorHit[] frameHits = new SensorHit[MaxPendingHits];

    enum Sensor { A0, A1, Cake }

    readonly struct SensorHit
    {
        public readonly Sensor Source;
        public readonly long Stamp;
        public SensorHit(Sensor source, long stamp) { Source = source; Stamp = stamp; }
    }

    void Awake() => game = GetComponent<RushHourGame>();

    void OnEnable()
    {
#if UNITY_EDITOR_WIN
        UnityEditor.EditorApplication.pauseStateChanged += OnEditorPause;
#endif
        SelectedPort = PlayerPrefs.GetString(PortPreference, defaultPort ?? "").Trim().ToUpperInvariant();
#if !UNITY_EDITOR
        var args = Environment.GetCommandLineArgs();
        int portFlag = Array.IndexOf(args, "-piezoPort");
        if (portFlag >= 0 && portFlag + 1 < args.Length)
        {
            string port = args[portFlag + 1].Trim().ToUpperInvariant();
            if (ValidPort(port)) SelectedPort = port;
        }
#endif
        if (ValidPort(SelectedPort)) StartSession();
    }

    void OnDisable()
    {
        ZeroTrayTilt();
        TrayWarning = 0f;
#if UNITY_EDITOR_WIN
        UnityEditor.EditorApplication.pauseStateChanged -= OnEditorPause;
#endif
        session?.Stop();
        session = null;
        DiscardPendingInput();
    }

    void OnApplicationPause(bool paused)
    {
        session?.ClearHits();
        leftWallLit = rightWallLit = false;
    }
#if UNITY_EDITOR_WIN
    void OnEditorPause(UnityEditor.PauseState state) => OnApplicationPause(state == UnityEditor.PauseState.Paused);
#endif

    public static string[] GetPortNames()
    {
        try
        {
            var names = SerialPort.GetPortNames();
            for (int i = 0; i < names.Length; i++)
                names[i] = names[i].TrimEnd('\0').Trim().ToUpperInvariant();
            names = Array.FindAll(names, ValidPort);
            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return names;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException)
        {
            return Array.Empty<string>();
        }
    }

    static bool ValidPort(string name) =>
        name != null && name.StartsWith("COM", StringComparison.Ordinal) &&
        int.TryParse(name.Substring(3), System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out int number) && number > 0;

    public void SelectPort(string name)
    {
        name = (name ?? "").Trim().ToUpperInvariant();
        if (name.Length != 0 && !ValidPort(name)) return;
        if (SelectedPort == name) return;
        session?.Stop();
        session = null;
        DiscardPendingInput();
        SelectedPort = name;
        PlayerPrefs.SetString(PortPreference, name);
        PlayerPrefs.Save();
        if (isActiveAndEnabled && name.Length > 0) StartSession();
    }

    void StartSession()
    {
        ZeroTrayTilt();
        session = new PortSession(SelectedPort) { TriggerMg = cakeTriggerMg };
        session.Start();
    }

    struct TraySample
    {
        public Vector3 axes;
        public int peak;
        public long stamp;
    }

    void UpdateTray(TraySample sample, long now)
    {
        float dt = Time.unscaledDeltaTime;
        bool live = sample.stamp != 0 && now - sample.stamp < Stopwatch.Frequency / 2;
        float ratio = live && now - sample.stamp < Stopwatch.Frequency / 5
            ? sample.peak / (float)cakeTriggerMg : 0f;
        // A single 100 ms report can be the only warning before the next jolt.
        float warning = Mathf.InverseLerp(.2f, 1f, ratio);
        if (warning > 0f && warning >= TrayWarning)
        {
            TrayWarning = warning;
            warningHoldUntil = sample.stamp + (long)(Stopwatch.Frequency * Mathf.Lerp(.12f, .42f, warning));
        }
        else if (!live || now >= warningHoldUntil)
            TrayWarning = Mathf.Max(warning, TrayWarning - dt * 2.25f);
        if (!live)
        {
            TrackingTray = false;
            TrayTilt = Quaternion.identity;
            return;
        }

        // A hard shove adds linear acceleration. Keep the last tilt until gravity is reliable again.
        float magnitude = sample.axes.magnitude;
        if (magnitude < .78f || magnitude > 1.22f) return;
        Vector3 up = sample.axes / magnitude;
        if (levelUp == Vector3.zero)
        {
            levelUp = up;
            Vector3 lateral = Mathf.Abs(up.x) < .95f ? Vector3.right : Vector3.forward;
            levelRight = Vector3.ProjectOnPlane(lateral, up).normalized;
            levelForward = Vector3.Cross(up, levelRight);
        }
        Vector3 localUp = new Vector3(Vector3.Dot(up, levelRight), Vector3.Dot(up, levelUp), Vector3.Dot(up, levelForward));
        localUp = Quaternion.AngleAxis(trayAxisRotation, Vector3.up) * localUp;
        Quaternion target = Quaternion.FromToRotation(localUp, Vector3.up);
        TrayTilt = Quaternion.Slerp(TrayTilt, target, 1f - Mathf.Exp(-18f * dt));
        TrackingTray = true;
    }

    void Update()
    {
        if (!IsConnected)
        {
            UpdateTray(default, 0);
            LastPadAction = "—";
            return;
        }
        session.TriggerMg = cakeTriggerMg;
        int count = session.TakeHits(frameHits, out TraySample tray);
        long now = Stopwatch.GetTimestamp();
        UpdateTray(tray.stamp > ignoreThrough ? tray : default, now);
        bool waiting = game.AwaitingStart && Time.timeScale > 0f;
        if (session.Readout.TakeStart(waiting, now, out bothPadsReady, out leftWallLit, out rightWallLit))
        {
            // A single W/D packet can follow the dual-wall trace by up to
            // 220 ms. Keep that winning elbow and any tray rattle out of play.
            if (game.TryStartRide()) ignoreThrough = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 4;
            return;
        }
        long oldest = Math.Max(ignoreThrough, now - Stopwatch.Frequency / 4);
        for (int i = 0; i < count && game.IsPlaying; i++)
        {
            SensorHit hit = frameHits[i];
            if (hit.Stamp < oldest) continue;
            if (hit.Source == Sensor.Cake)
            {
                // Use the sample's arrival time so ignored peaks never extend the cooldown.
                if (hit.Stamp >= session.NextCakeHit && game.DamageCake())
                {
                    session.NextCakeHit = hit.Stamp + Stopwatch.Frequency;
                    session.LastCakeHitTime = Time.unscaledTime;
                }
                continue;
            }
            // The installed left pad is wired to A1 and the right pad to A0.
            LastHitSide = hit.Source == Sensor.A1 ? -1 : 1;
            LastHitTime = Time.unscaledTime;
            string side = LastHitSide < 0 ? "Left" : "Right";
            if (!game.TryShove(LastHitSide, out bool scored)) LastPadAction = side + " / recovering";
            else LastPadAction = side + (scored ? " / hit" : " / swung");
        }
    }

    internal static bool TryParseAcceleration(string message, out Vector3 axesG, out int peakMg)
    {
        axesG = default;
        peakMg = 0;
        string[] fields = message.Split(' ');
        if (fields.Length != 5 || fields[0] != "ACC" ||
            !short.TryParse(fields[1], out short x) || !short.TryParse(fields[2], out short y) ||
            !short.TryParse(fields[3], out short z) || !ushort.TryParse(fields[4], out ushort peak) ||
            peak > 27713) return false;
        axesG = new Vector3(x, y, z) / 4096f;
        peakMg = peak;
        return true;
    }

    // One session owns one port and only its own mailbox; late reads after switching cannot reach the game.
    sealed class PortSession
    {
        enum MatPhase { Idle, Queued, AwaitStart, Sampling }
        const string MatReady = "Ready to test the right pad (A0).";
        public volatile bool Connected;
        public volatile string Status = "Connecting…";
        public volatile string MatStatus = MatReady;
        public volatile string LeftPadStatus, RightPadStatus;
        public volatile int TriggerMg = DefaultCakeTriggerMg;
        enum CakeState { Unknown, Absent, Ready }
        volatile CakeState cakeState;
        public long NextCakeHit;
        public string CakeSensorStatus => cakeState switch
        {
            CakeState.Absent => "Disconnected",
            CakeState.Ready => Stopwatch.GetTimestamp() < NextCakeHit ? "Cooldown" : "Ready",
            _ => null
        };
        public volatile float LastCakeHitTime = float.NegativeInfinity;
        long a0Hit, a1Hit;
        readonly Queue<SensorHit> hits = new Queue<SensorHit>(MaxPendingHits);
        TraySample tray;
        long discardThrough;
        readonly string name;
        readonly char[] line = new char[40];
        readonly byte[] buffer = new byte[128];
        readonly object matGate = new object();
        MatPhase matPhase;
        bool calibrationQueued;
        long matDeadline;
        volatile bool stopping;
        Thread worker;
        int lineLength;
        long lastReply, nextTraceRequest;
        public readonly RushHourPadReadout Readout = new RushHourPadReadout();

        public PortSession(string name) => this.name = name;

        public void Start()
        {
            worker = new Thread(Run) { IsBackground = true, Name = "Subway piezo serial" };
            worker.Start();
        }

        public void Stop()
        {
            stopping = true;
            // Normal reads finish within 80 ms. A stalled driver must not hold up the game.
            worker?.Join(120);
        }

        public void ClearHits()
        {
            Readout.StopListening();
            lock (hits)
            {
                hits.Clear();
                tray = default;
                a0Hit = a1Hit = 0;
                discardThrough = Stopwatch.GetTimestamp();
            }
        }

        void RecordHit(Sensor source, long stamp)
        {
            lock (hits)
            {
                if (stamp <= discardThrough) return;
                if (source == Sensor.A0) a0Hit = stamp;
                if (source == Sensor.A1) a1Hit = stamp;
                if (hits.Count == MaxPendingHits) hits.Dequeue();
                hits.Enqueue(new SensorHit(source, stamp));
            }
        }

        public int TakeHits(SensorHit[] output, out TraySample sample)
        {
            lock (hits)
            {
                sample = tray;
                int count = 0;
                while (hits.Count > 0)
                {
                    SensorHit hit = hits.Dequeue();
                    // Keep the latest shove per wall and every distinct cake pulse in wire order.
                    if (hit.Source == Sensor.A0 && hit.Stamp != a0Hit) continue;
                    if (hit.Source == Sensor.A1 && hit.Stamp != a1Hit) continue;
                    output[count++] = hit;
                }
                a0Hit = a1Hit = 0;
                return count;
            }
        }

        public void RequestMatTest()
        {
            lock (matGate)
            {
                if (!Connected || matPhase != MatPhase.Idle || calibrationQueued) return;
                matPhase = MatPhase.Queued;
                MatStatus = "Waiting for the board to start sampling…";
            }
        }

        public bool CanRecalibrate
        {
            get
            {
                lock (matGate) return Connected && (LeftPadStatus != null || RightPadStatus != null)
                    && matPhase == MatPhase.Idle && !calibrationQueued;
            }
        }

        public void RequestCalibration()
        {
            lock (matGate)
                if (CanRecalibrate) calibrationQueued = true;
        }

        bool TakeCalibrationCommand()
        {
            lock (matGate)
            {
                if (!calibrationQueued) return false;
                calibrationQueued = false;
                return true;
            }
        }

        // Only the serial worker writes to the port, including test requests from the Inspector.
        public bool TakeMatCommand(long now)
        {
            lock (matGate)
            {
                if (matPhase == MatPhase.Queued)
                {
                    matPhase = MatPhase.AwaitStart;
                    matDeadline = now + 2 * Stopwatch.Frequency;
                    return true;
                }
                if (matPhase != MatPhase.Idle && now >= matDeadline)
                {
                    MatStatus = matPhase == MatPhase.AwaitStart
                        ? "No response. Upload firmware with mat test support."
                        : "Test timed out. Start a new test to retry.";
                    matPhase = MatPhase.Idle;
                }
                return false;
            }
        }

        void Run()
        {
            while (!stopping)
            {
                try
                {
                    using (var port = new SerialPort(name, 115200, Parity.None, 8, StopBits.One))
                    {
                        port.ReadTimeout = 80;
                        port.WriteTimeout = 120;
                        port.DtrEnable = true;
                        port.Open();
                        ReadPort(port);
                    }
                }
                catch (UnauthorizedAccessException) { Status = "Port in use. Retrying…"; }
                catch (TimeoutException) { Status = "Board not responding. Retrying…"; }
                catch (Exception e) when (e is IOException || e is InvalidOperationException || e is ArgumentException ||
                    e is NotSupportedException || e is System.ComponentModel.Win32Exception || e is System.Security.SecurityException)
                { Status = "Port unavailable. Retrying…"; }
                finally
                {
                    lock (matGate)
                    {
                        Connected = false;
                        matPhase = MatPhase.Idle;
                        MatStatus = MatReady;
                        calibrationQueued = false;
                        LeftPadStatus = RightPadStatus = null;
                        cakeState = CakeState.Unknown;
                        LastCakeHitTime = float.NegativeInfinity;
                    }
                    ClearHits();
                }

                for (int i = 0; i < 25 && !stopping; i++) Thread.Sleep(80);
            }
        }

        void ReadPort(SerialPort port)
        {
            Status = "Waiting for the sensor firmware…";
            Readout.Reset();
            nextTraceRequest = 0;
            cakeState = CakeState.Unknown;
            lineLength = 0;
            lastReply = Stopwatch.GetTimestamp();
            long nextQuery = lastReply;
            while (!stopping)
            {
                long now = Stopwatch.GetTimestamp();
                if (now - lastReply > 5 * Stopwatch.Frequency) throw new TimeoutException();
                if (now >= nextQuery)
                {
                    port.Write(Connected ? "?I" : "?");
                    nextQuery = now + Stopwatch.Frequency;
                }
                // Existing boards only send motion peaks while tracing is enabled.
                if (Connected && now >= nextTraceRequest)
                {
                    port.Write("T");
                    nextTraceRequest = now + Stopwatch.Frequency;
                }
                if (TakeCalibrationCommand())
                {
                    Readout.Reset();
                    port.Write("CI");
                }
                if (TakeMatCommand(now)) port.Write("P");
                int count = Math.Min(buffer.Length, port.BytesToRead);
                if (count == 0) Thread.Sleep(8);
                else Feed(buffer, port.Read(buffer, 0, count));
            }
        }

        public void Feed(byte[] bytes, int count)
        {
            for (int i = 0; i < count; i++)
            {
                char c = (char)bytes[i];
                if (c != '\n')
                {
                    if (lineLength < line.Length) line[lineLength++] = c;
                    continue;
                }
                if (lineLength < line.Length)
                {
                    int length = lineLength;
                    if (length > 0 && line[length - 1] == '\r') length--;
                    HandleLine(new string(line, 0, length));
                }
                lineLength = 0;
            }
        }

        void HandleLine(string message)
        {
            long stamp = Stopwatch.GetTimestamp();
            if (message == "SUBWAY:READY")
            {
                lastReply = stamp;
                Connected = true;
                Status = "Connected";
            }
            else if (Connected && message == "SUBWAY:W") RecordHit(Sensor.A0, stamp);
            else if (Connected && message == "SUBWAY:D") RecordHit(Sensor.A1, stamp);
            // SUBWAY:CAKE has no amplitude and may use a different firmware threshold.
            // Only the measured peak in ACC can damage the cake.
            else if (Connected && message == "CAKE ABSENT")
            {
                cakeState = CakeState.Absent;
                lock (hits) tray = default;
#if UNITY_EDITOR_WIN
                Readout.ClearAcceleration();
#endif
            }
            // Older boards still stream valid ACC peaks while reporting SETTLING.
            else if (Connected && (message == "CAKE READY" || message == "CAKE SETTLING"))
                cakeState = CakeState.Ready;
            else if (Connected && message.StartsWith("ACC ", StringComparison.Ordinal)) HandleAcceleration(message, stamp);
            else if (Connected && message == "T END") nextTraceRequest = 0;
            else if (Connected && message.StartsWith("T ", StringComparison.Ordinal))
            {
                if (Readout.ReadWindow(message, stamp)) nextTraceRequest = stamp + Stopwatch.Frequency;
            }
            else if (Connected && message.StartsWith("BASE ", StringComparison.Ordinal)) Readout.ReadBaseline(message);
            else if (Connected && (message.StartsWith("A0 ", StringComparison.Ordinal) || message.StartsWith("A1 ", StringComparison.Ordinal)))
            {
                if (!HandlePadStatus(message) && message[1] == '0') HandleMatLine(message, stamp);
            }
        }

        void HandleAcceleration(string message, long stamp)
        {
            if (cakeState == CakeState.Absent || !TryParseAcceleration(message, out Vector3 axesG, out int peakMg)) return;
            cakeState = CakeState.Ready;
            lock (hits) tray = new TraySample { axes = axesG, peak = peakMg, stamp = stamp };
#if UNITY_EDITOR_WIN
            Readout.SetAcceleration(axesG, peakMg, stamp);
#endif
            if (peakMg >= TriggerMg) RecordHit(Sensor.Cake, stamp);
        }

        bool HandlePadStatus(string message)
        {
            string[] fields = message.Split(' ');
            if (fields.Length != 4) return false;
            var style = System.Globalization.NumberStyles.None;
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            const int maxAmplitude = 16383;
            if (!int.TryParse(fields[2], style, culture, out int idleAmplitude) || idleAmplitude > maxAmplitude ||
                !int.TryParse(fields[3], style, culture, out int threshold) || threshold > maxAmplitude) return false;
            string state;
            switch (fields[1])
            {
                case "CAL": state = "Calibrating"; break;
                case "READY": state = "Ready"; break;
                case "NOISY": state = "Muted (high noise)"; break;
                default: return false;
            }
            string status = $"{state}   ·   Idle noise {idleAmplitude}   ·   Trigger {threshold}";
            Readout.SetStatus(message[1] == '1', fields[1], threshold);
            if (message[1] == '1') LeftPadStatus = status;
            else RightPadStatus = status;
            return true;
        }

        void HandleMatLine(string message, long now)
        {
            lock (matGate)
            {
                if (matPhase == MatPhase.AwaitStart && message == "A0 START (3s)")
                {
                    matPhase = MatPhase.Sampling;
                    matDeadline = now + 5 * Stopwatch.Frequency;
                    MatStatus = "Sampling. Press and hold until the test ends.";
                    return;
                }
                const string prefix = "A0 peak=";
                if (matPhase != MatPhase.Sampling || !message.StartsWith(prefix, StringComparison.Ordinal)) return;
                int split = message.IndexOf(" W=", prefix.Length, StringComparison.Ordinal);
                if (split < 0) return;
                var style = System.Globalization.NumberStyles.None;
                var culture = System.Globalization.CultureInfo.InvariantCulture;
                if (!int.TryParse(message.Substring(prefix.Length, split - prefix.Length), style, culture, out int peak) ||
                    peak > 1023 || !int.TryParse(message.Substring(split + 3), style, culture, out int taps)) return;
                MatStatus = $"A0 peak {peak} / 1023    Right hits: {taps}";
                matPhase = MatPhase.Idle;
            }
        }
    }
#else
    public bool IsConnected => false;
    public string Status => "Keyboard only on this platform";
    public string MatTestStatus => MatOffline;
    public void RequestMatTest() { }
    public string LeftPadStatus => null;
    public string RightPadStatus => null;
    public string CakeSensorStatus => null;
    public float LastCakeHitTime => float.NegativeInfinity;
    public bool CanRecalibrate => false;
    public void RequestCalibration() { }
    public static string[] GetPortNames() => Array.Empty<string>();
    public void SelectPort(string name) { }
#endif

    public void DiscardPendingInput()
    {
        TrayWarning = 0f;
        bothPadsReady = leftWallLit = rightWallLit = false;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        if (session != null)
        {
            session.ClearHits();
            session.NextCakeHit = 0;
            session.LastCakeHitTime = float.NegativeInfinity;
        }
#endif
        LastHitSide = 0;
        LastHitTime = float.NegativeInfinity;
        LastPadAction = "—";
    }
}
