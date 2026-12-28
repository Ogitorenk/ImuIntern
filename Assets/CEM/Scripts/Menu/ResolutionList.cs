using System.Collections.Generic;
using UnityEngine;

/// <summary>Ayar menüsündeki çözünürlükler. Her boyut bir kere, büyükten küçüğe, ekrana uyan oranda.</summary>
public static class ResolutionList
{
    public static Resolution[] Get()
    {
        Resolution native = Screen.resolutions.Length > 0 ? Screen.resolutions[Screen.resolutions.Length - 1] : Screen.currentResolution;
        float aspect = (float)native.width / native.height;
        var list = new List<Resolution>();
        foreach (Resolution r in Screen.resolutions)
        {
            bool fits = Mathf.Abs((float)r.width / r.height - aspect) < 0.03f && r.height >= 720;
            bool current = r.width == Screen.width && r.height == Screen.height;
            if ((fits || current) && !list.Exists(o => o.width == r.width && o.height == r.height)) list.Add(r);
        }
        if (list.Count == 0) list.Add(native);
        list.Sort((a, b) => b.width != a.width ? b.width.CompareTo(a.width) : b.height.CompareTo(a.height));
        return list.ToArray();
    }
}
