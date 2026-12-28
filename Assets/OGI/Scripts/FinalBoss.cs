using System.Collections;
using Cinemachine;
using UnityEngine;

/// <summary>
/// Son boss. Don Kişot onu DEV, Sancho YEL DEĞİRMENİ olarak görür.
/// Dönme: yaklaşınca çevresini biçer, sonra başı döner ve 2 kat hasar yer.
/// Kaya: oyuncunun olduğu yere kırmızı daire + düşen kaya (balkona da ulaşır).
/// Rüzgar: canı yarıya inince oyuncuyu geri iter, ardından üçlü kaya atar.
/// </summary>
public class FinalBoss : MonoBehaviour, IDamageable
{
    [Tooltip("Giant.fbx: iskeletli dev (Legacy animasyon)")]
    public GameObject giantPrefab;
    [Tooltip("Windmill.fbx: MillBody + MillBlades")]
    public GameObject millPrefab;

    [Header("Zorluk")]
    public float maxHealth = 700f;
    public float activateRange = 14f;
    public float roamRadius = 7f;
    public float moveSpeed = 2.2f;
    public float spinRadius = 6.5f;
    public float spinDamage = 20f;
    public float rockRadius = 2.8f;
    public float rockDamage = 25f;
    public float windPush = 6f;
    [Tooltip("Sinematik kameranın merkezden en fazla uzaklaşacağı mesafe")]
    public Vector3 cameraBounds = new Vector3(15f, 9f, 13f);
    [Tooltip("Zaferden sonra ışık sütunu burada yanar (son kapı)")]
    public Vector3 beaconPosition = new Vector3(94f, 10f, 0f);

    private static FinalBoss instance;
    public static bool IsAlive => instance != null && !instance.dead;

    private GameObject giant, mill;
    private Animation anim;
    private Transform model, blades, effects;
    private Vector3 home;
    private Quaternion homeRotation;
    private float health, bladeSpeed, bodySpin;
    private bool dead, fighting, dizzy, showingGiant;
    private bool? forcedReality;            // sinematikte hangi yüzünün görüneceği
    private bool cinematic;
    private static bool introSeen;          // ölünce giriş sinematiği tekrar oynamasın
    private float nextHurtTime;
    private Material warnMaterial;

    private Transform Player => DualRealityManager.ActivePlayer;
    private bool Enraged => health <= maxHealth * 0.5f;

    void Awake()
    {
        instance = this;
        home = transform.position;
        homeRotation = transform.rotation;
        health = maxHealth;

        model = new GameObject("Model").transform;
        model.SetParent(transform, false);
        giant = Instantiate(giantPrefab, model);
        mill = Instantiate(millPrefab, model);
        anim = giant.GetComponent<Animation>();
        blades = FindDeep(mill.transform, "MillBlades");
        foreach (string loop in new[] { "Idle", "Walk", "Spin", "Dizzy" }) SetWrap(loop, WrapMode.Loop);
        foreach (string once in new[] { "SpinReady", "Death" }) SetWrap(once, WrapMode.ClampForever);

        var body = gameObject.AddComponent<CapsuleCollider>();
        body.radius = 2.3f;
        body.height = 8.6f;
        body.center = Vector3.up * 4.3f;
        gameObject.AddComponent<Rigidbody>().isKinematic = true;

        effects = new GameObject("FinalBoss_Effects").transform;
        warnMaterial = Vfx.RingMaterial(new Color(1f, 0.16f, 0.08f, 0.75f));
        ShowReality(true);
    }

    void Start()
    {
        StartCoroutine(Brain());
    }

    void Update()
    {
        if (dead && !cinematic) return;

        bool don = forcedReality ?? (DualRealityManager.Instance == null || DualRealityManager.Instance.isDonActive);
        if (don != showingGiant)
        {
            ShowReality(don);
            if (fighting) UpdateBar();
        }

        if (showingGiant && !dead && !anim.isPlaying) Anim("Idle", 0f);

        // Dünya ekseninde döndür: FBX'in yerel eksenleri önemsiz kalır
        blades.RotateAround(blades.position, model.forward, (60f + bladeSpeed) * Time.deltaTime);
        model.Rotate(0f, bodySpin * Time.deltaTime, 0f, Space.Self);
        model.localScale = Vector3.MoveTowards(model.localScale, Vector3.one, Time.deltaTime);
    }

