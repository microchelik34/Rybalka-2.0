using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(CharacterController))]
public sealed class IslandMovement : MonoBehaviour
{
    public Transform head;
    public GameObject xrLocomotion;
    public Collider island;
    public float speed = 3.2f;
    public float sensitivity = .14f;
    public float shoreRadius = 11.5f;

    CharacterController body;
    float pitch;

    void Awake()
    {
        body = GetComponent<CharacterController>();
    }

    void Update()
    {
        bool vr = XRSettings.isDeviceActive;
        if (xrLocomotion.activeSelf != vr)
        {
            head.localRotation = Quaternion.identity;
            xrLocomotion.SetActive(vr);
        }
        if (vr) return;

        var mouse = Mouse.current;
        if (mouse != null && mouse.rightButton.isPressed)
        {
            Vector2 look = mouse.delta.ReadValue() * sensitivity;
            transform.Rotate(0, look.x, 0);
            pitch = Mathf.Clamp(pitch - look.y, -70, 70);
        }

        var keys = Keyboard.current;
        Vector3 input = Vector3.zero;
        float pace = speed;
        if (keys != null)
        {
            input.x = Down(keys.dKey) - Down(keys.aKey);
            input.z = Down(keys.wKey) - Down(keys.sKey);
            if (keys.leftShiftKey.isPressed) pace *= 1.65f;
        }
        Vector3 step = transform.TransformDirection(Vector3.ClampMagnitude(input, 1)) * (pace * Time.deltaTime);
        Vector3 center = island.bounds.center;
        center.y = transform.position.y;
        Vector3 offset = transform.position - center;
        step = Vector3.ClampMagnitude(offset + step, shoreRadius) - offset;
        // Follow the curved beach, including downhill steps at running speed.
        step.y = -Mathf.Max(3, pace) * Time.deltaTime;
        body.Move(step);
    }

    static int Down(UnityEngine.InputSystem.Controls.KeyControl key)
        => key.isPressed || key.wasPressedThisFrame ? 1 : 0;

    void LateUpdate()
    {
        if (!XRSettings.isDeviceActive) head.localRotation = Quaternion.Euler(pitch, 0, 0);
    }
}
