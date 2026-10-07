using UnityEngine;

public class DraggableFood : MonoBehaviour
{
    float tableY;

    public void SetOnSurface(Vector3 surfacePoint, Quaternion rotation)
    {
        var plate = PlateSurface.Instance;
        bool hasPlate = plate != null && plate.isSet;

        if (hasPlate && plate.keepInsidePlate)
            surfacePoint = plate.ClampInside(surfacePoint);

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

        transform.position += Vector3.up * (targetY - bounds.min.y);
    }

    public void MoveOnSurface(Vector3 surfacePoint)
    {
        SetOnSurface(surfacePoint, transform.rotation);
    }

    // Tabak ayarı değişince yemeği yeniden oturt
    public void Resnap()
    {
        SetOnSurface(new Vector3(transform.position.x, tableY, transform.position.z), transform.rotation);
    }
}