using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>Diyalog seslendirmesi. Klip adı, konuşanın harfi + metnin özetidir (Resources/Voice).</summary>
public static class Voice
{
    private static AudioSource source;

    public static float Remaining => source != null && source.isPlaying && source.clip != null ? source.clip.length - source.time : 0f;

    public static void Stop() { if (source != null) source.Stop(); }

    /// <returns>Klibin süresi; ses yoksa 0.</returns>
    public static float Say(CharacterType who, string text)
    {
        AudioClip clip = Resources.Load<AudioClip>("Voice/" + (who == CharacterType.DonQuixote ? "d_" : who == CharacterType.SanchoPanza ? "s_" : "n_") + Hash(text));
        if (clip == null) return 0f;
        if (source == null)
        {
            source = new GameObject("Voice").AddComponent<AudioSource>();
            Object.DontDestroyOnLoad(source.gameObject);
            source.spatialBlend = 0f;
            source.priority = 0;
        }
        source.outputAudioMixerGroup = GameAudio.SfxGroup;
        source.Stop();
        source.clip = clip;
        source.Play();
        return clip.length;
    }

    /// <summary>"&lt;b&gt;Sancho:&lt;/b&gt; ..." biçimindeki sinematik altyazısı.</summary>
    public static float Subtitle(string text)
    {
        Match m = Regex.Match(text ?? "", "^<b>(Don Quixote|Sancho):</b> (.+)$");
        return m.Success ? Say(m.Groups[1].Value[0] == 'D' ? CharacterType.DonQuixote : CharacterType.SanchoPanza, m.Groups[2].Value) : 0f;
    }

    private static string Hash(string s)
    {
        uint h = 2166136261;
        foreach (char c in s) h = unchecked((h ^ c) * 16777619);
        return h.ToString("x8");
    }
}
