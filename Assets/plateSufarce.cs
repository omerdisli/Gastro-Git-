using UnityEngine;

public class PlateSurface : MonoBehaviour
{
    public static PlateSurface Instance;

    public bool isSet;
    public Vector3 center;             // tabağın merkezi (masa yüzeyinde)
    public float radius = 0.12f;       // metre
    public float thickness = 0.005f;   // tabağın dip kalınlığı (metre)
    public bool keepInsidePlate = false; // true: yemekler tabağın dışına çıkamaz
    public Material previewMaterial;

    GameObject preview;
    Mesh mesh;

    void Awake() => Instance = this;

    public bool IsInside(Vector3 p)
    {
        float dx = p.x - center.x;
        float dz = p.z - center.z;
        return isSet && (dx * dx + dz * dz) <= radius * radius;
    }

    // Noktayı tabağın içine çeker
    public Vector3 ClampInside(Vector3 p)
    {
        Vector3 d = p - center;
        d.y = 0;
        if (d.magnitude <= radius) return p;
        d = d.normalized * radius;
        return new Vector3(center.x + d.x, p.y, center.z + d.z);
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

        // Düz bir daire (disk) mesh'i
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

        // Tabak değişince sahnedeki yemekleri yeniden oturt
        foreach (var food in FindObjectsByType<DraggableFood>(FindObjectsSortMode.None))
            food.Resnap();
    }
}