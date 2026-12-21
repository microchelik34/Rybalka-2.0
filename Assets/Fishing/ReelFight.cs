using System;

// Positions and speeds use fractions of the full track.
public sealed class ReelFight
{
    public const float TimeLimit = 28, CancelTime = 1.2f;
    public float Fish { get; private set; }
    public float Zone { get; private set; }
    public float Progress { get; private set; }
    public float CancelHeld { get; private set; }
    public float Radius { get; private set; }
    public float MaxSpeed { get; private set; }
    public bool Inside => Math.Abs(Fish - Zone) <= Radius;
    public bool KnobMode { get; private set; }

    readonly Random random;
    float target, velocity, pause, holdTime;
    bool releasedHook, cancelling;
    int direction;

    public ReelFight(Random random) => this.random = random;

    public void Begin(float difficulty, float? knob)
    {
        Fish = target = .5f;
        Progress = velocity = CancelHeld = 0;
        pause = 1f;
        direction = random.Next(2) == 0 ? 1 : -1;
        releasedHook = cancelling = false;
        Radius = .195f - .052f * difficulty;
        MaxSpeed = .125f + .085f * difficulty;
        holdTime = 4.5f + 2.5f * difficulty;
        KnobMode = knob.HasValue;
        Zone = knob.HasValue ? MapDial(knob.Value) : .5f;
    }

    float MapDial(float dial) => Math.Clamp(Radius + dial * (1 - 2 * Radius), Radius, 1 - Radius);

    void Swim(float dt)
    {
        if (pause > 0)
        {
            pause -= dt;
            return;
        }
        if (target == Fish)
        {
            target = .5f + direction * (.29f + .115f * (float)random.NextDouble());
            direction = -direction;
        }
        float gap = target - Fish;
        float desired = Math.Sign(gap) * Math.Clamp(Math.Abs(gap) * 2.8f, .045f, MaxSpeed);
        velocity += Math.Clamp(desired - velocity, -dt * .5f, dt * .5f);
        if (Math.Abs(gap) <= Math.Abs(velocity * dt))
        {
            Fish = target;
            velocity = 0;
            pause = .35f + .55f * (float)random.NextDouble();
        }
        else Fish += velocity * dt;
    }

    public void Tick(float dt, bool pressed, bool held, float axis, float? knob)
    {
        if (!held) releasedHook = true;
        if (knob.HasValue) KnobMode = true;
        if (KnobMode && releasedHook && pressed) cancelling = true;
        if (!held) cancelling = false;
        CancelHeld = cancelling ? CancelHeld + dt : 0;
        if (cancelling) return;

        Swim(dt);
        if (KnobMode)
        {
            if (knob.HasValue)
            {
                float offset = MapDial(knob.Value) - Zone;
                if (Math.Abs(offset) > .003f) Zone += offset * (1 - (float)Math.Exp(-dt * 16));
            }
        }
        else
        {
            Zone += dt * (axis != 0 ? axis * .56f : held ? .38f : -.25f);
            Zone = Math.Clamp(Zone, Radius, 1 - Radius);
        }
        Progress = Math.Clamp(Progress + dt * (Inside ? 1 / holdTime : -.18f), 0, 1);
    }
}
