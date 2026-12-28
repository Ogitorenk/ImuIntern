using Cinemachine;
using UnityEngine;

/// <summary>
/// Don ve Sancho'nun ortak hareket hissi: ivmeli koşu, havada yön kontrolü, kenardan düşerken zıplama payı,
/// merdivene yapışma, yumuşak düşüş ve çıkıntılara takılmama.
/// </summary>
public class MoveFeel
{
    // Zıplama ve düşüş
    public const float Gravity = -24f, FallMultiplier = 2.1f, Terminal = -32f, FlingGravity = -19.62f;
    private const float Coyote = 0.15f, JumpBuffer = 0.2f;
    // Çıkılabilen basamak (m). CharacterController.stepOffset karakterin ölçeğiyle çarpılmaz, dünya ölçüsüdür.
    private const float Step = 0.5f, AirStep = 0.3f;
    // Yatay hız değişimi (m/s²)
    private const float GroundAccel = 70f, GroundBrake = 85f, AirAccel = 60f, AirBrake = 45f; // havada da tam kontrol: bloğun üstünde durabilsin

    private readonly CharacterController cc;
    private readonly Transform t, model;
    private readonly int mask;
    private readonly Vector3 modelScale;

    private Vector3 planar, wish, slide, headPush;
    private float lastGround = -9f, jumpPressed = -9f, noSnapUntil, squash, resting;
    private bool sprintAir;

    public bool Grounded { get; private set; }
    /// <summary>Mantar veya mızraktan fırladı: yere değene kadar eski uzun uçuş, bölüm mesafeleri ona göre.</summary>
    public bool Flung { get; private set; }

    public MoveFeel(CharacterController controller, Transform visual, string otherWorld)
    {
        cc = controller;
        t = controller.transform;
        model = visual;
        if (model != null) modelScale = model.localScale;
        mask = ~LayerMask.GetMask("Player_Don", "Player_Sancho", "Ignore Raycast", "DeathZoneLayer", "AudioZone", otherWorld);
        cc.radius = 0.42f / Mathf.Max(t.lossyScale.x, t.lossyScale.z);
        cc.slopeLimit = 52f;
        cc.minMoveDistance = 0f;
        cc.stepOffset = Step;
    }

    public LayerMask Mask => mask;
    private float Radius => cc.radius * Mathf.Max(t.lossyScale.x, t.lossyScale.z);
    private Vector3 Foot => t.TransformPoint(cc.center) + Vector3.down * (cc.height * 0.5f * t.lossyScale.y);

    /// <summary>Bu kare istenen yatay hız.</summary>
    public void Wish(Vector3 velocity) => wish = velocity;

    public void Stop() { planar = wish = Vector3.zero; }

    /// <summary>Havada sprint hızı kesilmesin.</summary>
    public bool KeepSprint(bool sprinting)
    {
        if (Grounded || Flung) sprintAir = sprinting;
        return Grounded ? sprinting : sprintAir;
    }

