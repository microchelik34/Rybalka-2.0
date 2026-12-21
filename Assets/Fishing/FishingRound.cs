using System;

public sealed class FishingRound
{
    public enum Phase { Ready, Charging, Flight, Waiting, Approach, Bite, Fight, Landing, Caught, Escaped, TooShort }
    public Phase State { get; private set; }
    public float Elapsed { get; private set; }
    public int Species { get; private set; }
    public FishKind Kind => FishingGrounds.Kinds[Species];
    public Water Area { get; private set; }
    public int Caught { get; private set; }
    public int Discovered { get; private set; }
    public bool NewSpecies { get; private set; }
    public bool NewRecord { get; private set; }
    public readonly ReelFight Fight;
    public bool CanCast => State == Phase.Ready || State == Phase.Caught || State == Phase.Escaped || State == Phase.TooShort;
    public float Power { get; private set; }
    public float Distance { get; private set; }
    public float Weight { get; private set; }
    public float Scale { get; private set; }
    public float FlightTime => .65f + .8f * Power;
    public float WaitTime { get; private set; }
    public float ApproachTime { get; private set; }
    public float SpawnAngle { get; private set; }
    public float SpawnDistance { get; private set; }
    public const float LandingTime = 1.1f, BiteWindow = 2.4f;
    public const float ShowCatchTime = 1.6f, ResultTime = 2.6f;
    public bool ShowFish => (State >= Phase.Approach && State <= Phase.Landing)
                            || (State == Phase.Caught && Elapsed < ShowCatchTime);

    readonly float[] records = new float[FishingGrounds.Kinds.Length];
    readonly Random random;
    public float Record(int species) => records[species];

    public FishingRound(Random rng = null)
    {
        random = rng ?? new Random();
        Fight = new ReelFight(random);
    }

    void Enter(Phase phase)
    {
        State = phase;
        Elapsed = 0;
    }

    public void ResetCast()
    {
        Power = Distance = Weight = Scale = 0;
        NewSpecies = NewRecord = false;
        Enter(Phase.Ready);
    }

    public void Aim(float power, float distance, bool released, Water area)
    {
        if (CanCast)
        {
            ResetCast();
            Enter(Phase.Charging);
        }
        if (State != Phase.Charging) return;
        Power = Math.Clamp(power, 0, 1);
        Distance = distance;
        Area = area;
        if (!released) return;
        if (area == Water.Land)
        {
            Enter(Phase.TooShort);
            return;
        }
        Species = FishingGrounds.Choose(random, area);
        Scale = .86f + .4f * Power + .22f * (float)random.NextDouble();
        Weight = Kind.Mass * Scale * Scale * Scale;
        WaitTime = FishingGrounds.WaitSeconds(random, area);
        ApproachTime = 2.3f + 1.6f * (float)random.NextDouble();
        SpawnAngle = ((float)random.NextDouble() - .5f) * 166;
        SpawnDistance = 2.2f + 2.8f * (float)random.NextDouble();
        Enter(Phase.Flight);
    }

    void Land()
    {
        Caught++;
        NewSpecies = records[Species] == 0;
        if (NewSpecies) Discovered++;
        NewRecord = Weight > records[Species];
        if (NewRecord) records[Species] = Weight;
        Enter(Phase.Landing);
    }

    public void Tick(float dt, bool pressed, bool held, float axis, float? knob)
    {
        Elapsed += dt;
        switch (State)
        {
            case Phase.Caught:
            case Phase.Escaped:
            case Phase.TooShort:
                if (Elapsed >= ResultTime) ResetCast();
                break;
            case Phase.Flight:
                if (pressed) ResetCast();
                else if (Elapsed >= FlightTime) Enter(Phase.Waiting);
                break;
            case Phase.Waiting:
                if (pressed) ResetCast();
                else if (Elapsed >= WaitTime) Enter(Phase.Approach);
                break;
            case Phase.Approach:
                if (pressed) ResetCast();
                else if (Elapsed >= ApproachTime) Enter(Phase.Bite);
                break;
            case Phase.Bite:
                if (Elapsed >= BiteWindow) Enter(Phase.Escaped);
                else if (pressed)
                {
                    Fight.Begin(.7f * Kind.Agility + .3f * Power, knob);
                    Enter(Phase.Fight);
                }
                break;
            case Phase.Fight:
                Fight.Tick(dt, pressed, held, axis, knob);
                if (Fight.CancelHeld >= ReelFight.CancelTime) ResetCast();
                else if (Fight.Progress >= 1) Land();
                else if (Elapsed >= ReelFight.TimeLimit) Enter(Phase.Escaped);
                break;
            case Phase.Landing:
                if (Elapsed >= LandingTime || pressed) Enter(Phase.Caught);
                break;
        }
    }
}
