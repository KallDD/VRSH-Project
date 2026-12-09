using System.Collections;
using UnityEngine;

// Taustan tuuliääni. Lisää mihin tahansa objektiin scenessä (esim. tyhjä "Wind").
// Soi luupilla koko ajan, ja puuskat vaihtelevat äänenvoimakkuutta ja sävyä satunnaisesti.
public class WindAmbienceController : MonoBehaviour
{
    [Header("Ääni")]
    [Tooltip("Oma tuuliääni (luupattava). Tyhjänä käytetään koodissa luotua tuulta.")]
    public AudioClip windClip;
    [Range(0f, 1f)] public float volume = 0.35f;
    public bool playOnStart = true;
    [Tooltip("Häivytys sisään pelin alussa (s)")]
    public float fadeInTime = 3f;

    [Header("Puuskat")]
    [Tooltip("Kuinka paljon puuskat vaihtelevat äänenvoimakkuutta (0 = tasainen tuuli)")]
    [Range(0f, 1f)] public float gustStrength = 0.5f;
    [Tooltip("Puuskien nopeus. Pienempi = hitaammat, pidemmät puuskat")]
    public float gustSpeed = 0.12f;
    [Tooltip("Puuskat nostavat myös sävelkorkeutta (vinkuva tuuli). 0 = ei vaikutusta")]
    [Range(0f, 0.5f)] public float gustPitch = 0.15f;

    [Header("Generoitu tuuli")]
    [Tooltip("Luupin pituus (s)")]
    public float loopLength = 12f;
    [Tooltip("Pienempi = matalampi, huminampi tuuli. Suurempi = suhisevampi")]
    [Range(0.005f, 0.2f)] public float brightness = 0.04f;

    AudioSource source;
    float masterFade;          // 0..1, häivytykset
    float seed;
    Coroutine fadeRoutine;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;   // tausta-ambienssi kuuluu kaikkialla
        source.dopplerLevel = 0f;
        source.priority = 200;      // tärkeämmät äänet (räjähdys, sireeni) voittavat
        if (windClip == null) windClip = CreateWindLoop(loopLength, brightness);
        source.clip = windClip;
        seed = Random.value * 100f;
    }

    void Start()
    {
        if (playOnStart) Play(fadeInTime);
    }

    void Update()
    {
        if (!source.isPlaying) return;
        float n = Mathf.PerlinNoise(seed, Time.time * gustSpeed);                  // 0..1, hidas
        float g = Mathf.Lerp(1f - gustStrength, 1f, Mathf.SmoothStep(0f, 1f, n));  // puuskakerroin
        source.volume = volume * masterFade * g;
        source.pitch = 1f + gustPitch * (n - 0.5f);
    }

    // --- Ohjaus muista skripteistä ---

    public void Play(float fade = 1f)
    {
        if (!source.isPlaying)
        {
            masterFade = 0f;
            source.time = Random.Range(0f, source.clip.length * 0.9f); // eri kohta joka kerta
            source.Play();
        }
        FadeTo(1f, fade);
    }

    public void Stop(float fade = 1f) => FadeTo(0f, fade, stopWhenDone: true);

    /// Häivyttää tuulen annettuun tasoon (0..1 suhteessa volumeen), esim. FadeTo(0.2f, 2f) hiljentää.
    public void FadeTo(float level, float time, bool stopWhenDone = false)
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeRoutine(Mathf.Clamp01(level), time, stopWhenDone));
    }

    IEnumerator FadeRoutine(float target, float time, bool stopWhenDone)
    {
        float start = masterFade;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            masterFade = Mathf.Lerp(start, target, t / time);
            yield return null;
        }
        masterFade = target;
        if (stopWhenDone && target <= 0f) source.Stop();
        fadeRoutine = null;
    }

    // Stereotuuli: suodatettua kohinaa, jonka sävy ja voimakkuus vaihtelevat hitaasti.
    // Loppu ristihäivytetään alkuun, joten luuppi on saumaton.
    static AudioClip CreateWindLoop(float seconds, float brightness)
    {
        const int sr = 44100;
        int n = Mathf.Max(sr, Mathf.RoundToInt(seconds * sr));
        int xf = sr;                              // 1 s ristihäivytys
        int total = n + xf;
        var rng = new System.Random(7);
        var buf = new float[2][];
        for (int ch = 0; ch < 2; ch++)
        {
            buf[ch] = new float[total];
            float lp1 = 0f, lp2 = 0f, hp = 0f, prev = 0f;
            float off = ch * 17.3f;               // kanavat hieman eri tahdissa -> leveä stereokuva
            for (int i = 0; i < total; i++)
            {
                float t = (float)i / sr;
                float slow = Mathf.PerlinNoise(t * 0.35f + off, 3.1f);           // hidas vaihtelu
                float swirl = Mathf.PerlinNoise(t * 1.7f + off, 9.4f);          // nopeampi pyörre
                float cutoff = brightness * Mathf.Lerp(0.4f, 1.8f, slow * 0.7f + swirl * 0.3f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp1 += cutoff * (white - lp1);    // kaksi alipäästöä peräkkäin = pehmeä humina
                lp2 += cutoff * (lp1 - lp2);
                hp = 0.995f * (hp + lp2 - prev);  // poistaa DC:n / jyrinän
                prev = lp2;
                float amp = Mathf.Lerp(0.35f, 1f, slow);
                buf[ch][i] = hp * amp;
            }
        }
        // Normalisointi
        float peak = 1e-6f;
        for (int ch = 0; ch < 2; ch++) foreach (var v in buf[ch]) peak = Mathf.Max(peak, Mathf.Abs(v));
        float norm = 0.8f / peak;

        var data = new float[n * 2];
        for (int i = 0; i < n; i++)
            for (int ch = 0; ch < 2; ch++)
            {
                float v = buf[ch][i];
                if (i < xf)
                {   // tasatehoinen ristihäivytys: luupin loppu (n..n+xf) sulautuu alkuun
                    float a = (float)i / xf;
                    v = v * Mathf.Sin(a * Mathf.PI * 0.5f) + buf[ch][n + i] * Mathf.Cos(a * Mathf.PI * 0.5f);
                }
                data[i * 2 + ch] = v * norm;
            }
        var clip = AudioClip.Create("Wind", n, 2, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
