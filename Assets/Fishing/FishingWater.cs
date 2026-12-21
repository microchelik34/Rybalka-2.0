using UnityEngine;
using Phase = FishingRound.Phase;

// Owns the visual objects for one rod, including the catch and the aiming ring.
internal sealed class FishingWater
{
    readonly Transform[] models = new Transform[FishingGrounds.Kinds.Length];
    readonly Transform water, bobber;
    readonly LineRenderer line, ripple;
    readonly Material white, orange;
    readonly AudioSource sound;
    readonly AudioClip bite, landed;
    readonly FishingRound round;
    readonly float waterHeight;
    Vector3 target, side, launch, startFish, landingFrom;

    public FishingWater(FishingRound round, float waterHeight, Shader tackleShader)
    {
        this.round = round;
        this.waterHeight = waterHeight;
        water = new GameObject("Fishing • Water").transform;
        sound = water.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false;
        sound.volume = .22f;
        bite = Chime("Поклёвка", 660, 880);
        landed = Chime("Улов", 523, 659, 784, 1047);
        white = new Material(tackleShader) { color = new Color(.93f,1f,1f) };
        orange = new Material(tackleShader) { color = new Color(1f,.15f,.03f) };
        line = MakeLine("Леска", 18, .007f);
        ripple = MakeLine("Круги на воде", 40, .018f);
        ripple.loop = true;
        bobber = new GameObject("Поплавок").transform;
        bobber.SetParent(water,false);
        Part("Основа",0,.18f,.21f,white);
        Part("Шапка",.079f,.165f,.14f,orange);
        Part("Антенна",.2f,.043f,.24f,orange);
        for (int i = 0; i < models.Length; i++)
        {
            var prefab = Resources.Load<GameObject>("Fish/" + FishingGrounds.Kinds[i].Model);
            models[i] = Object.Instantiate(prefab, water).transform;
            models[i].gameObject.SetActive(false);
        }
    }

    static AudioClip Chime(string name, params float[] notes)
    {
        const int rate = 24000;
        var samples = new float[(notes.Length+2) * rate / 8];
        for (int n = 0; n < notes.Length; n++)
        {
            for (int i = 0; i < rate * 3 / 8; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Min(1, t * 160) * Mathf.Exp(-13 * t);
                samples[n * rate / 8 + i] += Mathf.Sin(2 * Mathf.PI * notes[n] * t) * envelope * .7f;
            }
        }
        var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    void Part(string label, float y, float width, float height, Material material)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        part.name = label;
        part.transform.SetParent(bobber,false);
        part.transform.localPosition = Vector3.up * y;
        part.transform.localScale = new Vector3(width,height,width);
        part.GetComponent<Renderer>().sharedMaterial = material;
        Object.Destroy(part.GetComponent<Collider>());
    }

    LineRenderer MakeLine(string label, int points, float width)
    {
        var result = new GameObject(label).AddComponent<LineRenderer>();
        result.transform.SetParent(water,false);
        result.sharedMaterial = white;
        result.positionCount = points;
        result.widthMultiplier = width;
        result.useWorldSpace = true;
        result.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return result;
    }


    public void SetVisible(bool visible)
    {
        if (water) water.gameObject.SetActive(visible);
    }

