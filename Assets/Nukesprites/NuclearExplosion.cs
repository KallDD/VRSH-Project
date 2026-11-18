using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Flipbook-based nuclear explosion for (mobile) VR. Unity 6 / URP.
/// Layers: flash glow, fireball (additive flipbook), smoke (alpha flipbook), shockwave ring,
/// one dynamic point light, optional sun boost, distance-delayed audio.
///
/// Usage:  explosion.Play(worldPosition);   // or Play() to use this transform
/// Everything is built at runtime; just assign the textures (and optionally audio).
/// </summary>
public class NuclearExplosion : MonoBehaviour
{
    [Header("Textures (import: sRGB, Alpha Is Transparency, mipmaps OFF for sheets)")]
    public Texture2D fireSheet;     // NukeFire_8x8.png
    public Texture2D smokeSheet;    // NukeSmoke_8x8.png
    public Texture2D glowTexture;   // NukeGlow.png
    public Texture2D ringTexture;   // NukeRing.png
    public int tilesX = 8;
    public int tilesY = 8;

    [Header("Optional material overrides (URP Particles/Unlit). Leave empty to auto-create.")]
    public Material fireMaterial;   // Surface: Transparent, Blend: Additive
    public Material smokeMaterial;  // Surface: Transparent, Blend: Alpha
    public Material glowMaterial;   // Additive
    public Material ringMaterial;   // Additive

    [Header("Scale & timing")]
    [Tooltip("World width of the sprite frame in metres (cloud fills most of it).")]
    public float cloudSize = 600f;
    public float fireDuration = 10f;
    public float smokeDuration = 40f;
    public float flashSize = 900f;
    public float flashDuration = 3f;
    public float ringMaxSize = 2500f;
    public float ringDuration = 8f;

    [Header("Light")]
    public bool useLight = true;
    public float lightHeight = 150f;
    public float lightRange = 1500f;
    public float lightPeakIntensity = 60f;
    public float lightDuration = 6f;
    public AnimationCurve lightCurve = new AnimationCurve(
        new Keyframe(0f, 1f), new Keyframe(0.08f, 0.9f), new Keyframe(0.4f, 0.35f), new Keyframe(1f, 0f));
    public Gradient lightColor;

    [Header("Sun boost (optional): brightens your directional light during the flash")]
    public Light sun;
    public float sunBoost = 1.5f;
    public float sunBoostDuration = 3f;

    [Header("Audio")]
    public AudioClip boomClip;
    public AudioClip rumbleClip;
    [Range(0f, 1f)] public float volume = 1f;
    public float speedOfSound = 343f;
    [Tooltip("Cap on the delay so far-away blasts don't wait forever.")]
    public float maxSoundDelay = 6f;
    public float audioMaxDistance = 5000f;

    [Header("Misc")]
    public bool playOnStart = false;

    public bool IsPlaying { get; private set; }

    ParticleSystem _glow, _fire, _smoke, _ring;
    Light _light;
    AudioSource _boom, _rumble;
    Coroutine _routine;
    float _sunBase;

    static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    static readonly int MainTex = Shader.PropertyToID("_MainTex");

    // ------------------------------------------------------------------ public API
    public void Play(Vector3 worldPosition)
    {
        transform.position = worldPosition;
        Play();
    }

    [ContextMenu("Play")]
    public void Play()
    {
        if (_fire == null) Build();
        Stop();
        IsPlaying = true;
        _routine = StartCoroutine(Run());
    }

