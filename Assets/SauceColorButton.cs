using UnityEngine;
using UnityEngine.UI;

// Inspector'daki OnClick Color parametresi gönderemez; bu script bir renk butonuna eklenir,
// tıklanınca SauceMenuController.ChangeSauceColor(color) çağırır.
[RequireComponent(typeof(Button))]
public class SauceColorButton : MonoBehaviour
{
    public SauceMenuController menu;
    public Color color = Color.red;

    void Awake()
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            if (menu != null) menu.ChangeSauceColor(color);
        });

        var img = GetComponent<Image>();
        if (img != null) img.color = new Color(color.r, color.g, color.b, 1f);
    }
}