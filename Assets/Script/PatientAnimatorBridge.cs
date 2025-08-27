using UnityEngine;

public class PatientAnimatorBridge : MonoBehaviour
{
    public Animator animator;
    public AnimationClip compressOneClip;

    [Header("Animator names")]
    public string sideIdleStateName = "SideIdle";
    public string compressStateName = "CPR_CompressOne";
    public string rollTriggerName = "RollSupine";
    public string recoverTriggerName = "Recover";

    [Header("FSR mapping (raw -> 0..1)")]
    public int forceMin = 300;
    public int forceMax = 800;

    [Header("Speed limits (seconds per compression)")]
    public float minInterval = 0.3f;   // ~200/min
    public float maxInterval = 1.0f;   // ~60/min

    int baseLayer = 0;

    void Awake()
    {
        if (!animator) animator = GetComponent<Animator>();
        animator.ResetTrigger(rollTriggerName);
        animator.ResetTrigger(recoverTriggerName);
        animator.SetBool("IsCPRActive", false);
        // Force start pose
        animator.Play(sideIdleStateName, 0, 0f);
        animator.Update(0f);
    }

    public void RollSupine()
    {
        if (!animator) return;
        animator.ResetTrigger(rollTriggerName);
        animator.SetTrigger(rollTriggerName);
    }

    public void Recover()
    {
        if (!animator) return;
        animator.SetBool("IsCPRActive", false);
        animator.ResetTrigger(recoverTriggerName);
        animator.SetTrigger(recoverTriggerName);
    }

    /// <summary>Play one compression animation cycle, retimed to the measured interval, with intensity from FSR.</summary>
    public void PlayCompressionOnce(float intervalSec, int peakRaw)
    {
        if (!animator) return;
        animator.SetBool("IsCPRActive", true);

        float iv = Mathf.Clamp(intervalSec > 0 ? intervalSec : 0.5f, minInterval, maxInterval);
        float clipLen = compressOneClip ? compressOneClip.length : 0.5f;
        float speed = (clipLen > 0.0001f) ? clipLen / iv : 1f;

        animator.speed = speed;
        animator.Play(compressStateName, baseLayer, 0f);

        float amt = Mathf.InverseLerp(forceMin, forceMax, peakRaw);
        animator.SetFloat("CompressionAmount", Mathf.Clamp01(amt));
    }

    public void StopCPRAnim()
    {
        if (!animator) return;
        animator.SetBool("IsCPRActive", false);
    }
}
