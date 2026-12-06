using UnityEngine;

public class NightFireflies : MonoBehaviour
{
    [Header("Skybox Settings")]
    public Material nightSkybox;

    private ParticleSystem fireflyParticles;
    private ParticleSystem.EmissionModule emissionModule;
    private bool isNight = false;

    void Awake()
    {
        fireflyParticles = GetComponent<ParticleSystem>();
        emissionModule = fireflyParticles.emission;
    }

    void Start()
    {
        CheckSkybox();
    }

    void Update()
    {
        // Check if the active skybox matches the assigned night skybox
        bool currentlyNight = (RenderSettings.skybox == nightSkybox);

        if (currentlyNight != isNight)
        {
            isNight = currentlyNight;
            SetFirefliesActive(isNight);
        }
    }

    void CheckSkybox()
    {
        isNight = (RenderSettings.skybox == nightSkybox);
        SetFirefliesActive(isNight);
    }

    void SetFirefliesActive(bool active)
    {
        // Toggling emission lets existing fireflies fade out naturally
        emissionModule.enabled = active;
    }
}
