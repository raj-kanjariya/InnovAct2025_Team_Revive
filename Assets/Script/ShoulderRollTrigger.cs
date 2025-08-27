using UnityEngine;

public class ShoulderRollTrigger : MonoBehaviour
{
    public PatientAnimatorBridge patient; // Assign in Inspector
    public Collider triggerCol;           // Assign this object's collider

    bool fired;

    void Reset()
    {
        triggerCol = GetComponent<Collider>();
        if (triggerCol) triggerCol.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (fired) return;
        if (!other.CompareTag("Hand")) return;

        fired = true;
        if (patient) patient.RollSupine();
        if (triggerCol) triggerCol.enabled = false; // prevent any future re-entries
    }
}
