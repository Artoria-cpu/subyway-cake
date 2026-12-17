using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public sealed class RushHourGame : MonoBehaviour
{
    public enum ScreenMode { Title, Ride, Win, Loss }
    public ScreenMode Mode { get; private set; } = ScreenMode.Title;
    bool Active => isActiveAndEnabled && !suspended && Time.timeScale > 0f;
    public bool AwaitingStart => Active && Mode != ScreenMode.Ride && doors != null && !doors.Moving
        && (prologue == null || prologue.CanSkip);
    public bool IsPlaying => Active && Mode == ScreenMode.Ride && !IsOver && !doors.Moving;
    public bool InTutorial => tutorial.Active;
    public float Duration => (float)ride.Duration;
    public long Score => ride.Score;
    public float LeftGap => tutorial.Active ? tutorial.LeftGap : ride.LeftGap;
    public float RightGap => tutorial.Active ? tutorial.RightGap : ride.RightGap;
    public int Combo => ride.Combo;
    public int BestCombo => ride.BestCombo;
    public int CakeDurability => ride.CakeDurability;
    public bool IsFailed => ride.IsFailed;
    public bool IsCompleted => ride.IsCompleted;
    public float ArrivalTime { get; private set; }
    public bool IsOver => ride.IsOver;
    public float SecondsRemaining => (float)ride.SecondsRemaining;
    public float LevelProgress => ride.LevelProgress;
    public float RushIntensity => tutorial.Active ? 0f : ride.RushIntensity;
    public bool RushStarting => !tutorial.Active && !ride.IsOver && ride.RushStarting;

    const int PassengersPerRow = 4;
    // Leave a break between pairs so the bench shows through all three rows.
    static readonly float[] ColumnOffsets = { 0f, 0.58f, 1.60f, 2.18f };
    static readonly Vector2[] RowOffsets = {
        new Vector2(0f, 0.12f), new Vector2(0.64f, -0.42f), new Vector2(0.70f, -0.89f)
    };
    static readonly int PassengersPerSide = PassengersPerRow * RowOffsets.Length;
    const float ContactSpacing = 0.51f;
    const double HitStopSeconds = 0.055;
    const float ArrivalSeconds = 2.6f;
    const float DefeatSeconds = .85f;
    const float CameraShakeSeconds = 0.2f;
    const float CameraShakeDistance = 0.055f;
    const float CarriageKickSeconds = 0.42f;
    const float ShoveReturnSeconds = 0.24f;
    const float FallContactSeconds = 0.23f;
    const float FallSeconds = 0.69f;
    [SerializeField] Transform carriageSuspension;
    [SerializeField, Min(1f), Tooltip("Seconds to keep the cake intact before arriving at the station.")]
    float levelDuration = (float)RushHourRide.DefaultDuration;
    [SerializeField, Range(0f, 1f)] float musicVolume = .42f;
    [SerializeField, Range(0f, 1f), Tooltip("Volume of elbow impacts.")]
    float counterVolume = .78f;
    [SerializeField, Range(0f, 1f), Tooltip("Volume of the crowd landing on the carriage floor.")]
    float fallVolume = .42f;
    [SerializeField, Range(0f, 1f), Tooltip("Warning tone above 75% of the tray trigger level.")]
    float trayWarningVolume = .5f;
    [SerializeField, Tooltip("Show brief live side panels for commuter reactions, streaks and cake slips.")]
    bool comicCloseUps = true;
    [SerializeField, Range(.65f, 1.4f), Tooltip("Scale of the comic burst on a successful elbow.")]
    float comicImpactSize = 1f;
    [SerializeField, Range(0, 1), Tooltip("Steady ink coverage during play, independent of hits. At 1 the entire ride stays black and white.")]
    float comicInk = .16f;
    [SerializeField, Range(0f, 1f)] float arrivalVolume = .85f;
    [SerializeField, Range(1, 100), Tooltip("Percentage points lost per tray shake or Space press. Each crowd contact costs one additional point.")]
    int cakeDamagePerHit = RushHourRide.DefaultCakeDamage;
    Vector3 suspensionRestPosition;
    Quaternion suspensionRestRotation;
    double suspensionTime;
    double lastElbowTime = double.NegativeInfinity;
    int carriageKickSide;
    readonly RushHourRide ride = new RushHourRide();
    readonly RushHourTutorial tutorial = new RushHourTutorial();
    RushHourMusic music;
    RushHourArrival station;
    RushHourScreens screens;
    RushHourDoors doors;
    RushHourPrologue prologue;
    float defeatTime;
    double leftKeyTime = double.NegativeInfinity, rightKeyTime = double.NegativeInfinity;
    Quaternion arrivalTray;
    InputAction counters;
    bool suspended;
    RushHourFloorGuides guides;
    readonly Transform[,] passengers = new Transform[2, PassengersPerSide];
    readonly float[,] passengerGap = new float[2, PassengersPerSide];
    readonly float[] crowdPushAge = new float[2];
    readonly float[] fallAge = new float[2];
    readonly float[] lastFallInterval = new float[2];
    readonly CommuterFallRig[,] fallRigs = new CommuterFallRig[2, PassengersPerSide];
    readonly (MeshRenderer head, Color skin)[] passengerSkins = new (MeshRenderer, Color)[2 * PassengersPerSide];
    int lastFlush = -1;
    CarrierBody playerBody;
    readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
    Transform player, cake, headPivot;
    RushHourPiezo controller;
    LineRenderer trayRim;
    Material trayWarningLight, trayGaugeMaterial;
    MeshRenderer trayGauge;
    float warningPhase;
    Transform[] cakeStages;
    Bounds[] cakeBounds;
    RushHourImpactEffects impactEffects;
    RushHourComicMarks comicMarks;
    RushHourComicPanels comicPanels;
    Vector3 strikingElbow;
    int cakeStage;
    Shader lit;
    Material faceInk;
    MaterialPropertyBlock stare, calm, smile, pinch, scowl, wince, tears;
    MeshRenderer playerHead;
    MaterialPropertyBlock flushedSkin;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    float shoveTime, shoveDistance, shakeTime;
    int shoveSide, impactSide;
    double lastImpactTime = double.NegativeInfinity;
    double lastBumpTime = double.NegativeInfinity;
    int bumpSide;
    float BumpAge => (float)(Time.unscaledTimeAsDouble - lastBumpTime);
    Transform rideCamera;
    Vector3 cameraRestPosition;
    bool shakingCamera;

    public bool InHitStop => Time.unscaledTimeAsDouble - lastImpactTime < HitStopSeconds;

    void Awake()
    {
        music = new RushHourMusic(gameObject);
        counters = new InputAction("Counter", InputActionType.PassThrough);
        counters.AddBinding("<Keyboard>/a");
        counters.AddBinding("<Keyboard>/d");
        counters.AddBinding("<Keyboard>/space");
        counters.performed += OnCounter;
        if (carriageSuspension)
        {
            suspensionRestPosition = carriageSuspension.localPosition;
            suspensionRestRotation = carriageSuspension.localRotation;
        }
        lit = Shader.Find("Universal Render Pipeline/Lit");
        faceInk = new Material(Resources.Load<Shader>("CommuterFace"));
        // Match eye lines across the different margins of the original pictures.
        stare = Expression("Stare", 1.07f, 1.09f, .514f, .546f);
        calm = Expression("Calm", .935f, 1.04f, .50f, .565f);
        smile = Expression("Smile", .90f, 1.02f, .50f, .566f);
        pinch = Expression("Pinch", .88f, 1.17f, .49f, .57f);
        scowl = Expression("Scowl", .95f, 1.09f, .51f, .54f);
        wince = Expression("Wince", .93f, 1.18f, .50f, .58f);
        tears = Expression("Tears", .94f, 1.14f, .52f, .58f);
        flushedSkin = new MaterialPropertyBlock();
        if (carriageSuspension) station = new RushHourArrival(carriageSuspension, lit);
        guides = new RushHourFloorGuides(transform, lit, ContactSpacing, RushHourRide.ReachGap);
        MakePlayer();
        controller = GetComponent<RushHourPiezo>();
        MakeCake();
        impactEffects = player.gameObject.AddComponent<RushHourImpactEffects>();
        impactEffects.Initialize();
        // Keep the warning out of the character's afterimage mask.
        trayGaugeMaterial = new Material(Resources.Load<Shader>("TrayWarning"));
        trayGauge = Part(cake, "Tray warning gauge", PrimitiveType.Quad, Vector3.up * .15f,
            Vector3.one * 1.2f, trayGaugeMaterial).GetComponent<MeshRenderer>();
        trayGauge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trayGauge.receiveShadows = false;
        trayGauge.enabled = false;
        for (int side = 0; side < 2; side++)
        for (int rank = 0; rank < PassengersPerSide; rank++)
        {
            int row = rank / PassengersPerRow;
            int column = rank % PassengersPerRow;
            int outfit = (column * RowOffsets.Length + row + side * 5) % PassengersPerSide;
            int variant = 1 + side * PassengersPerSide + outfit;
            fallRigs[side, rank] = rank switch
            {
                // Fan out across the three visible rows instead of falling
                // directly behind a standing passenger in the foreground.
                0 => new CommuterFallRig(0f, 13f),
                PassengersPerRow => new CommuterFallRig(.065f, 18f),
                2 * PassengersPerRow => new CommuterFallRig(.125f, 44f),
                _ => null
            };
            passengers[side, rank] = MakePerson((side == 0 ? "Left" : "Right") + " commuter " + (rank + 1), variant, fallRigs[side, rank]);
        }
        comicMarks = new RushHourComicMarks(transform, Camera.main);
        comicPanels = new RushHourComicPanels(playerHead, cakeStages[0].parent,
            fallRigs[0, 0].head.transform, fallRigs[1, 0].head.transform);
        ResetRide();
        screens = new RushHourScreens(this, controller, Camera.main);
        doors = new RushHourDoors(music, station);
    }

    public bool TryStartRide()
    {
        if (!AwaitingStart) return false;
        // Another deliberate double tap skips the page. Replays bypass it.
        if (prologue == null)
        {
            music.PlayDeparture(.8f);
            if (Mode == ScreenMode.Title)
            {
                screens.Hide();
                leftKeyTime = rightKeyTime = double.NegativeInfinity;
                controller?.DiscardPendingInput();
                prologue = new RushHourPrologue();
                return true;
            }
        }
        doors.Close();
        return true;
    }

    void HidePrologue()
    {
        prologue?.Dispose();
        prologue = null;
    }

    // The doors cover both the camera cut and the reset of the carriage.
    void SwitchBehindDoors()
    {
        if (Mode == ScreenMode.Ride && IsOver)
        {
            Mode = IsCompleted ? ScreenMode.Win : ScreenMode.Loss;
            return;
        }
        // Only entering from the title starts practice. Play Again goes straight to the ride.
        if (Mode == ScreenMode.Title)
        {
            HidePrologue();
            gameObject.AddComponent<RushHourScoreDisplay>();
            tutorial.Begin();
        }
        Mode = ScreenMode.Ride;
        screens.Hide();
        ResetRide();
    }

    void ResetRide()
    {
        music.Stop();
        station?.Reset();
        ArrivalTime = defeatTime = 0f;
        leftKeyTime = rightKeyTime = double.NegativeInfinity;
        controller?.DiscardPendingInput();
        // Leave at least one point after the two demonstrations, even on a one-hit level.
        ride.CakeDamagePerHit = Mathf.Clamp(cakeDamagePerHit, 1, tutorial.Active ? 98 : 100);
        ride.Reset(levelDuration);
        impactEffects.Clear();
        comicMarks.Clear();
        comicPanels.Clear();
        RefreshCakeModel();
        ClearImpact();
        for (int side = 0; side < 2; side++)
        {
            crowdPushAge[side] = float.PositiveInfinity;
            fallAge[side] = lastFallInterval[side] = float.PositiveInfinity;
            float openingGap = side == 0 ? LeftGap : RightGap;
            for (int rank = 0; rank < PassengersPerSide; rank++)
                passengerGap[side, rank] = openingGap;
        }
        shoveTime = shakeTime = 0f;
        if (player != null) Pose(0f);
    }

    void OnCounter(InputAction.CallbackContext context)
    {
        if (!context.ReadValueAsButton() || context.control.device is not Keyboard keys) return;
        if (AwaitingStart)
        {
            // Only a disconnected board uses the two keyboard wall substitutes.
            if ((controller && controller.IsConnected) || context.control == keys.spaceKey) return;
            if (context.control == keys.aKey) leftKeyTime = context.time;
            if (context.control == keys.dKey) rightKeyTime = context.time;
            if (keys.aKey.isPressed && keys.dKey.isPressed &&
                System.Math.Abs(leftKeyTime - rightKeyTime) <= .160) TryStartRide();
            return;
        }
        if (context.control == keys.spaceKey) TryShake();
        else TryShove(context.control == keys.aKey ? -1 : 1);
    }

    public bool TryShove(int side) => TryShove(side, out _);

    internal bool TryShove(int side, out bool hit)
    {
        hit = false;
        if (!IsPlaying) return false;
        if (tutorial.Active)
        {
            if (!tutorial.TryShove(side)) return false;
            hit = true;
        }
        else if (!ride.Shove(side, out hit)) return false;
        PlayElbow(side, hit);
        return true;
    }

    void PlayElbow(int side, bool hit, bool heavy = false)
    {
        if (hit)
        {
            BeginCounterImpact(side);
            music.PlayElbow(side, counterVolume);
        }
        impactEffects.CaptureWindup();
        shoveSide = side;
        float gap = side < 0 ? LeftGap : RightGap;
        shoveDistance = hit ? Mathf.SmoothStep(.30f, .39f, 2f * gap / RushHourRide.ReachGap - 1f) : .26f;
        if (heavy) shoveDistance = .45f;
        shoveTime = ShoveReturnSeconds + (heavy ? .10f : 0f);
        if (hit)
        {
            lastElbowTime = Time.unscaledTimeAsDouble;
            carriageKickSide = side;
            BeginCrowdPush(side);
            int index = side < 0 ? 0 : 1;
            lastFallInterval[index] = fallAge[index];
            fallAge[index] = 0f;
        }
        Pose(0f);
        bool gold = hit && Combo >= RushHourImpactEffects.FireCombo;
        impactEffects.ShowElbow(gold);
        comicMarks.Strike(side, strikingElbow, hit, gold);
        if (hit && comicCloseUps && !heavy) comicPanels.Shove(side, Combo);
    }

    public bool TryShake()
    {
        if (!IsPlaying || tutorial.Active) return false;
        bool left = ride.InReach(-1), right = ride.InReach(1);
        if (!ride.Shake(out bool hit)) return false;
        if (IsFailed) return true;
        shakeTime = .52f;
        if (hit)
        {
            int side = left && right ? 0 : left ? -1 : 1;
            BeginCounterImpact(side);
            BeginCrowdPush(side);
            music.PlayElbow(side, counterVolume);
        }
        Pose(0f);
        return true;
    }

    public bool DamageCake()
    {
        if (!IsPlaying || tutorial.Active || !ride.DamageCake()) return false;
        shakeTime = 0.485f;
        Pose(0f);
        return true;
    }

    void Update()
    {
        if (!Active)
        {
            music.Pause();
            return;
        }
        music.ResumeDoors();
        if (doors.Moving)
        {
            if (doors.Advance(Time.deltaTime)) SwitchBehindDoors();
            if (!doors.Moving) controller?.DiscardPendingInput();
            return;
        }
        if (Mode == ScreenMode.Title)
        {
            if (prologue != null)
            {
                if (prologue.Advance(Time.deltaTime, music, fallVolume, counterVolume)) doors.Close();
                return;
            }
            // Keep the carriage alive without advancing the ride or taking damage.
            Pose(Time.deltaTime);
            return;
        }
        if (IsOver)
        {
            music.ResumeEnding();
            if (Mode != ScreenMode.Ride) return;
            if (IsCompleted)
                ArrivalTime = Mathf.Min(ArrivalSeconds, ArrivalTime + Time.deltaTime);
            else
                defeatTime = Mathf.Min(DefeatSeconds, defeatTime + Time.deltaTime);
            Pose(Time.deltaTime);
            if (ArrivalTime >= ArrivalSeconds || defeatTime >= DefeatSeconds)
                doors.Close();
            return;
        }

        if (tutorial.Active)
        {
            UpdateTutorial();
            return;
        }

        ride.AdvanceTo(ride.Elapsed + Time.deltaTime);
        if (IsCompleted)
        {
            // Freeze gameplay immediately. Only the arrival animation advances from here.
            ClearImpact();
            arrivalTray = cake.localRotation;
            music.PlayArrival(arrivalVolume);
        }
        else if (!IsFailed)
        {
            music.Update(RushIntensity, ride.SecondsRemaining, musicVolume);
            if (controller && Time.unscaledTime - controller.LastCakeHitTime >= .75f)
                music.UpdateTrayWarning(controller.TrayWarning, trayWarningVolume);
        }
        Pose(Time.deltaTime);
    }

    void UpdateTutorial()
    {
        switch (tutorial.Advance(Time.unscaledDeltaTime))
        {
            case RushHourTutorial.Cue.LeftElbow:
            case RushHourTutorial.Cue.RightElbow:
                PlayElbow(tutorial.Side, true);
                break;
            case RushHourTutorial.Cue.Bump:
                ride.CrowdContact(tutorial.Side);
                break;
            case RushHourTutorial.Cue.HeavyElbow:
                PlayElbow(tutorial.Side, true, heavy: true);
                ride.DamageCake();
                shakeTime = .52f;
                break;
            case RushHourTutorial.Cue.Finish:
                doors.Close();
                return;
        }
        Pose(Time.deltaTime);
    }

    void OnApplicationPause(bool paused)
    {
        suspended = paused;
        if (paused) music?.Pause();
    }

    void OnEnable()
    {
        ride.CakeDamaged += OnCakeDamaged;
        counters.Enable();
        if (IsCompleted) station?.Pose(ArrivalTime);
    }

    void OnCakeDamaged(int side, int damage)
    {
        int oldStage = cakeStage;
        RefreshCakeModel();
        screens.ShowDamage(damage, tutorial.Active);
        if (side != 0 && BumpAge > .22f)
        {
            // A pair of simultaneous hits should read as one jolt, with the full loss shown.
            bumpSide = side;
            lastBumpTime = Time.unscaledTimeAsDouble;
            shakeTime = .43f;
            BeginCounterImpact(-side);
            music.PlayLanding(side, fallVolume);
        }
        if (oldStage != cakeStage || damage > 1) comicMarks.Rattle();
        if (!IsFailed && oldStage != cakeStage && comicCloseUps)
            comicPanels.CakeSlipped(LeftGap > RightGap ? -1 : 1);
        if (IsFailed)
        {
            ClearImpact();
            shakeTime = .48f;
            music.PlayFailure(.85f);
        }
    }

    void OnDisable()
    {
        counters.Disable();
        HidePrologue();
        music.Pause();
        screens?.Hide();
        doors?.Hide();
        station?.Reset();
        ride.CakeDamaged -= OnCakeDamaged;
        comicMarks?.Clear();
        comicPanels?.Clear();
        if (impactEffects) impactEffects.Clear();
        if (trayGauge) trayGauge.enabled = false;
        if (trayRim) trayRim.enabled = false;
        ClearImpact();
        if (carriageSuspension)
            carriageSuspension.SetLocalPositionAndRotation(suspensionRestPosition, suspensionRestRotation);
    }

    void BeginCounterImpact(int side)
    {
        lastImpactTime = Time.unscaledTimeAsDouble;
        impactSide = side;
        if (!rideCamera)
        {
            var mainCamera = Camera.main;
            if (mainCamera) rideCamera = mainCamera.transform;
        }
        if (!rideCamera || shakingCamera) return;
        cameraRestPosition = rideCamera.localPosition;
        shakingCamera = true;
    }

    void LateUpdate()
    {
        if (prologue != null) return;
        impactEffects.Draw(Combo, IsOver);
        bool ready = IsPlaying && (tutorial.Active ? tutorial.Ready : ride.CanAct);
        guides.Update(ready && (tutorial.Active ? tutorial.Side < 0 : ride.InReach(-1)),
            ready && (tutorial.Active ? tutorial.Side > 0 : ride.InReach(1)),
            Mode != ScreenMode.Ride || IsOver);
        if (IsPlaying) comicMarks.Draw(trayGauge.transform.position, TrayRisk, comicImpactSize, comicInk);
        else comicMarks.Clear();
        if (comicCloseUps && IsPlaying) comicPanels.Draw();
        else comicPanels.Clear();
        if (Mode != ScreenMode.Ride) screens.Draw(Time.deltaTime);
        else screens.DrawRide(tutorial, cake.position);
        if (!shakingCamera) return;
        float elapsed = (float)(Time.unscaledTimeAsDouble - lastImpactTime);
        if (!rideCamera || elapsed >= CameraShakeSeconds)
        {
            RestoreCamera();
            return;
        }

        float fade = 1f - elapsed / CameraShakeSeconds;
        float horizontal = Mathf.Cos(2f * Mathf.PI * 16f * elapsed) * impactSide;
        float vertical = Mathf.Cos(2f * Mathf.PI * 11f * elapsed) * (impactSide == 0 ? 1f : 0.4f);
        Vector3 offset = new Vector3(horizontal, vertical, 0f) * (CameraShakeDistance * fade * fade);
        rideCamera.localPosition = cameraRestPosition + rideCamera.localRotation * offset;
    }

    void RestoreCamera()
    {
        if (shakingCamera && rideCamera) rideCamera.localPosition = cameraRestPosition;
        shakingCamera = false;
    }

    void ClearImpact()
    {
        lastImpactTime = double.NegativeInfinity;
        lastBumpTime = double.NegativeInfinity;
        lastElbowTime = double.NegativeInfinity;
        RestoreCamera();
    }

    // A slow rocking motion with a smaller, uneven correction from the track.
    static float TrackSway(double t) =>
        (float)(0.77 * System.Math.Sin(t * 2.18) + 0.23 * System.Math.Sin(t * 3.73));

    void PoseCarriage(float rolling, float brake)
    {
        if (!carriageSuspension) return;
        float sway = TrackSway(suspensionTime);
        float crossTrack = (float)System.Math.Sin(suspensionTime * 1.79);
        float heave = (float)System.Math.Sin(suspensionTime * 4.68);
        float kick = 0f;
        float age = (float)(Time.unscaledTimeAsDouble - lastElbowTime);
        if (age < CarriageKickSeconds)
        {
            float phase = age / CarriageKickSeconds;
            float fade = 1f - phase;
            kick = carriageKickSide * fade * fade * Mathf.Cos(2f * Mathf.PI * phase - 0.8f);
        }
        var displacement = new Vector3(-0.012f * sway + 0.062f * kick, 0.0045f * heave, 0.014f * crossTrack) * rolling;
        displacement.x -= .064f * brake;
        var tilt = Quaternion.Euler(.38f * crossTrack * rolling, 0f, (.48f * sway - 1.75f * kick) * rolling + 1.15f * brake);
        carriageSuspension.SetLocalPositionAndRotation(
            suspensionRestPosition + suspensionRestRotation * displacement, suspensionRestRotation * tilt);
    }

    void Pose(float dt)
    {
        suspensionTime += dt;
        float rolling = 1f - Mathf.SmoothStep(0f, 1f, ArrivalTime / .96f);
        float brake = IsCompleted ? Mathf.Sin(ArrivalTime * 8.3f) * Mathf.Exp(-ArrivalTime * 2.6f) * rolling : 0f;
        PoseCarriage(rolling, brake);
        if (IsCompleted) station?.Pose(ArrivalTime);
        float thrust = shoveSide * Mathf.SmoothStep(0f, 1f, shoveTime / ShoveReturnSeconds);
        float rattle = Mathf.Sin((0.52f - shakeTime) * 45f) * shakeTime / 0.52f;
        float strike = thrust;
        float lift = Mathf.Abs(strike);
        float recoilAge = BumpAge;
        float flinch = recoilAge < .36f ? bumpSide * Mathf.Cos(recoilAge * 19f) * Mathf.Exp(-recoilAge * 9f) : 0f;
        player.localPosition = new Vector3(thrust * shoveDistance - flinch * .085f, -lift * .18f - Mathf.Abs(flinch) * .055f, 0f);
        player.localRotation = Quaternion.Euler(0f, -strike * 12f, TrackSway(suspensionTime - 0.15) * rolling - thrust * 4f - brake * 5f + flinch * 4f);
        PosePlayerLegs(thrust);
        float relief = Mathf.SmoothStep(0f, 1f, (ArrivalTime - .85f) / .95f);
        FlushPassengers(Mathf.SmoothStep(0f, 1f, LevelProgress) * (1f - relief));
        float slump = Mathf.SmoothStep(0f, 1f, defeatTime / DefeatSeconds);
        // Tension stays in the neck, independent of the motion-sensor warning.
        float tension = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 0f, CakeDurability)) * (1f - relief) * (1f - slump);
        float t = (float)suspensionTime;
        headPivot.localRotation = Quaternion.Euler(
            lift * 5f - relief * 6f - slump * 24f + tension * .72f * Mathf.Sin(t * 54f),
            -strike * 17f + relief * 14f + tension * 1.35f * Mathf.Sin(t * 46f),
            -strike * 2f + slump * 7f + tension * 1.25f * Mathf.Sin(t * 61f));
        // Apply tilt before solving the arms so both palms stay on the board.
        Quaternion carry = IsPlaying && controller && controller.TrackingTray
            ? Quaternion.Inverse(player.localRotation) * controller.TrayTilt
            : Quaternion.Euler(-3f, 0f, -strike * 11f);
        if (IsCompleted) carry = Quaternion.Slerp(arrivalTray, Quaternion.identity, 1f - rolling);
        if (IsFailed) carry = Quaternion.Euler(-3f - 7f * slump, 0f, -9f * slump);
        Vector3 tremor = PoseTrayWarning(dt);
        cake.localPosition = new Vector3(rattle * 0.068f - strike * 0.052f, 1.11f + lift * 0.14f + Mathf.Abs(rattle) * 0.038f + .06f * relief - .115f * slump, -0.39f) + tremor;
        cake.localRotation = carry * Quaternion.Euler(rattle * 8f, rattle * 12f, rattle * 8f);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            var elbow = playerBody.Carry(i, cake, Mathf.Max(0f, sign * strike));
            if (sign == shoveSide) strikingElbow = player.TransformPoint(elbow);

            float gap = i == 0 ? LeftGap : RightGap;
            crowdPushAge[i] += dt;
            float previousAge = fallAge[i];
            fallAge[i] += dt;
            // One landing cue for the whole chain, even when three people fall.
            if (!IsOver && previousAge < FallContactSeconds && fallAge[i] >= FallContactSeconds && fallAge[i] < FallSeconds)
                music.PlayLanding(sign, fallVolume);
            float crowdLean = RushHourRide.CrowdLean(gap);
            for (int rank = 0; rank < PassengersPerSide; rank++)
            {
                Transform commuter = passengers[i, rank];
                int row = rank / PassengersPerRow;
                int column = rank % PassengersPerRow;
                Vector2 offset = RowOffsets[row];
                float stagger = rank == 0 ? 0f : Mathf.Sin(rank * 2.3f + i * 1.4f);
                float sway = Mathf.Cos((float)suspensionTime * 2.18f - .14f * column - .22f * row);
                // The hit travels outward across the line and then into the rows behind it.
                float pushTime = crowdPushAge[i] - (0.025f * row + 0.022f * column);
                float travelTime = Mathf.Clamp(pushTime, 0f, dt);
                passengerGap[i, rank] = Mathf.Min(gap, passengerGap[i, rank] + 8.4f * travelTime);
                float recoil = KnockbackPulse(pushTime, rank == 0);
                float follow = 1f - 0.13f * row - 0.055f * column;
                float lean = crowdLean * (1f - 0.13f * row - 0.14f * column);
                float height = commuter.localScale.x;
                commuter.localScale = new Vector3(height, height * (1f - 0.025f * Mathf.Max(0f, -lean)), height);
                // Set the nearer rows back from the contact lane so the player's lead elbow and knee stay visible.
                float standingX = ContactSpacing + offset.x * (1f - 0.16f * column) + ColumnOffsets[column] + stagger * 0.025f;
                // Narrow the foreground rows towards the slightly left-of-centre passenger camera.
                float clearance = passengerGap[i, rank] * follow;
                float x = sign * (standingX * (1f - 0.105f * row) + clearance) - 0.055f * row;
                float z = rank == 0 ? 0.01f : offset.y + stagger * 0.03f;
                float shoulderTilt = sign * (lean * 7f - recoil * follow * 19f);
                float facing = 35f + row * 23f + column * 5f + stagger * 20f + recoil * follow * 7f;
                float y = (1f - sway) * .009f * rolling;
                if (IsCompleted)
                {
                    // Let the back rows make room first, then clear the central doorway.
                    float wait = .43f + .12f * (3 - column) + .075f * row + .06f * i;
                    float step = Mathf.SmoothStep(0f, 1f, (ArrivalTime - wait) / 1.10f);
                    float aside = standingX * (1f - .07f * row) + .74f - .07f * column;
                    x = Mathf.Lerp(x, sign * aside, step);
                    y += .031f * Mathf.Abs(Mathf.Sin(step * 2f * Mathf.PI));
                    shoulderTilt = shoulderTilt * (1f - step) - brake * 6f;
                    facing = Mathf.Lerp(facing, 131f + stagger * 10f, step);
                }
                var rig = fallRigs[i, rank];
                if (rig != null)
                {
                    float age = fallAge[i] - rig.delay;
                    // During a double, finish the previous recovery instead of
                    // popping the next passenger upright before the hit arrives.
                    float prior = age + lastFallInterval[i];
                    float drop = Mathf.Max(FallAmount(age), FallAmount(prior));
                    rig.Pose(sign, drop);
                    float turn = Mathf.Max(ReactionTurn(age), ReactionTurn(prior));
                    if (age < 0f) age = prior;
                    var face = rig.restFace;
                    if (age < .18f) face = row == 0 ? scowl : row == 1 ? wince : pinch;
                    else if (age < .96f) face = tears;
                    rig.SetFace(face);
                    // Turn back toward the aisle so the tears read as they get up.
                    facing = Mathf.Lerp(facing, 14f, turn);
                }
                else if (row == 2 && column == 1)
                {
                    // The nearest bystander makes room for the falling group.
                    float age = fallAge[i] - .075f;
                    float dodge = Mathf.Max(FallAmount(age), FallAmount(age + lastFallInterval[i]));
                    x += sign * .21f * dodge;
                    shoulderTilt -= sign * 5f * dodge;
                }
                commuter.localPosition = new Vector3(x, y, z);
                // Passengers balance around their feet a fraction of a second after the car rolls.
                float balance = TrackSway(suspensionTime - (0.17 + 0.035 * row + 0.018 * stagger));
                commuter.localRotation = Quaternion.AngleAxis(shoulderTilt + balance * (1.85f + stagger * 0.25f) * rolling, Vector3.forward)
                    * Quaternion.Euler(1f + sway, sign * facing, 0.5f * sway);
            }
        }
        // Hold just the answering pose. The audio timeline and other queue keep moving.
        if (!InHitStop) shoveTime = Mathf.Max(0f, shoveTime - dt);
        shakeTime = Mathf.Max(0f, shakeTime - dt);
    }

    void BeginCrowdPush(int side)
    {
        if (side <= 0) crowdPushAge[0] = 0f;
        if (side >= 0) crowdPushAge[1] = 0f;
    }

    static float KnockbackPulse(float time, bool leading)
    {
        if (time < 0f || time >= 0.28f) return 0f;
        if (time < 0.10f) return Mathf.SmoothStep(leading ? 0.34f : 0f, 1f, time / 0.10f);
        return Mathf.SmoothStep(1f, 0f, (time - 0.10f) / 0.18f);
    }

    static float ReactionTurn(float age) =>
        Mathf.SmoothStep(0f, 1f, age / .22f) * (1f - Mathf.SmoothStep(0f, 1f, (age - .55f) / .41f));

    static float FallAmount(float age)
    {
        if (age <= 0f || age >= FallSeconds) return 0f;
        return Mathf.SmoothStep(0f, 1f, age / FallContactSeconds) * (1f - Mathf.SmoothStep(0f, 1f, (age - 0.33f) / (FallSeconds - 0.33f)));
    }

    void PosePlayerLegs(float thrust)
    {
        var toPlayer = Quaternion.Inverse(player.localRotation);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            float lead = Mathf.Max(0f, sign * thrust);
            float trail = Mathf.Max(0f, -sign * thrust);
            // Place the soles in carriage space so the crouching and turning body cannot tip them into the floor.
            Vector3 foot = new Vector3(sign * (.13f + .20f * lead + .4f * trail),
                -player.localPosition.y, .012f + sign * .038f - .08f * lead + .08f * trail);
            Quaternion toeOut = Quaternion.Euler(0f, -sign * (10f + 18f * lead + 26f * trail), 0f);
            Vector3 kneeDirection = new Vector3(sign * (0.16f + 1.54f * lead), 0f, -1f);
            playerBody.PlantFoot(i, toPlayer * foot, toPlayer * toeOut, kneeDirection);
        }
    }

    sealed class CommuterFallRig
    {
        public readonly float delay;
        readonly float roll;
        public CommuterFallRig(float delay, float roll)
        {
            this.delay = delay;
            this.roll = roll;
        }

        public CommuterBody body;
        public MeshRenderer head;
        public MaterialPropertyBlock restFace;
        MaterialPropertyBlock currentFace;

        public void SetFace(MaterialPropertyBlock face)
        {
            if (face == currentFace) return;
            currentFace = face;
            head.SetPropertyBlock(face, 1);
        }

        public void Pose(int side, float fall)
        {
            Vector3 pelvis = new Vector3(0f, 0.86f, 0.015f);
            Vector3 shift = new Vector3(side * 0.095f, -0.62f, -0.12f) * fall;
            Quaternion tilt = Quaternion.Euler(18f * fall, side * 10f * fall, -side * roll * fall);
            body.Lean(pelvis + shift, tilt);
            for (int i = 0; i < 2; i++)
            {
                int leg = i == 0 ? -1 : 1;
                bool outside = leg == side;
                body.Swing(i, Quaternion.Euler(-19f * fall, 0f, leg * (outside ? 52f : 32f) * fall));
                Vector3 travel = new Vector3(leg * .12f, 0, outside ? -.35f : -.57f) * fall;
                Quaternion toeOut = Quaternion.Euler(0, -leg * 25f * fall, 0);
                Vector3 hip = pelvis + shift + tilt * new Vector3(leg * .096f, 0, 0);
                body.Step(i, hip, travel, toeOut, new Vector3(leg * (.20f + .70f * fall), fall, -1));
            }
        }
    }

    internal RushHourRoom CreateEndingRoom() => new RushHourRoom(player, smile, tears);

    // Capture the undamaged silhouette for the title sign.
    internal PlatformWalkers CreateStationCast(Transform parent)
    {
        var parts = new Dictionary<Transform, Transform>();
        var carrier = StationShadow.Copy(player, parent, parts);
        carrier.name = "Player carrying the cake";
        carrier.SetLocalPositionAndRotation(new Vector3(-1.455f, 0, -.44f), Quaternion.Euler(0, -96f, 0));
        carrier.localScale = Vector3.one * 1.08f;

        // Keep the tray above the lettering while keeping the same grip as in play.
        parts[cake].SetLocalPositionAndRotation(new Vector3(0, 1.285f, -.505f), Quaternion.identity);
        var silhouette = new CarrierBody(carrier, shadow: true);
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            silhouette.Carry(i, parts[cake], 0);
            // Stagger the feet slightly so the legs stay distinct in profile.
            silhouette.PlantFoot(i, new Vector3(sign * .13f, 0, .012f + sign * .14f),
                Quaternion.Euler(0, -sign * 10, 0), new Vector3(sign * .16f, 0, -1));
        }
        return new PlatformWalkers(parent, passengers[0, 0], passengers[0, PassengersPerRow],
            passengers[1, 0], passengers[1, PassengersPerRow]);
    }

    static readonly float[] PersonHeights = { 1f, 1.025f, 0.94f, 1.075f, 0.97f, 1.045f, 0.91f, 0.99f, 1.06f };
    static readonly int[] SkinTones = { 0xb98466, 0x9f725b, 0xc09073, 0x79523f, 0xc69a7a, 0x8b604c, 0xb38268, 0xd1aa8c };
    static readonly int[] HairColors = { 0x382e2b, 0x292b2b, 0x57433a, 0x766b60, 0x302821 };

    static MaterialPropertyBlock Expression(string name, float scaleX, float scaleY, float x, float y)
    {
        var block = new MaterialPropertyBlock();
        block.SetTexture("_MainTex", Resources.Load<Texture2D>("Expressions/" + name));
        block.SetVector("_Fit", new Vector4(scaleX, scaleY, x, y));
        return block;
    }

    void MakePlayer()
    {
        player = Group("Player", transform);
        playerBody = new CarrierBody(player);
        var skin = Surface(SkinTones[0], "Mannequin");
        headPivot = Group("Head turn", player);
        headPivot.localPosition = new Vector3(0, 1.49f, 0);
        var head = Part(headPivot, "Head", PrimitiveType.Sphere, new Vector3(0, .137f, -.016f),
            new Vector3(.207f, .278f, .213f), skin);
        playerHead = head.GetComponent<MeshRenderer>();
        playerHead.sharedMaterials = new[] { skin, faceInk };
        playerHead.SetPropertyBlock(stare, 1);
        Part(headPivot, "Hair", PrimitiveType.Sphere, new Vector3(0, .224f, -.001f),
            new Vector3(.222f, .14f, .222f), Surface(HairColors[0], "Hair"));
    }

    Transform MakePerson(string label, int variant, CommuterFallRig fallRig)
    {
        Transform person = Group(label, transform);
        person.localScale = Vector3.one * PersonHeights[variant % PersonHeights.Length];
        Transform torso = fallRig != null ? Group("Torso", person) : person;
        var body = CommuterBody.Dress(person, torso, variant);
        if (fallRig != null) fallRig.body = body;

        int headStyle = variant % 6;
        Material skin = Surface(SkinTones[variant % SkinTones.Length], "Mannequin");
        Material trousers = Surface(variant % 2 == 0 ? 0x343943 : 0x42494c, "Twill");
        Material hair = Surface(HairColors[variant % HairColors.Length], "Hair");
        var head = Part(torso, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.577f, -0.002f), new Vector3(0.207f, 0.278f, 0.213f), skin);
        // Draw the ink on the same curved head as the lit skin. This keeps
        // the profile, occlusion and afterimage silhouette intact.
        var headRenderer = head.GetComponent<MeshRenderer>();
        headRenderer.sharedMaterials = new[] { skin, faceInk };
        var expression = variant % 3 == 0 ? smile : variant % 4 == 0 ? stare : calm;
        passengerSkins[variant - 1] = (headRenderer, skin.GetColor(BaseColor));
        if (fallRig != null)
        {
            fallRig.head = headRenderer;
            fallRig.restFace = expression;
            fallRig.SetFace(expression);
        }
        else headRenderer.SetPropertyBlock(expression, 1);
        if (headStyle == 1)
        {
            var wool = Surface((variant / 6) % 2 == 0 ? 0x5f3439 : 0x354c4b, "Knit cap");
            Part(torso, "Knit cap", PrimitiveType.Sphere, new Vector3(0f, 1.68f, 0.016f), new Vector3(0.234f, 0.194f, 0.235f), wool);
        }
        else if (headStyle == 5)
        {
            Part(torso, "Cap", PrimitiveType.Sphere, new Vector3(0f, 1.668f, 0.004f), new Vector3(0.233f, 0.145f, 0.231f), trousers);
            Part(torso, "Cap brim", PrimitiveType.Sphere, new Vector3(0f, 1.648f, -0.113f), new Vector3(0.163f, 0.023f, 0.137f), trousers);
        }
        else
        {
            Part(torso, "Hair", PrimitiveType.Sphere, new Vector3(0f, 1.664f, 0.013f), new Vector3(0.222f, 0.14f, 0.222f), hair);
        }
        if (headStyle == 2)
            Part(torso, "Tied hair", PrimitiveType.Sphere, new Vector3(0f, 1.635f, 0.12f), Vector3.one * 0.12f, hair);
        else if (headStyle == 4)
            Part(torso, "Bob", PrimitiveType.Sphere, new Vector3(0f, 1.589f, 0.053f), new Vector3(0.235f, 0.229f, 0.176f), hair);
        return person;
    }

    void MakeCake()
    {
        cake = Group("Hand-carried cake", player);
        trayRim = Group("Tray motion warning", cake).gameObject.AddComponent<LineRenderer>();
        trayRim.enabled = false;
        trayRim.useWorldSpace = false;
        trayRim.loop = true;
        trayRim.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trayRim.receiveShadows = false;
        trayWarningLight = new Material(lit) { name = "Tray warning rim" };
        trayWarningLight.EnableKeyword("_EMISSION");
        trayWarningLight.SetFloat("_Cull", 0f);
        trayRim.sharedMaterial = trayWarningLight;
        trayRim.positionCount = 64;
        for (int i = 0; i < trayRim.positionCount; i++)
        {
            float a = i * 2f * Mathf.PI / trayRim.positionCount;
            trayRim.SetPosition(i, new Vector3(.269f * Mathf.Cos(a), -.006f, .269f * Mathf.Sin(a)));
        }
        var model = Instantiate(Resources.Load<GameObject>("StrawberryCake"), cake, false).transform;
        cakeStages = new[] { model.Find("Fresh"), model.Find("Slipped"), model.Find("Buckled"),
            model.Find("Collapsed"), model.Find("Ruined") };
        cakeBounds = System.Array.ConvertAll(cakeStages, t => t.GetComponent<MeshFilter>().sharedMesh.bounds);
    }

    float TrayRisk => tutorial.Active ? tutorial.Warning : controller && IsPlaying ? controller.TrayWarning : 0f;

    Vector3 PoseTrayWarning(float dt)
    {
        float risk = TrayRisk;
        float flash = Mathf.Clamp01(1f - BumpAge / .45f);
        trayGauge.enabled = risk > .25f || flash > 0f;
        trayRim.enabled = risk > .01f || flash > 0f;
        if (!trayRim.enabled) return Vector3.zero;

        warningPhase += dt * Mathf.Lerp(7f, 17f, risk);
        float pulse = .5f + .5f * Mathf.Sin(warningPhase);
        float danger = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, .9f, risk));
        if (trayGauge.enabled)
            trayGaugeMaterial.SetVector("_Warning", new Vector4(risk, pulse, danger, bumpSide * flash));
        Color tint = Color.Lerp(new Color32(255, 174, 24, 255), new Color32(255, 14, 6, 255), danger);
        tint = Color.Lerp(tint, new Color32(255, 94, 8, 255), flash);
        trayRim.widthMultiplier = .006f + risk * .026f + danger * (.009f + .019f * pulse) + .046f * flash;
        trayWarningLight.SetColor("_BaseColor", tint);
        trayWarningLight.SetColor("_EmissionColor", tint.linear * (.45f + risk * (1.6f + 2.5f * pulse) + 3f * flash));
        // Translation keeps the measured angle readable even at maximum warning.
        float tremor = risk * risk * (1f + .55f * danger);
        return new Vector3(Mathf.Sin(warningPhase * 2.55f) * .029f, Mathf.Sin(warningPhase * 3.35f) * .014f, 0f) * tremor;
    }

    void FlushPassengers(float amount)
    {
        // Only update when the tint changes by a visible step. Slot 1 holds
        // the face drawing and must remain independent of skin and cake damage.
        int shade = Mathf.RoundToInt(amount * 255f);
        if (shade == lastFlush) return;
        lastFlush = shade;
        foreach (var (head, skin) in passengerSkins)
        {
            Color flushed = new Color(Mathf.Lerp(skin.r, 1f, .52f), skin.g * .43f, skin.b * .48f);
            flushedSkin.SetColor(BaseColor, Color.Lerp(skin, flushed, shade / 255f));
            head.SetPropertyBlock(flushedSkin, 0);
        }
    }

    void RefreshCakeModel()
    {
        // Skin is shared with other commuters and both hands. Tint only this
        // head's skin slot and leave its separate ink layer untouched.
        float damage = 1f - CakeDurability / 100f;
        Color skin = playerHead.sharedMaterial.GetColor(BaseColor);
        flushedSkin.SetColor(BaseColor, Color.Lerp(skin, new Color32(241, 32, 26, 255), damage));
        playerHead.SetPropertyBlock(flushedSkin, 0);
        comicPanels.SetHeroSkin(flushedSkin);

        int stage = CakeDurability switch
        {
            > 90 => 0,
            > 60 => 1,
            > 30 => 2,
            > 0 => 3,
            _ => 4
        };
        cakeStage = stage;
        for (int i = 0; i < cakeStages.Length; i++)
            cakeStages[i].gameObject.SetActive(i == stage);

        // These FBX meshes are Z-up. Interpolate the full range of collapse
        // across all 100 points, keeping the cake base fixed on the rigid board.
        float height = Mathf.Lerp(cakeBounds[4].size.z, cakeBounds[0].size.z, CakeDurability / 100f);
        float scale = height / cakeBounds[stage].size.z;
        cakeStages[stage].localScale = new Vector3(1f, 1f, scale);
        cakeStages[stage].localPosition = Vector3.up * (cakeBounds[stage].min.z * (1f - scale));
    }

    static Transform Group(string label, Transform parent)
    {
        var node = new GameObject(label).transform;
        node.SetParent(parent, false);
        return node;
    }

    static Transform Part(Transform parent, string label, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        var part = GameObject.CreatePrimitive(type);
        part.name = label;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        var collider = part.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }

    Material Surface(int rgb, string label, float smoothness = 0.24f, float metallic = 0f)
    {
        if (materials.TryGetValue(rgb, out var material)) return material;
        material = new Material(lit) { name = label };
        material.SetColor("_BaseColor", new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", metallic);
        materials.Add(rgb, material);
        return material;
    }

    void OnDestroy()
    {
        counters?.Dispose();
        comicMarks?.Dispose();
        comicPanels?.Dispose();
        screens?.Dispose();
        doors?.Dispose();
        music?.Dispose();
        guides?.Dispose();
        station?.Dispose();
        if (faceInk) Destroy(faceInk);
        if (trayWarningLight) Destroy(trayWarningLight);
        if (trayGaugeMaterial) Destroy(trayGaugeMaterial);
        foreach (var material in materials.Values) Destroy(material);
    }
}
