using System;
using UnityEngine;
using UnityEngine.Events;

/// Put this on the ChildBox Collider (child of Main Camera).
/// Make sure this GameObject has a BoxCollider set to "Is Trigger".
[DisallowMultipleComponent]
[AddComponentMenu("XR/Look Left→Right Gate (Collider)")]
public class LookAroundGate : MonoBehaviour
{
    [Header("Targets (under CameraOffset)")]
    [Tooltip("Sphere collider to the LEFT of the camera (under CameraOffset).")]
    public Collider LeftTarget;

    [Tooltip("Sphere collider to the RIGHT of the camera (under CameraOffset).")]
    public Collider RightTarget;

    [Header("Behaviour")]
    [Tooltip("If true, the gate arms itself on Start(). Otherwise call Init() from your flow.")]
    public bool AutoStart = true;

    [Tooltip("Max seconds allowed between LEFT hit and RIGHT hit. <=0 disables the limit.")]
    public float MaxSecondsBetween = 3f;

    [Tooltip("If true, the gate only completes in the order LEFT then RIGHT.")]
    public bool RequireLeftThenRight = true;

    [Tooltip("If true, the gate completes only once. If false, it re-arms after completion.")]
    public bool OneShot = true;

    [Header("Events")]
    public UnityEvent OnCompletedUnity;

    /// Subscribe from code if you prefer: gate.Completed += YourHandler;
    public event Action Completed;

    private enum State { Idle, WaitingLeft, WaitingRight, Completed }
    private State _state = State.Idle;
    private float _leftHitTime;

    // --- Public API ---
    /// Call this to arm/re-arm the gate.
    public void Init()
    {
        if (!ValidateSetup()) { _state = State.Idle; return; }
        _state = State.WaitingLeft;
        _leftHitTime = 0f;
        // Ensure the head box has a kinematic Rigidbody so trigger events fire reliably.
        var rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
#if UNITY_EDITOR
        // Safety: make sure our own collider is a trigger.
        var myCol = GetComponent<Collider>();
        if (myCol) myCol.isTrigger = true;
#endif
        Debug.Log("[LookLeftRightGate] Armed: waiting for LEFT then RIGHT.");
    }

    public void ResetGate()
    {
        _state = State.WaitingLeft;
        _leftHitTime = 0f;
    }

    // --- Unity ---
    private void Start()
    {
        if (AutoStart) Init();
    }

    private void Update()
    {
        if (_state == State.WaitingRight && MaxSecondsBetween > 0f)
        {
            if (Time.time - _leftHitTime > MaxSecondsBetween)
            {
                // Timed out: re-arm waiting for LEFT again.
                _state = State.WaitingLeft;
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_state == State.Completed && OneShot) return;

        // Hit LEFT?
        if (other == LeftTarget)
        {
            if (_state == State.WaitingLeft)
            {
                _leftHitTime = Time.time;
                _state = State.WaitingRight;
                // Debug.Log("LEFT hit → now waiting for RIGHT");
            }
            else if (_state == State.WaitingRight)
            {
                // Re-hit LEFT while waiting for RIGHT: refresh the timer
                _leftHitTime = Time.time;
            }
            return;
        }

        // Hit RIGHT?
        if (other == RightTarget)
        {
            if (_state == State.WaitingRight)
            {
                if (MaxSecondsBetween <= 0f || Time.time - _leftHitTime <= MaxSecondsBetween)
                {
                    Complete();
                }
                else
                {
                    // Too slow; restart.
                    _state = State.WaitingLeft;
                }
            }
            else if (_state == State.WaitingLeft)
            {
                // If strict order, ignore RIGHT-first. If not strict, treat RIGHT as first and now wait LEFT.
                if (!RequireLeftThenRight)
                {
                    // Flip the logic to require the other side next.
                    // But your request is LEFT→RIGHT, so default stays strict and we do nothing here.
                    _leftHitTime = Time.time; // optional: start window anyway
                    _state = State.WaitingRight; // optional: accept either order
                }
            }
        }
    }

    // --- Internals ---
    private void Complete()
    {
        _state = State.Completed;
        try { OnCompletedUnity?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        try { Completed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }

        if (!OneShot)
        {
            // Re-arm automatically
            _state = State.WaitingLeft;
            _leftHitTime = 0f;
        }
    }

    private bool ValidateSetup()
    {
        bool ok = true;
        if (LeftTarget == null)
        {
            Debug.LogError("[LookLeftRightGate] LeftTarget is not assigned.");
            ok = false;
        }
        if (RightTarget == null)
        {
            Debug.LogError("[LookLeftRightGate] RightTarget is not assigned.");
            ok = false;
        }
        var myCol = GetComponent<Collider>();
        if (myCol == null)
        {
            Debug.LogError("[LookLeftRightGate] No Collider found on this GameObject. Add a BoxCollider and set IsTrigger = true.");
            ok = false;
        }
        return ok;
    }
}
