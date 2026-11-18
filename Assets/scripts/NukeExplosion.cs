using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays the layered nuke explosion built by NukeExplosionBuilder.
/// Put this file in Assets/Scripts/.
/// </summary>
public class NukeExplosion : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public ParticleSystem system;
        public float delay;
    }

    [Header("Layers (played in order of delay)")]
    public List<Layer> layers = new List<Layer>();

    [Header("Flash Light")]
    public Light flashLight;
    public float flashIntensity = 80f;
    public float flashDuration = 1.5f;

    [Header("Camera Shake")]
    public bool cameraShake = true;
    public float shakeMagnitude = 0.8f;
    public float shakeDuration = 3f;
    public float shakeRadius = 400f;

    [Header("Playback")]
    public bool playOnStart = true;
    public bool destroyWhenFinished = false;
    public float lifetime = 20f;

    void Start()
    {
        if (playOnStart) Detonate();
    }

    [ContextMenu("Detonate (Play mode only)")]
    public void Detonate()
    {
        if (!Application.isPlaying)
        {
            Debug.Log("Enter Play mode to detonate.");
            return;
        }

        StopAllCoroutines();

        foreach (var layer in layers)
            if (layer.system != null)
                StartCoroutine(PlayLayer(layer));

        if (flashLight != null) StartCoroutine(Flash());
        if (cameraShake) StartCoroutine(Shake());
        if (destroyWhenFinished) Destroy(gameObject, lifetime);
    }

    IEnumerator PlayLayer(Layer layer)
    {
        if (layer.delay > 0f) yield return new WaitForSeconds(layer.delay);
        layer.system.Clear();
        layer.system.Play();
    }

    IEnumerator Flash()
    {
        flashLight.enabled = true;
        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / flashDuration);
            flashLight.intensity = Mathf.Lerp(flashIntensity, 0f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        flashLight.enabled = false;
    }

    IEnumerator Shake()
    {
        Camera cam = Camera.main;
        if (cam == null) yield break;

        Transform t = cam.transform;
        float dist = Vector3.Distance(t.position, transform.position);
        float strength = shakeMagnitude * Mathf.Clamp01(1f - dist / shakeRadius);
        if (strength <= 0f) yield break;

        // Applied as a delta so it doesn't fight other camera scripts.
        Vector3 lastOffset = Vector3.zero;
        float time = 0f;
        while (time < shakeDuration)
        {
            time += Time.deltaTime;
            float falloff = 1f - time / shakeDuration;
            Vector3 offset = Random.insideUnitSphere * strength * falloff;
            t.localPosition += offset - lastOffset;
            lastOffset = offset;
            yield return null;
        }
        t.localPosition -= lastOffset;
    }
}