    public void Stop()
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = null;
        foreach (var ps in new[] { _glow, _fire, _smoke, _ring })
            if (ps != null) ps.Clear();
        foreach (var ps in new[] { _glow, _fire, _smoke, _ring })
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (_light) _light.enabled = false;
        if (_boom) _boom.Stop();
        if (_rumble) _rumble.Stop();
        if (sun && _sunBase > 0f) sun.intensity = _sunBase;
        IsPlaying = false;
    }

    // ------------------------------------------------------------------ lifecycle
    void Awake()
    {
        if (lightColor == null || lightColor.colorKeys.Length == 0)
        {
            lightColor = new Gradient();
            lightColor.SetKeys(
                new[] {
                    new GradientColorKey(new Color(1f, 0.97f, 0.9f), 0f),
                    new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0.25f),
                    new GradientColorKey(new Color(0.9f, 0.25f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }
        Build();
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    // ------------------------------------------------------------------ build
    void Build()
    {
        if (_fire != null) return;

        // Ground-anchored layers: sprite base sits ~4% above the bottom edge of each frame.
        float yOffset = cloudSize * 0.46f;

        _glow = MakeSystem("Flash", Billboard.Camera, glowTexture, glowMaterial, additive: true,
                           size: 1f, life: flashDuration, tiles: false, localPos: new Vector3(0, 20f, 0));
        SetSizeOverLifetime(_glow, flashSize,
            new AnimationCurve(new Keyframe(0, 0.15f), new Keyframe(0.15f, 0.75f), new Keyframe(1, 1f)));
        SetFade(_glow, 0.10f);

        _fire = MakeSystem("Fire", Billboard.Vertical, fireSheet, fireMaterial, additive: true,
                           size: cloudSize, life: fireDuration, tiles: true, localPos: new Vector3(0, yOffset, 0));
        SetFade(_fire, 0.85f);

        _smoke = MakeSystem("Smoke", Billboard.Vertical, smokeSheet, smokeMaterial, additive: false,
                            size: cloudSize * 1.15f, life: smokeDuration, tiles: true,
                            localPos: new Vector3(0, yOffset * 1.15f, 0));
        SetFade(_smoke, 0.85f);

        _ring = MakeSystem("Shockwave", Billboard.Horizontal, ringTexture, ringMaterial, additive: true,
                           size: 1f, life: ringDuration, tiles: false, localPos: new Vector3(0, 1f, 0));
        SetSizeOverLifetime(_ring, ringMaxSize,
            new AnimationCurve(new Keyframe(0, 0.02f), new Keyframe(0.3f, 0.45f), new Keyframe(1f, 1f)));
        SetFade(_ring, 0.15f);

        // Smoke should draw behind fire/glow: later = on top
        _smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 10;
        _fire.GetComponent<ParticleSystemRenderer>().sortingFudge = 5;
        _ring.GetComponent<ParticleSystemRenderer>().sortingFudge = 8;
        _glow.GetComponent<ParticleSystemRenderer>().sortingFudge = 0;

        // Light (one point light, no shadows)
        var lgo = new GameObject("NukeLight");
        lgo.transform.SetParent(transform, false);
        lgo.transform.localPosition = new Vector3(0, lightHeight, 0);
        _light = lgo.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.shadows = LightShadows.None;
        _light.range = lightRange;
        _light.intensity = 0f;
        _light.enabled = false;

        // Audio
        _boom = MakeAudio("Boom");
        _rumble = MakeAudio("Rumble");
    }

    enum Billboard { Camera, Vertical, Horizontal }

    ParticleSystem MakeSystem(string name, Billboard mode, Texture2D tex, Material matOverride, bool additive,
                              float size, float life, bool tiles, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startSize = size;
        main.startRotation = 0f;
        main.startColor = Color.white;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 1;
        main.gravityModifier = 0f;
        main.scalingMode = ParticleSystemScalingMode.Local;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        var shape = ps.shape;
        shape.enabled = false;

        if (tiles)
        {
            var ts = ps.textureSheetAnimation;
            ts.enabled = true;
            ts.mode = ParticleSystemAnimationMode.Grid;
            ts.numTilesX = tilesX;
            ts.numTilesY = tilesY;
            ts.animation = ParticleSystemAnimationType.WholeSheet;
            ts.cycleCount = 1;
            ts.startFrame = 0f;
            ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = mode == Billboard.Camera ? ParticleSystemRenderMode.Billboard
                     : mode == Billboard.Vertical ? ParticleSystemRenderMode.VerticalBillboard
                     : ParticleSystemRenderMode.HorizontalBillboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        r.sharedMaterial = matOverride != null ? matOverride : CreateMaterial(name, tex, additive);
        return ps;
    }

    static Material CreateMaterial(string name, Texture2D tex, bool additive)
    {
        // Shader.Find needs the shader in the build: add "Universal Render Pipeline/Particles/Unlit"
        // to Project Settings > Graphics > Always Included Shaders, or assign material overrides instead.
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        var m = new Material(shader) { name = "Nuke_" + name + (additive ? "_Add" : "_Alpha") };

        if (m.HasProperty(BaseMap)) m.SetTexture(BaseMap, tex);
        if (m.HasProperty(MainTex)) m.SetTexture(MainTex, tex);
        m.SetColor("_BaseColor", Color.white);

        m.SetFloat("_Surface", 1f);                       // Transparent
        m.SetFloat("_Blend", additive ? 2f : 0f);         // 2 = Additive, 0 = Alpha
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    // Fades in over the first 1% of the lifetime, holds, then fades out linearly to the end.
    static void SetFade(ParticleSystem ps, float holdUntil)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.01f),
                    new GradientAlphaKey(1f, Mathf.Clamp(holdUntil, 0.02f, 0.99f)), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void SetSizeOverLifetime(ParticleSystem ps, float maxSize, AnimationCurve curve)
    {
        var main = ps.main;
        main.startSize = 1f;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(maxSize, curve);
    }

    AudioSource MakeAudio(string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 1f;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = 50f;
        a.maxDistance = audioMaxDistance;
        a.dopplerLevel = 0f;
        a.spread = 60f;
        return a;
    }

    // ------------------------------------------------------------------ run
    IEnumerator Run()
    {
        // Flipbook layers
        _glow.Clear(); _fire.Clear(); _smoke.Clear(); _ring.Clear();
        _glow.Play(); _fire.Play(); _smoke.Play(); _ring.Play();

        // Audio: light first, sound later (distance based)
        var cam = Camera.main;
        float dist = cam ? Vector3.Distance(cam.transform.position, transform.position) : 0f;
        float delay = Mathf.Min(dist / Mathf.Max(1f, speedOfSound), maxSoundDelay);
        if (boomClip) { _boom.clip = boomClip; _boom.volume = volume; _boom.PlayDelayed(delay); }
        if (rumbleClip) { _rumble.clip = rumbleClip; _rumble.volume = volume * 0.8f; _rumble.PlayDelayed(delay + 0.4f); }

        if (useLight) _light.enabled = true;
        if (sun) _sunBase = sun.intensity;

        float total = Mathf.Max(fireDuration, smokeDuration, ringDuration, lightDuration, sunBoostDuration,
                                delay + (boomClip ? boomClip.length : 0f) + 1f);
        float t = 0f;
        while (t < total)
        {
            t += Time.deltaTime;

            if (useLight)
            {
                float n = Mathf.Clamp01(t / lightDuration);
                _light.intensity = lightCurve.Evaluate(n) * lightPeakIntensity;
                _light.color = lightColor.Evaluate(n);
                if (n >= 1f) _light.enabled = false;
            }
            if (sun)
            {
                float n = Mathf.Clamp01(t / sunBoostDuration);
                sun.intensity = _sunBase * (1f + sunBoost * lightCurve.Evaluate(n));
            }
            yield return null;
        }

        if (_light) _light.enabled = false;
        if (sun) sun.intensity = _sunBase;
        IsPlaying = false;
        _routine = null;
    }

    void OnDisable()
    {
        if (sun && _sunBase > 0f) sun.intensity = _sunBase;
    }
}
