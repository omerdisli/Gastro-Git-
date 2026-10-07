using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARRaycastManager))]
public class FoodPlacer : MonoBehaviour
{
    ARRaycastManager raycastManager;
    Camera cam;
    Transform dragged;
    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>();
        cam = Camera.main;
    }

    void Update()
    {
        if (Input.touchCount == 0) { dragged = null; return; }

        Touch touch = Input.GetTouch(0);

        switch (touch.phase)
        {
            case TouchPhase.Began:
                if (EventSystem.current.IsPointerOverGameObject(touch.fingerId)) break;

                Ray ray = cam.ScreenPointToRay(touch.position);
                if (Physics.Raycast(ray, out RaycastHit physHit))
                {
                    var food = physHit.collider.GetComponentInParent<DraggableFood>();
                    if (food != null) dragged = food.transform;
                }
                break;

            case TouchPhase.Moved:
                if (dragged != null &&
                    raycastManager.Raycast(touch.position, hits, TrackableType.PlaneWithinPolygon))
                {
                    dragged.position = hits[0].pose.position;
                }
                break;

            case TouchPhase.Ended:
            case TouchPhase.Canceled:
                if (dragged != null &&
                    EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                {
                    Destroy(dragged.gameObject); // butonların üstüne bırakıldı: sil
                }
                dragged = null;
                break;
        }
    }
}