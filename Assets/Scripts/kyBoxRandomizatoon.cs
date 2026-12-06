using UnityEngine;

public class kyBoxRandomizatoon : MonoBehaviour
{
    [Header("Skybox Materials")]
    public Material[] skyboxes;

    void Start()
    {
        if (skyboxes == null || skyboxes.Length == 0)
        {
            return;
        }

        int randomINT = Random.Range(0, skyboxes.Length);
        RenderSettings.skybox = skyboxes[randomINT];

        // DynamicGI.UpdateEnvironment();
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
