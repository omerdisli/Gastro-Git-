using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

// Sahnedeki yemekleri parmakla sürükler. Girdi artık PointerInput üzerinden okunuyor.
[RequireComponent(typeof(ARRaycastManager))]
public class FoodPlacer : MonoBehaviour
{
    ARRaycastManager raycastManager;
    Camera cam;
    DraggableFood dragged;
    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        cam = Camera.main;
    }

    void Update()
    {
        // Sos dökerken aynı dokunuşla yemek sürüklenmesin
        if (SauceSimulator.Instance != null && SauceSimulator.Instance.IsInputAllowed)
        {
            dragged = null;
            return;
        }

        if (!PointerInput.Read(out Vector2 pos, out bool began, out bool overUI))
        {
            dragged = null;
            return;
        }

        if (cam == null) cam = Camera.main;

        if (began)
        {
            dragged = null;
            if (overUI || cam == null) return;

            Ray ray = cam.ScreenPointToRay(pos);
            if (Physics.Raycast(ray, out RaycastHit physHit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                dragged = physHit.collider.GetComponentInParent<DraggableFood>();
        }
        else if (dragged != null && TryGetSurfacePoint(pos, out Vector3 target))
        {
            // Tabağa sınırlama DraggableFood.SetOnSurface içinde yapılıyor
            dragged.MoveOnSurface(target);
        }
    }

    bool TryGetSurfacePoint(Vector2 screenPos, out Vector3 point)
    {
        var plate = PlateSurface.Instance;
        if (plate != null && plate.isSet && plate.RaycastScreen(cam, screenPos, out point))
            return true;

        if (raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
        {
            point = hits[0].pose.position;
            return true;
        }

        point = default;
        return false;
    }
}