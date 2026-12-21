using System;

public enum Water { Land, Shore, Lagoon, Reef, Current, Deep }

public sealed class FishKind
{
    public readonly string Model, Name;
    public readonly float Mass, Agility;
    readonly int[] odds;

    public FishKind(string model, string name, float mass, float agility, params int[] weights)
    {
        Model = model;
        Name = name;
        Mass = mass;
        Agility = agility;
        odds = weights;
    }

    public int Odds(Water area) => odds[(int)area - 1];
    public Water Habitat => (Water)(Array.IndexOf(odds, MaxWeight()) + 1);
    int MaxWeight()
    {
        int max = 0;
        foreach (int weight in odds) max = Math.Max(max, weight);
        return max;
    }
}

public static class FishingGrounds
{
    // Relative encounter weights in Shore, Lagoon, Reef, Current, Deep.
    public static readonly FishKind[] Kinds =
    {
        new FishKind("Goby",   "Песчаный бычок",    .32f, .05f, 42,  5,  0,  0,  0),
        new FishKind("Ember",  "Огненный окунь",    .56f, .25f, 33, 14, 17,  6,  0),
        new FishKind("Pearl",  "Золотой иглобрюх",  .67f, .12f, 19, 20,  8,  0,  0),
        new FishKind("Lagoon", "Лагунная бабочка",  .73f, .31f,  6, 38, 17,  0,  0),
        new FishKind("Ribbon", "Лиловая скалярия",  .85f, .43f,  0, 23, 16,  0,  0),
        new FishKind("Lion",   "Крылатка",         1.15f, .58f,  0,  0, 36, 11,  5),
        new FishKind("Needle", "Бирюзовый сарган", 1.08f, .74f,  0,  0,  6, 47, 16),
        new FishKind("Dorado", "Золотая дорадо",   1.62f, .65f,  0,  0,  0, 32, 35),
        new FishKind("Marlin", "Синий парусник",   2.25f, .94f,  0,  0,  0,  4, 44)
    };

    static readonly string[] Names = { "Берег", "Отмель", "Лагуна", "Риф", "Течение", "Глубина" };
    public static string Name(Water area) => Names[(int)area];

    public static Water Locate(float x, float z)
    {
        float r2 = x*x + z*z;
        if (r2 < 12.5f * 12.5f) return Water.Land;
        if (r2 < 17 * 17) return Water.Shore;
        if (r2 >= 26 * 26) return Water.Deep;
        if (Math.Abs(x) < Math.Abs(z) * .65f) return Water.Lagoon;
        return x > 0 ? Water.Reef : Water.Current;
    }

    public static int Choose(Random random, Water area)
    {
        int total = 0;
        foreach (var fish in Kinds) total += fish.Odds(area);
        int roll = random.Next(total);
        for (int i = 0; i < Kinds.Length; i++)
            if ((roll -= Kinds[i].Odds(area)) < 0) return i;
        throw new InvalidOperationException("Для этого места не заданы виды рыб");
    }

    public static float WaitSeconds(Random random, Water area)
    {
        float u = (float)random.NextDouble();
        switch (area)
        {
            case Water.Shore: return .7f + 2.5f * u;
            case Water.Lagoon: return 1 + 4 * u;
            case Water.Reef: return 1.5f + 5 * u;
            case Water.Current: return .8f + 4.5f * u;
            default: return 2 + 6 * u;
        }
    }
}
