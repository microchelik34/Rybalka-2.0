using System;

// Forward swing lowers the rod tip. Ignore the backswing and wrist roll.
public sealed class CastPower
{
    public bool Motion { get; private set; }
    float previousElevation, speed, peak, age, elapsed;

    public void Begin(bool motion, float elevation)
    {
        Motion = motion;
        previousElevation = elevation;
        speed = peak = age = elapsed = 0;
    }

    public float Sample(float dt, float elevation, float fullSpeed, float chargeTime)
    {
        if (dt <= 0) return 0;
        elapsed += dt;
        if (!Motion) return Math.Clamp(elapsed / Math.Max(.1f, chargeTime), 0, 1);

        float delta = previousElevation - elevation;
        previousElevation = elevation;
        if (delta > 180) delta -= 360;
        if (delta < -180) delta += 360;
        float rate = Math.Clamp(delta / dt, 0, 720);
        speed += (rate - speed) * (1 - (float)Math.Exp(-dt / .055f));
        age += dt;
        if (age > .14f) peak *= (float)Math.Exp(-dt / .08f);
        if (speed >= peak)
        {
            peak = speed;
            age = 0;
        }
        return Math.Clamp((peak - 18) / (Math.Max(40, fullSpeed) - 18), 0, 1);
    }
}
