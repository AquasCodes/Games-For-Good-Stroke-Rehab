using UnityEngine;

/// <summary>
/// Trigger zone for a fishing spot. Shows the "Press [E] to start fishing" prompt
/// while the player is inside and bridges the FishingMinigame events to the rod and
/// water-facing components. Enter/exit, prompt and event wiring live in the base.
/// </summary>
public class FishingTrigger : MinigameTriggerBase
{
    [Header("Minigame")]
    [SerializeField] private FishingMinigame minigame;

    [Header("UI")]
    [Tooltip("Panel shown while the player stands in the trigger area.")]
    [SerializeField] private GameObject promptPanel;

    [Header("Rod & Camera")]
    [Tooltip("Handles rod pickup and return. Auto-found in the scene if not assigned.")]
    [SerializeField] private FishingRodHandler rodHandler;

    [Tooltip("Turns the player toward the water. Auto-found, or created at runtime if missing.")]
    [SerializeField] private FishingWaterFacing waterFacing;

    private CoachBirdPrompt coachBird;  // bird speech bubble when available; promptPanel fallback otherwise

    public FishingMinigame Minigame => minigame;
    protected override GameObject PromptPanel => promptPanel;

    private void Start()
    {
        if (minigame == null) minigame = FindAnyObjectByType<FishingMinigame>();

        if (rodHandler == null) rodHandler = GetComponent<FishingRodHandler>();
        if (rodHandler == null) rodHandler = FindAnyObjectByType<FishingRodHandler>();

        // Facing can be authored as its own component; if missing, add one next to
        // the rod handler (or on this object) so the feature works without extra setup.
        if (waterFacing == null) waterFacing = FindAnyObjectByType<FishingWaterFacing>();
        if (waterFacing == null)
        {
            Transform host = rodHandler != null ? rodHandler.transform : transform;
            waterFacing = host.gameObject.AddComponent<FishingWaterFacing>();
        }

        BindSession(minigame);

        if (promptPanel == null)
        {
            // Prefer the coach bird's speech bubble; fall back to a screen prompt
            coachBird = CoachBirdPrompt.FindInScene();
            if (coachBird != null) coachBird.EnsureBuilt();
            else BuildDefaultPrompt();
        }

        HidePrompt();
    }

    protected override void OnSessionStarted()
    {
        base.OnSessionStarted();
        if (waterFacing != null) waterFacing.FaceWater();
        if (rodHandler != null) rodHandler.PickUp();
    }

    protected override void OnSessionEnded()
    {
        if (rodHandler != null) rodHandler.PutAway();
        if (waterFacing != null) waterFacing.ResetPitch();
        base.OnSessionEnded();
    }

    protected override void ShowPrompt()
    {
        if (Session != null && Session.IsActiveSession) return;
        if (PlayerController.IsCapturyMode) return;

        if (coachBird != null) coachBird.Show();
        else if (promptPanel != null) promptPanel.SetActive(true);
    }

    protected override void HidePrompt()
    {
        if (coachBird != null) coachBird.Hide();
        else if (promptPanel != null) promptPanel.SetActive(false);
    }

    /// <summary>Builds the fallback prompt UI when no promptPanel is assigned.</summary>
    private void BuildDefaultPrompt()
    {
        promptPanel = UIFactory.CreatePrompt(
            "FishingPromptUI",
            "Press [E] to start fishing",
            28,
            new Vector2(0.78f, 0.15f),
            new Vector2(600f, 60f));
        promptPanel.SetActive(false);
    }
}
