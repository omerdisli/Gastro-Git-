using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class PlateCalibrator : MonoBehaviour
{
    public static bool Active;   // ayar modu açık mı
    public ARRaycastManager raycastManager;

    static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    // UI butonu bunu çağırıyor
    public void ToggleCalibration() => Active = !Active;

    void Update()
    {
        if (!Active || Input.touchCount == 0) return;

        Touch t = Input.GetTouch(0);
        if (EventSystem.current.IsPointerOverGameObject(t.fingerId)) return;
        if (!raycastManager.Raycast(t.position, hits, TrackableType.PlaneWithinPolygon)) return;

        Vector3 p = hits[0].pose.position;
        var plate = PlateSurface.Instance;

        if (t.phase == TouchPhase.Began)
        {
            // Dokunulan nokta tabağın merkezi
            plate.center = p;
            plate.radius = 0.05f;
            plate.isSet = true;
        }
        else if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
        {
            // Parmağın merkeze uzaklığı tabağın yarıçapı
            Vector3 d = p - plate.center;
            d.y = 0;
            plate.radius = Mathf.Max(0.03f, d.magnitude);
        }
        else return;

        plate.Rebuild();
    }
}