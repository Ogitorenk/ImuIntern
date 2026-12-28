using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Sinematik siyah bantları, altyazı, başlık ve beyaz parlama. Koddan kurulur, oyunun kendi yazı tipini kullanır.</summary>
public class CinematicOverlay : MonoBehaviour
{
    private RectTransform top, bottom;
    private TextMeshProUGUI subtitle, title, tagline;
    private Image flash;
    private float bars, targetBars, titleAlpha, targetTitle;

    public static CinematicOverlay Create()
    {
        GameObject go = new GameObject("CinematicOverlay");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CinematicOverlay o = go.AddComponent<CinematicOverlay>();
        o.top = o.Box("Top", Color.black).rectTransform;
        o.bottom = o.Box("Bottom", Color.black).rectTransform;
        o.flash = o.Box("Flash", new Color(1f, 1f, 1f, 0f));
        Stretch(o.flash.rectTransform, Vector2.zero, Vector2.one);
        o.subtitle = o.Text("Subtitle", 40f, new Vector2(0.1f, 0.02f), new Vector2(0.9f, 0.12f));
        o.title = o.Text("Title", 120f, new Vector2(0.05f, 0.2f), new Vector2(0.95f, 0.36f));
        o.tagline = o.Text("Tagline", 40f, new Vector2(0.05f, 0.14f), new Vector2(0.95f, 0.2f));
        o.title.color = new Color(1f, 0.86f, 0.5f);
        o.title.outlineWidth = 0.2f;
        o.title.outlineColor = Color.black;
        o.LateUpdate();
        return o;
    }

    private Image Box(string n, Color c)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        Image i = g.AddComponent<Image>();
        i.color = c;
        i.raycastTarget = false;
        return i;
    }

    private TextMeshProUGUI Text(string n, float size, Vector2 min, Vector2 max)
    {
        GameObject g = new GameObject(n);
        g.transform.SetParent(transform, false);
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        TextMeshProUGUI sample = HUDManager.Instance != null ? HUDManager.Instance.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (sample != null) t.font = sample.font;
        t.fontSize = size;
        t.enableAutoSizing = true;
        t.fontSizeMin = 18f;
        t.fontSizeMax = size;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.text = "";
        Stretch(t.rectTransform, min, max);
        return t;
    }

    private static void Stretch(RectTransform r, Vector2 min, Vector2 max)
    {
        r.anchorMin = min;
        r.anchorMax = max;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    public void ShowBars(bool on) => targetBars = on ? 0.13f : 0f;
    /// <returns>Seslendirme süresi</returns>
    public float Say(string text)
    {
        subtitle.text = text;
        return Voice.Subtitle(text);
    }

    public void ShowTitle(string text, string small)
    {
        title.text = text;
        tagline.text = small;
        titleAlpha = 0f;
        targetTitle = 1f;
    }

    public void HideTitle() => targetTitle = 0f;
    public void Flash(float alpha = 1f) => flash.color = new Color(1f, 1f, 1f, alpha);

    public IEnumerator Close()
    {
        ShowBars(false);
        HideTitle();
        Say("");
        yield return new WaitForSecondsRealtime(0.6f);
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        bars = Mathf.MoveTowards(bars, targetBars, dt * 0.3f);
        Stretch(top, new Vector2(0f, 1f - bars), Vector2.one);
        Stretch(bottom, Vector2.zero, new Vector2(1f, bars));
        titleAlpha = Mathf.MoveTowards(titleAlpha, targetTitle, dt * 2.5f);
        title.alpha = tagline.alpha = titleAlpha;
        title.transform.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, titleAlpha);
        Color f = flash.color;
        f.a = Mathf.MoveTowards(f.a, 0f, dt * 1.6f);
        flash.color = f;
    }
}
