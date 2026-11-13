using UnityEngine;

public class DoorInteraction : MonoBehaviour
{
    [Header("Assign the Parent Door Animator")]
    public Animator doorAnimator;

    [Header("Target settings")]
    [SerializeField] private string playerTag = "Player";

    private void Start()
    {
        SetOpen(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag)) SetOpen(true);
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag)) SetOpen(false);
    }

    private void SetOpen(bool open)
    {
        if (doorAnimator != null) doorAnimator.SetBool("IsOpen", open);
    }
}
