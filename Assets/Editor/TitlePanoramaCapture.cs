using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Captures a 360-degree panorama of whatever scene is open and saves it as the Title screen backdrop.
///
/// HOW TO USE: open FishingMiniGameScene, fly the Scene view camera to the spot you want the view
/// from (for example the end of the dock at eye height), then run
///     Tools > Highland Coasts > Capture Title Panorama From Scene View
/// It writes Assets/TitleBackdrop/TitlePanorama.png and updates TitleSkybox.mat. TitleScene already
/// uses that material, so just re-run this whenever the Fishing environment changes.
/// </summary>
public static class TitlePanoramaCapture
{
    const string Folder = "Assets/TitleBackdrop";
    const string PngPath = Folder + "/TitlePanorama.png";
    const string MatPath = Folder + "/TitleSkybox.mat";

    [MenuItem("Tools/Highland Coasts/Capture Title Panorama From Scene View")]
    static void FromSceneView()
    {
        var sv = SceneView.lastActiveSceneView;
        if (sv == null) { EditorUtility.DisplayDialog("Title Panorama", "Open a Scene view first.", "OK"); return; }
        CaptureAt(sv.camera.transform.position, 2048);
    }

    public static void CaptureAt(Vector3 position, int faceSize)
    {
        Directory.CreateDirectory(Folder);

        var go = new GameObject("PanoramaCamera") { hideFlags = HideFlags.HideAndDontSave };
        go.transform.position = position;
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 3000f;

        var cube = new RenderTexture(faceSize, faceSize, 24, RenderTextureFormat.ARGB32) { dimension = UnityEngine.Rendering.TextureDimension.Cube };
        var equi = new RenderTexture(faceSize * 2, faceSize, 0, RenderTextureFormat.ARGB32);
        var prev = RenderTexture.active;
        try
        {
            cube.Create(); equi.Create();
            cam.RenderToCubemap(cube);
            cube.ConvertToEquirect(equi);

            RenderTexture.active = equi;
            var tex = new Texture2D(equi.width, equi.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, equi.width, equi.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(PngPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        finally
        {
            RenderTexture.active = prev;
            cube.Release(); equi.Release();
            Object.DestroyImmediate(cube); Object.DestroyImmediate(equi);
            Object.DestroyImmediate(go);
        }

        AssetDatabase.ImportAsset(PngPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(PngPath);
        imp.textureType = TextureImporterType.Default;
        imp.mipmapEnabled = false;
        imp.wrapModeU = TextureWrapMode.Repeat;
        imp.wrapModeV = TextureWrapMode.Clamp;
        imp.maxTextureSize = 4096;
        imp.textureCompression = TextureImporterCompression.Compressed;
        imp.SaveAndReimport();

        var tex2D = AssetDatabase.LoadAssetAtPath<Texture2D>(PngPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Skybox/Panoramic"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        mat.SetTexture("_MainTex", tex2D);
        mat.SetFloat("_Mapping", 1f);       // latitude/longitude layout
        mat.SetFloat("_ImageType", 0f);     // full 360
        mat.SetFloat("_Exposure", 1f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        Debug.Log("[TitleBackdrop] Panorama captured at " + position + " -> " + PngPath);
    }
}
