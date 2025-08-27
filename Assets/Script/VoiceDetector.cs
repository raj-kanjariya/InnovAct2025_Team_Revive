using System;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(AudioSource))]
public class VoiceDetector : MonoBehaviour
{
    [Header("Microphone")]
    [Tooltip("Leave empty for default input. You can also assign a specific Microphone.devices entry at runtime.")]
    public string deviceName = null;
    [Tooltip("Mic sampling rate. 16000 is plenty for VAD and light on CPU.")]
    public int sampleRate = 16000;
    [Tooltip("Internal clip length in seconds (ring buffer).")]
    public int clipLengthSec = 1;

    [Header("Calibration & Threshold")]
    [Tooltip("Seconds to learn ambient noise on start.")]
    public float calibrationSeconds = 1.0f;
    [Tooltip("How many dB above noise floor counts as speech.")]
    public float thresholdDbAboveNoise = 10f; // 8–15 is typical
    [Tooltip("Hard minimum level in dBFS. Useful if ambient is extremely low.")]
    public float floorDbMin = -70f;

    [Header("Debounce (durations)")]
    [Tooltip("Minimum time above threshold to declare speech.")]
    public float minSpeechMs = 120f;
    [Tooltip("Minimum time below threshold to declare silence.")]
    public float minSilenceMs = 200f;

    [Header("Smoothing")]
    [Tooltip("Attack time constant (ms) for level smoothing.")]
    public float attackMs = 40f;
    [Tooltip("Release time constant (ms) for level smoothing.")]
    public float releaseMs = 200f;

    [Header("Events")]
    public UnityEvent OnSpeechStart;
    public UnityEvent OnSpeechEnd;

    [Serializable] public class FloatEvent : UnityEvent<float> { }
    [Header("Diagnostics")]
    [Tooltip("Current smoothed dBFS level. Hook to a UI if you wish.")]
    public FloatEvent OnLevelDbChanged;

    [Tooltip("Print useful logs")]
    public bool debugLogs = false;

    AudioSource _src;
    AudioClip _clip;
    int _lastSamplePosition;
    float _smoothedDb = -80f;
    float _noiseFloorDb = -80f;
    float _speechTimerMs = 0f;
    float _silenceTimerMs = 0f;
    bool _speaking = false;
    bool _micReady = false;

    void Awake()
    {
        _src = GetComponent<AudioSource>();
        if (_src == null) _src = gameObject.AddComponent<AudioSource>();
        _src.playOnAwake = false;
        _src.loop = true;
        _src.mute = true;
        _src.bypassEffects = true;
        _src.bypassListenerEffects = true;
        _src.bypassReverbZones = true;
    }

    void Start()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // Runtime permission on Android/Quest
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
        {
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone);
        }
