using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.IO.Ports;
using System.Globalization;
using System.Text;

public class ESPRotation : MonoBehaviour
{
    public enum AxisSource { Roll, Pitch, Yaw, None }
    public enum RotationOrder { YXZ, XYZ, ZXY, YZX, XZY, ZYX }

    [Header("Подключение к ESP32")]
    public string portName = "COM3";
    public int baudRate = 115200;

    [Header("Тест без платы (выбрать до запуска)")]
    public bool simulate;
    public Vector3 testRollPitchYaw;
    public bool testButton;
    [Range(0f, 1f)] public float testKnob;

    [Header("Настройка вращения")]
    public float smoothing = 0f;
    public bool zeroOnStart = true;
    public Key resetKey = Key.R;

    [Header("Настройка осей (крути в Play Mode, чтобы подобрать)")]
    public AxisSource unityX_Pitch = AxisSource.Pitch; // Наклон вверх/вниз
    public bool invertX = false;

    public AxisSource unityY_Yaw = AxisSource.Yaw;     // Поворот влево/вправо
    public bool invertY = false;

    public AxisSource unityZ_Roll = AxisSource.Roll;   // Скручивание вокруг своей оси
    public bool invertZ = true;

    [Tooltip("Порядок применения осей. Если крутит странно при наклонах — поменяй.")]
    public RotationOrder order = RotationOrder.YXZ;

    [Header("Режим VR (удочка в руке)")]
    [Tooltip("ВКЛ: yaw (поворот влево/вправо) выключается. Его даёт рука VR, а датчик добавляет только крен и наклон. Так нет дрейфа.")]
    public bool handMode = false;

    [Header("Настройка крутилки (потенциометра)")]
    public bool invertKnob = false;
    [Tooltip("1 для значений 0..1. Для сырых показаний укажите максимум из прошивки.")]
    [Min(0.001f)] public float knobMax = 1f;

    [Header("Данные с контроллера (только просмотр)")]
    public bool isButtonPressed;
    public bool wasButtonPressedThisFrame;
    public bool wasButtonReleasedThisFrame;
    [Range(0f, 1f)]
    public float knobValue;
    public float knobDelta;
    public bool HasKnob => hasFirstKnob;
    public Quaternion SensorRotation { get; private set; } = Quaternion.identity;
    public bool ExternalPose { get; set; }

    SerialPort serial;
    readonly StringBuilder buf = new StringBuilder();
    Quaternion initialRotation, targetLocalRot, rawRot, zeroOffset;
    bool hasSample;
    bool hasFirstKnob;
    bool simulating;

    void Awake()
    {
        initialRotation = transform.localRotation;
    }

    void OnEnable()
    {
        targetLocalRot = initialRotation;
        SensorRotation = Quaternion.identity;
        zeroOffset = Quaternion.identity;
        hasSample = hasFirstKnob = false;
        simulating = simulate;
        if (simulating) return;

        try
        {
            serial = new SerialPort(portName, baudRate);
            serial.NewLine = "\n";
            serial.ReadTimeout = 10;
            serial.DtrEnable = true;
            serial.RtsEnable = true;
            serial.Open();
            serial.DiscardInBuffer();
            Debug.Log($"[ESP] Подключено к {portName}");
        }
        catch (Exception e)
        {
            ClosePort();
            Debug.LogError($"[ESP] Ошибка открытия порта {portName}: {e.Message}");
        }
    }

    void Update()
    {
        wasButtonPressedThisFrame = false;
        wasButtonReleasedThisFrame = false;
        knobDelta = 0f;

        if (simulating)
        {
            ApplySample(testRollPitchYaw.x, testRollPitchYaw.y, testRollPitchYaw.z, testButton, testKnob);
        }
        else if (serial != null && serial.IsOpen)
        {
            try
            {
                buf.Append(serial.ReadExisting());
                string data = buf.ToString();
                int newlineIdx;
                while ((newlineIdx = data.IndexOf('\n')) >= 0)
                {
                    ParseLine(data.Substring(0, newlineIdx).Trim());
                    data = data.Substring(newlineIdx + 1);
                }
                buf.Clear();
                if (data.Length <= 512) buf.Append(data);
            }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                ClosePort();
                Debug.LogWarning($"[ESP] Ошибка чтения: {e.Message}");
            }
        }

        if (!hasSample) return;
        if (Keyboard.current != null && resetKey != Key.None && Keyboard.current[resetKey].wasPressedThisFrame)
            ReZero();

