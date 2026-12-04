using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Tabağın üzerine yatay bir ızgara koyar. Her hücre iki bilgi tutar:
//   ground[i] : o hücrede yemeğin (varsa) tabaktan yüksekliği  -> yemeklerden otomatik okunur
//   h[i]      : o hücredeki sos kalınlığı
// Sos yüzeyi = ground + h. Sos, yüzey farkına göre komşu hücrelere akar; bu yüzden
// yemeğin üstüne dökülen sos yemeğin şeklini alır, yemeğin kenarından süzülür, yemek sosun üstüne
// konursa sos yemeğin çevresine itilir.
public class SauceSimulator : MonoBehaviour
{
    public static SauceSimulator Instance;

    [Header("Izgara")]
    [Range(32, 192)] public int resolution = 96;      // 12 cm tabakta ~2.5 mm hücre

    [Header("Dökme")]
    public float pourRateMl = 5f;                     // saniyede dökülen sos (ml)
    public float nozzleRadius = 0.008f;               // şişe ağzı yarıçapı (metre)

    [Header("Sos Özellikleri")]
    [Range(0f, 1f)] public float viscosity = 0.6f;    // 0 = sıvı (bal/sirop), 1 = koyu (ketçap/mayonez)
    public float minYieldSlope = 0.02f;               // akışkan sosun durabildiği en dik eğim
    public float maxYieldSlope = 0.8f;                // koyu sosun durabildiği en dik eğim
    public float maxFluidity = 0.15f;                 // akışkan sosun adım başına akış katsayısı (0.2'yi geçmeyin)
    public float minFluidity = 0.03f;                 // koyu sosun adım başına akış katsayısı
    [Tooltip("Akışı sürükleyen yükseklik farkı en fazla bu kadar hücre boyu sayılır. Sosun yemek duvarından aniden boşalmasını engeller.")]
    public float maxFlowSlope = 2.5f;

    [Header("Yemekler")]
    [Tooltip("En uzun yemeğin tabaktan yüksekliği (m). Işınlar bu yükseklikten aşağı atılır.")]
    public float maxFoodHeight = 0.15f;
    [Tooltip("Yemekler hareket ettiyse yüzeyin yeniden okunma aralığı (sn)")]
    public float groundRefreshInterval = 0.15f;

    [Header("Simülasyon")]
    public int stepsPerSecond = 60;
    public int maxStepsPerFrame = 4;
    public float surfaceLift = 0.0006f;               // yemek/tabak ile z-fighting olmasın
    public float visibleThreshold = 0.0001f;          // 0.1 mm'den ince sos çizilmez
    public float wallTolerance = 0.003f;              // sos olmayan yemek duvarlarını sos rengiyle boyama

    [Header("Yedek Materyal (SauceCustomizer yoksa)")]
    public Material fallbackMaterial;

    // --- Durum ---
    bool pourEnabled;
    bool touchOwned;   // dokunuş UI üzerinde başlamadıysa true
    Camera cam;

    int n;
    float cell, cellArea, half;
    float originX, originZ;
    float[] h;        // sos yüksekliği (m)
    float[] ground;   // yemek yüksekliği (m), tabak yüzeyine göre
    float[] delta;
    bool[] inside;    // hücre merkezi tabağın içinde mi

    Vector3[] verts, normals;
    readonly List<int> tris = new List<int>();
    GameObject surfaceObj;
    Mesh mesh;
    Material surfaceMat;

    float acc;
    bool sleeping = true;
    int idleSteps;
    bool dirty;
    bool gridBuilt;

    bool hasLast;
    Vector3 lastPoint;

    // Hacimler (m3)
    float totalPoured, spilled, discarded, onPlate;

    // Tabak değişti mi kontrolü
    Vector3 sigCenter;
    float sigRadius, sigX, sigZ;
    bool sigRect;

    // Yemekler
    readonly List<GameObject> plateItems = new List<GameObject>();
    readonly HashSet<Collider> foodColliders = new HashSet<Collider>();
    readonly RaycastHit[] rayHits = new RaycastHit[16];
    readonly List<int> displacedCells = new List<int>();
    readonly HashSet<int> borderSet = new HashSet<int>();
    int itemsSig;
    bool groundForce;
    float groundTimer;
    bool hasGroundRect;
    int gMinX, gMaxX, gMinZ, gMaxZ;
    const float CoverThreshold = 0.002f; // zemin 2 mm'den fazla yükselirse hücre "kapandı" sayılır

