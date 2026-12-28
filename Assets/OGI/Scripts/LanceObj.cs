using UnityEngine;
using System.Collections; // YENİ: Coroutine kullanmak için eklendi

public class LanceObj : MonoBehaviour
{
    // ========================================================
    // --- SAHNEDEKİ TEK MIZRAĞI TUTACAK HAFIZA ---
    // ========================================================
    private static LanceObj currentActiveLance;
    public static LanceObj Current => currentActiveLance;

    private const float ShaftLength = 4.8f;
    private Vector3 lastPos;
    private bool launched;
    private Transform followed;
    private Vector3 followPos;
    private Quaternion followRot;

    /// <summary>Nişanın gösterdiği nokta. Saplanabilir tablo biraz yandaysa ona yapışır.</summary>
    public static Vector3 AimPoint(Ray ray)
    {
        int mask = ~LayerMask.GetMask("Player_Don", "Player_Sancho", "Ignore Raycast", "DeathZoneLayer", "AudioZone");
        Transform player = DualRealityManager.ActivePlayer;
        // Kamera ile karakter arasındaki şeylere değil, karakterin önüne nişan al
        if (player != null) ray.origin = ray.GetPoint(Mathf.Max(0f, Vector3.Dot(player.position - ray.origin, ray.direction)));
        bool any = Physics.Raycast(ray, out RaycastHit hit, 300f, mask, QueryTriggerInteraction.Ignore);
        if (any && IsLatchWall(hit.collider)) return hit.point;
        float far = any ? hit.distance + 1.2f : 300f;
        if (Physics.SphereCast(ray, 0.8f, out RaycastHit near, far, 1 << LayerMask.NameToLayer("Wall"), QueryTriggerInteraction.Ignore) && IsLatchWall(near.collider))
        {
            Bounds b = near.collider.bounds;
            return near.collider.ClosestPoint(Vector3.MoveTowards(near.point, b.center, 0.35f));
        }
        return any ? hit.point : ray.GetPoint(300f);
    }

    /// <summary>Tablo duvara gömülü olduğu için mızrak bazen önce arkadaki duvara değiyor; yakındaki tabloyu bulur.</summary>
    private static Collider LatchNear(Collider touched, Vector3 point)
    {
        if (touched != null && IsLatchWall(touched)) return touched;
        Collider best = null;
        float near = 0.75f;
        foreach (Collider c in Physics.OverlapSphere(point, near, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!IsLatchWall(c) || (c is MeshCollider m && !m.convex)) continue;
            float d = Vector3.Distance(c.ClosestPoint(point), point);
            if (d < near) { near = d; best = c; }
        }
        return best;
    }

    private static bool IsLatchWall(Collider c) => c.CompareTag("Wall") || (c.transform.parent != null && c.transform.parent.CompareTag("Wall"));

    /// <summary>Verilen noktanın mızrak sapına uzaklığı.</summary>
    public float DistanceTo(Vector3 p)
    {
        Vector3 a = transform.position, d = -transform.up;
        return Vector3.Distance(p, a + d * Mathf.Clamp(Vector3.Dot(p - a, d), 0f, ShaftLength));
    }

    public void Launch(Vector3 direction)
    {
        Rigidbody body = GetComponent<Rigidbody>();
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.useGravity = false; // nişan alınan yere düz gitsin
        lastPos = body.position;
        launched = true;
    }

    // Çok hızlı uçtuğu için ince duvarın içinden geçebiliyordu: her adımda yolu tara
    void FixedUpdate()
    {
        if (!launched || isStuck || hasHitEnemy || rb == null) return;
        Vector3 next = rb.position + rb.velocity * Time.fixedDeltaTime, way = next - lastPos;
        int mask = ~LayerMask.GetMask("Player_Don", "Player_Sancho", "Ignore Raycast", "DeathZoneLayer", "AudioZone");
        if (way.sqrMagnitude > 0.0001f && Physics.Raycast(lastPos, way.normalized, out RaycastHit hit, way.magnitude, mask, QueryTriggerInteraction.Ignore)
            && hit.rigidbody != rb)
        {
            Collider wall = LatchNear(hit.collider, hit.point);
            if (wall != null) Stick(wall.transform, wall.ClosestPoint(hit.point), hit.normal);
        }
        lastPos = rb.position;
    }

