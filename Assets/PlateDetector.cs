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

    public BackendType backend = BackendType.GPUCompute;
    public int[] targetClassIds = { 45 };
    public float confidence = 0.35f;
    public float interval = 0.4f;
    public bool flipY = true;
    public bool scanning = true;

    const int size = 640;
    Worker worker;
    RenderTexture rt;
    float timer;
    int stable;
    Vector3 lastCenter;
    float lastWidth;
    float lastHeight;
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
        Graphics.Blit(null, rt, cameraBackground.material);

        using Tensor<float> input = TextureConverter.ToTensor(rt, size, size, 3);
        worker.Schedule(input);
        using Tensor<float> output = (worker.PeekOutput() as Tensor<float>).ReadbackAndClone();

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

        float cx = output[0, 0, bestIndex] / size;
        float cy = output[0, 1, bestIndex] / size;
        float w = output[0, 2, bestIndex] / size;
        float h = output[0, 3, bestIndex] / size;
        if (flipY) cy = 1f - cy;

        if (!Hit(cx, cy, out Vector3 center) ||
            !Hit(cx - w / 2, cy, out Vector3 left) ||
            !Hit(cx + w / 2, cy, out Vector3 right) ||
            !Hit(cx, cy + h / 2, out Vector3 top) ||
            !Hit(cx, cy - h / 2, out Vector3 bottom))
        {
            stable = 0;
            return;
        }

        float realWidth = Vector3.Distance(left, right);
        float realHeight = Vector3.Distance(top, bottom);

        bool consistent = stable > 0 &&
                          Vector3.Distance(center, lastCenter) < 0.04f;
        stable = consistent ? stable + 1 : 1;
        lastCenter = center;
        lastWidth = realWidth;
        lastHeight = realHeight;

        if (stable >= 3)
        {
            var plate = PlateSurface.Instance;
            plate.center = center;

            // En-boy oranına göre tabağın şeklini dinamik belirle (Yuvarlak vs Kare/Dikdörtgen)
            float ratio = Mathf.Min(realWidth, realHeight) / Mathf.Max(realWidth, realHeight);

            if (ratio < 0.75f) // Kare veya Dikdörtgen tabak
            {
                plate.isRectangular = true;
                plate.sizeX = Mathf.Clamp(realWidth, 0.08f, 0.40f);
                plate.sizeZ = Mathf.Clamp(realHeight, 0.08f, 0.40f);
            }
            else // Yuvarlak tabak / kase
            {
                plate.isRectangular = false;
                float diameter = Mathf.Max(realWidth, realHeight);
                plate.radius = Mathf.Clamp(diameter / 2f, 0.04f, 0.20f);
            }

            plate.isSet = true;
            plate.Rebuild();
            scanning = false;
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