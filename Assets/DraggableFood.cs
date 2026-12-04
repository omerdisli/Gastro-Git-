using UnityEngine;

public class DraggableFood : MonoBehaviour
{
    float tableY;

    public void SetOnSurface(Vector3 surfacePoint, Quaternion rotation)
    {
        var plate = PlateSurface.Instance;
        bool hasPlate = plate != null && plate.isSet;

        // Eğer tabak varsa, gelen noktayı kesinlikle tabağın içine hapset
        if (hasPlate && plate.keepInsidePlate)
        {
            surfacePoint = plate.ClampInside(surfacePoint);
        }

        tableY = surfacePoint.y;
        transform.rotation = rotation;
        transform.position = surfacePoint;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);

        // Tabağın içindeyse tabağın dip kalınlığı kadar yukarıda dur
        float targetY = surfacePoint.y;
        if (hasPlate && plate.IsInside(surfacePoint)) targetY += plate.thickness;

        transform.position = new Vector3(transform.position.x, targetY + (transform.position.y - bounds.min.y), transform.position.z);
    }

    public void MoveOnSurface(Vector3 surfacePoint)
    {
        // Sürükleme sırasında da sınırların dışına çıkmasını engellemek için doğrudan SetOnSurface çağırıyoruz
        SetOnSurface(surfacePoint, transform.rotation);
    }

    // Tabak ayarı değişince yemeği yeniden oturt
    public void Resnap()
    {
        SetOnSurface(new Vector3(transform.position.x, tableY, transform.position.z), transform.rotation);
    }
}