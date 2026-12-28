using UnityEngine;
using UnityEngine.Audio; // Mixer desteði için eklendi kanka
using System.Collections.Generic;

public enum EnemySoundEvent { Attack, Hurt, Death }

[System.Serializable]
public class EnemySoundSet
{
    public string id;
    public AudioClip attack, hurt, death;
    [Range(0f, 1f)] public float volume = 0.7f;
    [Range(0.3f, 2f)] public float pitch = 1f;
}

public class AudioManager : MonoBehaviour
{
    [Header("--- ENEMY SOUNDS ---")]
    public EnemySoundSet[] enemySounds = new EnemySoundSet[0];

    public static void PlayEnemy(string id, EnemySoundEvent e, Vector3 position)
    {
        // GÃ¶rsel tepki de buradan: bÃ¼tÃ¼n dÃ¼ÅŸmanlar tek yerden geÃ§iyor
        Vector3 chest = position + Vector3.up;
        if (e == EnemySoundEvent.Hurt) { Vfx.Hit(chest); GameAudio.Play("hit", chest, 0.7f); }
        else if (e == EnemySoundEvent.Death) { Vfx.Poof(chest); GameAudio.Play("poof", chest, 0.7f); }

        if (Instance == null) return;
        foreach (EnemySoundSet s in Instance.enemySounds)
        {
            if (s.id != id) continue;
            AudioClip clip = e == EnemySoundEvent.Attack ? s.attack : e == EnemySoundEvent.Hurt ? s.hurt : s.death;
            if (clip != null) Instance.PlaySoundWithGroup(clip, position, s.volume, s.pitch * Random.Range(0.93f, 1.07f), 1f);
            return;
        }
    }

    public static AudioManager Instance;

    // ========================================================
    // --- YENÝ EKLENDÝ: SETTINGS (MENÜ) MÝXER BAÐLANTILARI ---
    // ========================================================
    [Header("--- AUDIO MIXER KANALLARI (MENÜ ÝÇÝN) ---")]
    [Tooltip("MainMixer üzerindeki Master grubu kanka")]
    public AudioMixerGroup masterGroup;
    [Tooltip("MainMixer üzerindeki SFX grubu kanka")]
    public AudioMixerGroup sfxGroup;

    [Header("--- ÇEVRE SESLERÝ ---")]
    public AudioClip[] footstepDirt;
    public AudioClip[] footstepStone;
    public AudioClip[] footstepWood;
    [Range(0f, 1f)] public float footstepVolume = 0.4f;

    public AudioClip donJumpSound;
    [Range(0f, 1f)] public float donJumpVolume = 1f;

    public AudioClip sanchoJumpSound;
    [Range(0f, 1f)] public float sanchoJumpVolume = 1f;

    public AudioClip landSound;
    [Range(0f, 1f)] public float landVolume = 0.8f;

    public AudioClip boxPushSound;
    [Range(0f, 1f)] public float boxPushVolume = 0.5f;

    public AudioClip leverSound;
    [Range(0f, 1f)] public float leverVolume = 1f;

    [Tooltip("Ezici tuzak aþaðý küt diye inerken çalacak smash sesi kanka")]
    public AudioClip crusherSound;
    [Range(0f, 1f)] public float crusherVolume = 1f;

    [Tooltip("Duvar pistonu fýrlarken çalacak push sesi kanka")]
    public AudioClip pusherSound;
    [Range(0f, 1f)] public float pusherVolume = 1f;

    [Header("--- AKSÝYON SESLERÝ ---")]
    public AudioClip donDamageSound;
    [Range(0f, 1f)] public float donDamageVolume = 1f;

    public AudioClip sanchoDamageSound;
    [Range(0f, 1f)] public float sanchoDamageVolume = 1f;

    public AudioClip shieldBlockSound;
    [Range(0f, 1f)] public float shieldBlockVolume = 1f;

    public AudioClip dodgeSound;
    [Range(0f, 1f)] public float dodgeVolume = 0.8f;

    public AudioClip donMeleeSound;
    [Range(0f, 1f)] public float donMeleeVolume = 1f;

    public AudioClip sanchoMeleeSound;
    [Range(0f, 1f)] public float sanchoMeleeVolume = 1f;

    public AudioClip lanceThrowSound;
    [Range(0f, 1f)] public float lanceThrowVolume = 1f;

    public AudioClip arrowShootSound;
    [Range(0f, 1f)] public float arrowShootVolume = 1f;

    public AudioClip drinkPotionSound;
    [Range(0f, 1f)] public float drinkPotionVolume = 1f;

    [Header("--- ÖLÜM SESLERÝ ---")]
    [Tooltip("Don Kiþot öldüðünde çalacak ses kanka")]
    public AudioClip donDeathSound;
    [Range(0f, 1f)] public float donDeathVolume = 1f;

