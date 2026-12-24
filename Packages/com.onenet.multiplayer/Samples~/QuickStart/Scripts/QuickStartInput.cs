using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

// Works with the old Input Manager, the new Input System, or both.
public static class QuickStartInput
{
    public static bool Held(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        var control = ToControl(key);
        if (control != null) return control.isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(key);
#else
        return false;
#endif
    }

    public static bool Pressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        var control = ToControl(key);
        if (control != null) return control.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }

#if ENABLE_INPUT_SYSTEM
    private static KeyControl ToControl(KeyCode key)
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return null;

        switch (key)
        {
            case KeyCode.W: return keyboard.wKey;
            case KeyCode.A: return keyboard.aKey;
            case KeyCode.S: return keyboard.sKey;
            case KeyCode.D: return keyboard.dKey;
            case KeyCode.C: return keyboard.cKey;
            default: return null;
        }
    }
#endif
}