    void LateUpdate()
    {
        if (!isStuck) return;
        if (followed == null) { Destroy(gameObject); return; }
        // Çocuğu yapmak yerine takip et: ölçekli duvarlarda mızrak eğriliyordu
        transform.SetPositionAndRotation(followed.TransformPoint(followPos), followed.rotation * followRot);
    }

    private void Stick(Transform wall, Vector3 point, Vector3 normal)
    {
        if (isStuck) return;
        isStuck = true;
        launched = false;
        normal.y = 0f;
        normal.Normalize();
        GameAudio.Play("arrow_hit", point, 0.9f, 0.8f);
        Vfx.Burst(point, new Color(0.75f, 0.6f, 0.45f), 12, 0.14f, 3.5f, 0.5f, 1.5f, true, 0.2f);
        HitFeedback.Shake(0.06f);
        rb.velocity = rb.angularVelocity = Vector3.zero;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.isKinematic = true;
        wallNormal = normal;
        if (destroyRoutine != null) { StopCoroutine(destroyRoutine); destroyRoutine = null; }
        transform.SetPositionAndRotation(point - normal * embedDepth, Quaternion.LookRotation(-normal) * Quaternion.Euler(stickRotationOffset));
        followed = wall;
        followPos = wall.InverseTransformPoint(transform.position);
        followRot = Quaternion.Inverse(wall.rotation) * transform.rotation;
        gameObject.tag = "Lance";
    }

    private Rigidbody rb;
    public bool isStuck = false;

    [Header("--- Saplanma Ayarları ---")]
    public float embedDepth = 0.2f;
    public float maxHitAngle = 45f;

    // --- SAPLANMA ROTASYONU ---
    [Tooltip("Duvara saplandığında ters duruyorsa bu değerleri 0, 0, 0 yap!")]
    public Vector3 stickRotationOffset = new Vector3(90f, 0f, 0f);

    // --- Duvarın dışarı doğru bakan yönü ---
    [HideInInspector] public Vector3 wallNormal;

    private Coroutine destroyRoutine; // Ölüm sayacını tutacağımız değişken

    [Header("--- Düşman Hasar Ayarları ---")]
    [Tooltip("Mızrak düşmana çarptığında ne kadar hasar verecek?")]
    public float damageAmount = 40f;
    private bool hasHitEnemy = false; // Çift vuruş bug'ını önlemek için emniyet kilidi

    // ========================================================
    // --- YENİ MIZRAK DOĞDUĞUNDA ESKİSİNİ YOK ET ---
    // ========================================================
    void Awake()
    {
        if (currentActiveLance != null && currentActiveLance != this)
        {
            Destroy(currentActiveLance.gameObject);
        }

        currentActiveLance = this;
    }

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (isStuck || collision.gameObject.CompareTag("Player")) return;

        // ========================================================
        // === DÜŞMAN HASAR KONTROLÜ ===
        // ========================================================
        IDamageable enemy = collision.gameObject.GetComponent<IDamageable>();
        if (enemy == null) enemy = collision.gameObject.GetComponentInParent<IDamageable>();

        if (enemy != null)
        {
            if (!hasHitEnemy)
            {
                hasHitEnemy = true;
                enemy.TakeDamage(damageAmount);
                Debug.Log($"🎯 Mızrak {collision.gameObject.name} düşmanına çarptı ve {damageAmount} hasar verdi!");

                if (currentActiveLance == this) currentActiveLance = null; // Bellek temizliği kanka
                Destroy(gameObject);
            }
            return;
        }

        // ========================================================
        // --- SENİN ORİJİNAL DUVARA SAPLANMA MANTIĞIN ---
        // ========================================================
        ContactPoint contact = collision.GetContact(0);
        Collider wall = LatchNear(collision.collider, contact.point);
        if (wall == null || Mathf.Abs(contact.normal.y) > 0.8f)
        {
            CancelStick();
            return;
        }
        Stick(wall.transform, contact.point, contact.normal);
    }

    private void CancelStick()
    {
        gameObject.tag = "Untagged";
        if (launched)
        {
            launched = false;
            rb.useGravity = true;
            GameAudio.Play("shield_block", transform.position, 0.5f, 1.3f);
        }

        if (destroyRoutine == null && gameObject.activeInHierarchy)
        {
            destroyRoutine = StartCoroutine(DestroyAfterTime(2f));
        }
    }

    private IEnumerator DestroyAfterTime(float time)
    {
        yield return new WaitForSeconds(time);
        if (currentActiveLance == this) currentActiveLance = null; // Bellek emniyeti
        Destroy(gameObject);
    }
}