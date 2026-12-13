using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ONE-CLICK SETUP for the Calibration movement instructions. Two menu items:
///
///   Tools > Highland Coasts > Calibration > Create Starter Movement Instructions
///       Makes the 5 movement assets (plus one for the selection screen) with PLACEHOLDER wording and timing,
///       in Assets/AICompanion/Calibration/Movements. Existing assets are never overwritten. Rewrite the
///       wording in the Inspector.
///
///   Tools > Highland Coasts > Calibration > Add Instructions To Open Scene
///       With the Calibration (or MotionTest) scene open: adds a "CalibrationInstructions" object with the
///       player, director and preview panel, wired to the scene's StepLabel, SubtitleText and
///       AnimationSlot, and to the five assets. Save the scene afterwards.
/// </summary>
public static class CalibrationInstructionSetup
{
    const string Folder = "Assets/AICompanion/Calibration/Movements";

    class Starter
    {
        public string file, name;
        public float[] times;
        public string[] texts;
    }

    // In game order. The numbers in the file names are only names.
    static readonly Starter[] Starters =
    {
        new Starter { file = "Movement3_ElbowExtension", name = "Elbow Extension",
            times = new[] { 0f, 8f },
            texts = new[] {
                "Let's start with an arm movement. Keep your elbow pointing down, and bend your forearm toward your chest.",
                "Then reach your arm forward in front of you, as far as is comfortable." } },
        new Starter { file = "Movement5_SideArmRaise", name = "Side Arm Raise",
            times = new[] { 0f, 7f },
            texts = new[] {
                "Another arm movement. Stand with both feet planted and both arms down at your sides.",
                "Keep your arm straight, and raise it up out to the side." } },
        new Starter { file = "Movement1_BackKneeBend", name = "Back Knee Bend",
            times = new[] { 0f, 8f },
            texts = new[] {
                "Now the back knee bend. Stand tall, with your legs straight down, side by side.",
                "Now bend one knee backward, so your foot lifts up behind you. Keep your thigh pointing straight down." } },
        new Starter { file = "Movement2_LegSweep", name = "Leg Sweep",
            times = new[] { 0f, 7f, 13f },
            texts = new[] {
                "Next is the leg sweep. Stand with your legs together, pointing straight down.",
                "Keep your leg straight, and raise it out in front of you.",
                "Then swing it out to the side, still nice and straight." } },
        new Starter { file = "Movement4_LegSweepSeated", name = "Leg Sweep Seated",
            times = new[] { 0f, 7f, 13f },
            texts = new[] {
                "This one is done sitting down. Sit in the chair with both feet planted on the ground.",
                "Lift one leg forward, so your foot points out in front of you.",
                "Then, with your leg still in the air, turn it out to the side." } },
        new Starter { file = "Selection_ChooseMovements", name = "Choose your movements",
            times = new[] { 0f },
            texts = new[] {
                "Great work. Now choose which movements you would like to use for each activity. Use the up and down arrows, then press Space." } },
    };

    [MenuItem("Tools/Highland Coasts/Calibration/Create Starter Movement Instructions")]
    public static void CreateStarters()
    {
        EnsureFolder("Assets/AICompanion/Calibration");
        EnsureFolder(Folder);

        int created = 0;
        foreach (var s in Starters)
        {
            string path = Folder + "/" + s.file + ".asset";
            if (AssetDatabase.LoadAssetAtPath<MovementInstruction>(path) != null) continue;

            var ins = ScriptableObject.CreateInstance<MovementInstruction>();
            ins.movementName = s.name;
            ins.notes = "Placeholder wording and timing. Rewrite to match the drawn animation.";
            ins.cues = new List<InstructionCue>();
            for (int i = 0; i < s.texts.Length; i++)
                ins.cues.Add(new InstructionCue { atSeconds = s.times[i], text = s.texts[i] });
            AssetDatabase.CreateAsset(ins, path);
            created++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Calibration] Created " + created + " starter movement instruction asset(s) in " + Folder + ".");
    }

    [MenuItem("Tools/Highland Coasts/Calibration/Add Instructions To Open Scene")]
    public static void AddToScene()
    {
        CreateStarters();

        var stepLabel = FindText("StepLabel");
        var subtitle = FindText("SubtitleText");
        // The portrait also has a label with this name, so pick the one inside the animation slot.
        TextMeshProUGUI placeholder = null;
        var slot = FindImage("AnimationSlot");
        if (slot != null) placeholder = slot.GetComponentInChildren<TextMeshProUGUI>(true);
        var animImage = FindImage("AnimationImage");
        if (stepLabel == null || subtitle == null || animImage == null)
        {
            Debug.LogError("[Calibration] Open the Calibration (or MotionTest) scene first. Could not find StepLabel, " +
                           "SubtitleText and AnimationImage in the open scene.");
            return;
        }

        var existing = Object.FindFirstObjectByType<CalibrationInstructionDirector>(FindObjectsInactive.Include);
        GameObject go = existing != null ? existing.gameObject : new GameObject("CalibrationInstructions");
        if (existing == null) Undo.RegisterCreatedObjectUndo(go, "Add Calibration Instructions");

        var player = go.GetComponent<MovementInstructionPlayer>() ?? Undo.AddComponent<MovementInstructionPlayer>(go);
        var director = go.GetComponent<CalibrationInstructionDirector>() ?? Undo.AddComponent<CalibrationInstructionDirector>(go);
        var preview = go.GetComponent<MovementInstructionPreview>() ?? Undo.AddComponent<MovementInstructionPreview>(go);

        var pso = new SerializedObject(player);
        pso.FindProperty("subtitleText").objectReferenceValue = subtitle;
        pso.FindProperty("animationImage").objectReferenceValue = animImage;
        pso.FindProperty("placeholderLabel").objectReferenceValue = placeholder != null ? placeholder.gameObject : null;
        pso.FindProperty("placeholderText").objectReferenceValue = placeholder;
        pso.ApplyModifiedProperties();

        var dso = new SerializedObject(director);
        dso.FindProperty("player").objectReferenceValue = player;
        dso.FindProperty("stepLabel").objectReferenceValue = stepLabel;
        var arr = dso.FindProperty("movements");
        arr.arraySize = 5;
        for (int i = 0; i < 5; i++)
            arr.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<MovementInstruction>(Folder + "/" + Starters[i].file + ".asset");
        dso.FindProperty("selection").objectReferenceValue = AssetDatabase.LoadAssetAtPath<MovementInstruction>(Folder + "/" + Starters[5].file + ".asset");
        dso.ApplyModifiedProperties();

        var vso = new SerializedObject(preview);
        vso.FindProperty("director").objectReferenceValue = director;
        vso.FindProperty("player").objectReferenceValue = player;
        vso.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
        Debug.Log("[Calibration] Instructions added to the open scene. Save the scene (Ctrl+S).", go);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static TextMeshProUGUI FindText(string objectName)
    {
        foreach (var t in Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.gameObject.name == objectName && t.gameObject.scene.IsValid()) return t;
        return null;
    }

    static Image FindImage(string objectName)
    {
        foreach (var i in Object.FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (i.gameObject.name == objectName && i.gameObject.scene.IsValid()) return i;
        return null;
    }
}
