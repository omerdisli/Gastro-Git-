using UnityEngine;

public class SauceCustomizer : MonoBehaviour
{
    public static SauceCustomizer Instance;

    [Header("Temel Sos Materyali (çalışma anında DEĞİŞTİRİLMEZ, sadece kopyalanır)")]
    public Material sauceMaterial; // URP Lit. Saydamlık için Surface Type = Transparent olmalı

    [Header("Varsayılan Değerler")]
    public Color sauceColor = new Color(0.8f, 0.1f, 0.1f, 0.9f); // Ketçap kırmızısı
    [Range(0f, 1f)] public float smoothness = 0.6f;

    void Awake()
    {
        Instance = this;
    }

    // SauceSimulator sos yüzeyinin materyal kopyasına bu değerleri uygular.
    public void ApplyTo(Material m)
    {
        if (m == null) return;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", sauceColor); // URP
        if (m.HasProperty("_Color")) m.SetColor("_Color", sauceColor);         // Built-in
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
    }

    void Refresh()
    {
        if (SauceSimulator.Instance != null) SauceSimulator.Instance.RefreshMaterial();
    }

    // --- UI (Slider / Buton) olaylarından çağrılır; isimler eskisiyle aynı ---

    // 0 = tam şeffaf, 1 = tam opak
    public void UpdateOpacity(float value)
    {
        sauceColor.a = value;
        Refresh();
    }

    public void UpdateSmoothness(float value)
    {
        smoothness = value;
        Refresh();
    }

    // Renk değişince mevcut saydamlık korunur
    public void SetSauceColor(Color newColor)
    {
        newColor.a = sauceColor.a;
        sauceColor = newColor;
        Refresh();
    }

    // 0 = akışkan (bal/sirop), 1 = koyu (ketçap/mayonez)
    public void UpdateViscosity(float value)
    {
        if (SauceSimulator.Instance != null) SauceSimulator.Instance.SetViscosity(value);
    }
}