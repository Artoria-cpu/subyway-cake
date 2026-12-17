using System;

// Level time and the position of each queue are independent of audio playback.
internal sealed class RushHourRide
{
    public const double DefaultDuration = 65;
    public const int DefaultCakeDamage = 10;
    public const float ReachGap = .40f;
    public const double FirstContact = 1.6;
    const double PushSeconds = .20;
    public const float OpenGap = .82f;

    // Each side reads the spacing between its own turns. A player can still
    // interrupt either side early, without snapping the other queue into place.
    const string Order = "LRLRLLRR" + "LRRLRLLR" + "LRLRRLLR" + "LLRLRRLR" + "LRRLLRLR" + "LRLLRLRR";
    static readonly (float start, float end, float boost)[] rushes =
    {
        (.08f, .16f, .38f), (.32f, .415f, .52f), (.60f, .72f, .65f), (.87f, 1f, .76f)
    };

    enum Motion { Closing, Pushed, Packed }

    struct Crowd
    {
        public Motion motion;
        public int step;
        public double changedAt, contactAt;
        public float startGap;
    }

    readonly Crowd[] crowds = new Crowd[2];
    double recoverAt;
    // Side is -1 or +1 for a passenger, zero for a tray shake.
    public event Action<int, int> CakeDamaged;
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public long Score { get; private set; }
    public int CakeDurability { get; private set; } = 100;
    public int CakeDamagePerHit { get; set; } = DefaultCakeDamage;
    public double Duration { get; private set; } = DefaultDuration;
    public double Elapsed { get; private set; }
    public double SecondsRemaining => Duration - Elapsed;
    public float LevelProgress => (float)(Elapsed / Duration);
    public float RushIntensity
    {
        get
        {
            float progress = LevelProgress;
            float intensity = .24f * progress;
            float Ramp(float start) => Ease((progress - start) / .05f);
            foreach (var rush in rushes)
                intensity += rush.boost * (Ramp(rush.start) - Ramp(rush.end));
            return intensity;
        }
    }

    public bool RushStarting
    {
        get
        {
            foreach (var rush in rushes)
            {
                double offset = Elapsed - Duration * rush.start;
                if (offset >= -.5 && offset < 1.5) return true;
            }
            return false;
        }
    }

    public bool IsFailed => CakeDurability == 0;
    public bool IsCompleted => !IsFailed && Elapsed >= Duration;
    public bool IsOver => IsCompleted || IsFailed;
    public bool CanAct => !IsOver && Elapsed >= recoverAt;
    public float LeftGap => Gap(0);
    public float RightGap => Gap(1);

    public void Reset(double durationSeconds = DefaultDuration)
    {
        Duration = Math.Max(1, durationSeconds);
        Elapsed = recoverAt = 0;
        Score = Combo = BestCombo = 0;
        CakeDurability = 100;
        crowds[0] = new Crowd { startGap = .16f, contactAt = FirstContact };
        crowds[1] = new Crowd { step = 1, startGap = .19f, contactAt = FirstContact + .75 };
    }

    public void AdvanceTo(double elapsedSeconds)
    {
        if (IsOver || elapsedSeconds <= Elapsed) return;
        double target = Math.Min(Duration, elapsedSeconds);
        // Resolve both sides chronologically even when a frame spans several contacts.
        while (true)
        {
            int index = crowds[0].contactAt <= crowds[1].contactAt ? 0 : 1;
            double contact = crowds[index].contactAt;
            if (contact > target || contact >= Duration) break;
            Elapsed = contact;
            // A packed queue shifts its weight but never charges from a distance.
            ScheduleReturn(index, Motion.Packed);
            CrowdContact(index == 0 ? -1 : 1);
            if (IsFailed) return;
        }
        Elapsed = target;
    }

    public bool InReach(int side)
    {
        if (IsOver || (side != -1 && side != 1)) return false;
        int index = side < 0 ? 0 : 1;
        var crowd = crowds[index];
        return (crowd.motion != Motion.Pushed || Elapsed - crowd.changedAt >= PushSeconds)
            && Gap(index) <= ReachGap;
    }

