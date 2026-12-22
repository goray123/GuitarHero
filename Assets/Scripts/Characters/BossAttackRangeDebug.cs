using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine.InputSystem;
#endif

internal static class BossAttackRangeDebug
{
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    internal static bool Visible { get; private set; }
    private static InputAction toggle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        toggle?.Dispose();
        toggle = null;
        Visible = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        toggle = new InputAction("Toggle boss attack ranges", InputActionType.Button, "<Keyboard>/f5");
        toggle.performed += _ => Visible = !Visible;
        toggle.Enable();
    }
#else
    internal static bool Visible => false;
#endif
}
