// PulseCheckController.cs
// One heartbeat AudioClip used for both weak and strong. "No pulse" = Stop().
// Attach to neck trigger (IsTrigger = true). XR hand colliders must be tagged "Hand".

using UnityEngine;

public class PulseCheckController : MonoBehaviour
{
    [Header("Audio (single clip)")]
    public AudioSource heartbeatAudio;   // on patient; Spatial Blend 3D if you like
    public AudioClip heartbeatClip;      // one loopable heartbeat clip (clean)

    [Header("Weak/Strong Settings")]
    [Range(0f, 1f)] public float weakVolume = 0.5f;
    [Range(0.5f, 2f)] public float weakPitch = 0.95f;
    [Range(0f, 1f)] public float strongVolume = 1.0f;
    [Range(0.5f, 2f)] public float strongPitch = 1.0f;

    // Provided by CPRCoach when enabling the check
    private CPRCoach coach;
    private PatientAnimatorBridge patient;

    // Flow state
    private bool allowPulseCheck = false;
    private int currentCycle = 0;  // how many 30-compression sets already completed
    private int maxCycles = 2;     // recover when currentCycle >= maxCycles

    /// <summary>
    /// Enable/disable pulse check. Called by CPRCoach:
    /// cycle = completed sets so far (0,1,2,...).
    /// If cycle >= max, we recover on this check; else continue CPR.
    /// </summary>
    public void EnablePulseCheck(bool enable, int cycle, int max, CPRCoach coachRef, PatientAnimatorBridge patientRef)
    {
        allowPulseCheck = enable;
        currentCycle = cycle;
        maxCycles = max;
        coach = coachRef;
        patient = patientRef;

        if (enable)
        {
            StopHeartbeat(); // ensure fresh state
            // Debug.Log($"PulseCheck ENABLED (cycle {currentCycle}/{maxCycles}). Touch neck to evaluate.");
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!allowPulseCheck) return;
        if (!other.CompareTag("Hand")) return;

        EvaluatePulse();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Hand"))
            StopHeartbeat();
    }

    private void EvaluatePulse()
    {
        allowPulseCheck = false;

        // Final pulse check -> recover (play strong beat and notify coach)
        if (currentCycle >= maxCycles)
        {
            PlayStrongBeat();
            coach?.OnPulseCheckedRecover();
            return;
        }

        // Otherwise -> still no adequate pulse -> continue CPR
        // Choose strictly silent (usual BLS) OR weak beat feedback.
        // A) Strict: silence for "no pulse"
        StopHeartbeat();

        // B) If you prefer faint feedback while still instructing CPR, comment the line above and use:
        // PlayWeakBeat();

        coach?.OnPulseCheckedContinueCPR();
    }

    // ---- Audio helpers (single clip) ----

    public void PlayWeakBeat()
    {
        if (!heartbeatAudio || !heartbeatClip) return;
        heartbeatAudio.clip = heartbeatClip;
        heartbeatAudio.volume = weakVolume;
        heartbeatAudio.pitch = weakPitch;
        heartbeatAudio.loop = true;
        heartbeatAudio.Play();
    }

    public void PlayStrongBeat()
    {
        if (!heartbeatAudio || !heartbeatClip) return;
        heartbeatAudio.clip = heartbeatClip;
        heartbeatAudio.volume = strongVolume;
        heartbeatAudio.pitch = strongPitch;
        heartbeatAudio.loop = true;
        heartbeatAudio.Play();
    }

    public void StopHeartbeat()
    {
        if (heartbeatAudio) heartbeatAudio.Stop();
    }
}
