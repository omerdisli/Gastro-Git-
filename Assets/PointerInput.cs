using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Eski (Input.) ve yeni (Input System) girdi sistemlerinin ikisinde de çalışan tek bir okuyucu.
// Projede Active Input Handling "Input System Package (New)" ise Input.touchCount hata fırlatır
// ve Update yarıda kesilir. Sosun çalışmamasının en olası nedeni buydu.
public static class PointerInput
{
    // Parmak/fare basılıysa true döner.
    // began  : bu karede yeni basıldı mı
    // overUI : işaretçi bir UI elemanının üstünde mi
    public static bool Read(out Vector2 pos, out bool began, out bool overUI)
    {
        pos = default;
        began = false;
        overUI = false;
        var es = EventSystem.current;

#if ENABLE_INPUT_SYSTEM
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.isPressed)
        {
            var t = ts.primaryTouch;
            pos = t.position.ReadValue();
            began = t.press.wasPressedThisFrame;
            overUI = es != null && es.IsPointerOverGameObject(t.touchId.ReadValue());
            return true;
        }

        var m = Mouse.current;
        if (m != null && m.leftButton.isPressed)
        {
            pos = m.position.ReadValue();
            began = m.leftButton.wasPressedThisFrame;
            overUI = es != null && es.IsPointerOverGameObject();
            return true;
        }
        return false;
#else
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) return false;
            pos = t.position;
            began = t.phase == TouchPhase.Began;
            overUI = es != null && es.IsPointerOverGameObject(t.fingerId);
            return true;
        }

        if (Input.GetMouseButton(0))
        {
            pos = Input.mousePosition;
            began = Input.GetMouseButtonDown(0);
            overUI = es != null && es.IsPointerOverGameObject();
            return true;
        }
        return false;
#endif
    }
}