    public bool Shove(int side, out bool hit)
    {
        hit = false;
        if (!CanAct || (side != -1 && side != 1)) return false;
        recoverAt = Elapsed + .30;
        hit = TryPush(side);
        if (!hit) Combo = 0;
        return true;
    }

    public bool Shake(out bool hit)
    {
        hit = false;
        if (!CanAct) return false;
        recoverAt = Elapsed + .52;
        DamageCake();
        if (IsFailed) return true;
        bool left = TryPush(-1);
        bool right = TryPush(1);
        hit = left || right;
        if (!hit) Combo = 0;
        return true;
    }

    void ScheduleReturn(int index, Motion motion)
    {
        int step = crowds[index].step;
        int slots = 1;
        while (Order[(step + slots) % Order.Length] != Order[step]) slots++;

        // Two slots is an ordinary alternating return. Shorten a double and
        // give the opposite crowd a longer approach, even in the last rush.
        double spacing = 1 + .46 * (slots - 2);
        double intensity = RushIntensity;
        bool pushed = motion == Motion.Pushed;
        double seconds = pushed
            ? Math.Max(1.12, (2.65 - 1.26 * intensity) * spacing)
            : Math.Max(.30, (.72 - .33 * intensity) * spacing);
        // Let the opening right contact land before the left starts repeating.
        if (!pushed && index == 0 && crowds[1].motion == Motion.Closing)
            seconds = crowds[1].contactAt - Elapsed + .5 * seconds;
        crowds[index] = new Crowd
        {
            motion = motion, step = (step + slots) % Order.Length,
            startGap = pushed ? Gap(index) : 0,
            changedAt = Elapsed, contactAt = Elapsed + seconds
        };
    }

    bool TryPush(int side)
    {
        if (!InReach(side)) return false;
        int index = side < 0 ? 0 : 1;
        ScheduleReturn(index, Motion.Pushed);
        Score += 100;
        Combo++;
        BestCombo = Math.Max(BestCombo, Combo);
        return true;
    }

    public void CrowdContact(int side)
    {
        if (IsOver) return;
        Combo = 0;
        DamageCake(1, side);
    }

    public bool DamageCake() => DamageCake(CakeDamagePerHit, 0);

    bool DamageCake(int amount, int side)
    {
        if (IsOver) return false;
        int lost = Math.Min(CakeDurability, Math.Max(1, amount));
        CakeDurability -= lost;
        CakeDamaged?.Invoke(side, lost);
        return true;
    }

    float Gap(int index)
    {
        var crowd = crowds[index];
        double age = Elapsed - crowd.changedAt;
        double remaining = crowd.contactAt - Elapsed;
        if (crowd.motion == Motion.Packed)
        {
            double cycle = crowd.contactAt - crowd.changedAt;
            return .11f * Ease(age / (.36 * cycle)) * Ease(remaining / (.64 * cycle));
        }
        if (crowd.motion == Motion.Closing)
            return crowd.startGap * Ease(remaining / crowd.contactAt);
        if (age < PushSeconds)
        {
            float t = (float)(1 - age / PushSeconds);
            return OpenGap - (OpenGap - crowd.startGap) * t * t * t;
        }
        // Cover more distance early in a sprint so the lit floor line still
        // gives time for a second elbow after the 0.30 s recovery.
        double travel = crowd.contactAt - crowd.changedAt - PushSeconds;
        double tLeft = remaining / travel;
        float sprint = 1f - Ease((travel - .92) / .60);
        return OpenGap * Ease(tLeft - .36 * sprint * tLeft * (1 - tLeft));
    }

    public static float CrowdLean(float gap) => .48f * (1 - Ease(gap / ReachGap));

    public static float Ease(double value)
    {
        float t = (float)Math.Min(1, Math.Max(0, value));
        return t * t * (3 - 2 * t);
    }
}