    private void ShowReality(bool asGiant)
    {
        showingGiant = asGiant;
        giant.SetActive(asGiant);
        mill.SetActive(!asGiant);
        if (asGiant) Anim(dead ? "Death" : dizzy ? "Dizzy" : bodySpin > 0f ? "Spin" : "Idle", 0f);
    }

    private void UpdateBar()
    {
        if (HUDManager.Instance == null) return;
        HUDManager.Instance.ToggleBossUI(true, showingGiant ? "The Giant" : "The Windmill");
        HUDManager.Instance.UpdateBossHealth(health, maxHealth);
    }

    // ---------------------------------------------------------------- akış

    private IEnumerator Brain()
    {
        while (!PlayerAlive() || FlatDistance(home) > activateRange) yield return null;

        if (!introSeen) yield return Intro();
        introSeen = true;

        fighting = true;
        UpdateBar();
        GameAudio.OverrideMusic("music_boss");

        while (true)
        {
            if (!PlayerAlive()) { yield return null; continue; }

            yield return Approach(Enraged ? 1.2f : 2f);

            if (FlatDistance(transform.position) < spinRadius && Mathf.Abs(Player.position.y - home.y) < 4f)
            {
                yield return Spin();
            }
            else
            {
                if (Enraged && Random.value < 0.5f) yield return Wind();
                int rocks = Enraged ? 3 : 1;
                for (int i = 0; i < rocks; i++)
                {
                    StartCoroutine(Rock(Enraged ? 0.75f : 1f));
                    yield return new WaitForSeconds(0.55f);
                }
            }
            yield return new WaitForSeconds(Enraged ? 0.6f : 1.1f);
        }
    }

    private IEnumerator Approach(float time)
    {
        for (float t = 0f; t < time && Player != null; t += Time.deltaTime)
        {
            Vector3 to = Flat(Player.position - transform.position);
            Anim(to.magnitude > spinRadius * 0.75f ? "Walk" : "Idle");
            Footsteps();
            if (to.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 140f * Time.deltaTime);

            if (to.magnitude > spinRadius * 0.75f)
            {
                Vector3 next = transform.position + to.normalized * (moveSpeed * Time.deltaTime);
                transform.position = home + Vector3.ClampMagnitude(Flat(next - home), roamRadius); // sahanın dışına çıkmaz
            }
            yield return null;
        }
        Anim("Idle");
    }

    private float nextStep;
    private void Footsteps()
    {
        if (!anim.IsPlaying("Walk") || Time.time < nextStep) return;
        nextStep = Time.time + 0.53f;
        GameAudio.Play(showingGiant ? "giant_step" : "mill_creak", transform.position, 0.7f);
        Vfx.Dust(transform.position, 1.6f, 8);
    }

    private IEnumerator Spin()
    {
        GameObject warn = Warn(transform.position, spinRadius);
        bladeSpeed = 400f;
        Anim("SpinReady");
        GameAudio.Play("spin_ready", transform.position);
        yield return new WaitForSeconds(Enraged ? 0.7f : 0.95f);
        Destroy(warn);

        Say("giant_attack", "mill_creak");
        GameAudio.Play("spin_whoosh", transform.position, 1f);
        Anim("Spin", 0.1f);
        bodySpin = 900f;
        float dust = 0f;
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            Hit(transform.position, spinRadius, spinDamage); // oyuncunun kendi iFrame'i üst üste vurmayı önler
            if ((dust -= Time.deltaTime) <= 0f) { dust = 0.2f; Vfx.Dust(transform.position, spinRadius * 0.6f, 14); }
            yield return null;
        }

