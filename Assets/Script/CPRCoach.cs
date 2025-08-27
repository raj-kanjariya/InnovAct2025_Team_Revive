//using System;
//using System.Collections.Concurrent;
//using System.Collections.Generic;
//using System.Globalization;
//using System.Text;
//using System.Threading;
//using TMPro;
//using UnityEngine;

//#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
//using System.IO.Ports; // Windows Editor/Standalone
//#endif

//public class CPRCoach : MonoBehaviour
//{
//    // ===== Added: prompt event so AudioPromptPlayer can subscribe =====
//    public event Action<PromptType, string> OnPrompt;

//    [Header("Serial (Arduino Uno)")]
//    public string portName = "COM3";
//    public int baudRate = 115200;

//    [Header("Scene Hooks")]
//    [Tooltip("Assign the neck pulse trigger controller here.")]
//    public PulseCheckController pulseController;   // expects EnablePulseCheck(bool,int,int,CPRCoach,PatientAnimatorBridge)
//    [Tooltip("Assign the patient animator bridge if your PulseCheckController needs it.")]
//    public PatientAnimatorBridge patient;

//    [Header("UI (optional)")]
//    public TextMeshPro counterText, rateText, depthText, tipText;

//    [Header("Performance Targets")]
//    public int setSize = 30;
//    public int minRate = 100;
//    public int maxRate = 120;
//    public int goodForceMin = 350;
//    public int goodForceMax = 650;
//    public int scoreWindow = 10;

//    [Header("Scenario")]
//    [Tooltip("Number of 30-compression sets before recovery on the next pulse check.")]
//    public int maxCyclesBeforeRecovery = 2; // passed to PulseCheckController

//    // (Lightweight prompt strings just for audio/text hooks)
//    [Header("Prompt Text (for audio hooks)")]
//    [TextArea] public string prompt_CheckPulseBetweenSets = "Pause compressions. Check carotid pulse now for up to 10 seconds.";
//    [TextArea] public string prompt_NoPulse = "No pulse detected — start CPR immediately!";
//    [TextArea] public string prompt_CPRActions = "Place hands at the center of the chest and push hard and fast — ~5 cm deep, 100–120/min.";
//    [TextArea] public string prompt_Recovery = "Strong pulse detected — patient recovering.";
//    [TextArea] public string prompt_RecoveryNextSteps = "Monitor breathing, place in recovery position, reassess until help arrives.";

//    // Events (unchanged)
//    public event Action<float, int, float> OnCompression; // (intervalSec, peakRaw, rate)
//    public event Action OnSetComplete;

//    // Internals
//    private readonly ConcurrentQueue<string> _lines = new();
//    private Thread _readerThread;
//    private volatile bool _running;

//#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
//    private SerialPort _sp;
//#endif

//    private int _countThisSet = 0;
//    private int _cycleCount = 0; // number of completed 30-compression sets
//    private float _lastEventTime = -1f;
//    private readonly Queue<float> _recentIntervals = new();
//    private readonly Queue<float> _recentScores = new();

//    public float LastIntervalSec { get; private set; } = 0f;
//    public int LastPeakRaw { get; private set; } = 0;
//    public float CurrentRate { get; private set; } = 0f;

//    void Start()
//    {
//        StartSerialOnly();
//        UpdateUI();
//    }

//    void OnDestroy()
//    {
//        _running = false;
//        try { _readerThread?.Join(200); } catch { }
//#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
//        try { if (_sp != null && _sp.IsOpen) _sp.Close(); } catch { }
//#endif
//    }

//    // ---------- SERIAL ONLY ----------
//    void StartSerialOnly()
//    {
//#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
//        try
//        {
//            _sp = new SerialPort(portName, baudRate)
//            {
//                NewLine = "\n",
//                ReadTimeout = 1000,
//                DtrEnable = true, // helps Uno reset/enumerate cleanly
//                RtsEnable = true
//            };
//            // helpful: log available ports
//            try
//            {
//                var ports = SerialPort.GetPortNames();
//                Debug.Log($"[CPRCoach] Ports: {(ports.Length == 0 ? "(none)" : string.Join(", ", ports))}");
//            }
//            catch { }

//            _sp.Open();

//            _running = true;
//            _readerThread = new Thread(SerialLoop) { IsBackground = true };
//            _readerThread.Start();

//            SafeTip($"Serial OPEN {portName}@{baudRate}");
//            Debug.Log($"[CPRCoach] OPEN {portName}@{baudRate}");
//        }
//        catch (Exception e)
//        {
//            SafeTip($"Serial OPEN FAIL {portName}: {e.Message}");
//            Debug.LogError($"[CPRCoach] Serial open failed: {e.Message}");
//        }
//#else
//        SafeTip("Serial only build: this platform does not support System.IO.Ports.");
//        Debug.LogError("[CPRCoach] Serial not available on this platform.");
//#endif
//    }

