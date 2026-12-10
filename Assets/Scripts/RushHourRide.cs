using System;

public enum JourneyState { Riding, Broken }

// Distances measure the remaining clearance between the lead passenger and the player.
internal sealed class RushHourRide
{
    public const float Capacity = 100f;
    public const float ShakeCost = 7f;
    const float CrowdRampSeconds = 60f;
    const float ShoveReach = 0.76f;
    const float ContactInterval = 0.85f;
    const float ComboWindow = 2.5f;

    // A single impact can reach both sides (direction 0).
    public event Action<int> Impact;
    public int Combo { get; private set; }
    public int BestCombo { get; private set; }
    public float Integrity { get; private set; }
    public float LeftGap => gap[0];
    public float RightGap => gap[1];
    public JourneyState State { get; private set; }
    readonly float[] gap = new float[2];
    readonly float[] nextContactIn = new float[2];
    float actionRecovery;
    float comboRemaining;
    double elapsed;

    public void Reset()
    {
        State = JourneyState.Riding;
        Integrity = Capacity;
        elapsed = 0;
        gap[0] = 0.68f;
        gap[1] = 0.75f;
        nextContactIn[0] = nextContactIn[1] = actionRecovery = 0f;
        Combo = BestCombo = 0;
        comboRemaining = 0f;
    }

    public bool Shove(int side)
    {
        if (State != JourneyState.Riding || actionRecovery > 0f || (side != -1 && side != 1))
            return false;

        actionRecovery = 0.34f;
        if (PushCrowd(side < 0 ? 0 : 1, ShoveReach, 0.78f))
            RecordImpact(side < 0, side > 0);
        return true;
    }

    public bool Shake()
    {
        if (State != JourneyState.Riding || actionRecovery > 0f)
            return false;

        bool left = PushCrowd(0, 1.12f, 0.98f);
        bool right = PushCrowd(1, 1.12f, 0.98f);
        actionRecovery = 0.52f;
        Damage(ShakeCost);
        RecordImpact(left, right);
        return true;
    }

    bool PushCrowd(int sideIndex, float reach, float distance)
    {
        if (gap[sideIndex] > reach) return false;
        gap[sideIndex] += distance;
        nextContactIn[sideIndex] = 0f;
        return true;
    }

    public void Advance(float seconds)
    {
        if (State != JourneyState.Riding || seconds <= 0f) return;
        actionRecovery = Math.Max(0f, actionRecovery - seconds);
        comboRemaining = Math.Max(0f, comboRemaining - seconds);
        if (comboRemaining == 0f) Combo = 0;
        float baseSpeed = 0.21f + 0.16f * (float)Math.Min(1.0, elapsed / CrowdRampSeconds);
        bool left = AdvanceCrowd(0, baseSpeed, seconds);
        bool right = AdvanceCrowd(1, baseSpeed, seconds);
        elapsed += seconds;
        RecordImpact(left, right);
    }

    bool AdvanceCrowd(int i, float baseSpeed, float seconds)
    {
        // The two queues alternate in strength as the moving train changes speed.
        float wave = (float)Math.Sin(elapsed * 0.9f + i * 2.6f);
        float speed = baseSpeed + 0.085f * wave;
        float timeToContact = gap[i] / speed;
        if (seconds < timeToContact)
        {
            gap[i] = Math.Max(0f, gap[i] - speed * seconds);
            return false;
        }

        gap[i] = 0f;
        nextContactIn[i] -= seconds - timeToContact;
        while (nextContactIn[i] <= 0f && State == JourneyState.Riding)
        {
            Damage(5f);
            nextContactIn[i] += ContactInterval;
        }
        return timeToContact > 0f;
    }

    void RecordImpact(bool left, bool right)
    {
        if (!left && !right) return;
        bool both = left && right;
        Combo += both ? 2 : 1;
        BestCombo = Math.Max(BestCombo, Combo);
        comboRemaining = ComboWindow;
        Impact?.Invoke(both ? 0 : left ? -1 : 1);
    }

    void Damage(float amount)
    {
        Integrity = Math.Max(0f, Integrity - amount);
        if (Integrity == 0f) State = JourneyState.Broken;
    }
}
