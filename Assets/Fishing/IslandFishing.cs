using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using CommonUsages = UnityEngine.XR.CommonUsages;
using Phase = FishingRound.Phase;

[RequireComponent(typeof(ESPRotation))]
public sealed class IslandFishing : MonoBehaviour
{
    public Transform grip, rightHand;
    public Shader tackleShader;
    public float waterHeight = .08f;
    [Header("Заброс")]
    [Min(1)] public float minDistance = 5f;
    [Min(1)] public float maxDistance = 24f;
    [Tooltip("Скорость взмаха в градусах в секунду для максимального заброса")]
    [Min(40)] public float fullSwingSpeed = 220f;
    [Min(.1f)] public float chargeTime = 1.5f;
    public Vector3 tipLocal = new Vector3(30.55f, .22f, 0);
    public Vector3 handOffset = new Vector3(.26f, -.32f, .49f);

    readonly FishingRound round = new FishingRound();
    readonly CastPower cast = new CastPower();
    ESPRotation esp;
    Camera view;
    FishingHud hud;
    FishingWater water;
    Vector3 preview;
    Vector3 castBearing = Vector3.forward;
    bool lastTrigger;
    bool waitForRelease, lostFocus, dialInitialized;
    enum CastInput { Rod, Trigger, Mouse, Space }
    CastInput source;
    float lastKnob;
    int journalIndex;
    float journalTime;

    void Start()
    {
        view = Camera.main;
        esp = GetComponent<ESPRotation>();
        if (!view || !grip || !tackleShader)
        {
            Debug.LogError("Для рыбалки нужны Main Camera, GripPoint и шейдер снасти.", this);
            enabled = false;
            return;
        }
        esp.ExternalPose = true;
        hud = new FishingHud(view);
        water = new FishingWater(round, waterHeight, tackleShader);
    }