    public bool CheckGround(float verticalSpeed)
    {
        bool g = perched = false;
        if (cc.enabled && verticalSpeed <= 0.5f && Time.time >= noSnapUntil)
        {
            float r = Radius * 0.85f;
            g = Physics.SphereCast(Foot + Vector3.up * (r + 0.15f), r, Vector3.down, out RaycastHit hit, Grounded ? 0.75f : 0.32f, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f;
            // Düşmanın kafasında durulmaz, kenara kaydır
            Collider under = g ? hit.collider : null;
            if (under == null && cc.isGrounded && Physics.Raycast(Foot + Vector3.up * 0.3f, Vector3.down, out RaycastHit below, 0.9f, mask, QueryTriggerInteraction.Ignore)) under = below.collider;
            if (under != null && under.GetComponentInParent<IDamageable>() != null)
            {
                Vector3 away = t.position - under.bounds.center;
                away.y = 0f;
                headPush = (away.sqrMagnitude > 0.01f ? away.normalized : t.right) * 6f;
                return Grounded = false;
            }
            if (!g && cc.isGrounded) g = Physics.Raycast(Foot + Vector3.up * 0.3f, Vector3.down, out hit, 0.75f, mask, QueryTriggerInteraction.Ignore) || slide.sqrMagnitude < 0.01f;
            // Merdivenden inerken küre basamağın kenarına değer; ayağın altındaki basamağa bak
            if (!g && Grounded) g = StepBelow(out _);
            // Düşmesi gerekirken düşmüyorsa bir şeyin üstündedir: havada asılı kalıp zıplayamama olmasın
            perched = !g && resting > 0.06f;
            if (perched) g = true;
        }
        if (g) { lastGround = Time.time; Flung = false; }
        Grounded = g;
        return g;
    }

    /// <summary>Tuşa biraz erken basılsa da yere değince zıplar; kenardan yeni düştüyse de zıplatır.</summary>
    public bool WantsJump(bool pressed)
    {
        if (pressed) jumpPressed = Time.time;
        return Time.time - jumpPressed < JumpBuffer;
    }
    public bool CanGroundJump => Time.time - lastGround < Coyote;

    public void Jumped()
    {
        jumpPressed = lastGround = -9f;
        Flung = false;
        noSnapUntil = Time.time + 0.12f;
        Grounded = false;
        squash = -0.12f;
    }

    public float Fling(float height) { Jumped(); Flung = true; return Mathf.Sqrt(2f * height * -FlingGravity); }

    public static float JumpSpeed(float height) => Mathf.Sqrt(2f * height * -Gravity);

    public void Landed(float speed) => squash = Mathf.Clamp(Mathf.Abs(speed) * 0.011f, 0.05f, 0.2f);

    /// <summary>Yatay + dikey hareketi tek seferde uygular. velocity.y'yi günceller.</summary>
    public void Move(ref Vector3 velocity, float dt)
    {
        if (!cc.enabled || dt <= 0f) return;
        bool moving = wish.sqrMagnitude > 0.01f;
        float rate = Grounded ? (moving ? GroundAccel : GroundBrake) : (moving ? AirAccel : AirBrake);
        planar = Vector3.MoveTowards(planar, wish, rate * dt);
        wish = Vector3.zero;

        if (!Grounded)
        {
            float g = Flung ? FlingGravity : Gravity;
            if (velocity.y < 0f) g *= Flung ? 1.6f : FallMultiplier; // hızlı çık, daha hızlı in
            velocity.y = Mathf.Max(velocity.y + g * dt, Terminal);
        }

        cc.stepOffset = Grounded ? Step : velocity.y < 0f ? AirStep : 0.01f; // düşerken kenarı kıl payı yakalasın, çıkarken takılmasın
        Vector3 start = t.position;
        slide = Vector3.zero;
        CollisionFlags flags = cc.Move((planar + headPush + velocity) * dt);
        headPush = Vector3.zero;
        resting = velocity.y < -0.5f && t.position.y - start.y > velocity.y * dt * 0.2f ? resting + dt : 0f;
        if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;

        // Çıkıntının ucunda asılı kalma: kenardan it
        if (!Grounded && slide.sqrMagnitude > 0.01f && velocity.y < 0f) cc.Move(slide * (3.5f * dt));

        // Merdiven ve rampadan inerken yere yapış
        if (Grounded && Time.time >= noSnapUntil && !cc.isGrounded)
        {
            float r = Radius * 0.8f;
            if (Physics.SphereCast(Foot + Vector3.up * (r + 0.1f), r, Vector3.down, out RaycastHit hit, 0.7f, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f)
                cc.Move(Vector3.down * Mathf.Max(0f, hit.distance - 0.1f + 0.02f));
            else if (StepBelow(out float drop))
                cc.Move(Vector3.down * Mathf.Min(drop, 6f * dt)); // kenardan yumuşak in
        }
        Unstick(moving, start, dt);
    }

    private bool StepBelow(out float drop)
    {
        bool found = Physics.Raycast(Foot + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 0.95f, mask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.55f;
        drop = found ? Mathf.Max(0f, hit.distance - 0.3f) : 0f;
        return found;
    }

    // Düşman itmesi veya kapanan kapı karakteri duvarın içine gömerse son sağlam yerine döner
    private readonly Vector3[] safe = new Vector3[4];
    private int safeCount;
    private float safeTimer, stuck;
    private bool perched; // altında zemin yok ama düşmüyor: bir şeylerin arasında sıkışmış

    private void Unstick(bool moving, Vector3 start, float dt)
    {
        float moved = (t.position - start).magnitude;
        stuck = moving && moved < 0.5f * dt ? stuck + dt : 0f;
        if (Grounded && !perched && moved > 1f * dt && (safeTimer += dt) > 0.4f)
        {
            safeTimer = 0f;
            if (!Buried()) safe[safeCount++ % safe.Length] = t.position;
        }
        if (stuck < 1f) return;
        stuck = 0f;
        if (safeCount < safe.Length || !(perched || Buried())) return;
        cc.enabled = false;
        t.position = safe[safeCount % safe.Length]; // en eskisi
        cc.enabled = true;
        safeCount = 0;
        Stop();
    }

    private bool Buried()
    {
        float r = Radius * 0.6f, h = cc.height * t.lossyScale.y;
        return Physics.CheckCapsule(Foot + Vector3.up * (r + 0.3f), Foot + Vector3.up * (h - r - 0.1f), r, mask, QueryTriggerInteraction.Ignore);
    }

    public void OnHit(ControllerColliderHit hit)
    {
        if (hit.normal.y > 0.05f && hit.normal.y < 0.6f) slide = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
    }

    /// <summary>Zıplarken uzama, inerken yaylanma.</summary>
    public void Animate(float dt)
    {
        if (model == null) return;
        squash = Mathf.Lerp(squash, 0f, 1f - Mathf.Exp(-13f * dt));
        model.localScale = Vector3.Scale(modelScale, new Vector3(1f + squash * 0.55f, 1f - squash, 1f + squash * 0.55f));
    }

    /// <summary>Üçüncü şahıs kamerası: aynı uzaklık, daha rahat dönüş. Hız ekran hızından bağımsız.</summary>
    public static void TuneCamera(CinemachineFreeLook cam, Transform player)
    {
        if (cam == null) return;
        if (cam.m_BindingMode != CinemachineTransposer.BindingMode.WorldSpace)
        {
            cam.m_BindingMode = CinemachineTransposer.BindingMode.WorldSpace; // yana koşarken kamera kendi kendine dönmesin
            cam.m_XAxis.Value = player.eulerAngles.y;
            cam.m_YAxis.Value = 0.5f;
        }
        cam.m_RecenterToTargetHeading.m_enabled = false;
        cam.m_YAxisRecentering.m_enabled = false;
        cam.m_XAxis.m_SpeedMode = cam.m_YAxis.m_SpeedMode = AxisState.SpeedMode.InputValueGain;
        cam.m_XAxis.m_AccelTime = cam.m_XAxis.m_DecelTime = cam.m_YAxis.m_AccelTime = cam.m_YAxis.m_DecelTime = 0f;
        cam.m_XAxis.m_MinValue = -180f; cam.m_XAxis.m_MaxValue = 180f; cam.m_XAxis.m_Wrap = true;
        for (int i = 0; i < 3; i++)
        {
            CinemachineVirtualCamera rig = cam.GetRig(i);
            var body = rig.GetCinemachineComponent<CinemachineOrbitalTransposer>();
            if (body != null) { body.m_XDamping = 0.12f; body.m_YDamping = 0.35f; body.m_ZDamping = 0.12f; }
            var look = rig.GetCinemachineComponent<CinemachineComposer>();
            if (look != null) { look.m_HorizontalDamping = 0f; look.m_VerticalDamping = 0.12f; look.m_DeadZoneWidth = 0f; look.m_DeadZoneHeight = 0.04f; }
        }
        var wall = cam.GetComponent<CinemachineCollider>();
        if (wall != null)
        {
            wall.m_Damping = 0.35f;
            wall.m_DampingWhenOccluded = 0.08f;
            wall.m_SmoothingTime = 0.15f;
            wall.m_MinimumOcclusionTime = 0.05f;
            var old = cam.GetComponent<TpsCameraWallCollider>(); // ikisi birden kamerayı titretiyordu
            if (old != null) old.enabled = false;
        }
    }

    public const float LookX = 2.6f, LookY = 0.017f;

    /// <summary>Nişanda yavaş ve kaymasız kamera; k = 0 normal, 1 tam nişan.</summary>
    public static void AimCamera(CinemachineFreeLook cam, float k)
    {
        if (cam == null) return;
        cam.m_XAxis.m_MaxSpeed = Mathf.Lerp(LookX, LookX * 0.5f, k);
        cam.m_YAxis.m_MaxSpeed = Mathf.Lerp(LookY, LookY * 0.5f, k);
        for (int i = 0; i < 3; i++)
        {
            var look = cam.GetRig(i).GetCinemachineComponent<CinemachineComposer>();
            if (look == null) continue;
            look.m_VerticalDamping = k > 0.02f ? 0f : 0.12f;
            look.m_DeadZoneHeight = k > 0.02f ? 0f : 0.04f;
        }
    }
}
