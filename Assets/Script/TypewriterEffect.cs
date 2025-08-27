using System.Collections;
using UnityEngine;
using TMPro;

public class TypewriterEffect : MonoBehaviour
{
    public TMP_Text dialogueText; // Reference to the TMP UI Text component
    public float typingSpeed = 0.05f; // Speed of typewriting
    public AudioSource typingSound; // Publicly settable AudioSource for sound effect
    public float fadeOutTime = 1f; // Time for fade-out effect

    [TextArea(3, 10)]
    public string fullText; // Publicly settable text in Inspector

    private string currentText = "";

    void Start()
    {
        if (!string.IsNullOrEmpty(fullText))
        {
            StartCoroutine(TypeText());
        }
    }

    public void StartTyping(string newText)
    {
        StopAllCoroutines();
        fullText = newText;
        currentText = "";
        dialogueText.alpha = 1f; // Reset alpha
        StartCoroutine(TypeText());
    }

    IEnumerator TypeText()
    {
        if (typingSound != null)
        {
            typingSound.Play(); // Start typing sound effect
        }

        for (int i = 0; i <= fullText.Length; i++)
        {
            currentText = fullText.Substring(0, i);

            // Add an underscore after each word
            if (i > 0 && fullText[i - 1] == ' ')
            {
                currentText += "_";
            }

            dialogueText.text = currentText;
            yield return new WaitForSeconds(typingSpeed);
        }

        if (typingSound != null)
        {
            typingSound.Stop(); // Stop typing sound effect once typing is complete
        }

        yield return new WaitForSeconds(2f); // Wait for 1 second before fading out
       // StartCoroutine(FadeOutText());    // On it, whenever you want to off text after typewriting effect.
    }

    IEnumerator FadeOutText()
    {
        float startAlpha = dialogueText.alpha;
        float elapsedTime = 0f;

        while (elapsedTime < fadeOutTime)
        {
            elapsedTime += Time.deltaTime;
            dialogueText.alpha = Mathf.Lerp(startAlpha, 0f, elapsedTime / fadeOutTime);
            yield return null;
        }

        dialogueText.alpha = 0f; // Ensure text fully disappears
    }
}