        // Baş dönmesi: oyuncunun vurma fırsatı
        bodySpin = 0f;
        bladeSpeed = -50f;
        dizzy = true;
        Anim("Dizzy", 0.2f);
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            // Devin kendi animasyonu var; değirmen gövdesiyle sallanır
            model.localRotation = showingGiant ? Quaternion.identity : Quaternion.Euler(Mathf.Sin(t * 7f) * 7f, 0f, Mathf.Cos(t * 7f) * 7f);
            if (Time.frameCount % 20 == 0) Vfx.Sparkle(transform.position + Vector3.up * 8.6f, new Color(1f, 0.9f, 0.3f));
            yield return null;
        }
        dizzy = false;
        bladeSpeed = 0f;
        model.localRotation = Quaternion.identity;
        Anim("Idle", 0.25f);
    }

    private IEnumerator Rock(float delay)
    {
        if (Player == null) yield break;

        Vector3 target = Player.position;
        // Zıplarken/havadayken daire yere otursun (kendimize ve oyuncuya çarpmadan)
        foreach (RaycastHit h in Physics.RaycastAll(target + Vector3.up, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.CompareTag("Player") && h.collider.gameObject != gameObject) target.y = Mathf.Min(target.y, h.point.y + 0.02f);

        Anim("Throw", 0.08f);
        GameAudio.Play("rock_throw", transform.position + Vector3.up * 6f);
        GameObject warn = Warn(target, rockRadius);
        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(rock.GetComponent<Collider>());
        rock.transform.SetParent(effects);
        rock.transform.localScale = new Vector3(2.4f, 2f, 2.2f);
        rock.GetComponent<Renderer>().material.color = new Color(0.42f, 0.4f, 0.4f);

        Vector3 from = transform.position + Vector3.up * 9f;
        for (float t = 0f; t < delay; t += Time.deltaTime)
        {
            float k = t / delay;
            rock.transform.position = Vector3.Lerp(from, target, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 3f);
            rock.transform.Rotate(320f * Time.deltaTime, 190f * Time.deltaTime, 0f);
            yield return null;
        }

        GameAudio.Play("rock_impact", target, 1f);
        Vfx.Rubble(target, rockRadius);
        Hit(target, rockRadius, rockDamage);
        Destroy(warn);
        Destroy(rock);
    }

    private IEnumerator Wind()
    {
        Say("giant_roar", "mill_creak");
        GameAudio.Play("wind_gust", transform.position, 1f, 1f, 0.3f);
        Anim("Roar");
        bladeSpeed = 700f;
        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            if (PlayerAlive())
            {
                CharacterController cc = Player.GetComponent<CharacterController>();
                Vector3 away = Flat(Player.position - transform.position).normalized;
                if (cc != null && cc.enabled) cc.Move(away * (windPush * Time.deltaTime));
                if (Time.frameCount % 6 == 0) Vfx.Burst(transform.position + away * Random.Range(3f, 7f) + Vector3.up * Random.Range(0.5f, 4f), new Color(1f, 1f, 1f, 0.35f), 3, 0.7f, 9f, 0.5f, 0f, false, 1.5f);
            }
            yield return null;
        }
        bladeSpeed = 0f;
    }

    // ---------------------------------------------------------------- hasar

    public void TakeDamage(float damageAmount)
    {
        if (dead || !fighting) return;

        health -= dizzy ? damageAmount * 2f : damageAmount;
        model.localScale = Vector3.one * 1.05f;
        UpdateBar();

        if (health <= 0f)
        {
            dead = true;
            StopAllCoroutines();
            ClearEffects();
            GetComponent<Collider>().enabled = false;
            if (HUDManager.Instance != null) HUDManager.Instance.ToggleBossUI(false);
            StartCoroutine(Outro());
        }
        else if (Time.time >= nextHurtTime)
        {
            nextHurtTime = Time.time + 0.35f;
            Say("giant_hurt", "mill_hit");
            if (showingGiant && (anim.IsPlaying("Idle") || anim.IsPlaying("Walk"))) Anim("Hurt", 0.05f);
        }
    }

    // ---------------------------------------------------------------- sinematik

    private Camera cam;
    private CinemachineBrain brain;
    private CinematicOverlay overlay;
    private bool skip;

    private void BeginCinematic()
    {
        cinematic = true;
        skip = false;
        cam = Camera.main;
        brain = cam.GetComponent<CinemachineBrain>();
        if (brain != null) brain.enabled = false;
        LockPlayer(true);
        SetHud(false);
        overlay = CinematicOverlay.Create();
        overlay.ShowBars(true);
    }

    private void EndCinematic()
    {
        if (!cinematic) return;
        cinematic = false;
        forcedReality = null;
        bladeSpeed = 0f;
        if (brain != null) brain.enabled = true;
        LockPlayer(false);
        SetHud(true);
        if (overlay != null) overlay.StartCoroutine(overlay.Close());
    }

    private static void SetHud(bool visible)
    {
        Canvas c = HUDManager.Instance != null ? HUDManager.Instance.GetComponentInParent<Canvas>() : null;
        if (c != null) c.enabled = visible;
    }

    private void LockPlayer(bool locked)
    {
        if (DualRealityManager.Instance != null) DualRealityManager.Instance.canSwitch = !locked;
        if (Player == null) return;
        if (Player.TryGetComponent(out DonMovement don)) don.isControlled = !locked;
        if (Player.TryGetComponent(out SanchoMovement sancho)) sancho.isControlled = !locked;
    }

    /// <summary>Kamerayı iki nokta arasında kaydırır. Boşluk/tık ile atlanır.</summary>
    private IEnumerator Shot(float seconds, Vector3 fromPos, Vector3 toPos, Vector3 fromLook, Vector3 toLook, float shake = 0f)
    {
        for (float t = 0f; t < seconds && !skip; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            // Salonun duvarlarına girmesin
            Vector3 o = Vector3.Lerp(fromPos, toPos, k) - home;
            o = new Vector3(Mathf.Clamp(o.x, -cameraBounds.x, cameraBounds.x), Mathf.Clamp(o.y, 0.6f, cameraBounds.y), Mathf.Clamp(o.z, -cameraBounds.z, cameraBounds.z));
            cam.transform.position = home + o + Random.insideUnitSphere * shake;
            cam.transform.LookAt(Vector3.Lerp(fromLook, toLook, k));
            if (t > 0.3f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))) skip = true;
            yield return null;
        }
    }

    private IEnumerator Intro()
    {
        BeginCinematic();
        GameAudio.OverrideMusic(null);
        Vector3 f = transform.forward, r = transform.right, h = home;

        // 1) Sancho'nun gözü: eski bir değirmen
        forcedReality = false;
        bladeSpeed = -35f;
        GameAudio.Play("mill_creak", h, 0.9f);
        overlay.Say("<b>Sancho:</b> Master, look! It is only an old windmill...");
        yield return Shot(3.4f, h + f * 15f + r * 7f + Vector3.up * 1.2f, h + f * 12f + r * 3f + Vector3.up * 1.6f, h + Vector3.up * 4f, h + Vector3.up * 5.4f);

        // 2) Don'un gözü: dev
        overlay.Flash();
        forcedReality = true;
        ShowReality(true);
        GameAudio.Play("switch_world", cam.transform.position, 0.8f);
        overlay.Say("<b>Don Quixote:</b> No, Sancho. Now see it as I do.");
        yield return Shot(1.6f, h + f * 9f - r * 2f + Vector3.up * 1.4f, h + f * 8f - r * 1.6f + Vector3.up * 1.7f, h + Vector3.up * 5.5f, h + Vector3.up * 6.6f);

        Anim("Roar", 0.1f);
        GameAudio.Play("giant_roar", h + Vector3.up * 6f, 1f, 1f, 0.4f);
        overlay.Say("");
        overlay.ShowTitle("THE GIANT", "...or is it?");
        yield return Shot(2.6f, h + f * 8f - r * 1.6f + Vector3.up * 1.7f, h + f * 10.5f - r * 1.2f + Vector3.up * 2.2f, h + Vector3.up * 6.6f, h + Vector3.up * 5.4f, 0.07f);
        overlay.HideTitle();

        // 3) Oyuncunun arkasından
        if (Player != null)
        {
            Vector3 p = Player.position, d = Flat(p - h).normalized;
            overlay.Say("<b>Don Quixote:</b> For honour! Charge!");
            yield return Shot(1.7f, p + d * 6f + r * 1.5f + Vector3.up * 3f, p + d * 4.5f + r * 1.2f + Vector3.up * 2.4f, h + Vector3.up * 4f, h + Vector3.up * 3.6f);
        }
        EndCinematic();
    }

    private IEnumerator Outro()
    {
        // Son vuruş: ağır çekim
        Say("giant_death", "mill_break");
        model.localRotation = Quaternion.identity;
        bodySpin = 0f;
        dizzy = false;
        BeginCinematic();
        GameAudio.OverrideMusic(null);
        forcedReality = true;
        ShowReality(true);
        Anim("Death", 0.1f);

        Vector3 f = transform.forward, r = transform.right, h = transform.position;
        Time.timeScale = 0.45f;
        yield return Shot(1.4f, h + f * 11f + r * 6f + Vector3.up * 2f, h + f * 10f + r * 7f + Vector3.up * 2.4f, h + Vector3.up * 5f, h + Vector3.up * 3.6f);
        Time.timeScale = 1f;
        yield return Shot(1.4f, h + f * 10f + r * 7f + Vector3.up * 2.4f, h + f * 11f + r * 7.5f + Vector3.up * 3.4f, h + Vector3.up * 3.6f, h + f * 2f + Vector3.up * 1.5f, 0.04f);
        GameAudio.Play("giant_fall", h, 1f, 1f, 0.4f);
        Vfx.Rubble(h + f * 2f, 6f);

        // Dev düştü... geriye yıkık bir değirmen kaldı
        overlay.Flash(0.9f);
        forcedReality = false;
        ShowReality(false);
        model.localPosition = Vector3.down * 2.2f;
        model.localRotation = Quaternion.Euler(-16f, 0f, 11f);
        bladeSpeed = -60f;
        GameAudio.Play("mill_break", h, 0.9f);
        overlay.Say("<b>Sancho:</b> A windmill, master. ...But what a windmill!");
        overlay.ShowTitle("VICTORY", "The throne awaits above");
        GameAudio.PlayUI("victory", 0.8f);
        yield return Shot(4f, h + f * 13f - r * 4f + Vector3.up * 2.4f, h + f * 15f - r * 6f + Vector3.up * 4f, h + Vector3.up * 3f, h + Vector3.up * 4f);

        EndCinematic();
        Time.timeScale = 1f;
        if (HUDManager.Instance != null) HUDManager.Instance.ShowWarning("Climb the stairs!");
        Vfx.Beacon(beaconPosition);
        bladeSpeed = -45f;
        enabled = false; // yıkık değirmen sahnede kalır
    }

    /// <summary>Oyuncu ölünce çağrılır: boss dolu canla yerine döner.</summary>
    public static void ResetFight()
    {
        if (!IsAlive) return;
        FinalBoss b = instance;
        b.EndCinematic();
        b.StopAllCoroutines();
        b.ClearEffects();
        b.health = b.maxHealth;
        b.fighting = b.dizzy = false;
        b.bladeSpeed = b.bodySpin = 0f;
        b.transform.SetPositionAndRotation(b.home, b.homeRotation);
        b.model.localRotation = Quaternion.identity;
        b.Anim("Idle", 0f);
        GameAudio.OverrideMusic(null);
        b.StartCoroutine(b.Brain());
    }

    void OnDestroy()
    {
        if (cinematic) Time.timeScale = 1f;
        if (effects != null) Destroy(effects.gameObject);
        if (warnMaterial != null) Destroy(warnMaterial);
    }

    // ---------------------------------------------------------------- yardımcılar

    private void Hit(Vector3 center, float radius, float damage)
    {
        if (!PlayerAlive()) return;
        Vector3 d = Player.position - center;
        if (Flat(d).magnitude <= radius && Mathf.Abs(d.y) < 3.5f)
            Player.GetComponent<IDamageable>().TakeDamage(damage);
    }

    private bool PlayerAlive()
    {
        Transform p = Player;
        if (p == null) return false;
        if (p.TryGetComponent(out DonMovement don)) return don.currentHealth > 0f;
        return p.TryGetComponent(out SanchoMovement sancho) && sancho.currentHealth > 0f;
    }

    private GameObject Warn(Vector3 position, float radius)
    {
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(effects);
        disc.transform.position = position + Vector3.up * 0.15f;
        disc.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        disc.transform.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        GameAudio.Play("ui_hover", position, 0.5f, 0.6f);
        disc.GetComponent<Renderer>().sharedMaterial = warnMaterial;
        return disc;
    }

    private void ClearEffects()
    {
        foreach (Transform t in effects) Destroy(t.gameObject);
    }

    private void Say(string giantSound, string millSound) => GameAudio.Play(showingGiant ? giantSound : millSound, transform.position + Vector3.up * 5f, 1f);

    private void Anim(string clip, float blend = 0.15f)
    {
        if (anim == null || !giant.activeInHierarchy || anim[clip] == null) return;
        if ((clip == "Idle" || clip == "Walk") && (anim.IsPlaying("Throw") || anim.IsPlaying("Hurt") || anim.IsPlaying("Roar")) && blend > 0f) return; // vuruş bitsin
        if (blend <= 0f) anim.Play(clip); else anim.CrossFade(clip, blend);
    }

    private void SetWrap(string clip, WrapMode mode)
    {
        if (anim != null && anim[clip] != null) anim[clip].wrapMode = mode;
    }

    private static Transform FindDeep(Transform t, string n)
    {
        if (t.name == n) return t;
        foreach (Transform c in t)
        {
            Transform hit = FindDeep(c, n);
            if (hit != null) return hit;
        }
        return null;
    }

    private float FlatDistance(Vector3 from) => Player == null ? Mathf.Infinity : Flat(Player.position - from).magnitude;
    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, activateRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, spinRadius);
    }
}
