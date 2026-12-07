using System.Collections.Generic;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public sealed class CompanionTextContrast : MonoBehaviour
{
    [Tooltip("Canvas scale at which the authored text material is used as-is. A scale of 2 is 4K on this canvas.")]
    [SerializeField, Min(0.01f)] float fullDetailScale = 2f;
    [Tooltip("Canvas scale at which the low-resolution contrast adjustment reaches full strength.")]
    [SerializeField, Min(0.01f)] float lowDetailScale = .65f;
    [SerializeField, Range(0, .25f)] float strokeBoost = .16f;
    [SerializeField, Range(0, 1)] float inkBlend = .4f;
    [SerializeField] Color32 darkInk = new Color32(17, 12, 7, 255);

    static readonly int FaceDilate = Shader.PropertyToID("_FaceDilate");

    struct LabelStyle
    {
        public TMP_Text Label;
        public Material Material;
        public Color Color;
    }

    readonly Dictionary<Material, Material> strengthenedMaterials = new();
    Canvas canvas;
    LabelStyle[] labels;
    float lastStrength = -1f;

    void OnEnable()
    {
        canvas = GetComponent<Canvas>();
        var text = GetComponentsInChildren<TMP_Text>(true);
        labels = new LabelStyle[text.Length];
        for (int i = 0; i < text.Length; i++)
        {
            labels[i] = new LabelStyle
            {
                Label = text[i],
                Material = text[i].fontSharedMaterial,
                Color = text[i].color
            };
        }

        lastStrength = -1f;
    }

    void LateUpdate()
    {
        float strength = Mathf.InverseLerp(fullDetailScale, lowDetailScale, canvas.scaleFactor);
        if (Mathf.Approximately(strength, lastStrength))
            return;

        lastStrength = strength;
        foreach (var style in labels)
        {
            if (style.Label == null)
                continue;

            style.Label.fontSharedMaterial = strength > 0f
                ? GetStrengthenedMaterial(style.Material, strength)
                : style.Material;

            var color = Color.Lerp(style.Color, darkInk, strength * inkBlend);
            color.a = style.Label.color.a;
            style.Label.color = color;
        }
    }

    Material GetStrengthenedMaterial(Material source, float strength)
    {
        if (source == null || !source.HasProperty(FaceDilate))
            return source;

        if (!strengthenedMaterials.TryGetValue(source, out var material))
        {
            material = new Material(source) { name = source.name + " (Small UI)" };
            strengthenedMaterials.Add(source, material);
        }

        material.SetFloat(FaceDilate, source.GetFloat(FaceDilate) + strength * strokeBoost);
        return material;
    }

    void OnDisable()
    {
        if (labels != null)
            foreach (var style in labels)
            {
                if (style.Label == null)
                    continue;

                style.Label.fontSharedMaterial = style.Material;
                var color = style.Color;
                color.a = style.Label.color.a;
                style.Label.color = color;
            }

        foreach (var material in strengthenedMaterials.Values)
            Destroy(material);
        strengthenedMaterials.Clear();
    }
}
