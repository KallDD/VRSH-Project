using System;
using System.Collections;
using UnityEngine;

// Varoitussireeni: soi sirenDuration sekuntia, hiljenee, on hiljaa silenceBeforeExplosion sekuntia
// ja laukaisee sitten pommin.
// Käynnistetään napista (InteractionScript) kutsulla StartSiren().
public class SirenController : MonoBehaviour
{
    public NuclearExplosionController explosionController;

    [Header("Ajoitus")]
    [Tooltip("Kuinka kauan sireeni soi täydellä voimalla (sisältää fade-inin) ennen kuin alkaa hiljetä (s)")]
    public float sirenDuration = 8f;
    public float fadeInTime = 1.5f;
    [Tooltip("Kuinka nopeasti sireeni hiljenee loppuessaan (s)")]
    public float fadeOutTime = 1.5f;
    [Tooltip("Hiljaisuus sireenin loppumisen ja räjähdyksen välillä (s)")]
    public float silenceBeforeExplosion = 2f;

    [Header("Ääni")]
    [Tooltip("Oma sireeniääni (soitetaan luupilla). Tyhjänä käytetään koodissa luotua nousevaa/laskevaa ulvontaa.")]
    public AudioClip sirenClip;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Tooltip("0 = kuuluu yhtä kovaa kaikkialla, 1 = 3D-ääni tämän objektin kohdalta")]
    [Range(0f, 1f)] public float spatialBlend = 0f;

    [Header("Generoitu sireeni")]
    public float minFrequency = 280f;
    public float maxFrequency = 760f;
    [Tooltip("Yhden nousu+lasku -syklin pituus (s)")]
    public float cycleSeconds = 4f;

    public bool IsRunning { get; private set; }
    public event Action OnExploded;

    AudioSource source;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
        if (sirenClip == null) sirenClip = CreateSirenLoop(minFrequency, maxFrequency, cycleSeconds);
        source.clip = sirenClip;
    }

    public void StartSiren()
    {
        if (IsRunning) return;
        StartCoroutine(SirenSequence());
    }

    IEnumerator SirenSequence()
    {
        IsRunning = true;
        source.volume = 0f;
        source.Play();

        float t = 0f;
        while (t < sirenDuration)
        {
            t += Time.deltaTime;
            source.volume = volume * (fadeInTime > 0f ? Mathf.Clamp01(t / fadeInTime) : 1f);
            yield return null;
        }

        // Sireeni hiljenee ja loppuu
        for (float f = 0f; f < fadeOutTime; f += Time.deltaTime)
        {
            source.volume = volume * (1f - f / fadeOutTime);
            yield return null;
        }
        source.Stop();

        // Hetken hiljaisuus ennen räjähdystä
        if (silenceBeforeExplosion > 0f) yield return new WaitForSeconds(silenceBeforeExplosion);

        if (explosionController != null) explosionController.Play();
        else Debug.LogWarning("SirenController: explosionController puuttuu", this);
        OnExploded?.Invoke();
        IsRunning = false;
    }

    // Luupattava ilmahälytyssireeni: taajuus nousee ja laskee, vaihe jatkuu saumattomasti luupin yli.
    static AudioClip CreateSirenLoop(float fMin, float fMax, float cycle)
    {
        const int sr = 44100;
        int n = Mathf.Max(1, Mathf.RoundToInt(sr * cycle));
        var freq = new float[n];
        double total = 0;
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            freq[i] = Mathf.Lerp(fMin, fMax, 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * u));
            total += 2.0 * Math.PI * freq[i] / sr;
        }
        // Skaalaa taajuuksia hieman, jotta kokonaisvaihe on 2π:n monikerta -> ei naksahdusta luupissa
        double k = Math.Round(total / (2.0 * Math.PI)) * 2.0 * Math.PI / total;

        var data = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            float p = (float)phase;
            data[i] = 0.6f * (Mathf.Sin(p) + 0.35f * Mathf.Sin(2f * p) + 0.15f * Mathf.Sin(3f * p));
            phase += 2.0 * Math.PI * freq[i] * k / sr;
        }
        var clip = AudioClip.Create("Siren", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
