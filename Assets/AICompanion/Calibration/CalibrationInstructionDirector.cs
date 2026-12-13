using TMPro;
using UnityEngine;

/// <summary>
/// STARTS THE RIGHT MOVEMENT INSTRUCTIONS AT THE RIGHT TIME in the Calibration scene.
///
/// The 12 calibration poses belong to 5 movements. When the player moves on to the FIRST pose of a new
/// movement, that movement's instructions start (and the previous ones are cut off). Moving between poses
/// of the same movement does nothing. Going back (B) into an earlier movement plays its instructions again.
/// When the pose recording is finished and the player picks their movements, the optional Selection
/// instructions play.
///
/// It listens to CalibrationManager.StepChanged, so it changes nothing about how calibration works.
/// It also keeps the "Step n of 12 | Movement m of 5" label up to date.
/// </summary>
public class CalibrationInstructionDirector : MonoBehaviour
{
    [Header("Wiring")]
    public MovementInstructionPlayer player;
    public TextMeshProUGUI stepLabel;

    [Header("Instructions (one per movement, in game order)")]
    [Tooltip("1 Elbow Extension, 2 Side Arm Raise, 3 Back Knee Bend, 4 Leg Sweep, 5 Leg Sweep Seated.")]
    public MovementInstruction[] movements = new MovementInstruction[5];
    [Tooltip("Optional: played when the player reaches 'choose your movements'.")]
    public MovementInstruction selection;

    [Header("Behaviour")]
    [Tooltip("Start instructions automatically when a movement begins. Untick to control them from the preview panel only.")]
    public bool autoPlay = true;
    [Tooltip("Which movement each of the 12 calibration poses belongs to (index = pose number).")]
    public int[] movementOfPose = { 0, 0, 1, 1, 2, 2, 3, 3, 3, 4, 4, 4 };

    public int CurrentMovement { get { return _movement; } }

    const int SelectionStage = -2;
    int _movement = -1;

    void OnEnable() { CalibrationManager.StepChanged += OnStepChanged; }

    void OnDisable()
    {
        CalibrationManager.StepChanged -= OnStepChanged;
        if (player != null) player.Stop();
    }

    void OnStepChanged(bool isPoseStep, int index)
    {
        if (isPoseStep)
        {
            if (index < 0 || index >= movementOfPose.Length) return;
            int m = movementOfPose[index];
            if (stepLabel != null)
                stepLabel.text = "Step " + (index + 1) + " of " + movementOfPose.Length + "  |  Movement " + (m + 1) + " of " + movements.Length;
            if (m != _movement)
            {
                _movement = m;
                if (autoPlay) PlayMovement(m);
            }
        }
        else
        {
            if (stepLabel != null) stepLabel.text = "Choose your movements";
            if (_movement != SelectionStage)
            {
                _movement = SelectionStage;
                if (autoPlay && player != null) player.Play(selection);
            }
        }
    }

    // ---------- Also used by the preview panel ----------

    public void PlayMovement(int index)
    {
        if (player == null || movements == null || movements.Length == 0) return;
        index = Mathf.Clamp(index, 0, movements.Length - 1);
        player.Play(movements[index]);
    }
}
