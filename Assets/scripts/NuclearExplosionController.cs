using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
 
/// <summary>
/// Drives a 2D sprite-sheet nuclear explosion plus everything around it:
/// shockwave sphere, ground dust, light flash, audio and vegetation bending.
///
/// Call Play() / Stop() from code, a UnityEvent, or the component's context menu.
/// Put this on an empty GameObject placed at ground level where the blast happens.
/// Pair it with ShockwaveBendable on any plants you want to react.
/// </summary>
[DisallowMultipleComponent]
public class NuclearExplosionController : MonoBehaviour
{
    // ------------------------------------------------------------------ Playback
    [Header("Playback")]
    [SerializeField] private bool playOnStart = false;
    [Tooltip("Default fade time used by Stop().")]
    [SerializeField] private float stopFadeTime = 0.75f;
    public UnityEvent OnFinished;
 
    // ------------------------------------------------------------------ Orientation (VR)
    [Header("Particle Orientation (VR)")]
    [Tooltip("Overrides each particle renderer's Render Alignment so nothing is tied to the camera's orientation. " +
             "Applies to the explosion and dust systems (and their child systems).")]
    [SerializeField] private bool overrideParticleAlignment = true;
    [Tooltip("Fixed-orientation sprites are invisible from behind when the material culls back faces. " +
             "This sets the material's Render Face to Both (Cull Off) on the explosion and dust renderers at startup.")]
    [SerializeField] private bool forceDoubleSidedParticles = true;
    [Tooltip("Local = follows the particle system's transform (fixed). World = fixed to world axes. " +
             "Avoid View (camera plane) and Facing (camera position) in VR.")]
    [SerializeField] private ParticleSystemRenderSpace explosionAlignment = ParticleSystemRenderSpace.Local;
    [SerializeField] private ParticleSystemRenderSpace dustAlignment = ParticleSystemRenderSpace.Local;
    [Tooltip("When the explosion starts, turn the (Local-aligned) explosion sprite once, around the vertical axis, so it faces the viewer. " +
             "It does not follow the camera afterwards. This rotates the explosion particle system's transform.")]
    [SerializeField] private bool aimExplosionAtViewerOnPlay = true;
    [Tooltip("Extra rotation around the vertical axis applied after aiming. 180 flips the sprite to its other side " +
             "(needed when the quad / mesh faces the opposite way, e.g. when using Mesh render mode).")]
    [SerializeField] private float explosionYawOffset = 180f;
    [Tooltip("Optional: the player's head / camera. Falls back to Camera.main.")]
    [SerializeField] private Transform viewer;
 
    // ------------------------------------------------------------------ Explosion sprites
    [Header("Explosion (sprite sheet particle system)")]
    [SerializeField] private ParticleSystem explosionParticles;
    [Tooltip("Configures lifetime, burst, flipbook curve and fade from the values below.\n" +
             "Overrides: Duration, Start Lifetime, Emission, Texture Sheet frame curve, Color over Lifetime.")]
    [SerializeField] private bool autoConfigureExplosion = true;
    [SerializeField] private int totalFrames = 106;
    [SerializeField] private float framesPerSecond = 24f;
    [Tooltip("Seconds the last frame stays visible before fading. The cloud keeps growing / rising during this (see below).")]
    [SerializeField] private float holdLastFrame = 0.2f;
    [Tooltip("Seconds the last frame takes to fade to nothing. The cloud keeps growing / rising during this (see below).")]
    [SerializeField] private float fadeOutDuration = 1.5f;
    [SerializeField] private float explosionDelay = 0f;

    [Header("Explosion: Slow Ending")]
    [Tooltip("Play the start at Frames Per Second, then let the animation gradually slow down (like a real cloud " +
             "that decelerates) so the last frames are stretched out. Requires Auto Configure Explosion.")]
    [SerializeField] private bool slowDownEnding = true;
    [Tooltip("Frame where the slow-down begins. Frames before it play at normal speed.")]
    [SerializeField] private int slowDownFromFrame = 70;
    [Tooltip("Seconds the frames from 'Slow Down From Frame' to the last frame take. Longer = slower, longer-lasting cloud.")]
    [SerializeField] private float slowSectionDuration = 6f;

    [Header("Explosion: Flipbook Blending")]
    [Tooltip("Crossfade between neighbouring frames so slowed-down frames don't visibly step. " +
             "Turns on the material's flipbook blending and adds the needed vertex streams (UV2, AnimBlend) at startup.")]
    [SerializeField] private bool flipbookBlending = true;

