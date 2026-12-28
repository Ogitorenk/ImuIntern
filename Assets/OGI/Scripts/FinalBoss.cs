using System.Collections;
using UnityEngine;

/// <summary>
/// Son boss. Don Kişot onu DEV, Sancho YEL DEĞİRMENİ olarak görür.
/// Dönme: yaklaşınca çevresini biçer, sonra başı döner ve 2 kat hasar yer.
/// Kaya: oyuncunun olduğu yere kırmızı daire + düşen kaya (balkona da ulaşır).
/// Rüzgar: canı yarıya inince oyuncuyu geri iter, ardından üçlü kaya atar.
/// </summary>
public class FinalBoss : MonoBehaviour, IDamageable
{
    [Tooltip("GiantWindmill.fbx")]
    public GameObject modelPrefab;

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

    private static FinalBoss instance;
    public static bool IsAlive => instance != null && !instance.dead;

    private GameObject giant, mill;
    private Transform model, blades, effects;
    private Vector3 home;
    private Quaternion homeRotation;
    private float health, bladeSpeed, bodySpin;
    private bool dead, fighting, dizzy, showingGiant;
    private Material warnMaterial;

    private Transform Player => DualRealityManager.ActivePlayer;
    private bool Enraged => health <= maxHealth * 0.5f;
    private string SoundId => showingGiant ? "Giant" : "Windmill";

    void Awake()
    {
        instance = this;
        home = transform.position;
        homeRotation = transform.rotation;
        health = maxHealth;

        model = Instantiate(modelPrefab, transform).transform;
        giant = model.Find("Giant").gameObject;
        mill = model.Find("Mill").gameObject;
        blades = mill.transform.Find("MillBlades");

        var body = gameObject.AddComponent<CapsuleCollider>();
        body.radius = 2.3f;
        body.height = 8.6f;
        body.center = Vector3.up * 4.3f;
        gameObject.AddComponent<Rigidbody>().isKinematic = true;

        effects = new GameObject("FinalBoss_Effects").transform;
        warnMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.1f, 0.05f, 0.45f) };
        ShowReality(true);
    }

    void Start()
    {
        StartCoroutine(Brain());
    }

    void Update()
    {
        if (dead) return;

        bool don = DualRealityManager.Instance == null || DualRealityManager.Instance.isDonActive;
        if (don != showingGiant)
        {
            ShowReality(don);
            if (fighting) UpdateBar();
        }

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

        fighting = true;
        UpdateBar();
        Sound(EnemySoundEvent.Attack);
        yield return new WaitForSeconds(1.2f);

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
            if (to.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 140f * Time.deltaTime);

            if (to.magnitude > spinRadius * 0.75f)
            {
                Vector3 next = transform.position + to.normalized * (moveSpeed * Time.deltaTime);
                transform.position = home + Vector3.ClampMagnitude(Flat(next - home), roamRadius); // sahanın dışına çıkmaz
            }
            yield return null;
        }
    }

    private IEnumerator Spin()
    {
        GameObject warn = Warn(transform.position, spinRadius);
        bladeSpeed = 400f;
        yield return new WaitForSeconds(Enraged ? 0.7f : 0.95f);
        Destroy(warn);

        Sound(EnemySoundEvent.Attack);
        bodySpin = 900f;
        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
        {
            Hit(transform.position, spinRadius, spinDamage); // oyuncunun kendi iFrame'i üst üste vurmayı önler
            yield return null;
        }

        // Baş dönmesi: oyuncunun vurma fırsatı
        bodySpin = 0f;
        bladeSpeed = -50f;
        dizzy = true;
        for (float t = 0f; t < 2.2f; t += Time.deltaTime)
        {
            model.localRotation = Quaternion.Euler(Mathf.Sin(t * 7f) * 7f, 0f, Mathf.Cos(t * 7f) * 7f);
            yield return null;
        }
        dizzy = false;
        bladeSpeed = 0f;
        model.localRotation = Quaternion.identity;
    }

    private IEnumerator Rock(float delay)
    {
        if (Player == null) yield break;

        Vector3 target = Player.position;
        // Zıplarken/havadayken daire yere otursun (kendimize ve oyuncuya çarpmadan)
        foreach (RaycastHit h in Physics.RaycastAll(target + Vector3.up, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.CompareTag("Player") && h.collider.gameObject != gameObject) target.y = Mathf.Min(target.y, h.point.y + 0.02f);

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
            yield return null;
        }

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.crusherSound, target);
        Hit(target, rockRadius, rockDamage);
        Destroy(warn);
        Destroy(rock);
    }

    private IEnumerator Wind()
    {
        Sound(EnemySoundEvent.Attack);
        bladeSpeed = 700f;
        for (float t = 0f; t < 1.8f; t += Time.deltaTime)
        {
            if (PlayerAlive())
            {
                CharacterController cc = Player.GetComponent<CharacterController>();
                Vector3 away = Flat(Player.position - transform.position).normalized;
                if (cc != null && cc.enabled) cc.Move(away * (windPush * Time.deltaTime));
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
            Sound(EnemySoundEvent.Death);
            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ToggleBossUI(false);
                HUDManager.Instance.ShowWarning("Victory! Climb the stairs to the throne.");
            }
            StartCoroutine(Collapse());
        }
        else Sound(EnemySoundEvent.Hurt);
    }

    private IEnumerator Collapse()
    {
        GetComponent<Collider>().enabled = false;
        model.localRotation = Quaternion.identity;
        for (float t = 0f; t < 3f; t += Time.deltaTime)
        {
            model.localRotation = Quaternion.Euler(-75f * Mathf.Clamp01(t * t / 2f), 0f, Mathf.Sin(t * 30f) * 2f);
            if (t > 2f) model.localPosition += Vector3.down * (3f * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    /// <summary>Oyuncu ölünce çağrılır: boss dolu canla yerine döner.</summary>
    public static void ResetFight()
    {
        if (!IsAlive) return;
        FinalBoss b = instance;
        b.StopAllCoroutines();
        b.ClearEffects();
        b.health = b.maxHealth;
        b.fighting = b.dizzy = false;
        b.bladeSpeed = b.bodySpin = 0f;
        b.transform.SetPositionAndRotation(b.home, b.homeRotation);
        b.model.localRotation = Quaternion.identity;
        b.StartCoroutine(b.Brain());
    }

    void OnDestroy()
    {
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
        GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(disc.GetComponent<Collider>());
        disc.transform.SetParent(effects);
        disc.transform.position = position + Vector3.up * 0.15f;
        disc.transform.localScale = new Vector3(radius * 2f, 0.02f, radius * 2f);
        disc.GetComponent<Renderer>().sharedMaterial = warnMaterial;
        return disc;
    }

    private void ClearEffects()
    {
        foreach (Transform t in effects) Destroy(t.gameObject);
    }

    private void Sound(EnemySoundEvent e) => AudioManager.PlayEnemy(SoundId, e, transform.position + Vector3.up * 3f);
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
