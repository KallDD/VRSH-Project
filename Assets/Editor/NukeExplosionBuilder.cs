using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds a complete layered nuke explosion prefab.
/// Put this file in Assets/Editor/, then use: Tools > Nuke Explosion > Build Prefab
/// Works with Built-in and URP. (HDRP is not supported by the auto-generated materials.)
/// </summary>
public static class NukeExplosionBuilder
{
    const string Root = "Assets/NukeExplosion";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string PrefabDir = Root + "/Prefabs";

    [MenuItem("Tools/Nuke Explosion/Build Prefab")]
    public static void Build()
    {
        EnsureFolder(TexDir);
        EnsureFolder(MatDir);
        EnsureFolder(PrefabDir);

        if (GraphicsSettings.currentRenderPipeline != null &&
            Shader.Find("Universal Render Pipeline/Particles/Unlit") == null)
        {
            Debug.LogWarning("NukeExplosion: could not find the URP particle shader (HDRP?). " +
                             "Materials will need to be reassigned manually.");
        }

        // ---------- Textures ----------
        Texture2D smokeTex = SaveTexture(MakeFlipbook(), TexDir + "/NukeSmokeFlipbook.png");
        Texture2D ringTex = SaveTexture(MakeRing(), TexDir + "/NukeRing.png");
        Texture2D glowTex = SaveTexture(MakeGlow(), TexDir + "/NukeGlow.png");

        // ---------- Materials ----------
        Material fireMat = MakeMaterial("NukeFire", smokeTex, true);
        Material smokeMat = MakeMaterial("NukeSmoke", smokeTex, false);
        Material glowMat = MakeMaterial("NukeGlow", glowTex, true);
        Material ringMat = MakeMaterial("NukeRing", ringTex, true);

        // ---------- Hierarchy ----------
        GameObject root = new GameObject("NukeExplosion");
        Transform rt = root.transform;

        // Flash sprite (one huge glow particle, billboarded to the camera)
        ParticleSystem flash = NewPS("Flash", rt, new Vector3(0, 5, 0), glowMat, false);
        {
            var m = flash.main;
            m.duration = 1f;
            m.startLifetime = 0.7f;
            m.startSpeed = 0f;
            m.startSize = 90f;
            m.maxParticles = 1;
            var e = flash.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
            var s = flash.shape; s.enabled = false;
            var c = flash.colorOverLifetime; c.enabled = true;
            c.color = Grad(new[] { CK(1, 1, 1, 0), CK(1, 0.9f, 0.7f, 1) },
                           new[] { AK(1, 0), AK(0, 1) });
            var sz = flash.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, Curve(0, 0.4f, 0.3f, 0.85f, 1, 1));
            flash.GetComponent<ParticleSystemRenderer>().sortingFudge = -10f;
        }

