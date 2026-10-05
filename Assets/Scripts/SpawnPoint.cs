using UnityEngine;

public class SpawnPoint : MonoBehaviour
{
    [Header("Spawn Settings")]
    [Tooltip("If disabled, players keep their scene-assigned position (used in the Hub).")]
    [SerializeField] private bool applyOnStart = true;

    private void Start()
    {
        if (!applyOnStart) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        // Disable CharacterController while teleporting so it doesn't override position
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;

        player.transform.SetPositionAndRotation(transform.position, transform.rotation);

        if (controller != null) controller.enabled = true;

        // Reset camera pitch so the player looks straight ahead
        MouseLook look = player.GetComponentInChildren<MouseLook>();
        if (look != null) look.ResetPitch();
    }

    // Visualize the exit direction in the editor
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, 0.4f);
        Gizmos.DrawRay(transform.position, transform.forward * 2f);
    }
}