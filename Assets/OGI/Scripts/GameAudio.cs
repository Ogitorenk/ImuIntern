using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Müzik, ortam sesi, buton sesleri ve isimle çalınan efektler. Resources/GameAudio prefab'ı oyun açılınca
/// kendiliğinden kurulur, sahnelere elle bir şey koymak gerekmez. Sesler: Resources/Audio.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [System.Serializable]
    public class SceneTrack
    {
        public string scene;
        public AudioClip music, ambience;
    }

    public AudioMixerGroup musicGroup, sfxGroup;
    public SceneTrack[] scenes;
    [Range(0f, 1f)] public float musicVolume = 0.4f;
    [Range(0f, 1f)] public float ambienceVolume = 0.35f;

    private static GameAudio instance;
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private AudioSource music, ambience, ui;
    private Coroutine fade;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        GameAudio prefab = Resources.Load<GameAudio>("GameAudio");
        if (prefab == null || instance != null) return;
        instance = Instantiate(prefab);
        DontDestroyOnLoad(instance.gameObject);
    }

    void Awake()
    {
        music = NewSource(musicGroup, true);
        ambience = NewSource(sfxGroup, true);
        ui = NewSource(sfxGroup, false);
        ui.ignoreListenerPause = true;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private AudioSource NewSource(AudioMixerGroup group, bool loop)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.outputAudioMixerGroup = group;
        s.loop = loop;
        s.playOnAwake = false;
        return s;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SceneTrack track = System.Array.Find(scenes, t => t.scene == scene.name);
        ChangeMusic(track != null ? track.music : null);

        AudioClip amb = track != null ? track.ambience : null;
        if (ambience.clip != amb)
        {
            ambience.clip = amb;
            ambience.volume = ambienceVolume;
            if (amb != null) ambience.Play();
        }

        foreach (Button b in FindObjectsOfType<Button>(true)) AddButtonSounds(b);

        // Sinematik kopyalarında adım olayını dinleyen bileşen yok: "has no receiver" hatası veriyordu
        foreach (Animator an in FindObjectsOfType<Animator>(true))
        {
            RuntimeAnimatorController c = an.runtimeAnimatorController;
            if (c != null && (c.name == "DonAnimator" || c.name == "SanchoAnimator") && an.GetComponent<CharacterAudioBridge>() == null)
                an.gameObject.AddComponent<CharacterAudioBridge>();
        }
    }

    private void AddButtonSounds(Button button)
    {
        button.onClick.AddListener(() => PlayUI("ui_click"));
        // PauseMenuManager Start'ta triggers.Clear() yaptığı için EventTrigger yerine ayrı bileşen
        if (button.GetComponent<ButtonHoverSound>() == null) button.gameObject.AddComponent<ButtonHoverSound>();
    }

    // ------------------------------------------------------------ dışarıdan çağrılanlar

    /// <summary>Resources/Audio içindeki bir efekti dünyada çalar. Sonu rakamsız isimde "hit" -> hit1..hit3 arasından seçer.</summary>
    public static void Play(string id, Vector3 position, float volume = 0.8f, float pitch = 1f, float spatial = 0.9f)
    {
        if (instance == null) return;
        AudioClip clip = instance.Find(id);
        if (clip == null) return;

        GameObject go = new GameObject("Sfx_" + clip.name);
        go.transform.position = position;
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.outputAudioMixerGroup = instance.sfxGroup;
        s.volume = volume;
        s.pitch = pitch * Random.Range(0.94f, 1.06f);
        s.spatialBlend = spatial;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 5f;
        s.maxDistance = 45f;
        s.Play();
        Destroy(go, clip.length / s.pitch + 0.1f);
    }

    public static UnityEngine.Audio.AudioMixerGroup SfxGroup => instance != null ? instance.sfxGroup : null;

    public static void PlayUI(string id, float volume = 0.5f)
    {
        AudioClip clip = instance != null ? instance.Find(id) : null;
        if (clip != null) instance.ui.PlayOneShot(clip, volume);
    }

    /// <summary>Boss müziği gibi geçici parça. null verilirse sahnenin kendi müziğine döner.</summary>
    public static void OverrideMusic(string id)
    {
        if (instance == null) return;
        if (id != null) instance.ChangeMusic(instance.Find(id));
        else
        {
            SceneTrack t = System.Array.Find(instance.scenes, x => x.scene == SceneManager.GetActiveScene().name);
            instance.ChangeMusic(t != null ? t.music : null);
        }
    }

    private AudioClip Find(string id)
    {
        if (clips.TryGetValue(id + "1", out AudioClip v) || clips.TryGetValue(id, out v))
        {
            // varyasyonlu ses
            if (clips.ContainsKey(id + "1")) clips.TryGetValue(id + Random.Range(1, 4), out v);
            return v;
        }
        AudioClip first = Resources.Load<AudioClip>("Audio/" + id + "1");
        if (first != null)
        {
            for (int i = 1; i <= 3; i++) clips[id + i] = Resources.Load<AudioClip>("Audio/" + id + i);
            return first;
        }
        return clips[id] = Resources.Load<AudioClip>("Audio/" + id);
    }

    private void ChangeMusic(AudioClip clip)
    {
        if (music.clip == clip && music.isPlaying) return;
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeTo(clip));
    }

    private IEnumerator FadeTo(AudioClip clip)
    {
        while (music.isPlaying && music.volume > 0.01f)
        {
            music.volume -= musicVolume * Time.unscaledDeltaTime / 0.8f;
            yield return null;
        }
        music.Stop();
        music.clip = clip;
        if (clip == null) yield break;
        music.Play();
        while (music.volume < musicVolume)
        {
            music.volume = Mathf.Min(musicVolume, music.volume + musicVolume * Time.unscaledDeltaTime / 1.2f);
            yield return null;
        }
    }
}
