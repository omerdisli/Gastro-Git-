using UnityEngine;

// NOT: Dosya adı sınıf adıyla birebir aynı olmalı: PlateSurface.cs
public class PlateSurface : MonoBehaviour
{
    public static PlateSurface Instance;

    public bool isSet;
    public Vector3 center;             // tabağın merkezi (masa seviyesi)
    public float radius = 0.12f;       // yuvarlak tabaklar için yarıçap
    public float sizeX = 0.24f;        // kare/dikdörtgen tabaklar için genişlik
    public float sizeZ = 0.24f;        // kare/dikdörtgen tabaklar için derinlik
    public bool isRectangular = false; // tabağın şekil tipi
    public float thickness = 0.005f;
    public bool keepInsidePlate = true;
    public Material previewMaterial;

    GameObject preview;
    Mesh mesh;

    void Awake() => Instance = this;

    // Tabağın üst yüzeyinin yüksekliği: sos ve yemekler bu seviyede durur
    public float SurfaceY => center.y + thickness;

    public bool IsInside(Vector3 p)
    {
        if (!isSet) return false;

        float dx = p.x - center.x;
        float dz = p.z - center.z;

        if (isRectangular)
            return Mathf.Abs(dx) <= sizeX / 2f && Mathf.Abs(dz) <= sizeZ / 2f;

        return (dx * dx + dz * dz) <= radius * radius;
    }

    // Noktayı tabağın formuna göre içinde tutar
    public Vector3 ClampInside(Vector3 p)
    {
        Vector3 d = p - center;
        d.y = 0;

        if (isRectangular)
        {
            float clampedX = Mathf.Clamp(d.x, -sizeX / 2f, sizeX / 2f);
            float clampedZ = Mathf.Clamp(d.z, -sizeZ / 2f, sizeZ / 2f);
            return new Vector3(center.x + clampedX, p.y, center.z + clampedZ);
        }

        if (d.magnitude <= radius) return p;
        d = d.normalized * radius;
        return new Vector3(center.x + d.x, p.y, center.z + d.z);
    }

    // YENİ: p noktasından tabak kenarına olan en kısa mesafe.
    // Sosun taşmadan en fazla ne kadar büyüyebileceğini hesaplamak için kullanılır.
    public float MaxRadiusAt(Vector3 p)
    {
        if (!isSet) return 0f;

        if (isRectangular)
        {
            float rx = sizeX / 2f - Mathf.Abs(p.x - center.x);
            float rz = sizeZ / 2f - Mathf.Abs(p.z - center.z);
            return Mathf.Max(0f, Mathf.Min(rx, rz));
        }

        float dist = new Vector2(p.x - center.x, p.z - center.z).magnitude;
        return Mathf.Max(0f, radius - dist);
    }

    // YENİ: Ekrandaki bir noktadan, tabağın bulunduğu yatay düzleme ışın atar.
    // AR düzlemlerine (ARPlane) bağımlı değildir; düzlemler kapatılsa/silinse de çalışır.
    // Dönen nokta MASA seviyesindedir (y = center.y).
    public bool RaycastScreen(Camera cam, Vector2 screenPos, out Vector3 point)
    {
        point = default;
        if (!isSet || cam == null) return false;

        var table = new Plane(Vector3.up, center);
        Ray ray = cam.ScreenPointToRay(screenPos);
        if (!table.Raycast(ray, out float enter)) return false;

        point = ray.GetPoint(enter);
        return true;
    }

    public void Rebuild()
    {
        if (preview == null)
        {
            preview = new GameObject("PlatePreview");
            preview.AddComponent<MeshFilter>();
            preview.AddComponent<MeshRenderer>().material = previewMaterial;
            mesh = new Mesh();
            preview.GetComponent<MeshFilter>().mesh = mesh;
        }

        preview.transform.position = center;

        if (isRectangular)
        {
            var verts = new Vector3[4];
            verts[0] = new Vector3(-sizeX / 2f, 0.001f, -sizeZ / 2f);
            verts[1] = new Vector3(sizeX / 2f, 0.001f, -sizeZ / 2f);
            verts[2] = new Vector3(sizeX / 2f, 0.001f, sizeZ / 2f);
            verts[3] = new Vector3(-sizeX / 2f, 0.001f, sizeZ / 2f);

            var tris = new int[] { 0, 2, 1, 0, 3, 2 };

            mesh.Clear();
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
        }
        else
        {
            int seg = 48;
            var verts = new Vector3[seg + 1];
            var tris = new int[seg * 3];

            verts[0] = new Vector3(0, 0.001f, 0);
            for (int s = 0; s < seg; s++)
            {
                float a = s * Mathf.PI * 2f / seg;
                verts[s + 1] = new Vector3(Mathf.Cos(a) * radius, 0.001f, Mathf.Sin(a) * radius);
            }

            for (int s = 0; s < seg; s++)
            {
                tris[s * 3] = 0;
                tris[s * 3 + 1] = (s + 1) % seg + 1;
                tris[s * 3 + 2] = s + 1;
            }

            mesh.Clear();
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
        }

        foreach (var food in FindObjectsByType<DraggableFood>(FindObjectsSortMode.None))
            food.Resnap();
    }
}