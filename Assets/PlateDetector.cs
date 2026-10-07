using System.Collections.Generic;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class PlateDetector : MonoBehaviour
{
    public ModelAsset modelAsset;
    public ARCameraBackground cameraBackground;
    public ARRaycastManager raycastManager;

    public BackendType backend = BackendType.GPUCompute; // sorun olursa CPU dene
    public int[] targetClassIds = { 45 };  // OIV7 için "Plate" numarasını yaz; COCO için 45 = bowl
    public float confidence = 0.35f;       // düşürürsen daha kolay bulur, ama yanlış tespit artar
    public float interval = 0.4f;          // iki tarama arası (saniye)
    public bool flipY = true;              // daire dikey ters yerleşiyorsa bunu değiştir
    public bool scanning = true;

    const int size = 640;
    Worker worker;
    RenderTexture rt;
    float timer;
    int stable;
    Vector3 lastCenter;
    float lastRadius;
    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Start()
    {
        worker = new Worker(ModelLoader.Load(modelAsset), backend);
        rt = new RenderTexture(size, size, 0);
    }

    void OnDestroy()
    {
        worker?.Dispose();
        if (rt != null) rt.Release();
    }

    // "Yeniden Tara" butonu bunu çağıracak
    public void StartScan()
    {
        scanning = true;
        stable = 0;
    }

    void Update()
    {
        if (!scanning || PlateSurface.Instance == null) return;

        timer += Time.deltaTime;
        if (timer < interval) return;
        timer = 0;

        Detect();
    }

    void Detect()
    {
        // Kamera görüntüsünü kare bir dokuya aktar
        Graphics.Blit(null, rt, cameraBackground.material);

        using Tensor<float> input = TextureConverter.ToTensor(rt, size, size, 3);
        worker.Schedule(input);
        using Tensor<float> output = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone();

        // YOLOv8 çıktısı: [1, 4 + sınıf sayısı, 8400]
        int count = output.shape[2];

        float best = confidence;
        int bestIndex = -1;
        for (int i = 0; i < count; i++)
        {
            foreach (int c in targetClassIds)
            {
                float score = output[0, 4 + c, i];
                if (score > best) { best = score; bestIndex = i; }
            }
        }

        if (bestIndex < 0) { stable = 0; return; }

        // Kutu: merkez x, merkez y, genişlik, yükseklik (0-1 arası)
        float cx = output[0, 0, bestIndex] / size;
        float cy = output[0, 1, bestIndex] / size;
        float w = output[0, 2, bestIndex] / size;
        float h = output[0, 3, bestIndex] / size;
        if (flipY) cy = 1f - cy;

        // Kutunun merkezini ve dört kenar ortasını masa yüzeyine ışınla
        if (!Hit(cx, cy, out Vector3 center) ||
            !Hit(cx - w / 2, cy, out Vector3 left) ||
            !Hit(cx + w / 2, cy, out Vector3 right) ||
            !Hit(cx, cy + h / 2, out Vector3 top) ||
            !Hit(cx, cy - h / 2, out Vector3 bottom))
        {
            stable = 0;
            return;
        }

        float diameter = Mathf.Max(Vector3.Distance(left, right), Vector3.Distance(top, bottom));
        float radius = Mathf.Clamp(diameter / 2f, 0.04f, 0.30f);

        // Üst üste tutarlı sonuç gelmeli
        bool consistent = stable > 0 &&
                          Vector3.Distance(center, lastCenter) < 0.04f &&
                          Mathf.Abs(radius - lastRadius) < lastRadius * 0.25f;
        stable = consistent ? stable + 1 : 1;
        lastCenter = center;
        lastRadius = radius;

        if (stable >= 3)
        {
            var plate = PlateSurface.Instance;
            plate.center = center;
            plate.radius = radius;
            plate.isSet = true;
            plate.Rebuild();
            scanning = false; // yerleşti, taramayı durdur
        }
    }

    bool Hit(float nx, float ny, out Vector3 world)
    {
        Vector2 screen = new Vector2(nx * Screen.width, ny * Screen.height);
        if (raycastManager.Raycast(screen, hits, TrackableType.PlaneWithinInfinity))
        {
            world = hits[0].pose.position;
            return true;
        }
        world = default;
        return false;
    }
}