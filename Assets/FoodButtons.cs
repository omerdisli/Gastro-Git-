using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// NOT: Dosya adı sınıf adıyla birebir aynı olmalı: FoodButton.cs (eskisi FoodButtons.cs idi)
public class FoodButton : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public GameObject foodPrefab;
    public ARRaycastManager raycastManager; // tabak henüz yokken yedek olarak kullanılır

    GameObject ghost;
    DraggableFood ghostFood;
    Camera cam;
    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    public void OnBeginDrag(PointerEventData e)
    {
        ghost = Instantiate(foodPrefab);
        ghostFood = ghost.GetComponent<DraggableFood>();
        ghost.SetActive(false); // yüzey bulunana kadar gizli
    }

    public void OnDrag(PointerEventData e)
    {
        if (ghost == null) return;

        if (TryGetSurfacePoint(e.position, out Vector3 point))
        {
            ghost.SetActive(true); // önce aç: DraggableFood renderer'ları aktif objelerde bulur
            Place(point);
        }
        else
        {
            ghost.SetActive(false);
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (ghost == null) return;

        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(e.pointerId);

        if (!ghost.activeSelf || overUI)
        {
            Destroy(ghost); // yüzey yok ya da butonların üstüne bırakıldı: iptal
        }
        else if (SauceSimulator.Instance != null)
        {
            // ESKİ HATA: burada foodPrefab (proje asset'i) kaydediliyordu.
            // Doğrusu sahnede oluşan nesneyi, yani ghost'u kaydetmek.
            SauceSimulator.Instance.RegisterItemToPlate(ghost);
        }

        ghost = null;
        ghostFood = null;
    }

    // Yemeği tabağın içine sınırlayıp doğru yüksekliğe oturtur
    void Place(Vector3 point)
    {
        Quaternion rot = foodPrefab.transform.rotation;

        if (ghostFood != null) ghostFood.SetOnSurface(point, rot);
        else ghost.transform.SetPositionAndRotation(point, rot);
    }

    bool TryGetSurfacePoint(Vector2 screenPos, out Vector3 point)
    {
        if (cam == null) cam = Camera.main;

        var plate = PlateSurface.Instance;
        if (plate != null && plate.isSet && plate.RaycastScreen(cam, screenPos, out point))
            return true;

        if (raycastManager != null &&
            raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
        {
            point = hits[0].pose.position;
            return true;
        }

        point = default;
        return false;
    }
}