#endif
        StartCoroutine(BeginMicWhenReady());
    }

    System.Collections.IEnumerator BeginMicWhenReady()
    {
        // Wait a couple frames for permission & device list
        yield return null; yield return null;

        if (Microphone.devices == null || Microphone.devices.Length == 0)
        {
            if (debugLogs) Debug.LogWarning("[VoiceDetector] No microphone devices found.");
            yield break;
        }

        if (string.IsNullOrEmpty(deviceName))
        {
            deviceName = Microphone.devices[0];
        }

        if (debugLogs)
        {
            Debug.Log("[VoiceDetector] Using mic: " + deviceName + " | rate=" + sampleRate);
        }

        _clip = Microphone.Start(deviceName, true, clipLengthSec, sampleRate);
        if (_clip == null)
        {
            Debug.LogError("[VoiceDetector] Failed to start microphone.");
            yield break;
        }

        // Wait until mic starts delivering data
        const float timeout = 3f;
        float t = 0f;
        while (Microphone.GetPosition(deviceName) <= 0 && t < timeout)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        _src.clip = _clip;
        _src.Play();
        _lastSamplePosition = Microphone.GetPosition(deviceName);
        _micReady = true;

        // Quick calibration
        yield return StartCoroutine(CalibrateNoiseFloor(calibrationSeconds));
    }

    System.Collections.IEnumerator CalibrateNoiseFloor(float seconds)
    {
        if (debugLogs) Debug.Log("[VoiceDetector] Calibrating noise floor for " + seconds + "s...");
        float end = Time.unscaledTime + Mathf.Max(0.1f, seconds);
        float emaDb = -80f;
        bool first = true;

        while (Time.unscaledTime < end && _micReady)
        {
            float frameDb = ReadFrameDb();
            if (first)
            {
                emaDb = frameDb;
                first = false;
            }
            else
            {
                // Fast-ish average during calibration
                emaDb = Mathf.Lerp(emaDb, frameDb, 0.2f);
            }
            yield return null;
        }

        _noiseFloorDb = Mathf.Max(floorDbMin, emaDb);
        if (debugLogs) Debug.Log($"[VoiceDetector] Noise floor: {_noiseFloorDb:F1} dBFS, threshold ≈ {_noiseFloorDb + thresholdDbAboveNoise:F1} dBFS");
    }

    void Update()
    {
        if (!_micReady || _clip == null) return;

        float db = ReadFrameDb();

        // Attack/release smoothing
        float dt = Time.deltaTime;
        float attackCoeff = Mathf.Exp(-dt / (attackMs / 1000f));
        float releaseCoeff = Mathf.Exp(-dt / (releaseMs / 1000f));
        if (db > _smoothedDb)
            _smoothedDb = attackCoeff * _smoothedDb + (1f - attackCoeff) * db;
        else
            _smoothedDb = releaseCoeff * _smoothedDb + (1f - releaseCoeff) * db;

        OnLevelDbChanged?.Invoke(_smoothedDb);

        float threshold = Mathf.Max(floorDbMin, _noiseFloorDb + thresholdDbAboveNoise);

        if (_smoothedDb > threshold)
        {
            _speechTimerMs += dt * 1000f;
            _silenceTimerMs = 0f;

            if (!_speaking && _speechTimerMs >= minSpeechMs)
            {
                _speaking = true;
                if (debugLogs) Debug.Log("[VoiceDetector] Speech start");
                OnSpeechStart?.Invoke();
            }
        }
        else
        {
            _silenceTimerMs += dt * 1000f;
            _speechTimerMs = 0f;

            if (_speaking && _silenceTimerMs >= minSilenceMs)
            {
                _speaking = false;
                if (debugLogs) Debug.Log("[VoiceDetector] Speech end");
                OnSpeechEnd?.Invoke();
            }
        }
    }

    float ReadFrameDb()
    {
        int pos = Microphone.GetPosition(deviceName);
        int channels = _clip.channels;

        int delta = pos - _lastSamplePosition;
        if (delta < 0) delta += _clip.samples; // wrapped

        int samplesToRead = Mathf.Clamp(delta * channels, 0, 8192);
        if (samplesToRead == 0) return _smoothedDb;

        float[] buffer = new float[samplesToRead];
        // GetData offset is in *samples per channel*
        _clip.GetData(buffer, _lastSamplePosition);

        // RMS
        double sum = 0;
        for (int i = 0; i < buffer.Length; i++)
        {
            float s = buffer[i];
            sum += s * s;
        }
        double rms = Math.Sqrt(sum / Math.Max(1, buffer.Length));
        float db = (float)(20.0 * Math.Log10(rms + 1e-7)); // dBFS approx

        _lastSamplePosition = pos;
        return db;
    }

    void OnApplicationPause(bool pause)
    {
        if (pause) StopMic();
        else StartCoroutine(BeginMicWhenReady());
    }

    void OnDisable() => StopMic();

    void StopMic()
    {
        if (_clip != null && Microphone.IsRecording(deviceName))
        {
            Microphone.End(deviceName);
        }
        if (_src != null && _src.isPlaying) _src.Stop();
        _clip = null;
        _micReady = false;
        _speaking = false;
        _speechTimerMs = 0f;
        _silenceTimerMs = 0f;
    }
}
