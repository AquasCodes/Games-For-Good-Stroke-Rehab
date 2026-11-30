using UnityEngine;

/// <summary>
/// DEVELOPER PREVIEW PANEL for tuning the movement instructions without walking through calibration.
/// Shows only in the Editor and development builds. Lets you jump to any movement, replay it, stop it,
/// and switch the voice off (subtitles and bubble still show, so tuning costs nothing).
///
/// It plays the instructions only; it does not change the calibration step or the recorded poses.
/// </summary>
public class MovementInstructionPreview : MonoBehaviour
{
    public CalibrationInstructionDirector director;
    public MovementInstructionPlayer player;
    public bool visible = true;

    int _movement;

    void Awake()
    {
        if (director == null) director = FindAnyObjectByType<CalibrationInstructionDirector>();
        if (player == null && director != null) player = director.player;
    }

    void OnGUI()
    {
        // Debug.isDebugBuild is true in the Editor and in development builds only.
        if (!Debug.isDebugBuild || !visible || director == null || player == null) return;

        // Right half of the screen (the left half is the instruction panel), above the playback bar.
        float half = Screen.width * 0.5f;
        float w = Mathf.Min(560f, half - 20f);
        var r = new Rect(half + (half - w) * 0.5f, Screen.height - 150f, w, 88f);
        GUI.Box(r, GUIContent.none);
        GUILayout.BeginArea(new Rect(r.x + 8f, r.y + 6f, r.width - 16f, r.height - 12f));

        string name = director.movements != null && _movement < director.movements.Length && director.movements[_movement] != null
                      ? director.movements[_movement].movementName : "(none)";
        GUILayout.Label("Instruction preview: movement " + (_movement + 1) + " of " + director.movements.Length + "  " + name
                        + (player.IsPlaying ? "   [playing]" : ""));

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("< Prev", GUILayout.Width(60f))) { _movement = Mathf.Max(0, _movement - 1); director.PlayMovement(_movement); }
        if (GUILayout.Button("Play / Replay")) director.PlayMovement(_movement);
        if (GUILayout.Button("Next >", GUILayout.Width(60f))) { _movement = Mathf.Min(director.movements.Length - 1, _movement + 1); director.PlayMovement(_movement); }
        if (GUILayout.Button("Stop", GUILayout.Width(50f))) player.Stop();
        player.speakWithVoice = GUILayout.Toggle(player.speakWithVoice, "Voice", GUILayout.Width(55f));
        GUILayout.EndHorizontal();

        GUILayout.EndArea();
    }
}
