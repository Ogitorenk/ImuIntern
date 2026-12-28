using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Karakter hasar alınca: kırmızı kenar, modelde yanıp sönme, kıvılcım, kısa donma ve kamera sarsıntısı.</summary>
public class HitFeedback : MonoBehaviour
{
    private static HitFeedback instance;
    private Image edge;
    private float alpha, shake, low;
    private Camera cam;
    private Vector3 offset;

    public static void Play(Transform target, float healthLeft)
    {
        HitFeedback f = Get();
        f.alpha = 0.75f;
        f.shake = 0.28f;
        f.low = healthLeft > 0f && healthLeft < 0.3f ? 1f : 0f;
        Vfx.Burst(target.position + Vector3.up, new Color(1f, 0.25f, 0.2f), 16, 0.22f, 5.5f, 0.45f, 1f, true, 0.35f);
        Vfx.Burst(target.position + Vector3.up, new Color(1f, 0.95f, 0.8f), 8, 0.14f, 7f, 0.25f, 0f, true, 0.2f);
        f.StartCoroutine(f.Flash(target));
        f.StartCoroutine(f.Freeze());
    }

    /// <summary>Can yenilenince uyarı kenarı sönsün.</summary>
    public static void Health(float left) { if (instance != null) instance.low = left > 0f && left < 0.3f ? 1f : 0f; }
    public static void Shake(float amount) => Get().shake = Mathf.Max(Get().shake, amount);

    private static HitFeedback Get()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("HitFeedback");
        instance = go.AddComponent<HitFeedback>();
        Canvas c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = -5; // can barının arkasında
        instance.edge = new GameObject("Edge").AddComponent<Image>();
        instance.edge.transform.SetParent(go.transform, false);
        instance.edge.raycastTarget = false;
        RectTransform r = instance.edge.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 3f) + Mathf.Pow(Mathf.Abs(v), 3f), 1f / 3f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.12f, d))));
            }
        t.Apply();
        instance.edge.sprite = Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * 0.5f);
        instance.edge.color = Color.clear;
        Camera.onPreCull += instance.BeforeRender;
        Camera.onPostRender += instance.AfterRender;
        return instance;
    }

    void OnDestroy()
    {
        Camera.onPreCull -= BeforeRender;
        Camera.onPostRender -= AfterRender;
        if (instance == this) instance = null;
    }

    void Update()
    {
        alpha = Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 1.7f);
        shake = Mathf.MoveTowards(shake, 0f, Time.unscaledDeltaTime * 0.9f);
        float warn = low * (0.22f + 0.12f * Mathf.Sin(Time.unscaledTime * 4.5f));
        edge.color = new Color(0.78f, 0.05f, 0.04f, Mathf.Max(alpha, warn));
    }

    private void BeforeRender(Camera c)
    {
        if (shake <= 0f || c != (cam != null ? cam : cam = Camera.main)) return;
        offset = c.transform.rotation * (Vector3)(Random.insideUnitCircle * shake * 0.55f);
        c.transform.position += offset;
    }

    private void AfterRender(Camera c)
    {
        if (c != cam || offset == Vector3.zero) return;
        c.transform.position -= offset;
        offset = Vector3.zero;
    }

    private IEnumerator Freeze()
    {
        if (Time.timeScale < 0.99f) yield break;
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(0.06f);
        if (Mathf.Approximately(Time.timeScale, 0.08f)) Time.timeScale = 1f;
    }

    private IEnumerator Flash(Transform target)
    {
        Renderer[] all = target.GetComponentsInChildren<Renderer>();
        MaterialPropertyBlock red = new MaterialPropertyBlock();
        foreach (string n in new[] { "_Color", "_BaseColor", "_Color_Tint", "_TintColor" }) red.SetColor(n, new Color(1f, 0.22f, 0.18f));
        for (int i = 0; i < 3; i++)
        {
            foreach (Renderer r in all) if (r != null && !(r is ParticleSystemRenderer)) r.SetPropertyBlock(red);
            yield return new WaitForSecondsRealtime(0.09f);
            foreach (Renderer r in all) if (r != null && !(r is ParticleSystemRenderer)) r.SetPropertyBlock(null);
            yield return new WaitForSecondsRealtime(0.07f);
        }
    }
}
