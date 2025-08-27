// XRHandColliderManager.cs
// Auto-creates colliders for BOTH XR hands (no left/right field needed).
// Requires Unity's "XR Hands" package.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SubsystemsImplementation;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Management;

public class XRHandColliderManager : MonoBehaviour
{
    [Header("Collider Setup")]
    [Tooltip("Radius (meters) of the sphere colliders placed on hand joints.")]
    public float colliderRadius = 0.03f;

    [Tooltip("Optional physics layer name for hand colliders (leave blank to use default layer).")]
    public string physicsLayerName = "HandPhysics";

    [Tooltip("Tag applied to all hand collider objects so triggers can detect 'Hand'.")]
    public string handTag = "Hand";

    [Header("Which joints to track")]
    public bool includePalm = true;
    public bool includeIndexTip = true;
    public bool includeThumbTip = false;
    public bool includeMiddleTip = false;

    // --- Internals ---
    XRHandSubsystem _subsystem;

    class JointProxy
    {
        public XRHandJointID id;
        public Transform tf;
        public SphereCollider col;
        public Rigidbody rb;
        public bool isLeft; // true = left, false = right
    }

    readonly List<JointProxy> _leftProxies = new();
    readonly List<JointProxy> _rightProxies = new();

    void OnEnable()
    {
        _subsystem = GetOrCreateSubsystem();
        BuildProxies();
    }

    void OnDisable()
    {
        DestroyProxies();
    }

    void Update()
    {
        if (_subsystem == null)
        {
            // Try to (re)acquire
            _subsystem = GetOrCreateSubsystem();
            return;
        }

        UpdateHand(_subsystem.leftHand, _leftProxies);
        UpdateHand(_subsystem.rightHand, _rightProxies);
    }

    void UpdateHand(XRHand hand, List<JointProxy> proxies)
    {
        if (!hand.isTracked)
        {
            foreach (var p in proxies)
                if (p.tf) p.tf.gameObject.SetActive(false);
            return;
        }

        foreach (var p in proxies)
        {
            if (hand.GetJoint(p.id).TryGetPose(out Pose pose))
            {
                if (!p.tf.gameObject.activeSelf) p.tf.gameObject.SetActive(true);
                p.tf.SetPositionAndRotation(pose.position, pose.rotation);
            }
            else
            {
                p.tf.gameObject.SetActive(false);
            }
        }
    }

    XRHandSubsystem GetOrCreateSubsystem()
    {
        var subsystems = new List<XRHandSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        if (subsystems.Count > 0) return subsystems[0];

        // If XR Management is used, initialize loaders if needed
        var settings = XRGeneralSettings.Instance;
        if (settings && settings.Manager && settings.Manager.activeLoader == null)
        {
            settings.Manager.InitializeLoaderSync();
            settings.Manager.StartSubsystems();
        }

        subsystems.Clear();
        SubsystemManager.GetSubsystems(subsystems);
        return (subsystems.Count > 0) ? subsystems[0] : null;
    }

    void BuildProxies()
    {
        DestroyProxies();

        int layer = 0;
        if (!string.IsNullOrEmpty(physicsLayerName))
        {
            int l = LayerMask.NameToLayer(physicsLayerName);
            if (l >= 0) layer = l;
        }

        // Helper to create one joint proxy
        JointProxy Make(XRHandJointID id, bool isLeft, string name)
        {
            var go = new GameObject($"{(isLeft ? "Left" : "Right")}_{name}_Collider");
            go.transform.SetParent(transform, worldPositionStays: false);
            go.layer = layer;
            if (!string.IsNullOrEmpty(handTag)) go.tag = handTag;

            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = false; // patient zones are triggers; this should be a solid collider

            col.radius = colliderRadius;

            var rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true; // we will move it by transform
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            return new JointProxy { id = id, tf = go.transform, col = col, rb = rb, isLeft = isLeft };
        }

        // Build a list of which joints we want
        List<XRHandJointID> ids = new();
        if (includePalm) ids.Add(XRHandJointID.Palm);
        if (includeIndexTip) ids.Add(XRHandJointID.IndexTip);
        if (includeThumbTip) ids.Add(XRHandJointID.ThumbTip);
        if (includeMiddleTip) ids.Add(XRHandJointID.MiddleTip);

        foreach (var id in ids)
        {
            _leftProxies.Add(Make(id, true, id.ToString()));
            _rightProxies.Add(Make(id, false, id.ToString()));
        }
    }

    void DestroyProxies()
    {
        foreach (var p in _leftProxies) if (p.tf) Destroy(p.tf.gameObject);
        foreach (var p in _rightProxies) if (p.tf) Destroy(p.tf.gameObject);
        _leftProxies.Clear();
        _rightProxies.Clear();
    }
}
