using UnityEngine;
using System.Linq;
using System.Collections.Generic;

public class Blob2D : MonoBehaviour
{
    [System.Serializable]
    public struct EmotionPreset
    {
        public string name;
        public float scale;
        public float speed;
        public float distortion;
        public Color color;
    }

    [System.Serializable]
    public class BlobLayer
    {
        public LineRenderer lineRenderer;

        // Current Visual State
        public float currentScale;
        public float currentSpeed;
        public float currentDistort;
        public Color currentColor;
        public float currentAlpha;

        // Target Visual State
        public float targetScale;
        public float targetSpeed;
        public float targetDistort;
        public Color targetColor;
        public float targetAlpha;
    }

    [Header("Audio Reactivity (Lip Sync)")]
    public AudioSource audioSource; // <-- Drag your AudioSource here!
    public float lipSyncSensitivity = 0.5f; // How much it reacts (0.5 is usually good)
    public float maxLipSyncBoost = 1.0f; // Clamp so it doesn't explode

    [Header("Global Settings")]
    public int pointCount = 100;
    public float transitionSpeed = 2.0f;
    public Material lineMaterial;

    [Header("Layer Settings")]
    [Range(1, 5)] public int numberOfLayers = 3;
    public float baseRadius = 2.0f;
    public float layerGap = 0.5f;

    [Header("Emotion Definitions")]
    public EmotionPreset[] emotionPresets;

    // -- Internal State --
    private List<BlobLayer> layers = new List<BlobLayer>();
    private float[] currentProbabilities;
    private float currentAudioVolume = 0f; // Stores the volume for this frame

    void Start()
    {
        currentProbabilities = new float[emotionPresets.Length];

        for (int i = 0; i < numberOfLayers; i++)
        {
            CreateLayer(i);
        }
    }

    void CreateLayer(int index)
    {
        GameObject child = new GameObject($"Layer_{index}");
        child.transform.SetParent(this.transform, false);

        LineRenderer lr = child.AddComponent<LineRenderer>();
        lr.positionCount = pointCount;
        lr.useWorldSpace = false;
        lr.loop = true;

        lr.startWidth = 0.15f - (index * 0.03f);
        lr.endWidth = lr.startWidth;
        lr.material = lineMaterial != null ? lineMaterial : new Material(Shader.Find("Sprites/Default"));

        BlobLayer layer = new BlobLayer();
        layer.lineRenderer = lr;
        layer.currentColor = Color.white;
        layer.currentScale = 1f;

        layers.Add(layer);
    }

    void Update()
    {
        // 1. Analyze Audio Volume for this frame
        currentAudioVolume = GetAudioVolume();

        // 2. Update Visuals
        for (int i = 0; i < layers.Count; i++)
        {
            UpdateLayerVisuals(layers[i], i);
            DrawLayer(layers[i], i);
        }
    }

    // -- AUDIO ANALYSIS HELPER --
    float GetAudioVolume()
    {
        if (audioSource == null || !audioSource.isPlaying) return 0f;

        // Get a chunk of audio samples (256 samples is a good balance)
        float[] samples = new float[256];
        audioSource.GetOutputData(samples, 0);

        // Calculate RMS (Root Mean Square) - basically "Average Volume"
        float sum = 0f;
        foreach (float sample in samples)
        {
            sum += sample * sample; // Square it to make negative values positive
        }
        return Mathf.Sqrt(sum / 256f); // Average and Root
    }

    public void UpdateEmotions(float[] newProbs)
    {
        if (newProbs.Length != emotionPresets.Length) return;

        var sortedEmotions = newProbs
            .Select((prob, index) => new { Index = index, Prob = prob })
            .OrderByDescending(x => x.Prob)
            .ToList();

        for (int i = 0; i < layers.Count; i++)
        {
            BlobLayer layer = layers[i];

            if (i < sortedEmotions.Count)
            {
                int emotionID = sortedEmotions[i].Index;
                float probability = sortedEmotions[i].Prob;
                EmotionPreset preset = emotionPresets[emotionID];

                layer.targetScale = preset.scale;
                layer.targetSpeed = preset.speed;
                layer.targetDistort = preset.distortion;
                layer.targetColor = preset.color;
                layer.targetAlpha = probability > 0.05f ? 1.0f : 0.0f;
            }
            else
            {
                layer.targetAlpha = 0f;
            }
        }
    }

    void UpdateLayerVisuals(BlobLayer layer, int layerIndex)
    {
        float dt = Time.deltaTime * transitionSpeed;

        layer.currentScale = Mathf.Lerp(layer.currentScale, layer.targetScale, dt);
        layer.currentSpeed = Mathf.Lerp(layer.currentSpeed, layer.targetSpeed, dt);
        layer.currentDistort = Mathf.Lerp(layer.currentDistort, layer.targetDistort, dt);
        layer.currentAlpha = Mathf.Lerp(layer.currentAlpha, layer.targetAlpha, dt);
        layer.currentColor = Color.Lerp(layer.currentColor, layer.targetColor, dt);

        Color displayColor = layer.currentColor;
        displayColor.a = layer.currentAlpha;

        layer.lineRenderer.startColor = displayColor;
        layer.lineRenderer.endColor = displayColor;
    }

    void DrawLayer(BlobLayer layer, int layerIndex)
    {
        if (layer.currentAlpha < 0.01f)
        {
            layer.lineRenderer.enabled = false;
            return;
        }
        layer.lineRenderer.enabled = true;

        float angleStep = 360f / pointCount;
        float layerRadius = baseRadius - (layerIndex * layerGap);

        // -- APPLY AUDIO BOOST HERE --
        // We multiply volume by sensitivity and add it to the radius
        float audioBoost = Mathf.Clamp(currentAudioVolume * lipSyncSensitivity * 10f, 0f, maxLipSyncBoost);

        // Make inner layers react MORE strongly than outer layers for a "heartbeat" effect
        float layerSensitivity = 1.0f + (layerIndex * 0.5f);
        float finalRadius = layerRadius + (audioBoost * layerSensitivity);

        for (int i = 0; i < pointCount; i++)
        {
            float angle = i * angleStep;
            float radians = angle * Mathf.Deg2Rad;

            float noiseOffset = layerIndex * 50f;
            float noiseX = Mathf.Cos(radians) * layer.currentScale + 100f + noiseOffset;
            float noiseY = Mathf.Sin(radians) * layer.currentScale + (Time.time * layer.currentSpeed) + noiseOffset;

            float noiseVal = Mathf.PerlinNoise(noiseX, noiseY);
            float deviation = (noiseVal * 2f) - 1f;

            // Apply distortion to the AUDIO-BOOSTED radius
            float r = finalRadius + (deviation * layer.currentDistort);

            float x = Mathf.Cos(radians) * r;
            float y = Mathf.Sin(radians) * r;

            layer.lineRenderer.SetPosition(i, new Vector3(x, y, 0));
        }
    }
}