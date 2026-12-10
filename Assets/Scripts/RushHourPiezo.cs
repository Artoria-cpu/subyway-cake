using System;
using UnityEngine;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Diagnostics;
using System.IO;
using System.IO.Ports;
using System.Threading;
#endif

[DisallowMultipleComponent, RequireComponent(typeof(RushHourGame))]
public sealed class RushHourPiezo : MonoBehaviour
{
    const string PortPreference = "Subway.Piezo.Port";
    const string MatOffline = "Connect the board to test the left pad (A0).";
    [SerializeField, Tooltip("Windows serial port to use until a port is selected. Leave empty for keyboard-only play.")]
    string defaultPort = "COM4";
    public string SelectedPort { get; private set; } = "";
    public int LastHitSide { get; private set; }
    public float LastHitTime { get; private set; } = float.NegativeInfinity;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    public bool IsConnected => session != null && session.Connected;
    public string Status => session?.Status ?? "Disconnected";
    public string MatTestStatus => IsConnected ? session.MatStatus : MatOffline;
    public void RequestMatTest() => session?.RequestMatTest();
    PortSession session;
    RushHourGame game;

    void Awake() => game = GetComponent<RushHourGame>();

    void OnEnable()
    {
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
        session?.Stop();
        session = null;
        DiscardPendingInput();
    }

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
        session = new PortSession(SelectedPort);
        session.Start();
    }

    void Update()
    {
        if (!IsConnected) return;
        long left = Interlocked.Exchange(ref session.LeftHit, 0);
        long right = Interlocked.Exchange(ref session.RightHit, 0);
        // Preserve the order of opposing hits under the game's shared shove cooldown.
        if (right != 0 && right < left) ApplyHit(1, right);
        ApplyHit(-1, left);
        if (right >= left) ApplyHit(1, right);
    }

    void ApplyHit(int side, long stamp)
    {
        if (stamp == 0 || Stopwatch.GetTimestamp() - stamp > Stopwatch.Frequency / 4) return;
        LastHitSide = side;
        LastHitTime = Time.unscaledTime;
        game.TryShove(side);
    }

    // One session owns one port and only its own mailbox; late reads after switching cannot reach the game.
    sealed class PortSession
    {
        enum MatPhase { Idle, Queued, AwaitStart, Sampling }
        const string MatReady = "Ready to test the left pad.";
        public volatile bool Connected;
        public volatile string Status = "Connecting…";
        public volatile string MatStatus = MatReady;
        public long LeftHit, RightHit;
        readonly string name;
        readonly char[] line = new char[40];
        readonly byte[] buffer = new byte[128];
        readonly object matGate = new object();
        MatPhase matPhase;
        long matDeadline;
        volatile bool stopping;
        Thread worker;
        int lineLength;
        long lastReply;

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
            Interlocked.Exchange(ref LeftHit, 0);
            Interlocked.Exchange(ref RightHit, 0);
        }

        public void RequestMatTest()
        {
            lock (matGate)
            {
                if (!Connected || matPhase != MatPhase.Idle) return;
                matPhase = MatPhase.Queued;
                MatStatus = "Waiting for the board to start sampling…";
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
                    }
                    ClearHits();
                }

                for (int i = 0; i < 25 && !stopping; i++) Thread.Sleep(80);
            }
        }

        void ReadPort(SerialPort port)
        {
            Status = "Waiting for the sensor firmware…";
            lineLength = 0;
            lastReply = Stopwatch.GetTimestamp();
            long nextQuery = lastReply;
            while (!stopping)
            {
                long now = Stopwatch.GetTimestamp();
                if (now - lastReply > 5 * Stopwatch.Frequency) throw new TimeoutException();
                if (now >= nextQuery)
                {
                    port.Write("?");
                    nextQuery = now + Stopwatch.Frequency;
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
            else if (Connected && message == "SUBWAY:W") Interlocked.Exchange(ref LeftHit, stamp);
            else if (Connected && message == "SUBWAY:D") Interlocked.Exchange(ref RightHit, stamp);
            else if (Connected && message.StartsWith("A0 ", StringComparison.Ordinal))
                HandleMatLine(message, stamp);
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
                MatStatus = $"A0 peak {peak} / 1023    Left hits: {taps}";
                matPhase = MatPhase.Idle;
            }
        }
    }
#else
    public bool IsConnected => false;
    public string Status => "Keyboard only on this platform";
    public string MatTestStatus => MatOffline;
    public void RequestMatTest() { }
    public static string[] GetPortNames() => Array.Empty<string>();
    public void SelectPort(string name) { }
#endif

    public void DiscardPendingInput()
    {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        session?.ClearHits();
#endif
        LastHitSide = 0;
        LastHitTime = float.NegativeInfinity;
    }
}
