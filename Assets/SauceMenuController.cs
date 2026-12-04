using UnityEngine;
using UnityEngine.UI;

public class SauceMenuController : MonoBehaviour
{
    [Header("UI Panelleri ve Bileşenler")]
    public GameObject sauceSettingsPanel; // Sağ üstteki ana panel
    public Image colorPreviewImage;

    [Header("Davranış")]
    [Tooltip("Açıkken: panel açılınca sos dökme de açılır, kapanınca kapanır.")]
    public bool pourWhenPanelOpen = true;

    void Start()
    {
        // Oyun başladığında panel kapalı başlasın
        if (sauceSettingsPanel != null)
        {
            sauceSettingsPanel.SetActive(false);
        }
    }

    // --- PANELİ AÇIP KAPATMA (TOGGLE) ---
    public void ToggleSauceMenu()
    {
        if (sauceSettingsPanel == null) return;

        bool willOpen = !sauceSettingsPanel.activeSelf;
        sauceSettingsPanel.SetActive(willOpen);

        if (SauceSimulator.Instance == null) return;

        if (willOpen)
        {
            if (pourWhenPanelOpen) SauceSimulator.Instance.SetPouring(true);
        }
        else
        {
            // Panel kapanınca sos dökme de kapansın
            SauceSimulator.Instance.CloseSaucePanel();
        }
    }

    // --- SOS DÖKME (tek mod) ---
    // Panel açılınca otomatik açılmasını istemiyorsan, bir butona bağla.
    public void SelectPourMode()
    {
        if (SauceSimulator.Instance != null)
            SauceSimulator.Instance.SetPouring(true);
    }

    // Eski buton bağlantıların bozulmasın diye bırakıldı. İkisi de artık aynı işi yapar.
    // Menüde nokta/çizgi için iki ayrı buton varsa birini silip diğerini "Sos Dök" yapabilirsin.
    public void SelectDotMode() => SelectPourMode();
    public void SelectLineMode() => SelectPourMode();

    // --- RENK DEĞİŞTİRME ---
    public void ChangeSauceColor(Color newColor)
    {
        if (colorPreviewImage != null)
            colorPreviewImage.color = newColor;

        if (SauceCustomizer.Instance != null)
        {
            SauceCustomizer.Instance.SetSauceColor(newColor);
        }
    }
}