using UnityEngine;

public class CableCarInteraction : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("The canvas or panel containing the quick travel map buttons.")]
    [SerializeField] private GameObject mapUIPanel;

    private void Start()
    {
        // Ensure the map UI is hidden when the game starts
        if (mapUIPanel != null)
        {
            mapUIPanel.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (mapUIPanel != null)
            {
                mapUIPanel.SetActive(true);
                // Unlock cursor so user can click map buttons
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (mapUIPanel != null)
            {
                mapUIPanel.SetActive(false);
                // Relock cursor when exiting cable car zone
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }
    }
}