//#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
//    void SerialLoop()
//    {
//        // Uno resets on open; give it a moment
//        Thread.Sleep(1500);
//        while (_running)
//        {
//            try
//            {
//                var line = _sp.ReadLine();
//                if (!string.IsNullOrWhiteSpace(line))
//                    _lines.Enqueue(line.Trim());
//            }
//            catch (TimeoutException) { }
//            catch (Exception e)
//            {
//                Debug.LogWarning($"[CPRCoach] Serial loop stopped: {e.Message}");
//                _running = false;
//            }
//        }
//    }
//#endif

//    void Update()
//    {
//        while (_lines.TryDequeue(out var line))
//            ProcessLine(line);
//    }

//    void ProcessLine(string line)
//    {
//        // Expect: C,123456,742
//        var p = line.Split(',');
//        if (p.Length < 3 || !p[0].Equals("C", StringComparison.OrdinalIgnoreCase)) return;
//        if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long tsMs)) return;
//        if (!int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int peakRaw)) return;

//        float t = tsMs / 1000f;

//        float interval = (_lastEventTime > 0f) ? Mathf.Clamp(t - _lastEventTime, 0.15f, 2f) : 0f;
//        _lastEventTime = t;
//        LastIntervalSec = (interval > 0f) ? interval : LastIntervalSec;

//        if (interval > 0.15f && interval < 2f)
//        {
//            _recentIntervals.Enqueue(interval);
//            while (_recentIntervals.Count > 5) _recentIntervals.Dequeue();
//            float avgInt = Average(_recentIntervals);
//            CurrentRate = (avgInt > 0f) ? (60f / avgInt) : CurrentRate;
//        }

//        LastPeakRaw = peakRaw;

//        // Soft scoring (unchanged)
//        float rateScore = Map01(CurrentRate, minRate - 10, maxRate + 10);
//        float depthScore = Map01(peakRaw, goodForceMin - 80, goodForceMax + 80);
//        float score = Mathf.Clamp01(0.5f * (rateScore + depthScore));

//        _recentScores.Enqueue(score);
//        while (_recentScores.Count > scoreWindow) _recentScores.Dequeue();

//        _countThisSet++;
//        UpdateUI();

//        OnCompression?.Invoke(LastIntervalSec, peakRaw, CurrentRate);

//        // Finished the set → trigger pulse check
//        if (_countThisSet >= setSize)
//        {
//            _countThisSet = 0;
//            _cycleCount++;
//            OnSetComplete?.Invoke();

//            // Fire a prompt event so AudioPromptPlayer can speak
//            ShowPrompt(PromptType.CheckPulseBetweenSets, prompt_CheckPulseBetweenSets);
//            SafeTip("Check for pulse");

//            if (pulseController)
//            {
//                pulseController.EnablePulseCheck(
//                    enable: true,
//                    cycle: _cycleCount,
//                    max: maxCyclesBeforeRecovery,
//                    coachRef: this,
//                    patientRef: patient
//                );
//            }
//        }
//    }

//    void UpdateUI()
//    {
//        if (counterText) counterText.text = $"Compressions: {_countThisSet} / {setSize}";
//        if (rateText) rateText.text = (CurrentRate > 1f) ? $"Rate: {Mathf.RoundToInt(CurrentRate)}/min" : "Rate: --/min";
//        if (depthText) depthText.text = $"Force: {LastPeakRaw}";
//    }

//    void SafeTip(string msg) { if (tipText) tipText.text = msg; }

//    float Average(IEnumerable<float> vals) { float s = 0; int n = 0; foreach (var v in vals) { s += v; n++; } return n > 0 ? s / n : 0; }
//    float Map01(float x, float a, float b) => Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));

//    public float GetPerformanceScore()
//    {
//        float s = 0; int n = 0;
//        foreach (var v in _recentScores) { s += v; n++; }
//        return (n > 0) ? s / n : 0f;
//    }

//    // ===== Added: methods PulseCheckController expects =====
//    public void OnPulseCheckedRecover()
//    {
//        // Learner found a strong pulse
//        ShowPrompt(PromptType.Recovery, prompt_Recovery);
//        ShowPrompt(PromptType.RecoveryNextSteps, prompt_RecoveryNextSteps);
//        SafeTip("Strong pulse — recovery");
//    }

//    public void OnPulseCheckedContinueCPR()
//    {
//        // No/weak pulse → begin/continue CPR
//        ShowPrompt(PromptType.NoPulse, prompt_NoPulse);
//        ShowPrompt(PromptType.CPRActions, prompt_CPRActions);
//        SafeTip("No pulse — start/continue CPR");
//    }

