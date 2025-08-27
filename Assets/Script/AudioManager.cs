using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AudioManager : MonoBehaviour
{
    public AudioClip[] audioclips;
    AudioSource audiosource;

    void Awake()
    {
        audiosource = GetComponent<AudioSource>(); 
    }

    public void PlayAudioByIndex(int index)
    {
        StartCoroutine(WaitForFetchClip(index));
    }

    IEnumerator WaitForFetchClip(int index)
    {
        yield return new WaitForSeconds(.01f);

        if (index >= 0 && index < audioclips.Length && audiosource != null)
        {
            audiosource.clip = audioclips[index];
            audiosource.Play();
        }
        else
        {
            Debug.LogWarning("Audio index out of range: " + index);
        }
    }
}
