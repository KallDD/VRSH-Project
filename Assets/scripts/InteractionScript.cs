using System.Collections;
using UnityEngine;

public class InteractionScript : Interactive
{
    [Tooltip("Sireeni, joka käynnistyy painalluksesta ja laukaisee pommin soittuaan")]
    public SirenController siren;

    [Header("Napin animaatio")]
    [Tooltip("Liikkuva nappi. Tyhjänä käytetään tätä objektia.")]
    public Transform buttonTransform;
    [Tooltip("Suunta, johon nappi painuu (napin vanhemman paikallisissa koordinaateissa)")]
    public Vector3 pressDirection = Vector3.down;
    public float pressDepth = 0.02f;
    public float pressDuration = 0.08f;
    [Tooltip("Nappi nousee takaisin ylös, kun sireeni on soinut ja pommi räjähtänyt")]
    public bool releaseAfterExplosion = true;
    public float releaseDuration = 0.25f;

    [Header("Ääni")]
    [Tooltip("Oma klikkausääni. Tyhjänä käytetään koodissa luotua matalaa klikkiä.")]
    public AudioClip clickClip;
    [Range(0f, 1f)] public float clickVolume = 0.9f;
    [Tooltip("Generoidun klikin perustaajuus (Hz). Pienempi = matalampi.")]
    public float clickFrequency = 110f;

    AudioSource audioSource;
    Vector3 restLocalPos;
    bool busy;

    void Awake()
    {
        if (buttonTransform == null) buttonTransform = transform;
        restLocalPos = buttonTransform.localPosition;

        // Oma AudioSource, ettei klikki jaa lähdettä (ja äänenvoimakkuutta) sireenin kanssa
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 1f; // 3D-ääni napin kohdalta

        if (clickClip == null) clickClip = CreateLowClick(clickFrequency);
    }

    // CameraInteract kutsuu tätä SendMessage("Interact") -kutsulla
    public new void Interact()
    {
        if (busy || (siren != null && siren.IsRunning)) return; // ei uutta painallusta kesken sireenin
        StartCoroutine(PressSequence());
    }

    IEnumerator PressSequence()
    {
        busy = true;

        // Heti: klikki + napin painuminen
        audioSource.PlayOneShot(clickClip, clickVolume);
        Vector3 pressedPos = restLocalPos + pressDirection.normalized * pressDepth;
        yield return MoveButton(restLocalPos, pressedPos, pressDuration);

        // Sireeni soi ja laukaisee pommin itse; odotetaan että se on valmis
        if (siren != null)
        {
            siren.StartSiren();
            yield return new WaitUntil(() => !siren.IsRunning);
        }
        else Debug.LogWarning("InteractionScript: siren puuttuu", this);

        if (releaseAfterExplosion)
            yield return MoveButton(pressedPos, restLocalPos, releaseDuration);

        busy = false;
    }

    IEnumerator MoveButton(Vector3 from, Vector3 to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duration);
            buttonTransform.localPosition = Vector3.LerpUnclamped(from, to, k);
            yield return null;
        }
        buttonTransform.localPosition = to;
    }

    // Lyhyt, matala "tunk"-klikki: vaimeneva siniääni + pieni kohinaisku alkuun
    static AudioClip CreateLowClick(float freq)
    {
        const int sampleRate = 44100;
        const float length = 0.09f;
        int n = Mathf.CeilToInt(sampleRate * length);
        var data = new float[n];
        var rng = new System.Random(1);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / sampleRate;
            float body = Mathf.Sin(2f * Mathf.PI * freq * t) * Mathf.Exp(-t * 45f);
            float tick = (float)(rng.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 900f) * 0.5f;
            float attack = Mathf.Clamp01(t * sampleRate / 40f); // ei napsahdusta alussa
            data[i] = (body + tick) * attack * 0.9f;
        }
        var clip = AudioClip.Create("LowClick", n, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
