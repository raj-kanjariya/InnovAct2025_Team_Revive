// BillboardCanvas.cs
// Keeps a world-space Canvas in front of (and facing) the VR headset camera.
// Supports: attach/parent to camera, smooth follow, yaw-only facing, distance scaling,
// and yaw flip/offset to fix backward text.

using UnityEngine;

[ExecuteAlways]
public class BillboardCanvas : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("If left empty, will use Camera.main at runtime.")]
    public Camera targetCamera;

    [Header("Attachment")]
    [Tooltip("Keep the canvas positioned in front of the camera.")]
    public bool attachToCamera = true;

    [Tooltip("If true, make the canvas a child of the camera (local offsets). If false, we follow without parenting.")]
    public bool parentToCamera = false;

    [Tooltip("Distance in meters in front of the camera (camera local +Z).")]
    public float distance = 1.2f;

    [Tooltip("Local offset in camera space (meters). X=right, Y=up, Z=forward. Z is added on top of 'distance'.")]
    public Vector3 localOffset = new Vector3(0f, -0.05f, 0f);

    [Tooltip("Smoothly move the canvas toward the target position when not parenting.")]
    public bool smoothPosition = true;

    [Range(0f, 30f)]
    public float positionLerpSpeed = 12f;

    [Header("Facing Options")]
    [Tooltip("Rotate only around the Y axis (keeps text upright).")]
    public bool yawOnly = true;

    [Tooltip("Smoothly rotate toward the target instead of snapping.")]
    public bool smoothRotation = true;

    [Tooltip("Rotation speed in degrees/second when smoothing is enabled.")]
    [Range(0f, 720f)]
    public float rotationSpeed = 360f;

    [Header("Yaw Correction")]
    [Tooltip("Rotate an extra 180° around Y to fix backward/mirrored text.")]
    public bool flipY180 = false;

    [Tooltip("Additional yaw offset in degrees (-180..180) after facing the camera.")]
    [Range(-180f, 180f)]
    public float yawOffsetDeg = 0f;

    [Header("Size Options")]
    [Tooltip("Maintain apparent size by scaling with distance (useful when NOT attached at fixed distance).")]
    public bool scaleWithDistance = false;

    [Tooltip("World units per meter of distance (1 = no scaling; try 0.02–0.1).")]
    public float scalePerMeter = 0.05f;

    [Tooltip("Minimum and maximum uniform scale when scaling with distance.")]
    public Vector2 scaleClamp = new Vector2(0.01f, 2f);

    // Cache
    Vector3 _initialScale;
    Transform _cachedCam;

    void Awake()
    {
        _initialScale = transform.localScale;
    }

    void OnEnable()
    {
        EnsureCamera();

        if (attachToCamera && parentToCamera && _cachedCam != null)
        {
            if (transform.parent != _cachedCam)
                transform.SetParent(_cachedCam, worldPositionStays: false);

            transform.localPosition = LocalAnchor();
            transform.localRotation = Quaternion.identity; // clean local rot; billboard handles the facing
        }
    }

    void LateUpdate()
    {
        if (!EnsureCamera()) return;

        if (attachToCamera)
        {
            if (parentToCamera)
            {
                if (transform.parent != _cachedCam)
                    transform.SetParent(_cachedCam, worldPositionStays: false);

                transform.localPosition = LocalAnchor();
            }
            else
            {
                Vector3 targetPos = WorldAnchor();
                if (smoothPosition)
                    transform.position = Vector3.Lerp(
                        transform.position,
                        targetPos,
                        1f - Mathf.Exp(-positionLerpSpeed * Time.deltaTime)
                    );
                else
                    transform.position = targetPos;
            }
        }

        FaceCamera();
        HandleDistanceScale();
    }

    // ---------- Helpers ----------

    bool EnsureCamera()
    {
        if (targetCamera == null) targetCamera = Camera.main;
        if (targetCamera != null) _cachedCam = targetCamera.transform;
        return targetCamera != null;
    }

    // Local offset relative to camera, including forward distance
    Vector3 LocalAnchor() => localOffset + new Vector3(0f, 0f, Mathf.Max(0f, distance));

    // World anchor computed from camera transform + local offset
    Vector3 WorldAnchor()
    {
        var cam = _cachedCam;
        return cam.position
             + cam.forward * Mathf.Max(0f, distance)
             + cam.right * localOffset.x
             + cam.up * localOffset.y
             + cam.forward * localOffset.z;
    }

    void FaceCamera()
    {
        Vector3 toCam = targetCamera.transform.position - transform.position;
        if (toCam.sqrMagnitude < 0.0001f) return;

        Quaternion targetRot;
        if (yawOnly)
        {
            toCam.y = 0f; // keep upright
            if (toCam.sqrMagnitude < 0.000001f) return;
            targetRot = Quaternion.LookRotation(toCam.normalized, Vector3.up);
        }
        else
        {
            // Full billboard toward camera, keep world up to avoid roll flips
            Vector3 fwd = (targetCamera.transform.position - transform.position).normalized;
            targetRot = Quaternion.LookRotation(fwd, Vector3.up);
        }

        // --- Yaw corrections ---
        if (flipY180)
            targetRot = Quaternion.AngleAxis(180f, Vector3.up) * targetRot;

        if (Mathf.Abs(yawOffsetDeg) > 0.001f)
            targetRot = Quaternion.AngleAxis(yawOffsetDeg, Vector3.up) * targetRot;

        if (smoothRotation)
        {
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRot,
                rotationSpeed * Time.deltaTime
            );
        }
        else
        {
            transform.rotation = targetRot;
        }
    }

    void HandleDistanceScale()
    {
        if (!scaleWithDistance) return;

        float dist = Vector3.Distance(transform.position, targetCamera.transform.position);
        float k = Mathf.Clamp(dist * scalePerMeter, scaleClamp.x, scaleClamp.y);
        transform.localScale = _initialScale * k;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (scaleClamp.x < 0f) scaleClamp.x = 0f;
        if (scaleClamp.y < scaleClamp.x) scaleClamp.y = scaleClamp.x + 0.001f;
        if (rotationSpeed < 0f) rotationSpeed = 0f;
        if (positionLerpSpeed < 0f) positionLerpSpeed = 0f;

        _initialScale = transform.localScale;

        // Re-apply parent mode in editor if toggled
        if (enabled && attachToCamera && parentToCamera && EnsureCamera())
        {
            if (transform.parent != _cachedCam)
                transform.SetParent(_cachedCam, worldPositionStays: false);
            transform.localPosition = LocalAnchor();
        }
    }
#endif
}
