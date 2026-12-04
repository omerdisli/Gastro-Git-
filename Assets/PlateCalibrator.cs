using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARAnchorManager))]
public class PlateCalibrator : MonoBehaviour
{
    public static bool Active = true;
    public ARRaycastManager raycastManager;
    public ARAnchorManager anchorManager;
    public ARPlaneManager planeManager;

    static List<ARRaycastHit> hits = new List<ARRaycastHit>();
    private ARAnchor currentAnchor;

    public void ToggleCalibration()
    {
        Active = !Active;
        if (Active && planeManager != null) planeManager.enabled = true;
    }

    void Update()
    {
        if (!Active) return;
        if (!PointerInput.Read(out Vector2 pos, out bool began, out bool overUI) || !began || overUI) return;

        var plate = PlateSurface.Instance;
        if (plate == null) return;

        if (!raycastManager.Raycast(pos, hits, TrackableType.PlaneWithinPolygon)) return;

        ARRaycastHit hit = hits[0];
        Pose hitPose = hit.pose;

        if (currentAnchor != null)
            Destroy(currentAnchor.gameObject);

        if (hit.trackable is ARPlane plane && anchorManager.descriptor.supportsTrackableAttachments)
        {
            currentAnchor = anchorManager.AttachAnchor(plane, hitPose);
        }
        else
        {
            GameObject anchorGO = new GameObject("PlateAnchor");
            anchorGO.transform.SetPositionAndRotation(hitPose.position, hitPose.rotation);
            currentAnchor = anchorGO.AddComponent<ARAnchor>();
        }

        if (currentAnchor != null)
            plate.transform.SetParent(currentAnchor.transform);

        plate.center = hitPose.position;
        plate.isRectangular = false;   // elle kalibrasyon: yuvarlak, sabit boyut
        plate.radius = 0.12f;          // 12 cm
        plate.isSet = true;
        plate.Rebuild();

        // Tarama durdurulur ve AR düzlemleri yok edilir
        if (planeManager != null)
        {
            planeManager.enabled = false;
            foreach (var detectedPlane in planeManager.trackables)
                Destroy(detectedPlane.gameObject);
        }

        Active = false;
    }
}