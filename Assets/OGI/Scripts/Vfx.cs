using UnityEngine;

/// <summary>Koddan üretilen, low-poly tarza uygun kısa efektler (prefab gerekmez).</summary>
public static class Vfx
{
    private static Material soft, shard;

    public static void Hit(Vector3 p)
    {
        Burst(p, new Color(1f, 0.85f, 0.4f), 10, 0.16f, 6f, 0.3f, 1.5f, true);
        Burst(p, new Color(1f, 1f, 1f, 0.7f), 3, 0.9f, 0.6f, 0.14f, 0f, false);
    }

    public static void Dust(Vector3 p, float radius = 0.5f, int count = 8) =>
        Burst(p, new Color(0.78f, 0.72f, 0.62f, 0.55f), count, 0.5f + radius * 0.35f, 1.2f + radius * 1.6f, 0.75f, -0.05f, false, radius, true);

    public static void Poof(Vector3 p)
    {
        Burst(p, new Color(0.92f, 0.9f, 0.95f, 0.7f), 16, 0.9f, 2.6f, 0.7f, -0.1f, false, 0.4f);
        Burst(p, new Color(0.65f, 0.5f, 0.9f), 10, 0.14f, 4f, 0.6f, 0.6f, true);
    }

    public static void Rubble(Vector3 p, float radius)
    {
        Burst(p, new Color(0.45f, 0.42f, 0.4f), 22, 0.34f, 7f, 0.9f, 2.4f, true, radius * 0.4f);
        Dust(p, radius, 26);
    }

    public static void Sparkle(Vector3 p, Color c) => Burst(p, c, 14, 0.14f, 2.6f, 0.7f, -0.25f, true, 0.3f);

    public static void Burst(Vector3 p, Color c, int count, float size, float speed, float life, float gravity, bool hard, float radius = 0.15f, bool flat = false)
    {
        GameObject go = new GameObject("Vfx");
        go.transform.position = p;
        if (flat) go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.1f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.35f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = c;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = flat ? ParticleSystemShapeType.Circle : ParticleSystemShapeType.Sphere;
        shape.radius = Mathf.Max(0.01f, radius);
        if (flat) shape.rotation = Vector3.zero;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = !hard;
        limit.limit = speed * 0.25f;
        limit.dampen = 0.12f;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(hard ? 1f : 0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, hard ? AnimationCurve.Linear(0f, 1f, 1f, 0.2f) : AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.3f));

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = hard ? Shard : Soft;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    /// <summary>Yerde uyarı halkası: içi soluk, kenarı parlak.</summary>
    public static Material RingMaterial(Color c)
    {
        Material m = Make(128, (x, y) =>
        {
            float d = Mathf.Sqrt(x * x + y * y);
            return d > 0.98f ? 0f : d > 0.9f ? 1f : 0.18f + 0.3f * d * d;
        });
        m.color = c;
        return m;
    }

    /// <summary>Gidilecek yeri gösteren altın ışık sütunu.</summary>
    public static void Beacon(Vector3 p)
    {
        GameObject g = new GameObject("Beacon");
        g.transform.position = p;
        Light l = g.AddComponent<Light>();
        l.color = new Color(1f, 0.82f, 0.4f);
        l.range = 14f;
        l.intensity = 2.2f;
        l.transform.position = p + Vector3.up * 3f;
        LineRenderer line = g.AddComponent<LineRenderer>();
        line.sharedMaterial = Soft;
        line.startWidth = line.endWidth = 2.4f;
        line.SetPositions(new[] { p, p + Vector3.up * 14f });
        line.startColor = new Color(1f, 0.85f, 0.45f, 0.55f);
        line.endColor = new Color(1f, 0.85f, 0.45f, 0f);
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Material Soft => soft != null ? soft : soft = Make(32, (x, y) => Mathf.Clamp01((1f - Mathf.Sqrt(x * x + y * y)) * 2.2f));
    // Köşeli kıymık: stilize görünüm
    private static Material Shard => shard != null ? shard : shard = Make(16, (x, y) => Mathf.Abs(x) + Mathf.Abs(y) * 0.8f < 0.95f ? 1f : 0f);

    private static Material Make(int n, System.Func<float, float, float> alpha)
    {
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                t.SetPixel(x, y, new Color(1f, 1f, 1f, alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)));
        t.Apply();
        return new Material(Shader.Find("Sprites/Default")) { mainTexture = t };
    }
}
