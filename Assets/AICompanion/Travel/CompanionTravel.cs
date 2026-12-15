using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Lets the companion take the player to the hub, the fishing spot or the climbing cliffs when asked.
/// Each method is wired to one row on the companion's AvatarActions (go_to_hub, go_to_fishing, go_to_climbing).
/// Travel uses the game's own fade (FastTravelManager) and starts once she has finished her reply, so she is not
/// cut off mid-sentence.
/// </summary>
[DisallowMultipleComponent]
public sealed class CompanionTravel : MonoBehaviour
{
    public const string HubScene = "HubScene";
    public const string FishingScene = "FishingMiniGameScene";
    public const string ClimbingScene = "RockClimbingMinigameScene";

    [Tooltip("The longest wait, in seconds, for her reply to finish before travel starts anyway.")]
    [SerializeField] float maxWaitForReply = 10f;
    [Tooltip("Text mode without sound: seconds to leave her reply on screen before travel starts.")]
    [SerializeField] float readingTime = 2.5f;

    AvatarBrain brain;
    AvatarActions actions;
    string pendingScene;

    void Awake()
    {
        brain = GetComponentInParent<AvatarBrain>(true);
        actions = GetComponentInParent<AvatarActions>(true);
    }

    public void GoToHub() => GoTo(HubScene, "the hub");
    public void GoToFishing() => GoTo(FishingScene, "the fishing spot");
    public void GoToClimbing() => GoTo(ClimbingScene, "the climbing cliffs");

    void GoTo(string scene, string place)
    {
        if (SceneManager.GetActiveScene().name == scene)
        {
            Reply("You and the person are already at " + place + ". Tell them so, in one short line. Nothing changed.");
            return;
        }
        if (pendingScene != null || FastTravelManager.IsTransitioning || CompanionProfileHud.IsEditing ||
            !Application.CanStreamedLevelBeLoaded(scene))
        {
            Reply("The trip to " + place + " can not start right now. Tell the person, in one short line, to ask again in a moment.");
            return;
        }

        pendingScene = scene;
        StartCoroutine(TravelAfterReply());
    }

    // The action runs BEFORE her reply is made and spoken, so wait for the reply to come and go, then travel.
    IEnumerator TravelAfterReply()
    {
        float start = Time.unscaledTime;
        bool sawThinking = false, sawSpeaking = false;
        while (brain != null && Time.unscaledTime - start < maxWaitForReply)
        {
            var state = brain.CurrentState;
            if (state == AvatarBrain.State.Speaking) sawSpeaking = true;
            else if (state == AvatarBrain.State.Thinking) sawThinking = true;
            else if (state == AvatarBrain.State.Error) break;
            else if (sawSpeaking || sawThinking) break;   // the reply is done
            yield return null;
        }
        // A silent Text-mode reply only appears in her speech bubble: give the player a moment to read it.
        if (!sawSpeaking && sawThinking && brain != null && brain.TextMode)
            yield return new WaitForSecondsRealtime(readingTime);
        else
            yield return new WaitForSecondsRealtime(.3f);
        Travel();
    }

    // Hiding the companion (H) mid-reply stops its coroutines; travel at once rather than never.
    void OnDisable()
    {
        if (pendingScene != null) Travel();
    }

    void Travel()
    {
        string scene = pendingScene;
        pendingScene = null;
        if (scene == null) return;
        if (!FastTravelManager.TravelToScene(scene))
            Debug.LogWarning("[CompanionTravel] Could not start the trip to " + scene + ".");
    }

    void Reply(string whatToTellHer)
    {
        if (actions != null) actions.Reply(whatToTellHer);
    }
}