    [Tooltip("Sancho öldüðünde çalacak ses kanka")]
    public AudioClip sanchoDeathSound;
    [Range(0f, 1f)] public float sanchoDeathVolume = 1f;

    // === SPAM ENGELLEME SÝHRÝ ===
    private Dictionary<AudioClip, float> soundCooldowns = new Dictionary<AudioClip, float>();

    [Header("Spam Hassasiyet Ayarý")]
    [Tooltip("Ayný ses klibinin tekrar çalabilmesi için aradan geçmesi gereken minimum saniye kanka.")]
    public float globalSpamCooldown = 0.15f;

    private AudioSource loopAudioSource;
    private AudioSource footstepAudioSource;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            transform.SetParent(null); // DontDestroyOnLoad yalnÄ±z kÃ¶k objede Ã§alÄ±ÅŸÄ±r
            DontDestroyOnLoad(gameObject);

            loopAudioSource = gameObject.AddComponent<AudioSource>();
            loopAudioSource.loop = true;
            loopAudioSource.playOnAwake = false;

            footstepAudioSource = gameObject.AddComponent<AudioSource>();
            footstepAudioSource.loop = false;
            footstepAudioSource.playOnAwake = false;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // === MÝXER KANALLARINI BÝLEÞENLERE ÝÐNELEME ===
        if (loopAudioSource != null && sfxGroup != null) loopAudioSource.outputAudioMixerGroup = sfxGroup;
        if (footstepAudioSource != null && sfxGroup != null) footstepAudioSource.outputAudioMixerGroup = sfxGroup;
    }

    public void PlayBoxPushSound(Vector3 position)
    {
        if (boxPushSound == null) return;

        float customBoxCooldown = 1.0f;

        if (soundCooldowns.TryGetValue(boxPushSound, out float lastPlayedTime))
        {
            if (Time.time - lastPlayedTime < customBoxCooldown)
            {
                return;
            }
        }

        soundCooldowns[boxPushSound] = Time.time;

        PlaySoundWithGroup(boxPushSound, position, boxPushVolume);
    }

    public void PlayLoopingSound(AudioClip clip, float volume = -1f)
    {
        if (clip == null) return;

        if (loopAudioSource.isPlaying && loopAudioSource.clip == clip)
        {
            return;
        }

        float finalVolume = (volume < 0f) ? GetVolumeForClip(clip) : volume;

        loopAudioSource.clip = clip;
        loopAudioSource.volume = finalVolume;
        loopAudioSource.Play();
    }

    public void StopLoopingSound()
    {
        if (loopAudioSource != null && loopAudioSource.isPlaying)
        {
            loopAudioSource.Stop();
            loopAudioSource.clip = null;
        }
    }

    public void PlayCharacterDamageOrDeath(string characterName, float currentHealth, Vector3 position = default)
    {
        if (characterName == "Don")
        {
            if (currentHealth <= 0) PlaySound(donDeathSound, position, donDeathVolume);
            else PlaySound(donDamageSound, position, donDamageVolume);
        }
        else if (characterName == "Sancho")
        {
            if (currentHealth <= 0) PlaySound(sanchoDeathSound, position, sanchoDeathVolume);
            else PlaySound(sanchoDamageSound, position, sanchoDamageVolume);
        }
    }

    public void PlaySound(AudioClip clip, Vector3 position = default, float volume = -1f)
    {
        if (clip == null) return;

        if (soundCooldowns.TryGetValue(clip, out float lastPlayedTime))
        {
            if (Time.time - lastPlayedTime < globalSpamCooldown)
            {
                return;
            }
        }

        soundCooldowns[clip] = Time.time;

        float finalVolume = (volume < 0f) ? GetVolumeForClip(clip) : volume;

        AudioClip grunt = GruntFor(clip);
        if (grunt == null) PlaySoundWithGroup(clip, position, finalVolume);
        else
        {
            // Kalkan ve iksirin kendi sesi kalir, konusma ustune biner
            bool keep = clip == shieldBlockSound || clip == drinkPotionSound;
            if (keep) PlaySoundWithGroup(clip, position, finalVolume);
            PlaySoundWithGroup(grunt, position, finalVolume * 0.65f, Random.Range(0.96f, 1.05f));
        }
    }

    // === DON VE SANCHO'NUN KENDI SESLERI (Resources/Grunt: don_melee1, sancho_jump2...) ===
    private static readonly Dictionary<string, AudioClip[]> grunts = new Dictionary<string, AudioClip[]>();
    private static readonly Dictionary<string, int> lastGrunt = new Dictionary<string, int>();

    private AudioClip GruntFor(AudioClip clip)
    {
        bool don = DualRealityManager.Instance == null || DualRealityManager.Instance.isDonActive;
        if (clip == donJumpSound && clip == sanchoJumpSound) return Grunt(don ? "don_jump" : "sancho_jump");
        if (clip == donJumpSound) return Grunt("don_jump");
        if (clip == sanchoJumpSound) return Grunt("sancho_jump");
        if (clip == donMeleeSound) return Grunt("don_melee");
        if (clip == sanchoMeleeSound) return Grunt("sancho_melee");
        if (clip == donDamageSound) return Grunt("don_hurt");
        if (clip == sanchoDamageSound) return Grunt("sancho_hurt");
        if (clip == donDeathSound) return Grunt("don_death");
        if (clip == sanchoDeathSound) return Grunt("sancho_death");
        if (clip == lanceThrowSound) return Grunt("don_throw");
        if (clip == shieldBlockSound) return Grunt("don_block");
        if (clip == dodgeSound) return Grunt(don ? "don_dodge" : "sancho_dodge");
        if (clip == drinkPotionSound) return Grunt(don ? "don_drink" : "sancho_drink");
        return null;
    }

    /// <summary>Rasgele bir nida; ayni ses ust uste gelmez.</summary>
    public static AudioClip Grunt(string id)
    {
        if (!grunts.TryGetValue(id, out AudioClip[] list))
        {
            var found = new List<AudioClip>();
            for (AudioClip c; (c = Resources.Load<AudioClip>("Grunt/" + id + (found.Count + 1))) != null;) found.Add(c);
            grunts[id] = list = found.ToArray();
        }
        if (list.Length == 0) return null;
        lastGrunt.TryGetValue(id, out int last);
        int pick = list.Length > 1 ? (last + Random.Range(1, list.Length)) % list.Length : 0;
        lastGrunt[id] = pick;
        return list[pick];
    }

    // === MÝXER DESTEKLÝ DÝNAMÝK SES ÇALICI (ÇIKISI SFX KANALINA YÖNLENDÝRÝR) ===
    private void PlaySoundWithGroup(AudioClip clip, Vector3 position, float volume, float pitch = 1f, float spatial = 0f)
    {
        Vector3 targetPos = (position == default && Camera.main != null) ? Camera.main.transform.position : position;

        GameObject tempGO = new GameObject("TempAudioSource_" + clip.name);
        tempGO.transform.position = targetPos;

        AudioSource audioSource = tempGO.AddComponent<AudioSource>();
        audioSource.clip = clip;
        audioSource.volume = volume;
        audioSource.pitch = pitch;
        audioSource.spatialBlend = spatial;
        audioSource.minDistance = 4f;
        audioSource.maxDistance = 40f;
        audioSource.rolloffMode = AudioRolloffMode.Linear;
        if (sfxGroup != null) audioSource.outputAudioMixerGroup = sfxGroup; // Mixer'ýn SFX kanalýna baðlar!

        audioSource.Play();
        Destroy(tempGO, clip.length / pitch);
    }

    public void PlayFootstep(string groundTag, Vector3 position)
    {
        AudioClip[] targetArray = null;

        switch (groundTag)
        {
            case "Ground_Dirt": targetArray = footstepDirt; break;
            case "Ground_Stone": targetArray = footstepStone; break;
            case "Ground_Wood": targetArray = footstepWood; break;
        }

        if (targetArray != null && targetArray.Length > 0)
        {
            AudioClip randomClip = targetArray[Random.Range(0, targetArray.Length)];
            if (randomClip != null)
            {
                footstepAudioSource.transform.position = position;
                footstepAudioSource.volume = footstepVolume;
                footstepAudioSource.pitch = Random.Range(0.92f, 1.08f);
                footstepAudioSource.PlayOneShot(randomClip);
            }
        }
    }

    public void StopFootsteps()
    {
        if (footstepAudioSource != null && footstepAudioSource.isPlaying)
        {
            footstepAudioSource.Stop();
        }
    }

    private float GetVolumeForClip(AudioClip clip)
    {
        if (clip == donJumpSound) return donJumpVolume;
        if (clip == sanchoJumpSound) return sanchoJumpVolume;
        if (clip == landSound) return landVolume;
        if (clip == boxPushSound) return boxPushVolume;
        if (clip == leverSound) return leverVolume;
        if (clip == crusherSound) return crusherVolume;
        if (clip == pusherSound) return pusherVolume;
        if (clip == donDamageSound) return donDamageVolume;
        if (clip == sanchoDamageSound) return sanchoDamageVolume;
        if (clip == shieldBlockSound) return shieldBlockVolume;
        if (clip == dodgeSound) return dodgeVolume;
        if (clip == donMeleeSound) return donMeleeVolume;
        if (clip == sanchoMeleeSound) return sanchoMeleeVolume;
        if (clip == lanceThrowSound) return lanceThrowVolume;
        if (clip == arrowShootSound) return arrowShootVolume;
        if (clip == drinkPotionSound) return drinkPotionVolume;
        if (clip == donDeathSound) return donDeathVolume;
        if (clip == sanchoDeathSound) return sanchoDeathVolume;

        return 1f;
    }
}