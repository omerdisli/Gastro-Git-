using UnityEngine;

// Ekranın sol üstünde sos sisteminin durumunu yazar. Sos çalışmazsa hangi halkanın koptuğunu gösterir.
// Sorun çözülünce bu objeyi silebilir ya da 'show' kutusunu kapatabilirsiniz.
public class SauceDebugHUD : MonoBehaviour
{
    public bool show = true;

    void OnGUI()
    {
        if (!show) return;

        float s = Screen.dpi > 0 ? Screen.dpi / 160f : 2f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));

        var plate = PlateSurface.Instance;
        var sim = SauceSimulator.Instance;
        var cust = SauceCustomizer.Instance;

        bool pressed = PointerInput.Read(out Vector2 pos, out bool began, out bool overUI);

        string matInfo = "YOK";
        if (cust != null && cust.sauceMaterial != null) matInfo = "Customizer: " + cust.sauceMaterial.name;
        else if (sim != null && sim.fallbackMaterial != null) matInfo = "Fallback: " + sim.fallbackMaterial.name;

        string t =
            "PlateSurface: " + (plate == null ? "SAHNEDE YOK" : (plate.isSet ? "hazır" : "TABAK AYARLANMADI")) + "\n" +
            "SauceSimulator: " + (sim == null ? "SAHNEDE YOK" : (sim.IsInputAllowed ? "dökme AÇIK" : "dökme KAPALI")) + "\n" +
            "Sos materyali: " + matInfo + "\n" +
            "Camera.main: " + (Camera.main == null ? "YOK (tag MainCamera olmalı)" : "var") + "\n" +
            "Kalibrasyon aktif: " + PlateCalibrator.Active + "\n" +
            "Parmak: " + (pressed ? "basılı" : "yok") + (pressed && overUI ? "  (UI ÜSTÜNDE)" : "") + "\n" +
            "Dökülen: " + (sim == null ? "-" : sim.TotalPouredMl.ToString("F1")) + " ml   " +
            "Tabakta: " + (sim == null ? "-" : sim.OnPlateMl.ToString("F1")) + " ml\n" +
            "Taşan: " + (sim == null ? "-" : sim.SpilledMl.ToString("F1")) + " ml";

        GUI.Label(new Rect(10, 10, Screen.width / s - 20, 220), t);
    }
}