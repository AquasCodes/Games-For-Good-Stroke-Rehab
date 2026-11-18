using UnityEngine;

/// <summary>
/// Keeps Buddy's push-to-talk (SPACE) switched off while the player is arriving: seated in the cable car
/// waiting to get up (which also uses SPACE) and during the walk to the door.
///
/// It only READS the scene's ArrivalWalk (IsWaitingForGetUp / IsWalking) and uses AvatarBrain.ScriptedLock,
/// so no gameplay script is changed. In a scene with no ArrivalWalk it does nothing. It re-asserts the lock
/// every frame, so the DialogueDirector releasing its own lock at the end of a sequence can't open a gap.
/// Lives on the AICompanion prefab next to AvatarBrain.
/// </summary>
[DefaultExecutionOrder(100)]
public class ArrivalInputLock : MonoBehaviour
{
    [Header("Wiring (leave empty to auto-find)")]
    public AvatarBrain brain;

    DialogueDirector _director;
    ArrivalWalk _arrival;
    bool _held;

    void Awake()
    {
        if (brain == null) brain = GetComponent<AvatarBrain>();
        _director = GetComponent<DialogueDirector>();
    }

    void Start() { _arrival = FindAnyObjectByType<ArrivalWalk>(); }

    void LateUpdate()
    {
        if (brain == null || _arrival == null) return;

        if (_arrival.IsWalking || _arrival.IsWaitingForGetUp)
        {
            brain.ScriptedLock = true;
            _held = true;
        }
        else if (_held)
        {
            _held = false;
            // The dialogue director holds its own lock while a sequence plays; only release ours.
            if (_director == null || !_director.IsPlaying) brain.ScriptedLock = false;
        }
    }

    void OnDisable()
    {
        if (_held && brain != null && (_director == null || !_director.IsPlaying)) brain.ScriptedLock = false;
        _held = false;
    }
}