    void LateUpdate()
    {
        var device = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        bool tracked = rightHand && device.TryGetFeatureValue(CommonUsages.isTracked, out bool ok) && ok;
        bool trigger = device.TryGetFeatureValue(CommonUsages.triggerButton, out bool down) && down;
        var keys = Keyboard.current;
        var mouse = Mouse.current;
        bool triggerPressed = trigger && !lastTrigger;
        bool mousePressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
        bool mouseHeld = mouse != null && mouse.leftButton.isPressed;
        bool spaceHeld = keys != null && keys.spaceKey.isPressed;
        bool pressed = esp.wasButtonPressedThisFrame || triggerPressed || mousePressed ||
                       (keys != null && keys.spaceKey.wasPressedThisFrame);
        bool held = esp.isButtonPressed || trigger || spaceHeld || mouseHeld;
        lastTrigger = trigger;
        bool cancel = keys != null && (keys.escapeKey.wasPressedThisFrame || keys.qKey.wasPressedThisFrame);
        if (round.State == Phase.Charging)
        {
            cancel |= (source == CastInput.Trigger && !tracked)
                      || (source == CastInput.Rod && !esp.isButtonPressed && !esp.wasButtonReleasedThisFrame)
                      || (source == CastInput.Mouse && mouse == null)
                      || (source == CastInput.Space && keys == null);
        }
        if (cancel || lostFocus || waitForRelease)
        {
            if (cancel || (lostFocus && round.State == Phase.Charging)) round.ResetCast();
            waitForRelease = held || lostFocus;
            pressed = held = false;
        }
        float axis = keys == null ? 0 : (keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0);
        bool turned = esp.HasKnob && dialInitialized && Mathf.Abs(esp.knobValue - lastKnob) > .012f;
        if (turned || !dialInitialized) lastKnob = esp.knobValue;
        dialInitialized = esp.HasKnob;
        bool useDial = !esp.simulate || source == CastInput.Rod || esp.wasButtonPressedThisFrame
                       || (round.State == Phase.Fight && (turned || round.Fight.KnobMode));
        float? knob = useDial && esp.HasKnob ? esp.knobValue : (float?)null;
        Transform head = view.transform;
        var heading = Quaternion.Euler(0,head.eulerAngles.y,0);
        Vector3 hand = tracked ? rightHand.position : head.position + heading * handOffset;
        Quaternion basis = tracked && (esp.handMode || esp.simulate) ? rightHand.rotation : heading;
        Quaternion pose = basis * esp.SensorRotation;
        // Keep the same base orientation for the aiming ray and the visible rod.
        bool sensorAim = !esp.simulate && !esp.handMode;
        Quaternion rodPose = sensorAim ? pose : pose * Quaternion.Euler(-14, -8, 0);
        Vector3 direction = rodPose * Vector3.forward;
        // Keep the angle continuous when the tip passes above the player's head.
        Vector3 localAim = Quaternion.Inverse(heading) * direction;
        // Test before normalizing. Near vertical or behind the player the
        // backswing has no reliable forward bearing. Track even before button-down.
        Vector3 flat = new Vector3(localAim.x, 0, localAim.z);
        if (flat.z > 0 && flat.sqrMagnitude >= .25f)
            castBearing = flat.normalized;
        float elevation = Mathf.Atan2(localAim.y, localAim.z) * Mathf.Rad2Deg;
        Phase previous = round.State;
        bool begin = round.CanCast && pressed;
        if (begin)
        {
            source = esp.wasButtonPressedThisFrame ? CastInput.Rod : triggerPressed ? CastInput.Trigger
                     : mousePressed ? CastInput.Mouse : CastInput.Space;
            cast.Begin(source == CastInput.Rod || source == CastInput.Trigger, elevation);
        }
        if (begin || previous == Phase.Charging)
        {
            float power = cast.Sample(Time.deltaTime, elevation, fullSwingSpeed, chargeTime);
            float distance = Mathf.Lerp(minDistance, Mathf.Max(minDistance, maxDistance), power);
            Vector3 aim = sensorAim ? heading * castBearing : Vector3.ProjectOnPlane(direction, Vector3.up).normalized;
            if (aim.sqrMagnitude < .1f) aim = heading * Vector3.forward;
            Vector3 origin = sensorAim && source == CastInput.Rod ? hand : head.position;
            Vector3 endpoint = Vector3.ProjectOnPlane(origin, Vector3.up) + aim * distance;
            preview = endpoint + Vector3.up * waterHeight;
            bool released = source switch
            {
                CastInput.Rod => !esp.isButtonPressed,
                CastInput.Trigger => !trigger,
                CastInput.Mouse => !mouseHeld,
                _ => !spaceHeld
            };
            if (released && cast.Motion && power < .025f) round.ResetCast();
            else round.Aim(power, distance, released, FishingGrounds.Locate(endpoint.x,endpoint.z));
        }
        else if (!lostFocus) round.Tick(Time.deltaTime, pressed, held, axis, knob);

        float swing = 0;
        if (!cast.Motion && round.State == Phase.Charging) swing = 32 * round.Power;
        if (!cast.Motion && round.State == Phase.Flight)
            swing = Mathf.Lerp(32 * round.Power, 0, round.Elapsed / .18f);
        float pull = round.State == Phase.Fight ? 6 + 3 * Mathf.Sin(Time.time * 9) : 0;
        // The imported rod points along local +X. Rotate around its handle.
        transform.rotation = rodPose * Quaternion.Euler(-swing - pull, 0, 0) * Quaternion.Euler(0,-90,0);
        transform.position = hand - transform.TransformVector(grip.localPosition);
        Vector3 tip = transform.TransformPoint(tipLocal);

        UpdateJournal(turned, mouse);
        int page = journalTime > 0 ? journalIndex : -1;
        water.Draw(previous, tip, head, preview, page);
        hud.Draw(round, cast.Motion, page);
    }

    void UpdateJournal(bool turned, Mouse mouse)
    {
        if (round.State != Phase.Ready || lostFocus)
        {
            journalTime = 0;
            return;
        }
        journalTime -= Time.deltaTime;
        float scroll = mouse != null ? mouse.scroll.ReadValue().y : 0;
        if (turned)
        {
            journalIndex = Mathf.Min(FishingGrounds.Kinds.Length - 1, (int)(esp.knobValue * FishingGrounds.Kinds.Length));
            journalTime = 4;
        }
        else if (scroll != 0)
        {
            if (journalTime <= 0) journalIndex = 0;
            else journalIndex = (journalIndex + (scroll > 0 ? 1 : -1) + FishingGrounds.Kinds.Length) % FishingGrounds.Kinds.Length;
            journalTime = 4;
        }
    }

    void OnApplicationFocus(bool focused)
    {
        lostFocus = !focused;
        if (focused) return;
        waitForRelease = true;
        if (round.State == Phase.Charging) round.ResetCast();
    }

    void OnDisable()
    {
        round.ResetCast();
        water?.SetVisible(false);
        hud?.SetVisible(false);
        if (esp) esp.ExternalPose = false;
    }

    void OnEnable()
    {
        castBearing = Vector3.forward;
        if (water == null) return;
        water.SetVisible(true);
        hud.SetVisible(true);
        esp.ExternalPose = true;
        waitForRelease = true;
        lostFocus = !Application.isFocused;
    }

    void OnDestroy()
    {
        if (esp) esp.ExternalPose = false;
        hud?.Dispose();
        water?.Dispose();
    }
}
