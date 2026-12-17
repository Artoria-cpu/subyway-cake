using static RushHourRide;

// Practice has its own clock and queues. The ride timer and score stay at zero.
internal sealed class RushHourTutorial
{
    public enum Cue { None, LeftElbow, RightElbow, Bump, HeavyElbow, Finish }
    const float DemoAfter = 12f;
    const float ContactAt = 1.8f;
    const float HeavyElbowAt = 1.35f;
    const float Near = .12f;
    float age, hitGap;

    public int Step { get; private set; }
    public bool Active => Step != 0;
    public int Side { get; private set; }
    public bool Hit { get; private set; }
    public bool Ready => Step == 1 && !Hit && Approach <= ReachGap;
    public float LeftGap => Side < 0 ? Approach : OpenGap;
    public float RightGap => Side > 0 ? Approach : OpenGap;
    public float Warning => Step != 3 ? 0f : Hit ? Ease(1f - age / .85f) : Ease(1f + (age - HeavyElbowAt) / .8f);

    float Approach => Step switch
    {
        2 => Hit ? Near * Ease(age / .36f) : OpenGap * Ease(1f - age / ContactAt),
        _ when Hit => hitGap + (OpenGap - hitGap) * Ease(age / .2f),
        3 => Near,
        _ => Near + (OpenGap - Near) * Ease(1f - age / 1.4f)
    };

    public void Begin() => Enter(1, -1);

    void Enter(int step, int side)
    {
        Step = step;
        Side = side;
        Hit = false;
        age = 0f;
    }

    public bool TryShove(int side)
    {
        if (!Ready || Side != side) return false;
        Impact();
        return true;
    }

    void Impact()
    {
        hitGap = Approach;
        Hit = true;
        age = 0f;
    }

    public Cue Advance(float dt)
    {
        if (!Active) return Cue.None;
        age += dt;
        // Allow time to see the result before moving on, even after a slow frame.
        if (Hit)
        {
            if (Step == 1 && age >= .85f) Enter(Side < 0 ? 1 : 2, 1);
            else if (Step == 2 && age >= 2.6f) Enter(3, 1);
            else if (Step == 3 && age >= 3f)
            {
                Enter(0, 0);
                return Cue.Finish;
            }
            return Cue.None;
        }

        // Demonstrate a missed input. Never ask someone to strike the hardware hard.
        if (Step == 1 && age >= DemoAfter)
        {
            Impact();
            return Side < 0 ? Cue.LeftElbow : Cue.RightElbow;
        }
        if (Step == 2 && age >= ContactAt)
        {
            Impact();
            return Cue.Bump;
        }
        if (Step == 3 && age >= HeavyElbowAt)
        {
            Impact();
            return Cue.HeavyElbow;
        }
        return Cue.None;
    }
}