        SensorRotation = smoothing > 0f
            ? Quaternion.Slerp(SensorRotation, targetLocalRot, Time.deltaTime * smoothing)
            : targetLocalRot;
        if (!ExternalPose) transform.localRotation = initialRotation * SensorRotation;
    }

    float GetAxisValue(AxisSource source, bool invert, float roll, float pitch, float yaw)
    {
        float val = 0f;
        switch (source)
        {
            case AxisSource.Roll:  val = roll; break;
            case AxisSource.Pitch: val = pitch; break;
            case AxisSource.Yaw:   val = yaw; break;
            case AxisSource.None:  val = 0f; break;
        }
        return invert ? -val : val;
    }

    // Собираем поворот по одной оси за раз — углы не путаются между собой.
    Quaternion BuildRotation(float x, float y, float z)
    {
        Quaternion qx = Quaternion.AngleAxis(x, Vector3.right);   // pitch
        Quaternion qy = Quaternion.AngleAxis(y, Vector3.up);      // yaw
        Quaternion qz = Quaternion.AngleAxis(z, Vector3.forward); // roll

        switch (order)
        {
            case RotationOrder.YXZ: return qy * qx * qz;
            case RotationOrder.XYZ: return qx * qy * qz;
            case RotationOrder.ZXY: return qz * qx * qy;
            case RotationOrder.YZX: return qy * qz * qx;
            case RotationOrder.XZY: return qx * qz * qy;
            case RotationOrder.ZYX: return qz * qy * qx;
            default:                return qy * qx * qz;
        }
    }

    static bool ReadNumber(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !float.IsNaN(value) && !float.IsInfinity(value);
    }

    void ParseLine(string line)
    {
        if (!line.StartsWith("ROT:") && !line.StartsWith("ROD:")) return;

        string[] parts = line.Substring(4).Split(',');
        if (parts.Length < 3 || parts.Length > 5 ||
            !ReadNumber(parts[0], out float roll) ||
            !ReadNumber(parts[1], out float pitch) ||
            !ReadNumber(parts[2], out float yaw)) return;

        int button = 0;
        if (parts.Length >= 4 && (!int.TryParse(parts[3], out button) || (button != 0 && button != 1))) return;
        float? knob = null;
        if (parts.Length == 5)
        {
            if (!ReadNumber(parts[4], out float pot) || knobMax <= 0f) return;
            knob = Mathf.Clamp01(pot / knobMax);
        }
        ApplySample(roll, pitch, yaw, button == 1, knob);
    }

    void ApplySample(float roll, float pitch, float yaw, bool button, float? knob)
    {
        if (handMode) yaw = 0f;
        float x = GetAxisValue(unityX_Pitch, invertX, roll, pitch, yaw);
        float y = GetAxisValue(unityY_Yaw, invertY, roll, pitch, yaw);
        float z = GetAxisValue(unityZ_Roll, invertZ, roll, pitch, yaw);
        rawRot = BuildRotation(x, y, z);
        if (!hasSample && zeroOnStart) zeroOffset = Quaternion.Inverse(rawRot);
        hasSample = true;
        targetLocalRot = zeroOffset * rawRot;
        // At vertical, yaw and roll can both jump 180 degrees. When roll is
        // disabled, follow the calibrated direction without twisting the rod.
        if (unityZ_Roll == AxisSource.None && unityX_Pitch == AxisSource.Pitch &&
            unityY_Yaw == AxisSource.Yaw && order == RotationOrder.YXZ && !handMode)
        {
            Vector3 aim = targetLocalRot * Vector3.forward;
            targetLocalRot = Quaternion.FromToRotation(Vector3.forward, aim);
        }

        wasButtonPressedThisFrame |= button && !isButtonPressed;
        wasButtonReleasedThisFrame |= !button && isButtonPressed;
        isButtonPressed = button;

        if (!knob.HasValue) return;
        float normalized = invertKnob ? 1f - knob.Value : knob.Value;
        if (hasFirstKnob) knobDelta += normalized - knobValue;
        hasFirstKnob = true;
        knobValue = normalized;
    }

    public void ReZero()
    {
        if (!hasSample) return;
        zeroOffset = Quaternion.Inverse(rawRot);
        targetLocalRot = Quaternion.identity;
        Debug.Log("[ESP] Центр ориентации сброшен");
    }

    void OnDisable()
    {
        ClosePort();
        wasButtonPressedThisFrame = wasButtonReleasedThisFrame = false;
        knobDelta = knobValue = 0f;
    }

    void ClosePort()
    {
        isButtonPressed = false;
        buf.Clear();
        try { serial?.Dispose(); }
        catch (Exception e) { Debug.LogWarning($"[ESP] Ошибка закрытия порта: {e.Message}"); }
        serial = null;
    }
}