//    // ===== Added: helper to fire the prompt event (and optionally mirror in tip) =====
//    void ShowPrompt(PromptType type, string msg)
//    {
//        // If you want the text to show somewhere, reuse tipText (optional)
//        if (tipText) tipText.text = msg;
//        OnPrompt?.Invoke(type, msg);
//    }
//}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using TMPro;
using UnityEngine;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.IO.Ports; // Windows Editor/Standalone
#endif

public class CPRCoach : MonoBehaviour
{
    // ===== Added: prompt event so AudioPromptPlayer can subscribe =====
    public event Action<PromptType, string> OnPrompt;

    [Header("Serial (Arduino Uno)")]
    public string portName = "COM3";
    public int baudRate = 115200;

    [Header("Scene Hooks")]
    [Tooltip("Assign the neck pulse trigger controller here.")]
    public PulseCheckController pulseController;   // expects EnablePulseCheck(bool,int,int,CPRCoach,PatientAnimatorBridge)
    [Tooltip("Assign the patient animator bridge if your PulseCheckController needs it.")]
    public PatientAnimatorBridge patient;

    [Header("UI (optional)")]
    public TextMeshPro counterText, rateText, depthText, tipText;

    [Header("Performance Targets")]
    public int setSize = 30;
    public int minRate = 100;
    public int maxRate = 120;
    public int goodForceMin = 350;
    public int goodForceMax = 650;
    public int scoreWindow = 10;

    [Header("Scenario")]
    [Tooltip("Number of 30-compression sets before recovery on the next pulse check.")]
    public int maxCyclesBeforeRecovery = 2; // passed to PulseCheckController

    // (Lightweight prompt strings just for audio/text hooks)
    [Header("Prompt Text (for audio hooks)")]
    [TextArea] public string prompt_CheckPulseBetweenSets = "Pause compressions. Check carotid pulse now for up to 10 seconds.";
    [TextArea] public string prompt_NoPulse = "No pulse detected — start CPR immediately!";
    [TextArea] public string prompt_CPRActions = "Place hands at the center of the chest and push hard and fast — ~5 cm deep, 100–120/min.";
    [TextArea] public string prompt_Recovery = "Strong pulse detected — patient recovering.";
    [TextArea] public string prompt_RecoveryNextSteps = "Monitor breathing, place in recovery position, reassess until help arrives.";

    // Events (unchanged)
    public event Action<float, int, float> OnCompression; // (intervalSec, peakRaw, rate)
    public event Action OnSetComplete;

    // Internals
    private readonly ConcurrentQueue<string> _lines = new();
    private Thread _readerThread;
    private volatile bool _running;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private SerialPort _sp;
#endif

    private int _countThisSet = 0;
    private int _cycleCount = 0; // number of completed 30-compression sets
    private float _lastEventTime = -1f;
    private readonly Queue<float> _recentIntervals = new();
    private readonly Queue<float> _recentScores = new();

    public float LastIntervalSec { get; private set; } = 0f;
    public int LastPeakRaw { get; private set; } = 0;
    public float CurrentRate { get; private set; } = 0f;

    void Start()
    {
        StartSerialOnly();
        UpdateUI();
    }

    void OnDestroy()
    {
        _running = false;
        try { _readerThread?.Join(200); } catch { }
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        try { if (_sp != null && _sp.IsOpen) _sp.Close(); } catch { }
#endif
    }

    // ---------- SERIAL ONLY ----------
    void StartSerialOnly()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        try
        {
            _sp = new SerialPort(portName, baudRate)
            {
                NewLine = "\n",
                ReadTimeout = 1000,
                DtrEnable = true, // helps Uno reset/enumerate cleanly
                RtsEnable = true
            };
            // helpful: log available ports
            try
            {
                var ports = SerialPort.GetPortNames();
                Debug.Log($"[CPRCoach] Ports: {(ports.Length == 0 ? "(none)" : string.Join(", ", ports))}");
            }
            catch { }

            _sp.Open();

            _running = true;
            _readerThread = new Thread(SerialLoop) { IsBackground = true };
            _readerThread.Start();

            SafeTip($"Serial OPEN {portName}@{baudRate}");
            Debug.Log($"[CPRCoach] OPEN {portName}@{baudRate}");
        }
        catch (Exception e)
        {
            SafeTip($"Serial OPEN FAIL {portName}: {e.Message}");
            Debug.LogError($"[CPRCoach] Serial open failed: {e.Message}");
        }
#else
        SafeTip("Serial only build: this platform does not support System.IO.Ports.");
        Debug.LogError("[CPRCoach] Serial not available on this platform.");
#endif
    }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    void SerialLoop()
    {
        // Uno resets on open; give it a moment
        Thread.Sleep(1500);
        while (_running)
        {
            try
            {
                var line = _sp.ReadLine();
                if (!string.IsNullOrWhiteSpace(line))
                    _lines.Enqueue(line.Trim());
            }
            catch (TimeoutException) { }
            catch (Exception e)
            {
                Debug.LogWarning($"[CPRCoach] Serial loop stopped: {e.Message}");
                _running = false;
            }
        }
    }