        // Ground shockwave ring
        ParticleSystem shock = NewPS("Shockwave", rt, new Vector3(0, 0.3f, 0), ringMat, false);
        {
            var m = shock.main;
            m.duration = 1f;
            m.startLifetime = 2.8f;
            m.startSpeed = 0f;
            m.startSize = 260f;
            m.maxParticles = 1;
            var e = shock.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
            var s = shock.shape; s.enabled = false;
            var c = shock.colorOverLifetime; c.enabled = true;
            c.color = Grad(new[] { CK(1, 0.95f, 0.85f, 0), CK(0.9f, 0.75f, 0.55f, 1) },
                           new[] { AK(0.9f, 0), AK(0.5f, 0.5f), AK(0, 1) });
            var sz = shock.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, Curve(0, 0.02f, 0.15f, 0.5f, 1, 1));
            shock.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        }

        // Fireball (additive)
        ParticleSystem fireball = NewPS("Fireball", rt, Vector3.zero, fireMat, true);
        {
            var m = fireball.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(8f, 18f);
            m.startSize = new ParticleSystem.MinMaxCurve(6f, 12f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            m.gravityModifier = -0.12f;
            m.maxParticles = 200;
            var e = fireball.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
            var s = fireball.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 2f;
            Billow(fireball,
                Grad(new[] { CK(1f, 0.95f, 0.7f, 0f), CK(1f, 0.6f, 0.15f, 0.25f),
                             CK(0.7f, 0.15f, 0.05f, 0.6f), CK(0.15f, 0.1f, 0.08f, 1f) },
                     new[] { AK(0, 0), AK(1, 0.08f), AK(0.8f, 0.6f), AK(0, 1) }),
                2f, 2f, 0.05f);
            fireball.GetComponent<ParticleSystemRenderer>().sortingFudge = 0f;
        }

        // Big billowing smoke (alpha blended, sits behind the fire)
        ParticleSystem smoke = NewPS("Smoke", rt, new Vector3(0, 2, 0), smokeMat, true);
        {
            var m = smoke.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(5f, 10f);
            m.startSize = new ParticleSystem.MinMaxCurve(14f, 24f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            m.gravityModifier = -0.03f;
            m.maxParticles = 150;
            var e = smoke.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)45) });
            var s = smoke.shape; s.shapeType = ParticleSystemShapeType.Sphere; s.radius = 4f;
            Billow(smoke,
                Grad(new[] { CK(0.35f, 0.2f, 0.1f, 0f), CK(0.2f, 0.19f, 0.18f, 0.3f), CK(0.38f, 0.37f, 0.36f, 1f) },
                     new[] { AK(0, 0), AK(0.65f, 0.1f), AK(0.5f, 0.7f), AK(0, 1) }),
                1.5f, 1.5f, 0.03f);
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;
        }

        // Ground dust ring
        ParticleSystem dust = NewPS("DustRing", rt, new Vector3(0, 1, 0), smokeMat, true);
        {
            var m = dust.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(30f, 50f);
            m.startSize = new ParticleSystem.MinMaxCurve(10f, 18f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            m.gravityModifier = 0f;
            m.maxParticles = 150;
            var e = dust.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)60) });
            var s = dust.shape; s.shapeType = ParticleSystemShapeType.Circle; s.radius = 3f; s.radiusThickness = 0.3f;
            Billow(dust,
                Grad(new[] { CK(0.55f, 0.42f, 0.3f, 0f), CK(0.42f, 0.35f, 0.28f, 0.5f), CK(0.3f, 0.28f, 0.26f, 1f) },
                     new[] { AK(0, 0), AK(0.7f, 0.1f), AK(0.4f, 0.7f), AK(0, 1) }),
                1f, 2f, 0.06f);
            dust.GetComponent<ParticleSystemRenderer>().sortingFudge = 12f;
        }

        // Stem
        ParticleSystem stem = NewPS("Stem", rt, Vector3.zero, smokeMat, true);
        {
            var m = stem.main;
            m.duration = 3f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(14f, 20f);
            m.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            m.gravityModifier = -0.02f;
            m.maxParticles = 300;
            var e = stem.emission; e.rateOverTime = 50f;
            var s = stem.shape; s.shapeType = ParticleSystemShapeType.Cone; s.angle = 4f; s.radius = 1.5f;
            Billow(stem,
                Grad(new[] { CK(0.8f, 0.4f, 0.12f, 0f), CK(0.3f, 0.22f, 0.18f, 0.3f), CK(0.35f, 0.34f, 0.33f, 1f) },
                     new[] { AK(0, 0), AK(0.7f, 0.1f), AK(0.5f, 0.7f), AK(0, 1) }),
                1.5f, 4f, 0.04f);
            stem.GetComponent<ParticleSystemRenderer>().sortingFudge = 5f;
        }

        // Mushroom cap (donut emitter rolling outward)
        ParticleSystem cap = NewPS("Cap", rt, new Vector3(0, 16, 0), smokeMat, true);
        {
            var m = cap.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(6f, 10f);
            m.startSize = new ParticleSystem.MinMaxCurve(9f, 15f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            m.gravityModifier = -0.04f;
            m.maxParticles = 150;
            var e = cap.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
            var s = cap.shape; s.shapeType = ParticleSystemShapeType.Donut; s.radius = 5f; s.donutRadius = 1.5f;
            var v = cap.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
            v.x = new ParticleSystem.MinMaxCurve(0f);
            v.y = new ParticleSystem.MinMaxCurve(3f);
            v.z = new ParticleSystem.MinMaxCurve(0f);
            Billow(cap,
                Grad(new[] { CK(0.95f, 0.45f, 0.12f, 0f), CK(0.55f, 0.25f, 0.12f, 0.25f),
                             CK(0.3f, 0.26f, 0.24f, 0.6f), CK(0.4f, 0.39f, 0.38f, 1f) },
                     new[] { AK(0, 0), AK(0.8f, 0.1f), AK(0.6f, 0.7f), AK(0, 1) }),
                2f, 1.5f, 0.12f);
            cap.GetComponent<ParticleSystemRenderer>().sortingFudge = 3f;
        }

        // Sparks / debris
        ParticleSystem sparks = NewPS("Sparks", rt, new Vector3(0, 1, 0), glowMat, true);
        {
            var m = sparks.main;
            m.duration = 1f;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(25f, 70f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            m.gravityModifier = 1.2f;
            m.maxParticles = 300;
            var e = sparks.emission; e.rateOverTime = 0f;
            e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)200) });
            var s = sparks.shape; s.shapeType = ParticleSystemShapeType.Hemisphere; s.radius = 1f;
            var c = sparks.colorOverLifetime; c.enabled = true;
            c.color = Grad(new[] { CK(1f, 0.9f, 0.5f, 0f), CK(1f, 0.45f, 0.1f, 0.5f), CK(0.5f, 0.1f, 0.05f, 1f) },
                           new[] { AK(1, 0), AK(1, 0.6f), AK(0, 1) });
            var r = sparks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.04f;
            r.lengthScale = 2f;
        }

        // Flash light
        GameObject lightGo = new GameObject("Flash Light");
        lightGo.transform.SetParent(rt, false);
        lightGo.transform.localPosition = new Vector3(0, 12, 0);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 300f;
        light.color = new Color(1f, 0.85f, 0.6f);
        light.intensity = 0f;
        light.shadows = LightShadows.None;
        light.enabled = false;

        // Controller
        NukeExplosion ctl = root.AddComponent<NukeExplosion>();
        ctl.flashLight = light;
        ctl.layers = new List<NukeExplosion.Layer>
        {
            new NukeExplosion.Layer { system = flash,    delay = 0f   },
            new NukeExplosion.Layer { system = shock,    delay = 0f   },
            new NukeExplosion.Layer { system = fireball, delay = 0f   },
            new NukeExplosion.Layer { system = sparks,   delay = 0f   },
            new NukeExplosion.Layer { system = dust,     delay = 0.1f },
            new NukeExplosion.Layer { system = smoke,    delay = 0.2f },
            new NukeExplosion.Layer { system = stem,     delay = 0.3f },
            new NukeExplosion.Layer { system = cap,      delay = 1.2f },
        };

        // Save prefab and drop an instance into the scene
        string prefabPath = PrefabDir + "/NukeExplosion.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("NukeExplosion prefab created at " + prefabPath +
                  ". Drag it into a scene and press Play (or untick 'Play On Start' and call Detonate()).");
    }

    // =====================================================================
    // Particle system helpers
    // =====================================================================

    static ParticleSystem NewPS(string name, Transform parent, Vector3 pos, Material mat, bool faceUp)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        // Shapes (cone, circle, donut, hemisphere) point along local +Z; rotate so that is world-up.
        go.transform.localRotation = faceUp ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy; // lets you scale the root prefab
        main.startColor = Color.white;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    /// <summary>Common "billowing smoke/fire" modules: color, size curve, noise, drag, spin, flipbook.</summary>
    static void Billow(ParticleSystem ps, Gradient color, float noiseStrength, float limit, float dampen)
    {
        var c = ps.colorOverLifetime; c.enabled = true; c.color = color;

        var s = ps.sizeOverLifetime; s.enabled = true;
        s.size = new ParticleSystem.MinMaxCurve(1f, Curve(0, 0.35f, 0.35f, 0.8f, 1, 1));

        var n = ps.noise; n.enabled = true;
        n.strength = noiseStrength; n.frequency = 0.25f; n.scrollSpeed = 0.3f; n.damping = true;

        var l = ps.limitVelocityOverLifetime; l.enabled = true;
        l.limit = limit; l.dampen = dampen;

        var rot = ps.rotationOverLifetime; rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);

        var t = ps.textureSheetAnimation; t.enabled = true;
        t.mode = ParticleSystemAnimationMode.Grid;
        t.numTilesX = 4; t.numTilesY = 4;
        t.animation = ParticleSystemAnimationType.WholeSheet;
        t.frameOverTime = new ParticleSystem.MinMaxCurve(0f);        // no flicker, each puff keeps its look
        t.startFrame = new ParticleSystem.MinMaxCurve(0f, 1f);       // random puff per particle
    }

    static AnimationCurve Curve(params float[] timeValuePairs)
    {
        var keys = new Keyframe[timeValuePairs.Length / 2];
        for (int i = 0; i < keys.Length; i++)
            keys[i] = new Keyframe(timeValuePairs[i * 2], timeValuePairs[i * 2 + 1]);
        var curve = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }

    static Gradient Grad(GradientColorKey[] c, GradientAlphaKey[] a)
    {
        var g = new Gradient();
        g.SetKeys(c, a);
        return g;
    }

    static GradientColorKey CK(float r, float g, float b, float t) { return new GradientColorKey(new Color(r, g, b), t); }
    static GradientAlphaKey AK(float a, float t) { return new GradientAlphaKey(a, t); }

    // =====================================================================
    // Materials
    // =====================================================================

    static Material MakeMaterial(string name, Texture2D tex, bool additive)
    {
        string path = MatDir + "/" + name + ".mat";
        AssetDatabase.DeleteAsset(path);

        Shader urp = GraphicsSettings.currentRenderPipeline != null
            ? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            : null;

        Material m;
        if (urp != null)
        {
            m = new Material(urp);
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);                      // Transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);        // Additive / Alpha
            m.SetFloat("_SrcBlend", 5f);                     // SrcAlpha
            m.SetFloat("_DstBlend", additive ? 1f : 10f);    // One / OneMinusSrcAlpha
            m.SetFloat("_SrcBlendAlpha", 1f);
            m.SetFloat("_DstBlendAlpha", additive ? 1f : 10f);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        else
        {
            Shader s = Shader.Find(additive ? "Legacy Shaders/Particles/Additive"
                                            : "Legacy Shaders/Particles/Alpha Blended");
            if (s == null) s = Shader.Find("Sprites/Default");
            m = new Material(s);
            m.SetTexture("_MainTex", tex);
            m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
        }

        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // =====================================================================
    // Procedural textures (placeholders: swap in a real flipbook any time)
    // =====================================================================

    static Texture2D MakeFlipbook()
    {
        const int tiles = 4, tile = 128, size = tiles * tile;
        var px = new Color32[size * size];
        var rng = new System.Random(1234);

        for (int ty = 0; ty < tiles; ty++)
        for (int tx = 0; tx < tiles; tx++)
        {
            float ox = (float)rng.NextDouble() * 100f;
            float oy = (float)rng.NextDouble() * 100f;

            for (int y = 0; y < tile; y++)
            for (int x = 0; x < tile; x++)
            {
                float u = (x + 0.5f) / tile * 2f - 1f;
                float v = (y + 0.5f) / tile * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float n = Fbm(u * 1.6f + ox, v * 1.6f + oy);

                float a = Mathf.Clamp01((1f - r) * 1.8f + (n - 0.5f) * 1.4f);
                a = a * a * (3f - 2f * a);
                a *= Mathf.Clamp01((1f - r) * 6f);   // guarantee zero alpha at tile edges

                byte c = (byte)(Mathf.Lerp(0.55f, 1f, n) * 255f);
                px[(ty * tile + y) * size + tx * tile + x] = new Color32(c, c, c, (byte)(a * 255f));
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        return tex;
    }

    static Texture2D MakeRing()
    {
        const int size = 256;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f;
            float v = (y + 0.5f) / size * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float d = (r - 0.9f) / 0.05f;
            float ring = Mathf.Exp(-d * d);
            float inner = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(r / 0.9f)) * 0.12f * (r < 0.95f ? 1f : 0f);
            float a = Mathf.Clamp01(ring + inner);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        return tex;
    }

    static Texture2D MakeGlow()
    {
        const int size = 128;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f;
            float v = (y + 0.5f) / size * 2f - 1f;
            float r = Mathf.Sqrt(u * u + v * v);
            float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.5f);
            px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        return tex;
    }

    static float Fbm(float x, float y)
    {
        float sum = 0f, amp = 0.5f, freq = 1f, norm = 0f;
        for (int i = 0; i < 4; i++)
        {
            sum += amp * Mathf.PerlinNoise(x * freq, y * freq);
            norm += amp;
            amp *= 0.5f;
            freq *= 2f;
        }
        return sum / norm;
    }

    static Texture2D SaveTexture(Texture2D tex, string assetPath)
    {
        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        File.WriteAllBytes(full, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(assetPath);
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