    [Header("Explosion: Drift & Grow")]
    [Tooltip("How much the sprite grows by the time it has faded out. Starts with the slow ending " +
             "(or at the last frame if Slow Ending is off) so the motion takes over smoothly as the frames slow down. 0.15 = 15% bigger.")]
    [SerializeField] private float afterGrow = 0.15f;
    [Tooltip("How far the sprite drifts up over the same time, as a fraction of its height. 0.08 = 8% of its height.")]
    [SerializeField] private float afterRise = 0.08f;
    [Tooltip("Sprites scale around their center, so growing pushes the bottom down. This adds extra rise so the base stays put.")]
    [SerializeField] private bool keepBaseInPlace = true;
    [Tooltip("Normalized time (motion start -> fully faded) -> normalized grow / rise amount. " +
             "Starts flat so there is no jolt, then keeps moving while the sprite fades.")]
    [SerializeField] private AnimationCurve afterMotionEase =
        new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 1.2f, 1.2f));

    // ------------------------------------------------------------------ Hold until released
    [Header("Explosion: Hold Until Released")]
    [Tooltip("Keep the last frame on screen (no fade) until ReleaseHold() is called, e.g. from the info panel's " +
             "'Back to start' button. The shockwave, dust, plants and sound still finish on their own.")]
    [SerializeField] private bool holdUntilReleased = true;
    [Tooltip("Used instead of After Motion Ease while holding: the grow / rise ends with zero speed exactly when " +
             "the cloud freezes, so it settles instead of stopping abruptly.")]
    [SerializeField] private AnimationCurve holdMotionEase =
        new AnimationCurve(new Keyframe(0f, 0f, 0f, 0f), new Keyframe(1f, 1f, 0f, 0f));
 
    // ------------------------------------------------------------------ Shockwave
    [Header("Shockwave Sphere")]
    [Tooltip("A sphere with a transparent material (default Unity sphere, diameter 1). Keep it unparented or under a unit-scale parent.")]
    [SerializeField] private Transform shockwaveSphere;
    [SerializeField] private float shockwaveDelay = 0f;
    [SerializeField] private float shockwaveDuration = 4f;
    [Tooltip("Final radius in world units.")]
    [SerializeField] private float shockwaveMaxRadius = 120f;
    [Tooltip("Normalized time -> normalized radius. Ease-out feels right (fast then slowing).")]
    [SerializeField] private AnimationCurve shockwaveRadiusCurve =
        new AnimationCurve(new Keyframe(0f, 0f, 3f, 3f), new Keyframe(1f, 1f, 0.15f, 0.15f));
    [Tooltip("Normalized time -> opacity multiplier.")]
    [SerializeField] private AnimationCurve shockwaveAlphaCurve =
        new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.06f, 1f), new Keyframe(1f, 0f));
    [SerializeField] private Color shockwaveColor = new Color(1f, 0.9f, 0.75f, 1f);
    [Range(0f, 1f)] [SerializeField] private float shockwaveMaxAlpha = 0.35f;
    [SerializeField] private Vector3 shockwaveOffset = Vector3.zero;
    [Tooltip("The default white material is opaque, so alpha does nothing. If the sphere's material is not transparent " +
             "(render queue < 3000), swap it for a built-in transparent unlit material at startup.")]
    [SerializeField] private bool replaceOpaqueShockwaveMaterial = true;
 
    // ------------------------------------------------------------------ Dust
    [Header("Ground Dust (particle system)")]
    [Tooltip("Particle system with Simulation Space = World. Emission is driven by this script.")]
    [SerializeField] private ParticleSystem dustParticles;
    [SerializeField] private float dustStartRadius = 3f;
    [SerializeField] private float dustEndRadius = 100f;
    [Tooltip("Particles emitted per second for every meter of shockwave circumference.")]
    [SerializeField] private float dustPerSecondPerMeter = 4f;
    [SerializeField] private float dustMaxPerSecond = 1200f;
    [SerializeField] private int dustMaxPerFrame = 60;
    [Tooltip("How much of the circle gets dust. 180 = half circle (halves the particle count), 360 = full ring.")]
    [Range(10f, 360f)] [SerializeField] private float dustArcDegrees = 180f;
    [Tooltip("Center the dust arc on the side facing the main camera.")]
    [SerializeField] private bool dustArcFacesCamera = true;
    [Tooltip("Optional: center the arc toward this transform instead of the camera. If neither is set, the arc faces this object's forward (+Z).")]
    [SerializeField] private Transform dustArcTarget;
    [Tooltip("Extra rotation of the arc around the vertical axis, in degrees.")]
    [SerializeField] private float dustArcYawOffset = 0f;
    [Tooltip("Dust spawns in a band this wide just behind the wavefront.")]
    [SerializeField] private float dustBandWidth = 3f;
    [Tooltip("Normalized distance (start..end radius) -> dust amount multiplier.")]
    [SerializeField] private AnimationCurve dustIntensityOverRadius =
        new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
    [SerializeField] private Vector2 dustOutwardSpeed = new Vector2(3f, 9f);
    [SerializeField] private Vector2 dustUpSpeed = new Vector2(1.5f, 5f);
    [SerializeField] private Vector2 dustSize = new Vector2(2f, 5f);
    [SerializeField] private Vector2 dustLifetime = new Vector2(2.5f, 5f);
    [Tooltip("If set, dust is placed on the ground found by a downward raycast (terrain / hills). Leave empty to use this object's height.")]
    [SerializeField] private LayerMask groundMask = 0;
    [SerializeField] private float dustHeightOffset = 0.1f;
 
    // ------------------------------------------------------------------ Flash
    [Header("Light Flash")]
    [SerializeField] private Light flashLight;
    [SerializeField] private float flashDelay = 0f;
    [SerializeField] private float flashDuration = 0.8f;
    [Tooltip("Directional light: roughly 3-10 (it adds to your sun). Point light: thousands, because brightness " +
             "falls off with distance squared (rule of thumb: distance in meters squared, e.g. 100 m -> ~10000).")]
    [SerializeField] private float flashPeakIntensity = 5000f;
    [Tooltip("Ignored by Directional lights.")]
    [SerializeField] private float flashRange = 300f;
    [SerializeField] private Color flashColor = new Color(1f, 0.92f, 0.8f);
    [Tooltip("Normalized time -> intensity multiplier.")]
    [SerializeField] private AnimationCurve flashCurve =
        new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.04f, 1f), new Keyframe(0.25f, 0.35f), new Keyframe(1f, 0f));
 
    // ------------------------------------------------------------------ Audio
    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip explosionClip;
    [Tooltip("Fixed delay, used only when 'Play When Shockwave Hits Player' is off or no player / shockwave sphere is found.")]
    [SerializeField] private float audioDelay = 0f;
    [Range(0f, 1f)] [SerializeField] private float audioVolume = 1f;
    [Tooltip("Extra loudness beyond volume 1. 1 = original clip. Higher values raise the quiet parts (rumble, tail) and " +
             "softly limit the peaks so they don't clip. Try 2-4.")]
    [Range(1f, 8f)] [SerializeField] private float audioGain = 2.5f;
    [Tooltip("Realistic order: flash -> silence -> bang when the shockwave reaches the player. " +
             "Works at any distance, also if the player moves or teleports. If the wave never reaches the player, " +
             "the sound starts when the wave ends.")]
    [SerializeField] private bool playWhenShockwaveHitsPlayer = true;
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Start the sound this many seconds before the hit, to compensate for a quiet build-up at the start of the clip.")]
    [SerializeField] private float audioLeadTime = 0f;
 
    // ------------------------------------------------------------------ Vegetation
    [Header("Vegetation")]
    [Tooltip("Normalized distance (0 = ground zero, 1 = max radius) -> bend strength.")]
    [SerializeField] private AnimationCurve bendStrengthOverDistance =
        new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
    [Tooltip("Only colliders on these layers can be hit by the shockwave. Also make sure the sphere's layer collides with them in the Physics matrix.")]
    [SerializeField] private LayerMask vegetationLayers = ~0;
    [Tooltip("Extra seconds plants stay bent after the shockwave has finished (independent of the explosion animation).")]
    [SerializeField] private float vegetationHoldExtra = 0.5f;
    [Tooltip("Time reserved at the end so plants can finish springing back before OnFinished fires.")]
    [SerializeField] private float vegetationRecoverTime = 2.5f;
 
    // ------------------------------------------------------------------ Runtime state
    // Plants the shockwave trigger has touched this run
    private readonly List<ShockwaveBendable> hitBendables = new List<ShockwaveBendable>();
    private readonly HashSet<ShockwaveBendable> hitSet = new HashSet<ShockwaveBendable>();
 
    private static readonly string[] ColorPropertyNames = { "_BaseColor", "_Color", "_TintColor" };
    private MaterialPropertyBlock block; // created in Awake (cannot be created in a field initializer)
 
    private ParticleSystemRenderer explosionRenderer;
    private Renderer shockwaveRenderer;
    private int explosionColorId, shockwaveColorId;
    private Color explosionBaseColor = Color.white;
 
    private float sphereBaseDiameter = 1f;
    private bool isPlaying, stopping;
    private float t, finishTime, releaseTime;
    private float animDuration, explosionLifetime;
    private bool explosionStarted, audioStarted, vegetationReleased, waveActive, waveMovedThisFrame;
    private float currentRadius, prevRadius, lastWaveN, lastFlashN, masterFade = 1f;
    private float stopElapsed, stopDuration, audioBaseVolume = 1f, dustCarry;
    private ParticleSystem.Particle[] explosionBuffer;
    private Transform player;
    private bool afterMotionStarted;
    private float afterPrevE, afterBaseHeight;
    private bool holdReleased, holdPaused;
 
    public bool IsPlaying => isPlaying;
    /// <summary>True while the cloud is frozen on its last frame, waiting for ReleaseHold().</summary>
    public bool IsHolding => holdPaused;
 
    // ================================================================== Lifecycle
    private void Awake()
    {
        block = new MaterialPropertyBlock();
 
        if (forceDoubleSidedParticles)
        {
            if (explosionParticles != null) MakeDoubleSided(explosionParticles);
            if (dustParticles != null) MakeDoubleSided(dustParticles);
        }
        ApplyAlignmentOverride(true);
 
        if (explosionParticles != null)
        {
            explosionRenderer = explosionParticles.GetComponent<ParticleSystemRenderer>();
            if (explosionRenderer != null)
            {
                if (flipbookBlending) SetupFlipbookBlending(explosionRenderer);
                explosionColorId = FindColorProperty(explosionRenderer);
                var mat = explosionRenderer.sharedMaterial;
                if (mat != null && mat.HasProperty(explosionColorId)) explosionBaseColor = mat.GetColor(explosionColorId);
            }
 
            var main = explosionParticles.main;
            main.playOnAwake = false;
            if (autoConfigureExplosion) ConfigureExplosion();
            explosionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
 
        if (shockwaveSphere != null)
        {
            shockwaveRenderer = shockwaveSphere.GetComponent<Renderer>();
 
            // Unity's default sphere has diameter 1, but other sphere meshes (ProBuilder, imported) are often 2.
            var meshFilter = shockwaveSphere.GetComponent<MeshFilter>();
            if (meshFilter != null && meshFilter.sharedMesh != null)
                sphereBaseDiameter = Mathf.Max(0.0001f, meshFilter.sharedMesh.bounds.size.x);
 
            if (shockwaveRenderer != null)
            {
                EnsureTransparentShockwaveMaterial();
                shockwaveColorId = FindColorProperty(shockwaveRenderer);
                shockwaveRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shockwaveRenderer.receiveShadows = false;
            }
            SetupShockwaveTrigger();
            shockwaveSphere.gameObject.SetActive(false);
        }
 
        if (dustParticles != null)
        {
            var main = dustParticles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = false;
            main.loop = true;
            var emission = dustParticles.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            emission.SetBursts(new ParticleSystem.Burst[0]);
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
 
        if (flashLight != null) flashLight.enabled = false;
        if (audioSource != null)
        {
            audioSource.playOnAwake = false;
            audioBaseVolume = audioSource.volume;
            GetBoostedClip(); // build now so there's no hitch when the bang plays
        }
    }
 
    private void Start()
    {
        if (playOnStart) Play();
    }
 
    private void Update()
    {
        if (!isPlaying) return;
 
        if (stopping)
        {
            UpdateStopFade(Time.deltaTime);
            return;
        }
 
        Step(Time.deltaTime);
        // While holding, everything else finishes but the cloud stays until ReleaseHold()
        if (t >= finishTime && !WaitingForRelease) Finish();
    }

    private bool WaitingForRelease => holdUntilReleased && !holdReleased && explosionParticles != null;

    /// <summary>Seconds from Play() to the moment the fade would start (end of Hold Last Frame).</summary>
    private float HoldPoint => explosionDelay + animDuration + holdLastFrame;
 
    // ================================================================== Public API
    [ContextMenu("Play")]
    public void Play()
    {
        if (isPlaying) HardStop();
 
        WarnAboutLightSetup();
        ApplyAlignmentOverride(false); // re-apply in case something reset it
 
        animDuration = autoConfigureExplosion ? FlipbookDuration() : totalFrames / Mathf.Max(1f, framesPerSecond);
        explosionLifetime = autoConfigureExplosion
            ? animDuration + holdLastFrame + fadeOutDuration
            : (explosionParticles != null ? explosionParticles.main.startLifetime.constantMax : 0f);
 
        float shockEnd = shockwaveDelay + shockwaveDuration;
        FindPlayer();
        // Plants follow the shockwave only, not the (possibly long, slowed-down) explosion animation.
        releaseTime = shockEnd + vegetationHoldExtra;
 
        finishTime = Mathf.Max(
            explosionDelay + explosionLifetime,
            shockEnd + (dustParticles != null ? dustLifetime.y : 0f),
            releaseTime + vegetationRecoverTime,
            flashDelay + flashDuration,
            audioSource != null && explosionClip != null ? EstimateAudioStart() + explosionClip.length : 0f);
 
        ResetVegetation();
 
        t = 0f;
        explosionStarted = audioStarted = vegetationReleased = waveActive = waveMovedThisFrame = false;
        currentRadius = prevRadius = lastWaveN = lastFlashN = 0f;
        dustCarry = 0f;
        afterMotionStarted = false;
        afterPrevE = 0f;
        holdReleased = holdPaused = false;
        masterFade = 1f;
        stopping = false;
        isPlaying = true;
 
        ClearExplosionTint();
        if (audioSource != null) audioSource.volume = audioBaseVolume;
        if (dustParticles != null)
        {
            dustParticles.Clear();
            dustParticles.Play();
        }
 
        Step(0f); // fire anything with zero delay immediately
    }
 
    /// <summary>Stops everything with a short fade (uses the Stop Fade Time field).</summary>
    public void Stop() => Stop(stopFadeTime);
 
    /// <summary>Stops with a custom fade. 0 = instant.</summary>
    public void Stop(float fadeTime)
    {
        if (!isPlaying || stopping) return;
 
        ReleaseVegetation(); // plants start recovering right away
 
        if (fadeTime <= 0f)
        {
            HardStop();
            return;
        }
 
        stopping = true;
        stopDuration = fadeTime;
        stopElapsed = 0f;
    }
 
    public void StopImmediate() => Stop(0f);

    /// <summary>
    /// Lets a held cloud fade out (Fade Out Duration) and finish. Called by the info panel's "Back to start" button.
    /// If called before the cloud has frozen, it simply fades at the normal time.
    /// </summary>
    public void ReleaseHold()
    {
        if (!isPlaying || holdReleased) return;
        holdReleased = true;
        if (!holdPaused) return;

        holdPaused = false;
        if (explosionParticles != null) explosionParticles.Play(true); // resumes the paused particle -> its fade plays
        // Remaining particle lifetime = the rest of Hold Last Frame (already used up) + the fade
        float remaining = explosionLifetime - (animDuration + holdLastFrame);
        finishTime = Mathf.Max(finishTime, t + remaining);
    }
 
    // ================================================================== Simulation
    private void Step(float dt)
    {
        t += dt;
        waveMovedThisFrame = false;
 
        TickExplosion();
        TickAfterMotion();
        TickHold();
        TickFlash();
        TickAudio();
        TickShockwave();
        TickDust(dt);
        TickVegetation();
    }
 
    private void TickExplosion()
    {
        if (explosionStarted || t < explosionDelay) return;
        explosionStarted = true;
        if (explosionParticles == null) return;
 
        if (aimExplosionAtViewerOnPlay && overrideParticleAlignment && explosionAlignment == ParticleSystemRenderSpace.Local)
            AimExplosionAtViewer();
 
        explosionParticles.Clear(true);
        explosionParticles.Play(true);
    }
 
    /// <summary>Freezes the explosion particle on its last frame just before its fade would begin.</summary>
    private void TickHold()
    {
        if (!WaitingForRelease || holdPaused || !explosionStarted || t < HoldPoint) return;
        explosionParticles.Pause(true);
        holdPaused = true;
    }

    /// <summary>After the last frame: slowly grow the sprite and drift it upward while it holds and fades.</summary>
    private void TickAfterMotion()
    {
        if (explosionParticles == null || !explosionStarted) return;
        if (Mathf.Approximately(afterGrow, 0f) && Mathf.Approximately(afterRise, 0f)) return;

        float motionFrom = autoConfigureExplosion && UseSlowEnding(out int slowFrom, out _)
            ? slowFrom / Mathf.Max(1f, framesPerSecond)
            : animDuration;
        float start = explosionDelay + motionFrom;
        // With holding on, the motion ends (and settles) at the freeze point instead of continuing through the fade.
        // Not tied to holdReleased, so an early release doesn't switch curves mid-motion (that would make the cloud jump).
        bool holding = holdUntilReleased;
        float span = holding ? animDuration + holdLastFrame - motionFrom : explosionLifetime - motionFrom;
        if (holdPaused) return;
        if (span <= 0.0001f || t < start) return;

        AnimationCurve ease = holding ? holdMotionEase : afterMotionEase;
        float e = ease.Evaluate(Mathf.Clamp01((t - start) / span));
        if (afterMotionStarted && Mathf.Approximately(e, afterPrevE)) return;

        int max = explosionParticles.main.maxParticles;
        if (explosionBuffer == null || explosionBuffer.Length < max) explosionBuffer = new ParticleSystem.Particle[max];
        int count = explosionParticles.GetParticles(explosionBuffer);
        if (count == 0) return;

        if (!afterMotionStarted)
        {
            afterMotionStarted = true;
            afterPrevE = 0f;
            afterBaseHeight = explosionBuffer[0].GetCurrentSize3D(explosionParticles).y;
        }

        float sizeRatio = (1f + afterGrow * e) / Mathf.Max(0.0001f, 1f + afterGrow * afterPrevE);
        float riseFactor = afterRise + (keepBaseInPlace ? afterGrow * 0.5f : 0f);
        float riseDelta = afterBaseHeight * riseFactor * (e - afterPrevE);

        Vector3 up = explosionParticles.main.simulationSpace == ParticleSystemSimulationSpace.Local
            ? explosionParticles.transform.InverseTransformDirection(Vector3.up)
            : Vector3.up;

        for (int i = 0; i < count; i++)
        {
            explosionBuffer[i].startSize3D *= sizeRatio;
            explosionBuffer[i].position += up * riseDelta;
        }
        explosionParticles.SetParticles(explosionBuffer, count);
        afterPrevE = e;
    }

    private void TickFlash()
    {
        if (flashLight == null) return;
        float n = (t - flashDelay) / Mathf.Max(0.0001f, flashDuration);
        if (n < 0f) return;
        if (n >= 1f)
        {
            flashLight.enabled = false;
            return;
        }
        lastFlashN = n;
        ApplyFlash(n);
    }
 
    private void ApplyFlash(float n)
    {
        flashLight.enabled = true;
        flashLight.color = flashColor;
        flashLight.range = flashRange;
        flashLight.intensity = flashPeakIntensity * flashCurve.Evaluate(n) * masterFade;
    }
 
    private void TickAudio()
    {
        if (audioStarted) return;

        if (!UseShockwaveAudio())
        {
            if (t >= audioDelay) StartAudio();
            return;
        }

        float dur = Mathf.Max(0.0001f, shockwaveDuration);
        float n = (t - shockwaveDelay) / dur;
        if (n >= 1f) { StartAudio(); return; } // wave ended without reaching the player

        float ahead = n + audioLeadTime / dur;
        if (ahead < 0f) return;
        float radiusAhead = shockwaveRadiusCurve.Evaluate(Mathf.Min(ahead, 1f)) * shockwaveMaxRadius;
        if (radiusAhead >= DistanceToPlayer()) StartAudio();
    }

    private void StartAudio()
    {
        audioStarted = true;
        if (audioSource == null || explosionClip == null) return;
        audioSource.PlayOneShot(GetBoostedClip(), audioVolume);
        finishTime = Mathf.Max(finishTime, t + explosionClip.length); // player may have moved since Play()
    }

    private AudioClip boostedClip;
    private float boostedClipGain = -1f;

    /// <summary>
    /// AudioSource volume caps at 1, so extra loudness is baked into a copy of the clip: gain + tanh soft limiter.
    /// Built once (rebuilt if audioGain changes). Needs the clip's Load Type to be Decompress On Load.
    /// </summary>
    private AudioClip GetBoostedClip()
    {
        if (explosionClip == null || audioGain <= 1.001f) return explosionClip;
        if (boostedClip != null && Mathf.Approximately(boostedClipGain, audioGain)) return boostedClip;

        if (explosionClip.loadState != AudioDataLoadState.Loaded) explosionClip.LoadAudioData();
        var data = new float[explosionClip.samples * explosionClip.channels];
        if (!explosionClip.GetData(data, 0))
        {
            Debug.LogWarning("NuclearExplosionController: could not read explosion clip data for audioGain. " +
                             "Set the clip's Load Type to 'Decompress On Load'.", this);
            return explosionClip;
        }
        for (int i = 0; i < data.Length; i++)
            data[i] = (float)System.Math.Tanh(data[i] * audioGain);

        if (boostedClip != null) Destroy(boostedClip);
        boostedClip = AudioClip.Create(explosionClip.name + "_boosted", explosionClip.samples,
                                       explosionClip.channels, explosionClip.frequency, false);
        boostedClip.SetData(data, 0);
        boostedClipGain = audioGain;
        return boostedClip;
    }

    private bool UseShockwaveAudio()
    {
        if (!playWhenShockwaveHitsPlayer || shockwaveSphere == null) return false;
        if (player == null) FindPlayer();
        return player != null;
    }

    private void FindPlayer()
    {
        if (player != null || string.IsNullOrEmpty(playerTag)) return;
        try
        {
            var go = GameObject.FindWithTag(playerTag);
            if (go != null) player = go.transform;
        }
        catch (UnityException) { } // tag not defined in the project
    }

    private float DistanceToPlayer() => Vector3.Distance(player.position, transform.position + shockwaveOffset);

    /// <summary>Predicted audio start, so finishTime leaves room for the clip. Corrected in StartAudio if needed.</summary>
    private float EstimateAudioStart()
    {
        if (!UseShockwaveAudio()) return audioDelay;
        float dist = DistanceToPlayer();
        const int steps = 64;
        for (int i = 0; i <= steps; i++)
        {
            float u = (float)i / steps;
            if (shockwaveRadiusCurve.Evaluate(u) * shockwaveMaxRadius >= dist)
                return Mathf.Max(0f, shockwaveDelay + u * shockwaveDuration - audioLeadTime);
        }
        return shockwaveDelay + shockwaveDuration;
    }

    private static bool HasTagInParents(Transform tr, string tag)
    {
        for (; tr != null; tr = tr.parent)
            if (tr.CompareTag(tag)) return true;
        return false;
    }
 
    private void TickShockwave()
    {
        if (shockwaveSphere == null) return;
 
        float n = (t - shockwaveDelay) / Mathf.Max(0.0001f, shockwaveDuration);
        if (n < 0f) return;
        if (!waveActive && n > 1f) return; // already finished
 
        bool finishing = n >= 1f;
        n = Mathf.Min(n, 1f);
 
        if (!waveActive)
        {
            waveActive = true;
            shockwaveSphere.gameObject.SetActive(true);
            currentRadius = prevRadius = 0f;
        }
 
        prevRadius = currentRadius;
        lastWaveN = n;
        ApplyShockwave(n);
        waveMovedThisFrame = true;
 
        if (finishing)
        {
            waveActive = false;
            shockwaveSphere.gameObject.SetActive(false);
        }
    }
 
    private void ApplyShockwave(float n)
    {
        currentRadius = shockwaveRadiusCurve.Evaluate(n) * shockwaveMaxRadius;
 
        float parentScale = shockwaveSphere.parent != null ? shockwaveSphere.parent.lossyScale.x : 1f;
        shockwaveSphere.position = transform.position + shockwaveOffset;
        shockwaveSphere.localScale = Vector3.one * (currentRadius * 2f / (Mathf.Max(0.0001f, parentScale) * sphereBaseDiameter));
 
        if (shockwaveRenderer != null)
        {
            Color c = shockwaveColor;
            c.a = shockwaveAlphaCurve.Evaluate(n) * shockwaveMaxAlpha * masterFade;
            shockwaveRenderer.GetPropertyBlock(block);
            block.SetColor(shockwaveColorId, c);
            shockwaveRenderer.SetPropertyBlock(block);
        }
    }
 
    private void TickDust(float dt)
    {
        if (dustParticles == null || !waveMovedThisFrame) return;
        if (currentRadius < dustStartRadius || currentRadius > dustEndRadius) return;
 
        float arcFraction = Mathf.Clamp(dustArcDegrees, 1f, 360f) / 360f;
        float circumference = 2f * Mathf.PI * currentRadius * arcFraction;
        float rate = Mathf.Min(dustPerSecondPerMeter * circumference, dustMaxPerSecond);
        rate *= dustIntensityOverRadius.Evaluate(Mathf.InverseLerp(dustStartRadius, dustEndRadius, currentRadius));
 
        dustCarry += rate * dt;
        int whole = Mathf.FloorToInt(dustCarry);
        dustCarry -= whole;
        int count = Mathf.Min(whole, dustMaxPerFrame);
 
        Vector3 center = transform.position;
        var ep = new ParticleSystem.EmitParams();
 
        // Direction the dust arc is centered on
        Vector3 facing = transform.forward;
        if (dustArcTarget != null) facing = dustArcTarget.position - center;
        else if (dustArcFacesCamera && Camera.main != null) facing = Camera.main.transform.position - center;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.0001f) facing = Vector3.forward;
        float baseAngle = Mathf.Atan2(facing.z, facing.x) + dustArcYawOffset * Mathf.Deg2Rad;
        float halfArc = dustArcDegrees * 0.5f * Mathf.Deg2Rad;
 
        for (int i = 0; i < count; i++)
        {
            float angle = baseAngle + Random.Range(-halfArc, halfArc);
            Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            float r = Random.Range(Mathf.Max(0f, currentRadius - dustBandWidth), currentRadius);
 
            Vector3 pos = center + dir * r;
            if (groundMask.value != 0 &&
                Physics.Raycast(pos + Vector3.up * 100f, Vector3.down, out RaycastHit hit, 300f, groundMask))
                pos.y = hit.point.y;
            pos.y += dustHeightOffset;
 
            ep.position = pos;
            ep.velocity = dir * Random.Range(dustOutwardSpeed.x, dustOutwardSpeed.y)
                          + Vector3.up * Random.Range(dustUpSpeed.x, dustUpSpeed.y);
            ep.startSize = Random.Range(dustSize.x, dustSize.y);
            ep.startLifetime = Random.Range(dustLifetime.x, dustLifetime.y);
            dustParticles.Emit(ep, 1);
        }
    }
 
    private void TickVegetation()
    {
        // Straighten up once the explosion has happened
        if (!vegetationReleased && t >= releaseTime)
            ReleaseVegetation();
    }
 
    /// <summary>Adds / configures the trigger collider that is the shockwave's hit box.</summary>
    private void SetupShockwaveTrigger()
    {
        // Keep one SphereCollider, remove any other collider (e.g. a MeshCollider)
        SphereCollider sphereCol = null;
        foreach (var c in shockwaveSphere.GetComponents<Collider>())
        {
            if (sphereCol == null && c is SphereCollider sc) sphereCol = sc;
            else Destroy(c);
        }
        if (sphereCol == null) sphereCol = shockwaveSphere.gameObject.AddComponent<SphereCollider>();
 
        sphereCol.isTrigger = true;
        sphereCol.center = Vector3.zero;
        sphereCol.radius = sphereBaseDiameter * 0.5f; // matches the visible mesh exactly
 
        // Trigger events need a Rigidbody on one of the two objects; a kinematic one on the sphere is enough
        var rb = shockwaveSphere.GetComponent<Rigidbody>();
        if (rb == null) rb = shockwaveSphere.gameObject.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
 
        var relay = shockwaveSphere.GetComponent<ShockwaveTriggerRelay>();
        if (relay == null) relay = shockwaveSphere.gameObject.AddComponent<ShockwaveTriggerRelay>();
        relay.Entered = OnShockwaveHit;
    }
 
    /// <summary>Called by the sphere's trigger when its surface first touches a collider.</summary>
    private void OnShockwaveHit(Collider other)
    {
        if (!isPlaying || stopping) return;

        // Backup for the distance check: the sphere's surface touched the player's collider.
        if (!audioStarted && playWhenShockwaveHitsPlayer && !string.IsNullOrEmpty(playerTag) &&
            HasTagInParents(other.transform, playerTag))
        {
            StartAudio();
            return;
        }

        if ((vegetationLayers.value & (1 << other.gameObject.layer)) == 0) return;
 
        var bendable = other.GetComponentInParent<ShockwaveBendable>();
        if (bendable == null || !hitSet.Add(bendable)) return; // not a plant, or already bent
 
        hitBendables.Add(bendable);
 
        Vector3 offset = bendable.transform.position - transform.position;
        float distance = offset.magnitude;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.0001f)
        {
            float a = Random.value * Mathf.PI * 2f;
            offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }
 
        float strength = bendStrengthOverDistance.Evaluate(Mathf.Clamp01(distance / shockwaveMaxRadius));
        bendable.Bend(offset.normalized, strength);
    }
 
    private void ResetVegetation()
    {
        hitBendables.Clear();
        hitSet.Clear();
        foreach (var b in ShockwaveBendable.All)
            if (b != null) b.ResetImmediate();
    }
 
    private void ReleaseVegetation()
    {
        vegetationReleased = true;
        foreach (var b in hitBendables)
            if (b != null) b.Release();
    }
 
    // ================================================================== Stopping
    private void UpdateStopFade(float dt)
    {
        stopElapsed += dt;
        masterFade = 1f - Mathf.Clamp01(stopElapsed / stopDuration);
 
        SetExplosionTint(masterFade);
        if (waveActive && shockwaveSphere != null) ApplyShockwave(lastWaveN);
        if (flashLight != null && flashLight.enabled) ApplyFlash(lastFlashN);
        if (audioSource != null) audioSource.volume = audioBaseVolume * masterFade;
 
        if (masterFade <= 0f) HardStop();
    }
 
    private void HardStop()
    {
        isPlaying = false;
        stopping = false;
        holdPaused = false;
        masterFade = 1f;
 
        if (explosionParticles != null)
            explosionParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ClearExplosionTint();
 
        if (dustParticles != null)
            dustParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting); // let leftover dust settle
 
        if (shockwaveSphere != null) shockwaveSphere.gameObject.SetActive(false);
        waveActive = false;
 
        if (flashLight != null) flashLight.enabled = false;
 
        if (audioSource != null)
        {
            audioSource.Stop();
            audioSource.volume = audioBaseVolume;
        }
 
        if (!vegetationReleased) ReleaseVegetation();
    }
 
    private void Finish()
    {
        HardStop();
        OnFinished?.Invoke();
    }
 
    // ================================================================== Helpers
    private void ConfigureExplosion()
    {
        float fps = Mathf.Max(1f, framesPerSecond);
        float anim = FlipbookDuration();
        float life = anim + holdLastFrame + fadeOutDuration;
 
        var main = explosionParticles.main;
        main.loop = false;
        main.duration = life;
        main.startLifetime = life;
 
        // One particle, emitted once
        var emission = explosionParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
 
        // Flipbook: play frames 0..N-1 (optionally slowing down toward the end), then hold the last frame
        var tsa = explosionParticles.textureSheetAnimation;
        tsa.enabled = true;
        tsa.cycleCount = 1;
        tsa.startFrame = 0f;
 
        int tiles = tsa.mode == ParticleSystemAnimationMode.Sprites
            ? tsa.spriteCount
            : tsa.numTilesX * tsa.numTilesY;
        tiles = Mathf.Max(tiles, totalFrames);

        // Curve value v shows frame v * tiles. With blending, a fractional frame mixes in the next tile, so end exactly
        // on the last frame (otherwise it would blend toward an empty / wrong tile). Without blending, aim mid-frame.
        float endFrame = flipbookBlending ? totalFrames - 1f : totalFrames - 0.5f;
        float toV = 1f / tiles;      // frames -> curve value
        float toN = 1f / life;       // seconds -> normalized lifetime
        float rateToSlope = life / tiles; // frames/second -> curve slope

        var keys = new List<Keyframe>();
        if (!UseSlowEnding(out int slowFrom, out float slowT))
        {
            float tEnd = Mathf.Clamp(anim * toN, 0.0001f, 1f);
            float s = endFrame * toV / tEnd;
            keys.Add(new Keyframe(0f, 0f, 0f, s));
            keys.Add(new Keyframe(tEnd, endFrame * toV, s, 0f));
        }
        else
        {
            // Normal speed up to slowFrom, then an exponential slow-down that starts at the same speed
            // (no visible jolt) and covers the remaining frames in slowT seconds.
            float tA = slowFrom / fps;
            float sNormal = fps * rateToSlope;
            if (tA > 0f) keys.Add(new Keyframe(0f, 0f, 0f, sNormal)); // else the first sample below is at t = 0

            float d = endFrame - slowFrom;
            float k = SolveDecay(d, slowT, fps);
            float denom = 1f - Mathf.Exp(-k * slowT);
            // Particle System curves allow at most 8 keys (more and Unity falls back to a constant, so the
            // flipbook gets stuck on frame 1). 1 start key + 6 samples + 1 end key = 8. Samples are packed toward
            // the fast start (power 1.5); with exact tangents the error is ~0.01 frames.
            const int samples = 5;
            for (int i = 0; i <= samples; i++)
            {
                float tau = slowT * Mathf.Pow((float)i / samples, 1.5f);
                float ex = Mathf.Exp(-k * tau);
                float frame = k > 0f ? slowFrom + d * (1f - ex) / denom : slowFrom + d * tau / slowT;
                float rate = k > 0f ? d * k * ex / denom : d / slowT;
                float slope = rate * rateToSlope;
                bool last = i == samples;
                keys.Add(new Keyframe(Mathf.Min((tA + tau) * toN, 1f), frame * toV, slope, last ? 0f : slope));
            }
        }

        float tAnim = Mathf.Clamp(anim * toN, 0.0001f, 1f);
        if (tAnim < 0.9999f) keys.Add(new Keyframe(1f, endFrame * toV, 0f, 0f));
        tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(keys.ToArray()));
 
        // Fade out after the hold
        var col = explosionParticles.colorOverLifetime;
        col.enabled = true;
        float tHold = Mathf.Clamp01((anim + holdLastFrame) / life);
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            SmoothFadeKeys(tHold));
        col.color = g;
    }
 
    /// <summary>
    /// Alpha keys: fully visible until tHold, then a smoothstep fade to 0 (no visible kink at the start or end,
    /// unlike a straight linear fade). Gradients allow 8 keys: 0, tHold, 5 samples, 1.
    /// </summary>
    private static GradientAlphaKey[] SmoothFadeKeys(float tHold)
    {
        tHold = Mathf.Clamp(tHold, 0f, 0.999f);
        var keys = new List<GradientAlphaKey>();
        if (tHold > 0f) keys.Add(new GradientAlphaKey(1f, 0f));
        const int samples = 5;
        for (int i = 0; i <= samples + 1; i++)
        {
            float u = (float)i / (samples + 1);
            float a = 1f - u * u * (3f - 2f * u);
            keys.Add(new GradientAlphaKey(a, Mathf.Lerp(tHold, 1f, u)));
        }
        return keys.ToArray();
    }

    /// <summary>True when the slow ending applies; returns the frame it starts at and its duration.</summary>
    private bool UseSlowEnding(out int fromFrame, out float duration)
    {
        fromFrame = Mathf.Clamp(slowDownFromFrame, 0, Mathf.Max(0, totalFrames - 2));
        duration = Mathf.Max(0.01f, slowSectionDuration);
        return slowDownEnding && totalFrames > 2;
    }

    /// <summary>Seconds from the first frame to the last frame being reached (with Auto Configure Explosion).</summary>
    private float FlipbookDuration()
    {
        float fps = Mathf.Max(1f, framesPerSecond);
        if (!UseSlowEnding(out int from, out float slowT)) return totalFrames / fps;
        return from / fps + slowT;
    }

    /// <summary>
    /// Finds k so that frames(t) = d * (1 - e^-kt) / (1 - e^-kT) starts at `startRate` frames/s.
    /// Returns 0 when the section isn't slower than normal speed (then it plays linearly).
    /// </summary>
    private static float SolveDecay(float d, float T, float startRate)
    {
        if (d <= 0f || startRate * T <= d * 1.001f) return 0f;
        System.Func<float, float> rateAt0 = kk => d * kk / (1f - Mathf.Exp(-kk * T));
        float lo = 1e-5f, hi = startRate / d + 1f / T;
        while (rateAt0(hi) < startRate && hi < 1e4f) hi *= 2f;
        for (int i = 0; i < 50; i++)
        {
            float mid = 0.5f * (lo + hi);
            if (rateAt0(mid) < startRate) lo = mid; else hi = mid;
        }
        return 0.5f * (lo + hi);
    }

    /// <summary>Turns on flipbook frame blending on the explosion material and adds the UV2 / AnimBlend vertex streams.</summary>
    private void SetupFlipbookBlending(ParticleSystemRenderer r)
    {
        bool any = false;
        foreach (var mat in r.materials) // instances, so the shared asset is not modified
        {
            if (mat == null) continue;
            if (mat.HasProperty("_FlipbookMode"))          // Built-in Particles/Standard (Unlit)
            {
                mat.SetFloat("_FlipbookMode", 1f);
                mat.EnableKeyword("_REQUIRE_UV2");
                any = true;
            }
            else if (mat.HasProperty("_FlipbookBlending")) // URP / HDRP particle shaders
            {
                mat.SetFloat("_FlipbookBlending", 1f);
                mat.EnableKeyword("_FLIPBOOKBLENDING_ON");
                any = true;
            }
            else
            {
                Debug.LogWarning($"[NuclearExplosionController] Material '{mat.name}' has no flipbook blending option. " +
                                 "Use a particle shader (e.g. Particles/Standard Unlit or URP Particles/Unlit) or turn off Flipbook Blending.", r);
            }
        }
        if (!any) return;

        // Mesh particles with GPU instancing read the frame from fixed per-instance data. Custom vertex streams
        // change that layout, and the shader then always sees frame 0. The explosion is a single particle,
        // so instancing gains nothing: turn it off and use the regular UV2 / AnimBlend streams.
        if (r.renderMode == ParticleSystemRenderMode.Mesh && r.enableGPUInstancing)
            r.enableGPUInstancing = false;

        // The shader expects UV2 and AnimBlend right after UV.
        var streams = new List<ParticleSystemVertexStream>();
        r.GetActiveVertexStreams(streams);
        streams.Remove(ParticleSystemVertexStream.UV2);
        streams.Remove(ParticleSystemVertexStream.AnimBlend);
        int uv = streams.IndexOf(ParticleSystemVertexStream.UV);
        if (uv < 0) { streams.Add(ParticleSystemVertexStream.UV); uv = streams.Count - 1; }
        streams.Insert(uv + 1, ParticleSystemVertexStream.UV2);
        streams.Insert(uv + 2, ParticleSystemVertexStream.AnimBlend);
        r.SetActiveVertexStreams(streams);
    }

    private void SetExplosionTint(float alphaMultiplier)
    {
        if (explosionRenderer == null) return;
        Color c = explosionBaseColor;
        c.a *= alphaMultiplier;
        explosionRenderer.GetPropertyBlock(block);
        block.SetColor(explosionColorId, c);
        explosionRenderer.SetPropertyBlock(block);
    }
 
    private void ClearExplosionTint()
    {
        if (explosionRenderer != null) explosionRenderer.SetPropertyBlock(null);
    }
 
    private void MakeDoubleSided(ParticleSystem ps)
    {
        foreach (var r in ps.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            foreach (var mat in r.materials) // instances, so the shared asset is not modified
            {
                if (mat == null) continue;
 
                if (mat.HasProperty("_Cull"))
                    mat.SetFloat("_Cull", 0f); // 0 = Off (both faces) in URP and most particle shaders
                else
                    Debug.LogWarning($"[NuclearExplosionController] Material '{mat.name}' on '{r.name}' has no _Cull property. " +
                                     "If the sprite is invisible from behind, set the material to render both faces (Render Face: Both / Two Sided) yourself.", r);
            }
        }
    }
 
    private void ApplyAlignmentOverride(bool log)
    {
        if (!overrideParticleAlignment)
        {
            if (log) Debug.Log("[NuclearExplosionController] Particle alignment override is OFF, renderers keep their own settings.", this);
            return;
        }
 
        if (explosionParticles != null) SetAlignment(explosionParticles, explosionAlignment, log);
        if (dustParticles != null) SetAlignment(dustParticles, dustAlignment, log);
    }
 
    private void SetAlignment(ParticleSystem ps, ParticleSystemRenderSpace alignment, bool log)
    {
        var renderers = ps.GetComponentsInChildren<ParticleSystemRenderer>(true);
        foreach (var r in renderers)
        {
            r.alignment = alignment;
 
            if (!log) continue;
            Debug.Log($"[NuclearExplosionController] '{r.name}': Render Mode = {r.renderMode}, Render Alignment set to {r.alignment}.", r);
            if (r.renderMode == ParticleSystemRenderMode.Stretch)
                Debug.LogWarning($"[NuclearExplosionController] '{r.name}' uses Stretched Billboard, which always faces the camera. " +
                                 "Switch its Render Mode to Billboard or Mesh.", r);
        }
 
        if (log && renderers.Length == 0)
            Debug.LogWarning($"[NuclearExplosionController] No ParticleSystemRenderer found on '{ps.name}'.", ps);
    }
 
    /// <summary>One-time yaw rotation so a Local-aligned sprite faces the viewer when the blast starts.</summary>
    private void AimExplosionAtViewer()
    {
        Transform v = viewer != null ? viewer : (Camera.main != null ? Camera.main.transform : null);
        if (v == null) return;
 
        // Point +Z away from the viewer, then apply the extra yaw (180 by default, see explosionYawOffset).
        Vector3 away = explosionParticles.transform.position - v.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) return;
 
        explosionParticles.transform.rotation =
            Quaternion.LookRotation(away.normalized, Vector3.up) * Quaternion.Euler(0f, explosionYawOffset, 0f);
    }
 
    private void EnsureTransparentShockwaveMaterial()
    {
        var mat = shockwaveRenderer.sharedMaterial;
        bool transparent = mat != null && mat.renderQueue >= 3000;
        if (transparent) return;
 
        if (!replaceOpaqueShockwaveMaterial)
        {
            Debug.LogWarning("[NuclearExplosionController] Shockwave material is opaque, so its opacity will not change. " +
                             "Use a transparent material or enable 'Replace Opaque Shockwave Material'.", this);
            return;
        }
 
        // Sprites/Default is transparent, unlit, double-sided and ships with every pipeline except HDRP.
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[NuclearExplosionController] Could not find a fallback transparent shader. " +
                             "Assign a transparent material to the shockwave sphere.", this);
            return;
        }
 
        shockwaveRenderer.material = new Material(shader) { name = "Shockwave (runtime)" };
    }
 
    private void WarnAboutLightSetup()
    {
        if (flashLight == null)
        {
            Debug.LogWarning("[NuclearExplosionController] No flash light assigned.", this);
            return;
        }
#if UNITY_EDITOR
        if (flashLight.lightmapBakeType == LightmapBakeType.Baked)
            Debug.LogWarning("[NuclearExplosionController] Flash light is set to Baked, so runtime changes are ignored. " +
                             "Set its Mode to Realtime.", flashLight);
#endif
        if (flashLight.type != LightType.Directional && flashPeakIntensity < 500f)
            Debug.LogWarning("[NuclearExplosionController] Point/spot lights fade with distance squared, so a low peak " +
                             "intensity is invisible from far away. Raise Flash Peak Intensity (thousands) or use a Directional light.", flashLight);
    }
 
    private static int FindColorProperty(Renderer r)
    {
        var mat = r.sharedMaterial;
        if (mat != null)
            foreach (var n in ColorPropertyNames)
                if (mat.HasProperty(n)) return Shader.PropertyToID(n);
        return Shader.PropertyToID("_Color");
    }
 
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position + shockwaveOffset, shockwaveMaxRadius);
        Gizmos.color = new Color(0.7f, 0.5f, 0.3f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, dustStartRadius);
    }
}
 