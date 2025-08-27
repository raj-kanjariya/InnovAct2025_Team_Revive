// AudioPromptPlayer.cs
// Subscribes to CPRCoach.OnPrompt and plays the matching AudioClip.

using System;
using System.Linq;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class AudioPromptPlayer : MonoBehaviour
{
    [Serializable]
    public struct PromptClip
    {
        public PromptType type;
        public AudioClip clip;
    }

    [Header("Refs")]
    public CPRCoach coach;           // drag CPRCoach here
    public AudioSource audioSource;  // will auto-grab if null

    [Header("Clips")]
    public PromptClip[] clips;

    [Header("Behavior")]
    [Tooltip("Stop any current audio when a new prompt arrives.")]
    public bool interruptOnNewPrompt = true;

    [Tooltip("Don’t replay the same clip if the same prompt repeats consecutively.")]
    public bool avoidImmediateRepeat = true;

    [Tooltip("Play even if no clip is assigned (ignored).")]
    public bool logMissingClip = true;

    private PromptType? _lastTypePlayed = null;

    void Reset()
    {
        audioSource = GetComponent<AudioSource>();
        if (audioSource)
        {
            audioSource.playOnAwake = false;
            audioSource.loop = false;
        }
    }

    void OnEnable()
    {
        if (!audioSource) audioSource = GetComponent<AudioSource>();
        if (coach) coach.OnPrompt += HandlePrompt;
    }

    void OnDisable()
    {
        if (coach) coach.OnPrompt -= HandlePrompt;
    }

    void HandlePrompt(PromptType type, string _)
    {
        if (avoidImmediateRepeat && _lastTypePlayed == type && audioSource && audioSource.isPlaying)
            return;

        var match = clips.FirstOrDefault(c => c.type == type);
        if (match.clip == null)
        {
            if (logMissingClip)
                Debug.Log($"AudioPromptPlayer: no clip mapped for {type}");
            _lastTypePlayed = null;
            return;
        }

        if (interruptOnNewPrompt && audioSource.isPlaying)
            audioSource.Stop();

        audioSource.clip = match.clip;
        audioSource.Play();
        _lastTypePlayed = type;
    }
}