    public void Draw(Phase previous, Vector3 tip, Transform head, Vector3 preview, int journalIndex)
    {
        if (previous != Phase.Flight && round.State == Phase.Flight)
        {
            launch = tip;
            target = preview;
            Vector3 offshore = Vector3.ProjectOnPlane(target, Vector3.up).normalized;
            side = Vector3.Cross(Vector3.up,offshore);
            startFish = target + Quaternion.AngleAxis(round.SpawnAngle,Vector3.up) * offshore * round.SpawnDistance;
            models[round.Species].localScale = Vector3.one * round.Scale;
        }
        if (previous != Phase.Bite && round.State == Phase.Bite) sound.PlayOneShot(bite);
        if (previous == Phase.Fight && round.State == Phase.Landing)
        {
            sound.PlayOneShot(landed);
            landingFrom = models[round.Species].position;
        }
        Phase phase = round.State;
        float t = round.Elapsed;
        bool fishing = phase >= Phase.Flight && phase <= Phase.Landing;
        line.enabled = fishing;
        bobber.gameObject.SetActive(fishing && phase != Phase.Landing);
        bool aiming = phase == Phase.Charging && round.Area != Water.Land;
        ripple.enabled = aiming || phase == Phase.Approach || phase == Phase.Bite || phase == Phase.Fight;
        if (aiming) DrawRing(preview, .38f);
        bool visible = round.ShowFish;
        bool showRecord = journalIndex >= 0 && round.Record(journalIndex) > 0;
        for (int i = 0; i < models.Length; i++)
            models[i].gameObject.SetActive(showRecord ? i == journalIndex : visible && i == round.Species);
        if (showRecord)
        {
            Transform entry = models[journalIndex];
            entry.localScale = Vector3.one * .72f;
            entry.position = head.TransformPoint(-.28f, -.08f, 1.45f);
            entry.rotation = head.rotation * Quaternion.Euler(0, 24 * Mathf.Sin(Time.time), 0);
        }
        if (!fishing && !visible) return;

        Transform fish = models[round.Species];
        Vector3 end = target;
        float sag = .12f;
        if (phase == Phase.Flight)
        {
            float u = t / round.FlightTime;
            end = Vector3.Lerp(launch,target,u) + Vector3.up * (.5f * 9.81f * t * (round.FlightTime - t));
        }
        else if (phase == Phase.Waiting)
        {
            end.y += .035f * Mathf.Sin(t*4);
            sag = .34f;
        }
        else if (phase == Phase.Approach)
        {
            float u = t / round.ApproachTime;
            end.y += .035f * Mathf.Sin(t*6);
            float bend = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(round.SpawnAngle * Mathf.Deg2Rad);
            Swim(fish, Vector3.Lerp(startFish,target,u) + side * bend,target-startFish);
            sag = .34f;
        }
        else if (phase == Phase.Bite || phase == Phase.Fight)
        {
            end += side * (phase == Phase.Fight ? (round.Fight.Fish - .5f) * 2 : .27f * Mathf.Sin(7*t));
            end.y -= .24f + .07f * Mathf.Sin(t*12);
            Swim(fish, end + Vector3.up * .22f, side);
            sag = .01f;
        }
        else
        {
            float u = phase == Phase.Caught ? 1 : Mathf.SmoothStep(0,1,t / FishingRound.LandingTime);
            float stow = phase == Phase.Caught ? Mathf.SmoothStep(0,1, (t - FishingRound.ShowCatchTime + .45f) / .45f) : 0;
            Vector3 display = head.TransformPoint(-.32f, -.10f - 1.6f * stow, 1.45f);
            end = Vector3.Lerp(landingFrom,display,u) + Vector3.up * Mathf.Sin(u*Mathf.PI);
            fish.localScale = Vector3.one * Mathf.Lerp(round.Scale, Mathf.Min(1, round.Scale), u);
            fish.position = end;
            fish.rotation = head.rotation * Quaternion.Euler(0,12*Mathf.Sin(Time.time*3),5*Mathf.Sin(Time.time*6));
        }
        bobber.position = end;
        if (ripple.enabled)
        {
            float radius = .16f + .47f * Mathf.Repeat(t * 1.7f,1);
            DrawRing(fish.position, radius);
        }
        for (int i = 0; i < line.positionCount; i++)
        {
            float u = (float)i / (line.positionCount-1);
            line.SetPosition(i,Vector3.Lerp(tip,end,u) + Vector3.down * (4 * sag * u * (1-u)));
        }
    }

    void DrawRing(Vector3 center, float radius)
    {
        center.y = waterHeight + .04f;
        for (int i = 0; i < ripple.positionCount; i++)
        {
            float a = i * 2 * Mathf.PI / ripple.positionCount;
            ripple.SetPosition(i,center + new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius);
        }
    }

    static void Swim(Transform fish, Vector3 position, Vector3 direction)
    {
        position.y += .036f * Mathf.Sin(8 * Time.time) - .04f;
        fish.position = position;
        fish.rotation = Quaternion.LookRotation(direction) * Quaternion.Euler(0,-90 + 12*Mathf.Sin(10*Time.time),0);
    }


    public void Dispose()
    {
        if (water) Object.Destroy(water.gameObject);
        if (white) Object.Destroy(white);
        if (orange) Object.Destroy(orange);
        if (bite) Object.Destroy(bite);
        if (landed) Object.Destroy(landed);
    }
}