#endif

    void Update()
    {
        while (_lines.TryDequeue(out var line))
            ProcessLine(line);
    }

    void ProcessLine(string line)
    {
        // Expect: C,123456,742
        var p = line.Split(',');
        if (p.Length < 3 || !p[0].Equals("C", StringComparison.OrdinalIgnoreCase)) return;
        if (!long.TryParse(p[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long tsMs)) return;
        if (!int.TryParse(p[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int peakRaw)) return;

        float t = tsMs / 1000f;

        float interval = (_lastEventTime > 0f) ? Mathf.Clamp(t - _lastEventTime, 0.15f, 2f) : 0f;
        _lastEventTime = t;
        LastIntervalSec = (interval > 0f) ? interval : LastIntervalSec;

        if (interval > 0.15f && interval < 2f)
        {
            _recentIntervals.Enqueue(interval);
            while (_recentIntervals.Count > 5) _recentIntervals.Dequeue();
            float avgInt = Average(_recentIntervals);
            CurrentRate = (avgInt > 0f) ? (60f / avgInt) : CurrentRate;
        }

        LastPeakRaw = peakRaw;

        // Soft scoring (unchanged)
        float rateScore = Map01(CurrentRate, minRate - 10, maxRate + 10);
        float depthScore = Map01(peakRaw, goodForceMin - 80, goodForceMax + 80);
        float score = Mathf.Clamp01(0.5f * (rateScore + depthScore));

        _recentScores.Enqueue(score);
        while (_recentScores.Count > scoreWindow) _recentScores.Dequeue();

        _countThisSet++;
        UpdateUI();

        OnCompression?.Invoke(LastIntervalSec, peakRaw, CurrentRate);

        // Finished the set → trigger pulse check
        if (_countThisSet >= setSize)
        {
            _countThisSet = 0;
            _cycleCount++;
            OnSetComplete?.Invoke();

            // Fire a prompt event so AudioPromptPlayer can speak
            ShowPrompt(PromptType.CheckPulseBetweenSets, prompt_CheckPulseBetweenSets);
            SafeTip("Check for pulse");

            if (pulseController)
            {
                pulseController.EnablePulseCheck(
                    enable: true,
                    cycle: _cycleCount,
                    max: maxCyclesBeforeRecovery,
                    coachRef: this,
                    patientRef: patient
                );
            }
        }
    }

    void UpdateUI()
    {
        if (counterText) counterText.text = $"Compressions: {_countThisSet} / {setSize}";
        if (rateText) rateText.text = (CurrentRate > 1f) ? $"Rate: {Mathf.RoundToInt(CurrentRate)}/min" : "Rate: --/min";
        if (depthText) depthText.text = $"Force: {LastPeakRaw}";
    }

    void SafeTip(string msg) { if (tipText) tipText.text = msg; }

    float Average(IEnumerable<float> vals) { float s = 0; int n = 0; foreach (var v in vals) { s += v; n++; } return n > 0 ? s / n : 0; }
    float Map01(float x, float a, float b) => Mathf.Clamp01((x - a) / Mathf.Max(0.0001f, b - a));

    public float GetPerformanceScore()
    {
        float s = 0; int n = 0;
        foreach (var v in _recentScores) { s += v; n++; }
        return (n > 0) ? s / n : 0f;
    }

    // ===== Added: methods PulseCheckController expects =====
    public void OnPulseCheckedRecover()
    {
        // Learner found a strong pulse
        ShowPrompt(PromptType.Recovery, prompt_Recovery);
        ShowPrompt(PromptType.RecoveryNextSteps, prompt_RecoveryNextSteps);
        SafeTip("Strong pulse — recovery");
    }

    public void OnPulseCheckedContinueCPR()
    {
        // No/weak pulse → begin/continue CPR
        ShowPrompt(PromptType.NoPulse, prompt_NoPulse);
        ShowPrompt(PromptType.CPRActions, prompt_CPRActions);
        SafeTip("No pulse — start/continue CPR");
    }

    // ===== Added: helper to fire the prompt event (and optionally mirror in tip) =====
    void ShowPrompt(PromptType type, string msg)
    {
        // If you want the text to show somewhere, reuse tipText (optional)
        if (tipText) tipText.text = msg;
        OnPrompt?.Invoke(type, msg);
    }
}
