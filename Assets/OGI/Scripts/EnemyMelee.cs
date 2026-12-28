using UnityEngine;
using UnityEngine.AI; // Yürüme yapay zekası için şart
using System.Collections;
using System.Collections.Generic;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyMelee : MonoBehaviour, IDamageable
{
    [Header("--- MOD SEÇİMİ (HİBRİT) ---")]
    [Tooltip("Eğer bunu tiklersen kanka, bu haydut dibe koşmaz, uzaktan mermi/ok fırlatır!")]
    public bool isRanged = false;

    [Header("Sağlık Ayarları")]
    public float maxHealth = 100f;
    private float currentHealth;
    private bool isDead = false;
    private bool isTakingDamage = false; // Hasar yerken movement kesilsin diye

    [Header("Hareket ve Hedef")]
    public Transform player;
    [Tooltip("Düşman seni kaç metreden fark edip koşmaya başlasın?")]
    public float chaseRange = 15f;
    private NavMeshAgent agent;

    [Header("Saldırı Ayarları")]
    [Tooltip("Düşmanın vurma/sıkma menzili. (HİLE: Eğer Uzakçıysa Start'ta otomatik 10f olur kanka, burayı yakıncıya göre ayarlayabilirsin)")]
    public float attackRange = 2f;
    public float attackDamage = 15f;
    [Tooltip("İki saldırı arası kaç saniye beklesin?")]
    public float attackCooldown = 2f;
    [Tooltip("Animasyon başladıktan kaç saniye sonra hasar işlesin veya ok elden çıksın?")]
    public float attackHitDelay = 0.5f;

    private bool isAttacking = false;
    private float nextStagger;
    private float lastAttackTime = 0f;

    [HideInInspector] public Animator animator;
    private EnemyRealityVisuals visuals;

    [Header("--- MELEE (Yakın Dövüş) Silah Ayarları ---")]
    [Tooltip("Düşmanın elinde duran fiziksel Balta GameObject'i. Başlangıçta kapalı olacak kanka.")]
    public GameObject visualAxe;

    [Header("--- RANGED (Uzakçı) Silah Ayarları ---")]
    [Tooltip("Uzakçı modu açıkken düşmanın elinde belirecek görsel Yay (Bow) objesi kanka.")]
    public GameObject visualBow;
    [Tooltip("Uzakçının elinden fırlatacağı ok, mızrak veya mermi prefab'ı.")]
    public GameObject projectilePrefab;
    [Tooltip("Okun elinden çıkması için yayın önüne veya el kemiğine koyduğun boş obje (Spawn Point).")]
    public Transform shootSpawnPoint;
    [Tooltip("Fırlatılan okun uçuş hızı kanka.")]
    public float projectileSpeed = 15f;

    void Start()
    {
        if (!isRanged) maxHealth *= 0.85f; // artık daha sık vuruyor, sünger gibi olmasın
        currentHealth = maxHealth;
        animator = GetComponentInChildren<Animator>();
        agent = GetComponent<NavMeshAgent>();
        visuals = GetComponent<EnemyRealityVisuals>();

        FindActivePlayer();

        // Oyun başlarken iki silah da elinde gizlensin, saçmalamasınlar
        if (visualAxe != null) visualAxe.SetActive(false);
        if (visualBow != null) visualBow.SetActive(false);

        agent.speed = 5.2f;
        agent.acceleration = 24f;
        agent.radius = Mathf.Max(agent.radius, 0.6f);
        agent.avoidancePriority = Random.Range(30, 70); // iç içe girmesinler
        agent.angularSpeed = 540f;
        chaseRange *= 1.4f;
        attackDamage *= isRanged ? 1.1f : 0.88f;
        attackCooldown *= isRanged ? 0.8f : 0.6f;
        projectileSpeed *= 1.35f;
        attackHitDelay *= 0.8f;

        // ==============================================================================================
        // --- BUG FIX 2: MENZİL KARIŞIKLIĞINI KÖKTEN ÇÖZME HİLESİ ---
        // ==============================================================================================
        if (isRanged)
        {
            // Eğer uzakçıysa ve yanlışlıkla Inspector'da menzili küçük bıraktıysan emniyet olarak 10 metreye çekiyoruz kanka!
            if (attackRange <= 3f) attackRange = 10f;

            agent.stoppingDistance = attackRange; // Tam atış sınırında zınk diye dursun
        }
        else
        {
            agent.stoppingDistance = attackRange - 0.2f; // Yakıncıysa dibine girsin
        }
    }

    void Update()
    {
        if (isDead) return;
        EnemyDirector.Separate(agent, 1.7f);

        FindActivePlayer();

        // PLAYER YOKSA VEYA PLAYER ÖLDÜYSE HAYDUTU DURDURAN KONTROL
        if (player == null || !isPlayerAlive())
        {
            agent.isStopped = true;
            if (animator != null) animator.SetBool("isWalking", false);

            if (visualAxe != null && visualAxe.activeInHierarchy) visualAxe.SetActive(false);
            if (visualBow != null && visualBow.activeInHierarchy) visualBow.SetActive(false);

            isAttacking = false;
            return;
        }

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        if (isTakingDamage || isAttacking)
        {
            agent.isStopped = true;
            if (animator != null) animator.SetBool("isWalking", false);
            return;
        }

        // SALDIRI MENZİLİNDEYSE
        if (distanceToPlayer <= attackRange)
        {
            agent.isStopped = true;
            if (animator != null) animator.SetBool("isWalking", false);

            // === DİKEY EKSEN BUGFIX DOKUNUŞU ===
            // Uzakçıysa hedefin Y eksenini (yukarı/aşağı) sıfırlamıyoruz ki tam çapraz nişan alabilsin kanka!
            Vector3 direction = (player.position - transform.position).normalized;
            if (!isRanged)
            {
                direction.y = 0; // Sadece yakıncılar düz baksın sahnede bükülmesin
            }

            if (direction != Vector3.zero)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), 1f - Mathf.Exp(-6f * Time.deltaTime));

            if (Time.time >= lastAttackTime + attackCooldown && (isRanged || EnemyDirector.TryAttack()))
            {
                StartCoroutine(AttackRoutine());
            }
        }
        // TAKİP MENZİLİNDEYSE
        else if (distanceToPlayer <= chaseRange)
        {
            // === DİKEY MESAFE VE NAVMESH DOĞRULAMA KİLİDİ ===
            float heightDifference = Mathf.Abs(player.position.y - transform.position.y);

            if (heightDifference > 3.0f && (!agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathPartial))
            {
                agent.isStopped = true;
                if (animator != null) animator.SetBool("isWalking", false);
            }
            else
            {
                agent.isStopped = false;
                agent.SetDestination(player.position);

                if (animator != null)
                {
                    bool isActuallyMoving = agent.velocity.sqrMagnitude > 0.1f;
                    animator.SetBool("isWalking", isActuallyMoving);
                }
            }
        }
        // MENZİL DIŞINDAYSA (BEKLE)
        else
        {
            agent.isStopped = true;
            if (animator != null) animator.SetBool("isWalking", false);
        }
    }

    void FindActivePlayer()
    {
        player = DualRealityManager.ActivePlayer;
    }

    private bool isPlayerAlive()
    {
        if (player == null) return false;
        var targetHealth = player.GetComponent<IDamageable>();
        return targetHealth != null;
    }

    private IEnumerator AttackRoutine()
    {
        isAttacking = true;
        AudioManager.PlayEnemy(SoundId, EnemySoundEvent.Attack, transform.position);
        lastAttackTime = Time.time;

        if (isRanged)
        {
            if (visualBow != null) visualBow.SetActive(true);
            if (animator != null) animator.SetTrigger("RangedAttack");
        }
        else
        {
            if (visualAxe != null) visualAxe.SetActive(true);
            if (animator != null) animator.SetTrigger("Attack");
        }

        // Balta inerken hedefe doğru atılır, geri çekilerek kaçmak yetmez
        for (float t = 0f; t < attackHitDelay; t += Time.deltaTime)
        {
            if (!isRanged && player != null && agent.enabled)
            {
                Vector3 to = player.position - transform.position;
                to.y = 0f;
                if (to.magnitude > 1.9f) agent.Move(to.normalized * (5.5f * Time.deltaTime));
                if (to != Vector3.zero) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-8f * Time.deltaTime));
            }
            yield return null;
        }

        if (!isDead && !isTakingDamage && player != null && isPlayerAlive())
        {
            if (isRanged)
            {
                // ==================================================================
                // RANGED (UZAKÇI - YAY) MODU - TAM 3B DİKEY NİŞAN ALMA SİSTEMİ
                // ==================================================================
                if (projectilePrefab != null && shootSpawnPoint != null)
                {
                    // === KRİTİK GÜNCELLEME: Y ekseni dahil tam yön vektörü hesaplanıyor kanka ===
                    Vector3 targetDir = ((player.position + Vector3.up * 1f) - shootSpawnPoint.position).normalized;

                    // Oku tam hedefe doğru döndürerek yaratıyoruz
                    Quaternion projectileRotation = Quaternion.LookRotation(targetDir);
                    GameObject bullet = Instantiate(projectilePrefab, shootSpawnPoint.position, projectileRotation);

                    Rigidbody rb = bullet.GetComponentInChildren<Rigidbody>();
                    if (rb != null)
                    {
                        rb.isKinematic = false;
                        rb.velocity = Vector3.zero; // Kalıntı fizik verilerini sıfırla

                        // Ok artık yukarı/aşağı çapraz eksende kusursuz uçacak kanka!
                        rb.velocity = targetDir * projectileSpeed;
                    }

                    var bulletScript = bullet.GetComponent<SpitBullet>();
                    if (bulletScript != null)
                    {
                        bulletScript.SetupBullet(attackDamage);
                    }
                    Debug.Log($"🎯 Uzakçı Haydut oku tam 3B eksende hedefe doğrultup fırlattı!");
                }
            }
            else
            {
                // ==================================================================
                // MELEE (YAKIN DÖVÜŞ - BALTA) MODU
                // ==================================================================
                float distance = Vector3.Distance(transform.position, player.position);
                if (distance <= attackRange + 0.5f)
                {
                    IDamageable damageableTarget = player.GetComponent<IDamageable>();
                    if (damageableTarget != null)
                    {
                        damageableTarget.TakeDamage(attackDamage);
                        Debug.Log($"🪓 Haydut anlık beliren baltasıyla oyuncuya {attackDamage} hasar vurdu!");
                    }
                }
            }
        }

        yield return new WaitForSeconds(Mathf.Max(0.15f, 0.85f - attackHitDelay));

        if (visualAxe != null) visualAxe.SetActive(false);
        if (visualBow != null) visualBow.SetActive(false);

        isAttacking = false;
    }

    public void TakeDamage(float damageAmount)
    {
        if (isDead) return;

        currentHealth -= damageAmount;
        Debug.Log($"{gameObject.name} Hasar Yedi! Kalan Can: {currentHealth}");

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            // Her vuruşta donup kalıyordu, hiç saldıramıyordu: saldırırken ve art arda vuruşta sendelemez
            if (isAttacking || Time.time < nextStagger) { Vfx.Hit(transform.position + Vector3.up); return; }
            nextStagger = Time.time + 1.8f;
            StopAllCoroutines();
            AudioManager.PlayEnemy(SoundId, EnemySoundEvent.Hurt, transform.position);
            StartCoroutine(DamageRoutine());
        }
    }

    private IEnumerator DamageRoutine()
    {
        isTakingDamage = true;
        agent.isStopped = true;

        if (animator != null) animator.SetTrigger("Damage");

        if (visualAxe != null) visualAxe.SetActive(false);
        if (visualBow != null) visualBow.SetActive(false);

        isAttacking = false;

        yield return new WaitForSeconds(0.6f);

        if (!isDead)
        {
            isTakingDamage = false;
        }
    }

    private string SoundId => visuals != null && visuals.IsDonReality ? "Skeleton" : "Bandit";

    private void Die()
    {
        isDead = true;
        StopAllCoroutines();
        AudioManager.PlayEnemy(SoundId, EnemySoundEvent.Death, transform.position);
        agent.isStopped = true;
        agent.enabled = false;

        if (visualAxe != null) visualAxe.SetActive(false);
        if (visualBow != null) visualBow.SetActive(false);

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = false;

        if (animator != null) animator.SetTrigger("Death");

        Debug.Log(gameObject.name + " GEBERDİ!");
        Destroy(gameObject, 3f);
    }
}