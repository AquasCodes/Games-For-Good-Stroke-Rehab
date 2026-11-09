using UnityEngine;

public class DoorInteraction : MonoBehaviour
{
    [Header("Assign the Parent Door Animator")]
    public Animator doorAnimator;

    [Header("Target settings")]
    [SerializeField] private string playerTag = "Player";

    private void Start()
    {
        if (doorAnimator != null)
        {
            // Start the doors in the closed state logic
            doorAnimator.SetBool("IsOpen", false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log($"Something entered: {other.gameObject.name}");

        if (other.CompareTag(playerTag))
        {
            Debug.Log("<color=green><b>Player detected!</b> Opening doors.</color>");
            if (doorAnimator != null) doorAnimator.SetBool("IsOpen", true);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        Debug.Log($"Something left: {other.gameObject.name}");

        if (other.CompareTag(playerTag))
        {
            Debug.Log("<color=red><b>Player left!</b> Closing doors.</color>");
            if (doorAnimator != null) doorAnimator.SetBool("IsOpen", false);
        }
    }
}