    struct Snapshot { public float[] h; public float poured, spilled; }
    readonly List<Snapshot> undoStack = new List<Snapshot>();
    const int MaxUndo = 8;

    static readonly int[] DX = { 1, -1, 0, 0 };
    static readonly int[] DZ = { 0, 0, 1, -1 };

    // --- Dışarıya açılanlar ---
    public bool IsInputAllowed => pourEnabled;
    public float TotalPouredMl => totalPoured * 1e6f;
    public float SpilledMl => spilled * 1e6f;       // tabaktan taşan (israf)
    public float DiscardedMl => discarded * 1e6f;   // "temizle" ile atılan (israf)
    public float OnPlateMl => onPlate * 1e6f;       // şu an tabakta duran

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (surfaceMat != null) Destroy(surfaceMat);
        if (mesh != null) Destroy(mesh);
    }

    // =====================================================================
    //  UI'DAN ÇAĞRILANLAR
    // =====================================================================

    public void SetPouring(bool on)
    {
        pourEnabled = on;
        if (on) PlateCalibrator.Active = false; // sos dökerken dokunuşlar tabağı yeniden konumlamasın
        if (!on) { hasLast = false; touchOwned = false; }
    }

    public void TogglePouring() => SetPouring(!pourEnabled);
    public void OpenSaucePanel() => SetPouring(true);
    public void CloseSaucePanel() => SetPouring(false);

    public void SetViscosity(float value) => viscosity = Mathf.Clamp01(value);

    // Tabaktaki yemekleri kaydet (sos bunların şeklini alır, ClearPlate bunları siler).
    // Sahnede oluşmuş nesneyi ver, prefab asset'ini değil.
    public void RegisterItemToPlate(GameObject item)
    {
        if (item != null && !plateItems.Contains(item))
        {
            plateItems.Add(item);
            groundForce = true;
        }
    }

    public void UndoLastSauce()
    {
        if (h == null || undoStack.Count == 0) return;

        Snapshot s = undoStack[undoStack.Count - 1];
        undoStack.RemoveAt(undoStack.Count - 1);

        System.Array.Copy(s.h, h, h.Length);
        totalPoured = s.poured;
        spilled = s.spilled;

        hasLast = false;
        Wake();
    }

    public void ClearPlate()
    {
        foreach (GameObject item in plateItems)
            if (item != null) Destroy(item);
        plateItems.Clear();
        groundForce = true;

        if (h != null)
        {
            discarded += SumHeight() * cellArea;
            System.Array.Clear(h, 0, h.Length);
        }

        undoStack.Clear();
        hasLast = false;
        Wake();
    }

    // Renk / saydamlık / parlaklık değişince SauceCustomizer çağırır.
    public void RefreshMaterial()
    {
        if (surfaceObj == null) return;

        var cust = SauceCustomizer.Instance;
        Material baseMat = (cust != null && cust.sauceMaterial != null) ? cust.sauceMaterial : fallbackMaterial;
        if (baseMat == null)
        {
            Debug.LogWarning("SauceSimulator: sos materyali yok. SauceCustomizer.sauceMaterial ya da fallbackMaterial atayın.");
            return;
        }

        if (surfaceMat == null || surfaceMat.shader != baseMat.shader)
        {
            if (surfaceMat != null) Destroy(surfaceMat);
            surfaceMat = new Material(baseMat);
        }

        if (cust != null) cust.ApplyTo(surfaceMat);
        surfaceObj.GetComponent<MeshRenderer>().sharedMaterial = surfaceMat;
    }

    // =====================================================================
    //  ANA DÖNGÜ
    // =====================================================================

    void Update()
    {
        var plate = PlateSurface.Instance;
        if (plate == null || !plate.isSet) return;

        if (!gridBuilt || PlateChanged(plate)) BuildGrid(plate);

        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        // Yemekler hareket ettiyse zemin yüksekliğini yeniden oku
        groundTimer += dt;
        if (groundTimer >= groundRefreshInterval)
        {
            groundTimer = 0f;
            if (ItemsChanged())
            {
                RefreshGround(plate);
                Wake();
            }
        }

        if (HandlePouring(plate, dt)) Wake();

        if (!sleeping)
        {
            acc += dt;
            float fixedDt = 1f / stepsPerSecond;
            int steps = 0;
            while (acc >= fixedDt && steps < maxStepsPerFrame)
            {
                Step();
                acc -= fixedDt;
                steps++;
            }
            if (steps >= maxStepsPerFrame) acc = 0f;
            dirty = true;
        }

        if (dirty)
        {
            UpdateMesh();
            dirty = false;
        }
    }

    void Wake()
    {
        sleeping = false;
        idleSteps = 0;
        dirty = true;
    }

    // =====================================================================
    //  GİRDİ VE DÖKME
    // =====================================================================

    bool HandlePouring(PlateSurface plate, float dt)
    {
        if (!pourEnabled || !PointerInput.Read(out Vector2 pos, out bool began, out bool overUI))
        {
            hasLast = false;
            touchOwned = false;
            return false;
        }

        // UI üzerinde başlayan dokunuş sos dökmez
        if (began) touchOwned = !overUI;
        if (!touchOwned || overUI)
        {
            hasLast = false;
            return false;
        }

        if (!TryGetPourPoint(plate, pos, out Vector3 tp))
        {
            hasLast = false; // şişe tabağın dışına çıktı: dökme durur
            return false;
        }

        if (!hasLast) PushUndo(); // yeni bir dökme hareketi başlıyor

        Vector3 p = new Vector3(tp.x, 0f, tp.z);
        float volume = pourRateMl * 1e-6f * dt;

        // Hızlı hareket edince aynı hacim daha uzun bir yola yayılır => doğal olarak daha ince çizgi
        if (hasLast) PourAlong(lastPoint, p, volume);
        else AddVolume(p, volume);

        lastPoint = p;
        hasLast = true;
        totalPoured += volume;
        return true;
    }

    // Parmağın altındaki noktayı bulur. Önce yemeğe çarpıyor mu bakar (sos yemeğin üstüne düşsün),
    // çarpmıyorsa tabak düzlemini kullanır.
    bool TryGetPourPoint(PlateSurface plate, Vector2 screenPos, out Vector3 point)
    {
        point = default;
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(screenPos);

        if (plateItems.Count > 0)
        {
            int c = Physics.RaycastNonAlloc(ray, rayHits, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            for (int k = 0; k < c; k++)
            {
                if (rayHits[k].collider.GetComponentInParent<DraggableFood>() == null) continue;
                if (rayHits[k].distance < best)
                {
                    best = rayHits[k].distance;
                    point = rayHits[k].point;
                    found = true;
                }
            }
            if (found) return plate.IsInside(point);
        }

        return plate.RaycastScreen(cam, screenPos, out point) && plate.IsInside(point);
    }

    void PourAlong(Vector3 a, Vector3 b, float volume)
    {
        float len = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        float spacing = Mathf.Max(cell, nozzleRadius * 0.5f);
        int count = Mathf.Max(1, Mathf.CeilToInt(len / spacing));
        float each = volume / count;

        for (int s = 1; s <= count; s++)
            AddVolume(Vector3.Lerp(a, b, s / (float)count), each);
    }

    // Hacmi, nokta etrafındaki hücrelere yumuşak (merkezde yoğun) dağıtır.
    void AddVolume(Vector3 w, float volume)
    {
        float r = Mathf.Max(nozzleRadius, cell * 1.5f);
        float r2 = r * r;
        int cr = Mathf.CeilToInt(r / cell);
        int cx = Mathf.RoundToInt((w.x - originX) / cell);
        int cz = Mathf.RoundToInt((w.z - originZ) / cell);

        float sumW = 0f;
        for (int dz = -cr; dz <= cr; dz++)
            for (int dx = -cr; dx <= cr; dx++)
                sumW += Weight(cx + dx, cz + dz, w, r2);

        if (sumW <= 0f) return;

        float scale = volume / (sumW * cellArea);
        for (int dz = -cr; dz <= cr; dz++)
        {
            for (int dx = -cr; dx <= cr; dx++)
            {
                float wgt = Weight(cx + dx, cz + dz, w, r2);
                if (wgt > 0f) h[(cz + dz) * n + (cx + dx)] += wgt * scale;
            }
        }
    }

    float Weight(int x, int z, Vector3 w, float r2)
    {
        if (x < 0 || z < 0 || x >= n || z >= n) return 0f;
        if (!inside[z * n + x]) return 0f;

        float dx = originX + x * cell - w.x;
        float dz = originZ + z * cell - w.z;
        float d2 = dx * dx + dz * dz;
        if (d2 >= r2) return 0f;

        float t = 1f - d2 / r2;
        return t * t;
    }

    // =====================================================================
    //  YEMEKLER -> ZEMİN YÜKSEKLİĞİ
    // =====================================================================

    bool ItemsChanged()
    {
        var hc = new System.HashCode();
        hc.Add(plateItems.Count);
        foreach (GameObject it in plateItems)
        {
            if (it == null) continue;
            Transform t = it.transform;
            hc.Add(t.position);
            hc.Add(t.rotation);
            hc.Add(t.lossyScale);
        }

        int sig = hc.ToHashCode();
        if (!groundForce && sig == itemsSig) return false;

        itemsSig = sig;
        groundForce = false;
        return true;
    }

    // Yemeklerin collider'larına yukarıdan ışın atarak her hücrenin zemin yüksekliğini bulur.
    // Sadece yemeklerin kapladığı bölge (ve önceki bölge) taranır, bu yüzden ucuzdur.
    // Yemeğin altında kalan sos silinmez: yemeğin çevresine itilir.
    void RefreshGround(PlateSurface plate)
    {
        Physics.SyncTransforms(); // taşınan collider'lar güncel konumda olsun
        plateItems.RemoveAll(o => o == null);
        foodColliders.Clear();

        int iMinX = n, iMaxX = -1, iMinZ = n, iMaxZ = -1;
        foreach (GameObject item in plateItems)
        {
            foreach (Collider col in item.GetComponentsInChildren<Collider>())
            {
                if (!col.enabled || col.isTrigger) continue;
                foodColliders.Add(col);

                Bounds b = col.bounds;
                iMinX = Mathf.Min(iMinX, Mathf.FloorToInt((b.min.x - originX) / cell) - 1);
                iMaxX = Mathf.Max(iMaxX, Mathf.CeilToInt((b.max.x - originX) / cell) + 1);
                iMinZ = Mathf.Min(iMinZ, Mathf.FloorToInt((b.min.z - originZ) / cell) - 1);
                iMaxZ = Mathf.Max(iMaxZ, Mathf.CeilToInt((b.max.z - originZ) / cell) + 1);
            }
        }

        iMinX = Mathf.Clamp(iMinX, 0, n - 1); iMaxX = Mathf.Clamp(iMaxX, -1, n - 1);
        iMinZ = Mathf.Clamp(iMinZ, 0, n - 1); iMaxZ = Mathf.Clamp(iMaxZ, -1, n - 1);
        bool hasItems = foodColliders.Count > 0 && iMinX <= iMaxX && iMinZ <= iMaxZ;

        // Taranacak bölge = şimdiki yemek bölgesi + önceki yemek bölgesi (eski yüksekler sıfırlansın)
        int minX = hasItems ? iMinX : n, maxX = hasItems ? iMaxX : -1;
        int minZ = hasItems ? iMinZ : n, maxZ = hasItems ? iMaxZ : -1;
        if (hasGroundRect)
        {
            minX = Mathf.Min(minX, gMinX); maxX = Mathf.Max(maxX, gMaxX);
            minZ = Mathf.Min(minZ, gMinZ); maxZ = Mathf.Max(maxZ, gMaxZ);
        }

        if (minX > maxX || minZ > maxZ)
        {
            hasGroundRect = false;
            return;
        }

        float baseY = plate.SurfaceY;
        float rayTop = baseY + maxFoodHeight;
        float rayLen = maxFoodHeight + 0.01f;

        displacedCells.Clear();
        float displaced = 0f;

        for (int z = minZ; z <= maxZ; z++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                int i = z * n + x;
                float g = 0f;

                if (hasItems)
                {
                    Vector3 o = new Vector3(originX + x * cell, rayTop, originZ + z * cell);
                    int c = Physics.RaycastNonAlloc(o, Vector3.down, rayHits, rayLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    float best = float.MinValue;
                    for (int k = 0; k < c; k++)
                    {
                        if (!foodColliders.Contains(rayHits[k].collider)) continue;
                        if (rayHits[k].point.y > best) best = rayHits[k].point.y;
                    }
                    if (best > baseY + 0.0005f) g = best - baseY;
                }

                // Hücre yeni yemekle kapandıysa içindeki sos sıkışıp dışarı çıkar
                if (g - ground[i] > CoverThreshold && h[i] > 0f)
                {
                    displaced += h[i] * cellArea;
                    h[i] = 0f;
                    displacedCells.Add(i);
                }

                ground[i] = g;
            }
        }

        if (displaced > 0f)
        {
            borderSet.Clear();
            foreach (int i in displacedCells)
            {
                int x = i % n, z = i / n;
                for (int dir = 0; dir < 4; dir++)
                {
                    int nx = x + DX[dir], nz = z + DZ[dir];
                    if (nx < 0 || nz < 0 || nx >= n || nz >= n) continue;
                    int j = nz * n + nx;
                    if (!inside[j] || ground[j] > CoverThreshold) continue;
                    borderSet.Add(j);
                }
            }

            if (borderSet.Count > 0)
            {
                float add = displaced / borderSet.Count / cellArea;
                foreach (int j in borderSet) h[j] += add;
            }
            else
            {
                discarded += displaced; // her yer yemekle kapalı: sos israf sayılır
            }
        }

        hasGroundRect = hasItems;
        if (hasItems) { gMinX = iMinX; gMaxX = iMaxX; gMinZ = iMinZ; gMaxZ = iMaxZ; }
    }

    // =====================================================================
    //  AKIŞ SİMÜLASYONU
    // =====================================================================
    // Komşu iki hücrenin yüzey (zemin + sos) yükseklik farkı "akma eşiğini" aşarsa, fazlalığın bir kısmı
    // yüksek hücreden alçak hücreye akar. Koyu sosta eşik yüksek (şekil korunur),
    // akışkan sosta eşik düşük (hızla yayılır). Toplam hacim korunur.

    void Step()
    {
        float yield = Mathf.Lerp(minYieldSlope, maxYieldSlope, viscosity) * cell;
        float k = Mathf.Lerp(maxFluidity, minFluidity, viscosity);

        System.Array.Clear(delta, 0, delta.Length);
        float moved = 0f;

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                if (!inside[i]) continue;

                for (int dir = 0; dir < 4; dir++)
                {
                    int nx = x + DX[dir], nz = z + DZ[dir];
                    bool inBounds = nx >= 0 && nz >= 0 && nx < n && nz < n;
                    int j = inBounds ? nz * n + nx : -1;

                    if (j >= 0 && inside[j])
                    {
                        if (j < i) continue; // iç hücre çifti yalnızca bir kez işlenir
                        moved += Exchange(i, j, yield, k);
                    }
                    else
                    {
                        moved += Overflow(i, yield, k); // komşu tabak dışı: sos taşar
                    }
                }
            }
        }

        for (int i = 0; i < h.Length; i++)
        {
            float v = h[i] + delta[i];
            h[i] = v > 0f ? v : 0f;
        }

        if (moved < 1e-6f)
        {
            if (++idleSteps >= 30) sleeping = true;
        }
        else
        {
            idleSteps = 0;
        }
    }

    float Exchange(int i, int j, float yield, float k)
    {
        float diff = (ground[i] + h[i]) - (ground[j] + h[j]);
        float drive = Mathf.Min(Mathf.Abs(diff), maxFlowSlope * cell);
        float excess = drive - yield;
        if (excess <= 0f) return 0f;

        int src = diff > 0f ? i : j;
        int dst = diff > 0f ? j : i;

        // Bir hücrenin 4 komşuya toplam çıkışı kendi hacmini aşamaz (negatif yükseklik olmaz)
        float flux = Mathf.Min(k * excess, h[src] * 0.25f);
        if (flux <= 0f) return 0f;

        delta[src] -= flux;
        delta[dst] += flux;
        return flux;
    }

    float Overflow(int i, float yield, float k)
    {
        float excess = h[i] - yield;
        if (excess <= 0f) return 0f;

        float flux = Mathf.Min(k * excess, h[i] * 0.25f);
        if (flux <= 0f) return 0f;

        delta[i] -= flux;
        spilled += flux * cellArea;
        return flux;
    }

    // =====================================================================
    //  GÖRSEL (MESH)
    // =====================================================================

    void UpdateMesh()
    {
        float sum = 0f;

        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int i = z * n + x;
                sum += h[i];

                verts[i] = new Vector3(-half + x * cell, ground[i] + h[i] + surfaceLift, -half + z * cell);

                float sl = Surface(x - 1, z);
                float sr = Surface(x + 1, z);
                float sd = Surface(x, z - 1);
                float su = Surface(x, z + 1);
                normals[i] = new Vector3(sl - sr, 2f * cell, sd - su).normalized;
            }
        }

        onPlate = sum * cellArea;

        // Sadece içinde sos olan kareleri çiz
        tris.Clear();
        for (int z = 0; z < n - 1; z++)
        {
            for (int x = 0; x < n - 1; x++)
            {
                int i = z * n + x;
                if (!QuadVisible(i, i + 1, i + n, i + n + 1)) continue;

                tris.Add(i); tris.Add(i + n); tris.Add(i + 1);
                tris.Add(i + 1); tris.Add(i + n); tris.Add(i + n + 1);
            }
        }

        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0, false);
        mesh.RecalculateBounds();
    }

    // En az bir köşede sos varsa çizilir. Ama sossuz köşe, sosluya göre çok daha yüksekteyse
    // (yemeğin dik kenarı) kare çizilmez; yoksa yemeğin yan duvarı sos rengine boyanırdı.
    bool QuadVisible(int a, int b, int c, int d)
    {
        float t = visibleThreshold;
        bool sa = h[a] >= t, sb = h[b] >= t, sc = h[c] >= t, sd = h[d] >= t;

        if (!(sa || sb || sc || sd)) return false;
        if (sa && sb && sc && sd) return true;

        float minG = float.MaxValue;
        if (sa) minG = Mathf.Min(minG, ground[a]);
        if (sb) minG = Mathf.Min(minG, ground[b]);
        if (sc) minG = Mathf.Min(minG, ground[c]);
        if (sd) minG = Mathf.Min(minG, ground[d]);

        float lim = minG + wallTolerance;
        if (!sa && ground[a] > lim) return false;
        if (!sb && ground[b] > lim) return false;
        if (!sc && ground[c] > lim) return false;
        if (!sd && ground[d] > lim) return false;
        return true;
    }

    float Surface(int x, int z)
    {
        x = Mathf.Clamp(x, 0, n - 1);
        z = Mathf.Clamp(z, 0, n - 1);
        int i = z * n + x;
        return ground[i] + h[i];
    }

    // =====================================================================
    //  IZGARA KURULUMU
    // =====================================================================

    bool PlateChanged(PlateSurface p)
    {
        return p.center != sigCenter || p.radius != sigRadius ||
               p.sizeX != sigX || p.sizeZ != sigZ || p.isRectangular != sigRect;
    }

    void BuildGrid(PlateSurface plate)
    {
        // Tabak yeniden ayarlandıysa üzerindeki sos atılır
        if (h != null) discarded += SumHeight() * cellArea;

        n = Mathf.Clamp(resolution, 32, 192);
        float plateHalf = plate.isRectangular ? Mathf.Max(plate.sizeX, plate.sizeZ) * 0.5f : plate.radius;
        half = plateHalf * 1.03f;
        cell = 2f * half / (n - 1);
        cellArea = cell * cell;
        originX = plate.center.x - half;
        originZ = plate.center.z - half;

        int count = n * n;
        h = new float[count];
        ground = new float[count];
        delta = new float[count];
        inside = new bool[count];
        verts = new Vector3[count];
        normals = new Vector3[count];

        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
                inside[z * n + x] = plate.IsInside(new Vector3(originX + x * cell, plate.center.y, originZ + z * cell));

        if (surfaceObj != null) Destroy(surfaceObj);
        if (mesh != null) Destroy(mesh);

        surfaceObj = new GameObject("SauceSurface");
        surfaceObj.transform.position = new Vector3(plate.center.x, plate.SurfaceY, plate.center.z);
        var mf = surfaceObj.AddComponent<MeshFilter>();
        var mr = surfaceObj.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = ShadowCastingMode.Off;

        mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.MarkDynamic();
        mf.sharedMesh = mesh;

        RefreshMaterial();

        undoStack.Clear();
        hasLast = false;

        sigCenter = plate.center;
        sigRadius = plate.radius;
        sigX = plate.sizeX;
        sigZ = plate.sizeZ;
        sigRect = plate.isRectangular;

        // Yeni ızgarada yemeklerin yüksekliği baştan okunsun
        hasGroundRect = false;
        groundForce = true;

        gridBuilt = true;
        Wake();
    }

    void PushUndo()
    {
        if (undoStack.Count >= MaxUndo) undoStack.RemoveAt(0);
        undoStack.Add(new Snapshot { h = (float[])h.Clone(), poured = totalPoured, spilled = spilled });
    }

    float SumHeight()
    {
        float s = 0f;
        for (int i = 0; i < h.Length; i++) s += h[i];
        return s;
    }
}