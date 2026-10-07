using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class FoodButton : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public GameObject foodPrefab;
    public ARRaycastManager raycastManager;

    GameObject ghost;
    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    public void OnBeginDrag(PointerEventData e)
    {
        ghost = Instantiate(foodPrefab);
        ghost.SetActive(false); // yüzey bulunana kadar gizli
    }

    public void OnDrag(PointerEventData e)
    {
        if (ghost == null) return;

        if (raycastManager.Raycast(e.position, hits, TrackableType.PlaneWithinPolygon))
        {
            Pose pose = hits[0].pose;
            ghost.SetActive(true);
            ghost.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        else
        {
            ghost.SetActive(false);
        }
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (ghost == null) return;

        bool overUI = EventSystem.current.IsPointerOverGameObject(e.pointerId);
        if (!ghost.activeSelf || overUI)
            Destroy(ghost); // yüzey yok ya da butonların üstüne bırakıldı: iptal

        ghost = null;
    }
}