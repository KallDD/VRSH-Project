using System.Collections;
using UnityEngine;

public class ExplosionController : MonoBehaviour
{
    [Header("Effects")]
    public ParticleSystem fireball;
    public ParticleSystem stem;
    public ParticleSystem cap;
    public ParticleSystem dustRing;
    public ParticleSystem debris;
    public Light flashLight;
    public Transform shockwave;       // scaled sphere/ring mesh
    public CanvasGroup whiteFlash;    // full-screen white UI Image

    [Header("Timing")]
    public float shockwaveMaxScale = 80f;
    public float shockwaveDuration = 3f;
    public float stemDelay = 0.4f;
    public float capDelay = 1.2f;

    [Header("Camera Shake")]
    public Transform cam;
    public float shakeDuration = 2.5f;
    public float shakeMagnitude = 0.4f;

    [ContextMenu("Detonate")]
    public void Detonate()
    {
        StartCoroutine(Sequence());
    }

    IEnumerator Sequence()
    {
        StartCoroutine(Flash());
        StartCoroutine(Shockwave());
        StartCoroutine(Shake());

        fireball.Play();
        debris.Play();
        dustRing.Play();

        yield return new WaitForSeconds(stemDelay);
        stem.Play();

        yield return new WaitForSeconds(capDelay - stemDelay);
        cap.Play();
    }

    IEnumerator Flash()
    {
        flashLight.enabled = true;
        flashLight.intensity = 50f;
        whiteFlash.alpha = 1f;

        float t = 0;
        while (t < 1.5f)
        {
            t += Time.deltaTime;
            float k = t / 1.5f;
            flashLight.intensity = Mathf.Lerp(50f, 0f, k);
            whiteFlash.alpha = Mathf.Lerp(1f, 0f, k * 2f);
            yield return null;
        }
        flashLight.enabled = false;
    }

    IEnumerator Shockwave()
    {
        shockwave.gameObject.SetActive(true);
        float t = 0;
        while (t < shockwaveDuration)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - t / shockwaveDuration, 3f); // ease-out
            shockwave.localScale = Vector3.one * Mathf.Lerp(1f, shockwaveMaxScale, k);
            yield return null;
        }
        shockwave.gameObject.SetActive(false);
    }

    IEnumerator Shake()
    {
        Vector3 origin = cam.localPosition;
        float t = 0;
        while (t < shakeDuration)
        {
            t += Time.deltaTime;
            float falloff = 1f - t / shakeDuration;
            cam.localPosition = origin + Random.insideUnitSphere * shakeMagnitude * falloff;
            yield return null;
        }
        cam.localPosition = origin;
    }
}