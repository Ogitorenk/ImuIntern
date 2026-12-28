using UnityEngine;
using Cinemachine;
using System.Collections;

[RequireComponent(typeof(CharacterController))]
public class SanchoMovement : MonoBehaviour, IDamageable
{
    [Header("--- SCRIPTABLE OBJECT DATA ---")]
    [SerializeField] private CharacterData sanchoData; // Sancho'nun verilerini kalıcı tutan ScriptableObject kanka

    [Header("Özel Bölüm Kontrolü")]
    public bool isControlled = true;

    [Header("Sağlık Sistemi")]
    public float maxHealth = 100f;
    public float currentHealth;
    private float iFrames = 0f;

    // ========================================================
    // --- GÜNCELLENDİ: SANCHO STAMINA SİSTEMİ ---
    // ========================================================
    [Header("Kondisyon (Stamina) Sistemi")]
    public float maxStamina = 100f;
    public float currentStamina;
    [Tooltip("Saniyede kaç stamina geri dolsun?")]
    public float staminaRegenRate = 25f;
    [Tooltip("Saldırı veya ok attıktan sonra stamina yenilenmeye başlamadan önce kaç saniye beklensin?")]
    public float staminaRegenDelay = 0.5f;
    private float staminaRegenTimer = 0f;

    [Header("Envanter (Can İksiri)")]
    public int healthPotionCount = 0;
    public float healthPotionHealAmount = 20f;
    public KeyCode healKey = KeyCode.Alpha1; // 1 Tuşu

    [Header("Envanter (Zaman İksiri)")]
    public int slowPotionCount = 0;
    public float slowTimeAmount = 0.5f;
    public float slowTimeDuration = 5f;
    public KeyCode slowTimeKey = KeyCode.Alpha2; // 2 Tuşu

    // --- YENİ EKLENDİ: OK / SADAK SİSTEMİ EŞLEŞMESİ ---
    [HideInInspector] public int arrowCount = 20;

    [Header("Etkileşim Durumu")]
    public bool isHoldingBox = false;

    // --- İKSİR VE TAMİR KİLİTLERİ ---
    [HideInInspector] public bool isDrinking = false;
    [HideInInspector] public bool isRepairing = false; // TAMİR KİLİDİ

    private Transform activePlatform;
    private Vector3 activeLocalPlatformPoint;
    private Vector3 activeGlobalPlatformPoint;
    private Quaternion activeLocalPlatformRotation;
    private Quaternion activeGlobalPlatformRotation;

    [Header("Hareket Ayarları")]
    public float speed = 6f;
    public float turnSmoothTime = 0.1f;
    private float turnSmoothVelocity;
    private float referenceYaw;

    [Header("Ekstra Hareket (Koşma/Yürüme/Eğilme/Sürünme)")]
    public float sprintSpeed = 10f;
    public float walkSpeed = 2f;
    public float crouchSpeed = 3f;

    public float crawlSpeed = 1.5f;
    public float normalHeight = 2f;
    public float crouchHeight = 1f;
    public float crawlHeight = 0.6f;
    public float crouchTransitionSpeed = 10f;

    [Tooltip("Ctrl'ye basıp eğilirken kaç saniye hareket kilitlensin?")]
    public float crouchDelayDuration = 1f;

    [Tooltip("Eğildikten sonra kalkmak veya kalktıktan sonra eğilmek için Ctrl'nin bekleme süresi (Saniye)")]
    public float crouchCooldown = 2f;
    private float crouchCooldownTimer = 0f;

    private float currentSpeed;
    private bool isCrouching = false;
    private bool isWalking = false;

    [HideInInspector] public bool isCrawling = false;
    [HideInInspector] public bool isCrouchToggled = false;
    private float crawlStartTimer = 0f;

    private Vector3 baseCenter;
    private float baseBottom;

    [Header("Dodge (Kaçınma) Ayarları")]
    public float dodgeSpeed = 15f;
    public float dodgeDuration = 0.4f;
    [Tooltip("Shift'e ne kadar kısa basılırsa dodge sayılacak?")]
    public float shiftTapThreshold = 0.25f;

    [HideInInspector] public bool isDodging = false;
    private float dodgeTimer = 0f;
    private bool isShiftPressed = false;
    private float shiftPressTimer = 0f;

    [Header("Zıplama & Fizik")]
    public float jumpHeight = 2f;
    [Range(0.1f, 0.9f)] public float jumpCutMultiplier = 0.5f;
    public float gravity = -19.62f;
    public int maxJumps = 2;
    private int jumpCount;
    private Vector3 velocity;

    // --- YENİ EKLENDİ: PLATFORM MOMENTUM DEĞİŞKENLERİ ---
    [Header("Düşüş Momentum Ayarları")]
    [Tooltip("Düşerken yerçekimi normalin kaç katı etki etsin? (Daha sert ve gerçekçi düşüş)")]
    public float fallMultiplier = 2.5f;
    [Tooltip("Karakterin düşebileceği maksimum dikey hız sınırı")]
    public float terminalVelocity = -30f;

    public Vector3 CurrentVelocity { get { return velocity; } set { velocity = value; } }

    [Header("Zemin Kontrolü")]
    public Transform groundCheck;
    public float groundDistance = 0.4f;
    public LayerMask groundMask;

    [Tooltip("Yere ne kadar mesafe kala iniş animasyonu başlasın?")]
    public float nearGroundDistance = 1.2f;
    private bool isNearGround;
    private bool wasGrounded;

    [Header("İniş Ayarları (Land)")]
    public float landStunDuration = 0.15f;
    private float landStunTimer = 0f;

    [HideInInspector] public bool isGrounded;

    [Header("Kamera Sistemi")]
    public CinemachineFreeLook normalCamera;

    // ========================================================
    // --- YENİ: NİŞAN ALMA (ZOOM VE KAMERA FOV) EKLENTİLERİ ---
    // ========================================================
    [Header("Nişan Alma (Zoom)")]
    public float normalFOV = 40f;
    public float aimFOV = 20f;
    public float zoomSpeed = 10f;
    public GameObject crosshairUI;

    private CharacterController controller;
    private MoveFeel feel;
    private Vector3 spawnPosition;
    private Transform cam;
    private Animator animator;
    [HideInInspector] public bool isZiplining = false;

    // --- YENİ: SAVAŞ SCRİPTİ BAĞLANTISI ---
    private SanchoCombat sanchoCombat;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        spawnPosition = transform.position;
        cam = Camera.main.transform;
        animator = GetComponentInChildren<Animator>();
        // Adım olayını iletir; bazı sahnelerde eksikti ve ayak sesi hiç çalmıyordu
        if (animator != null && animator.GetComponent<CharacterAudioBridge>() == null) animator.gameObject.AddComponent<CharacterAudioBridge>();

        jumpHeight = Mathf.Max(jumpHeight, 2.5f); // atlayışlar kıl payı olmasın
        feel = new MoveFeel(controller, animator != null ? animator.transform : null, "World_Don");
        groundMask = feel.Mask;
        MoveFeel.TuneCamera(normalCamera, transform);

        // Savaş scriptini otomatik bul
        sanchoCombat = GetComponent<SanchoCombat>();

        currentHealth = maxHealth;
        currentStamina = maxStamina; // Stamina full başlasın kanka
        currentSpeed = speed;
        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateSanchoStamina(currentStamina, maxStamina);
        }

        controller.height = normalHeight;
        baseCenter = controller.center;
        baseBottom = baseCenter.y - (controller.height / 2f);

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateSanchoHealth(currentHealth, maxHealth);
        }

        if (crosshairUI != null) crosshairUI.SetActive(false);

        // --- HUD BAŞLANGIÇ EŞİTLEMESİ ---
        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateSanchoHealth(currentHealth, maxHealth);
            HUDManager.Instance.UpdateSanchoPotions(healthPotionCount, slowPotionCount);
        }

        if (normalCamera != null)
        {
            normalCamera.Priority = 10;
            normalCamera.Follow = this.transform;
            normalCamera.LookAt = this.transform;
            normalCamera.PreviousStateIsValid = false;
            normalCamera.m_Lens.FieldOfView = normalFOV;
        }
    }

    void Update()
    {
        // === PAUSE PANEL KORUMASI: OYUN DURDUĞUNDA HAREKET MATEMATİĞİNİ KESER ===
        if (Time.timeScale == 0f) return;

        // === BUGFIX 1: SANCHO KİLİT ŞALTERİ ===
        if (currentHealth <= 0) return;

        // === STAMINA DOLMA MEKANİZMASI ===
        if (staminaRegenTimer > 0f)
        {
            staminaRegenTimer -= Time.deltaTime;
        }
        else if (currentStamina < maxStamina)
        {
            currentStamina += staminaRegenRate * Time.deltaTime;
            currentStamina = Mathf.Clamp(currentStamina, 0f, maxStamina);
            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.UpdateSanchoStamina(currentStamina, maxStamina);
            }
        }

        // --- OK SAYISINI DATADAN EŞZAMANLI ÇEK KANKA ---
        if (sanchoData != null)
        {
            arrowCount = sanchoData.arrowCount;
        }

        // ========================================================
        // --- YENİ: SAVAŞ DURUMLARINI OKU ---
        // ========================================================
        bool isAttacking = false;
        bool isAiming = false;
        if (sanchoCombat != null)
        {
            isAttacking = sanchoCombat.isAttacking;
            isAiming = sanchoCombat.isAiming;
        }

        if (activePlatform != null)
        {
            Vector3 newGlobalPlatformPoint = activePlatform.TransformPoint(activeLocalPlatformPoint);
            Vector3 moveDiff = newGlobalPlatformPoint - activeGlobalPlatformPoint;

            if (moveDiff.magnitude > 0.0001f)
            {
                controller.Move(moveDiff);
            }

            Quaternion newGlobalPlatformRotation = activePlatform.rotation * activeLocalPlatformRotation;
            Quaternion rotationDiff = newGlobalPlatformRotation * Quaternion.Inverse(activeGlobalPlatformRotation);

            rotationDiff.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 0.001f)
            {
                transform.Rotate(axis, angle, Space.World);
            }

            activeGlobalPlatformPoint = transform.position;
            activeGlobalPlatformRotation = transform.rotation;
            activeLocalPlatformPoint = activePlatform.InverseTransformPoint(transform.position);
            activeLocalPlatformRotation = Quaternion.Inverse(activePlatform.rotation) * transform.rotation;
        }

        RaycastHit platformHit;
        if (Physics.Raycast(groundCheck.position, Vector3.down, out platformHit, 1.5f, groundMask, QueryTriggerInteraction.Ignore))
        {
            Transform hitTransform = null;

            MovingColliders mc = platformHit.collider.GetComponent<MovingColliders>();
            if (mc == null) mc = platformHit.collider.GetComponentInParent<MovingColliders>();
            if (mc != null) hitTransform = platformHit.collider.transform;

            MovingIllusionPlatform mip = platformHit.collider.GetComponent<MovingIllusionPlatform>();
            if (mip == null) mip = platformHit.collider.GetComponentInParent<MovingIllusionPlatform>();
            if (mip != null) hitTransform = mip.movingBody;

            if (hitTransform != null)
            {
                if (activePlatform != hitTransform)
                {
                    activePlatform = hitTransform;
                    activeGlobalPlatformPoint = transform.position;
                    activeGlobalPlatformRotation = transform.rotation;
                    activeLocalPlatformPoint = activePlatform.InverseTransformPoint(transform.position);
                    activeLocalPlatformRotation = Quaternion.Inverse(activePlatform.rotation) * transform.rotation;
                }
            }
            else { activePlatform = null; }
        }
        else { activePlatform = null; }

        if (iFrames > 0)
        {
            iFrames -= Time.deltaTime;
        }

        if (isControlled && Input.GetKeyDown(healKey))
        {
            UseHealthPotion();
        }

        if (isControlled && Input.GetKeyDown(slowTimeKey))
        {
            UseSlowPotion();
        }

        if (isZiplining && isControlled && Input.GetButtonDown("Jump"))
        {
            isZiplining = false;
            velocity.y = MoveFeel.JumpSpeed(jumpHeight);
            jumpCount = 1;
            feel.Jumped();

            // --- SES ENTEGRASYONU (SANCHO ZIPLAMA SESİNE BAĞLANDI) ---
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.sanchoJumpSound, transform.position);

            if (animator != null) animator.SetTrigger("Jump");
        }

        if (landStunTimer > 0)
        {
            landStunTimer -= Time.deltaTime;
        }

        if (crawlStartTimer > 0)
        {
            crawlStartTimer -= Time.deltaTime;
        }

        if (crouchCooldownTimer > 0)
        {
            crouchCooldownTimer -= Time.deltaTime;
        }

        // Dodge Atarken veya SAVAŞIRKEN Shift iptal
        if (isControlled && !isDrinking && !isRepairing && !isZiplining && !isHoldingBox && !isDodging && !isCrouchToggled && !isAttacking && !isAiming)
        {
            if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            {
                isShiftPressed = true;
                shiftPressTimer = 0f;
            }

            if (isShiftPressed)
            {
                shiftPressTimer += Time.deltaTime;

                if (Input.GetKeyUp(KeyCode.LeftShift) || Input.GetKeyUp(KeyCode.RightShift))
                {
                    isShiftPressed = false;

                    if (shiftPressTimer <= shiftTapThreshold && isGrounded && landStunTimer <= 0f)
                    {
                        isDodging = true;
                        dodgeTimer = dodgeDuration;

                        // --- SES ENTEGRASYONU ---
                        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.dodgeSound, transform.position);

                        if (animator != null) animator.SetTrigger("Dodge");
                    }
                }
            }
        }
        else if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift))
        {
            isShiftPressed = false;
            shiftPressTimer = 0f;
        }

        // Dodge atarken veya SAVAŞIRKEN sürünme tetiklenmesin
        if (!isZiplining && !isHoldingBox && !isDrinking && !isRepairing && !isDodging && !isAttacking && !isAiming)
        {
            if (isControlled && (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)))
            {
                if (isGrounded && crouchCooldownTimer <= 0f)
                {
                    isCrouchToggled = !isCrouchToggled;
                    crouchCooldownTimer = crouchCooldown;

                    if (isCrouchToggled)
                    {
                        crawlStartTimer = crouchDelayDuration;
                        if (animator != null) animator.SetTrigger("CrawlStart");
                    }
                    else
                    {
                        crawlStartTimer = 0f;
                    }
                }
            }

            if (isCrouchToggled)
            {
                if (crawlStartTimer > 0f)
                {
                    isCrouching = true;
                    isCrawling = false;
                }
                else
                {
                    isCrouching = false;
                    isCrawling = true;
                }
            }
            else
            {
                isCrouching = false;
                isCrawling = false;
            }

            if (isControlled && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)))
            {
                isWalking = true;
            }
            else
            {
                isWalking = false;
            }

            if (isCrawling) currentSpeed = crawlSpeed;
            else if (isCrouching) currentSpeed = crouchSpeed;
            else if (isWalking) currentSpeed = walkSpeed;
            else if (feel.KeepSprint(isControlled && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) && !isCrouchToggled)) currentSpeed = sprintSpeed;
            else currentSpeed = speed;

            if (DonMovement.isTimePotionActive)
            {
                currentSpeed = currentSpeed * 1.5f;
            }

            float targetHeight = isCrawling ? crawlHeight : (isCrouching ? crouchHeight : normalHeight);
            controller.height = Mathf.Lerp(controller.height, targetHeight, Time.deltaTime * crouchTransitionSpeed);

            controller.center = new Vector3(baseCenter.x, baseBottom + (controller.height / 2f), baseCenter.z);
        }
        else
        {
            isCrouching = false;
            isCrawling = false;
            isWalking = false;
        }

        wasGrounded = isGrounded;
        float impact = velocity.y;
        isGrounded = feel.CheckGround(velocity.y);

        if (!isGrounded && velocity.y < 0)
        {
            isNearGround = Physics.Raycast(groundCheck.position, Vector3.down, nearGroundDistance, groundMask, QueryTriggerInteraction.Ignore);
        }
        else
        {
            isNearGround = isGrounded;
        }

        if (!wasGrounded && isGrounded && !isZiplining && iFrames <= 0)
        {
            // --- SES ENTEGRASYONU ---
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.landSound, transform.position);
            Vfx.Dust(groundCheck.position, 0.4f, 7);

            if (animator != null) animator.SetTrigger("Land");
            feel.Landed(impact);
        }

        if (isZiplining)
        {
            velocity.y = 0f;
            jumpCount = 0;
            isGrounded = false;
            isNearGround = false;
        }
        else
        {
            if (isGrounded && velocity.y <= 0.5f) // tepe noktasında inince de zıplama hakkı dönsün (CheckGround ile aynı sınır)
            {
                velocity = new Vector3(0f, -2f, 0f); // merdivene yapışmayı MoveFeel yapıyor
                jumpCount = 0;
                if (animator != null) animator.ResetTrigger("Jump");
            }
            else if (!isGrounded && jumpCount == 0)
            {
                if (wasGrounded && velocity.y < 0f) velocity.y = 0f; // kenardan çıkınca taş gibi düşmesin
                if (!feel.CanGroundJump) jumpCount = maxJumps;
            }
        }

        float horizontal = 0f;
        if (isControlled && !isDrinking && !isRepairing && crawlStartTimer <= 0f && !isAttacking)
        {
            if (!isAiming)
            {
                horizontal = Input.GetAxisRaw("Horizontal");
            }
        }
        float vertical = (isControlled && !isDrinking && !isRepairing && crawlStartTimer <= 0f && !isAttacking) ? Input.GetAxisRaw("Vertical") : 0f;
        Vector3 inputDir = new Vector3(horizontal, 0f, vertical).normalized;

        // Kamera nereye bakıyorsa ileri orası
        {
            referenceYaw = cam.eulerAngles.y;
        }

        float animSpeed = 0f;

        if (isZiplining || isDrinking || isRepairing)
        {
            animSpeed = 0f;
        }
        else if (isDodging)
        {
            dodgeTimer -= Time.deltaTime;
            if (dodgeTimer <= 0)
            {
                isDodging = false;
            }
            else
            {
                if (controller.enabled) controller.Move(transform.forward * dodgeSpeed * Time.deltaTime);
            }
        }
        else if (isAttacking)
        {
            animSpeed = 0f;
            float yawCamera = cam.eulerAngles.y;
            if (!isHoldingBox) transform.rotation = Quaternion.Euler(0, yawCamera, 0);
            referenceYaw = yawCamera;
        }
        else
        {
            if (!isAiming)
            {
                if (inputDir.magnitude >= 0.1f)
                {
                    if (landStunTimer > 0)
                    {
                        animSpeed = 0f;
                    }
                    else
                    {
                        animSpeed = currentSpeed;
                        float targetAngle = Mathf.Atan2(inputDir.x, inputDir.z) * Mathf.Rad2Deg + referenceYaw;

                        if (!isHoldingBox)
                        {
                            float angle = Mathf.SmoothDampAngle(transform.eulerAngles.y, targetAngle, ref turnSmoothVelocity, turnSmoothTime);
                            transform.rotation = Quaternion.Euler(0f, angle, 0f);
                        }

                        Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;
                        feel.Wish(moveDir.normalized * currentSpeed);
                    }
                }
            }
            else
            {
                Vector3 camToPlayer = transform.position - cam.position;
                camToPlayer.y = 0f;
                camToPlayer.Normalize();

                float trueYaw = Mathf.Atan2(camToPlayer.x, camToPlayer.z) * Mathf.Rad2Deg;

                if (!isHoldingBox) transform.rotation = Quaternion.Euler(0, trueYaw, 0);
                referenceYaw = trueYaw;

                if (inputDir.magnitude >= 0.1f && landStunTimer <= 0)
                {
                    animSpeed = currentSpeed * 0.6f;

                    float targetAngle = Mathf.Atan2(horizontal, vertical) * Mathf.Rad2Deg + trueYaw;
                    Vector3 moveDir = Quaternion.Euler(0f, targetAngle, 0f) * Vector3.forward;

                    feel.Wish(moveDir.normalized * (currentSpeed * 0.6f));
                }
            }
        }

        // ==============================================================================
        // === KUTU İTME SES ENTEGRASYONU (GÜNCELLENDİ: 1s MÜHÜRLÜ RİTMİK SES) ===
        // ==============================================================================
        float boxInputX = Input.GetAxisRaw("Horizontal");
        float boxInputZ = Input.GetAxisRaw("Vertical");
        bool isMovingInputForBox = (Mathf.Abs(boxInputX) > 0.1f || Mathf.Abs(boxInputZ) > 0.1f);

        if (isHoldingBox && isGrounded && isMovingInputForBox)
        {
            if (AudioManager.Instance != null)
            {
                // AudioManager kendi içindeki 1.0s saniyelik mühürle sesi pürüzsüz ritmle çalacak kanka!
                AudioManager.Instance.PlayBoxPushSound(transform.position);
            }
        }

        if (animator != null)
        {
            animator.SetFloat("Speed", animSpeed, 0.1f, Time.deltaTime);
            animator.SetBool("isGrounded", isGrounded);
            animator.SetBool("isNearGround", isNearGround);
            animator.SetFloat("VerticalVelocity", velocity.y);
            animator.SetBool("isZiplining", isZiplining);

            animator.SetBool("isCrawling", isCrawling);
            animator.SetBool("isDodging", isDodging);

            animator.SetBool("isAiming", isAiming);
            if (isAiming) animator.SetFloat("AimSpeed", vertical, 0.1f, Time.deltaTime);

            animator.SetBool("isHoldingBox", isHoldingBox);
            if (isHoldingBox)
            {
                animator.SetFloat("PushPull", vertical, 0.1f, Time.deltaTime);
            }

            animator.SetBool("isRepairing", isRepairing);
        }

        // === IDLE / DURMA KONTROLÜ (SANCHO DURDUĞUNDA ADIM SESİNİ SIFIRLAR) ===
        float rawH = Input.GetAxisRaw("Horizontal");
        float rawV = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(rawH) < 0.05f && Mathf.Abs(rawV) < 0.05f)
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopFootsteps();
            }
        }

        bool wantsJump = isControlled && feel.WantsJump(Input.GetButtonDown("Jump")) && jumpCount < maxJumps && !isDodging && !isZiplining && !isDrinking && currentHealth > 0;
        // Zıplama; saldırıyı keser, eğilmeden kaldırır. Tuşa basınca tepki gelsin.
        if (wantsJump && isCrouchToggled) isCrouchToggled = CeilingAbove();
        if (wantsJump && !isCrouchToggled && !isHoldingBox && !isRepairing)
        {
            if (isAttacking) { sanchoCombat.isAttacking = false; if (animator != null) animator.SetBool("isAttacking", false); }
            velocity = new Vector3(0f, MoveFeel.JumpSpeed(jumpHeight), 0f);
            jumpCount++;
            feel.Jumped();

            // --- SES ENTEGRASYONU (SANCHO OK ZIPLAMA SESİNE BAĞLANDI) ---
            if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.sanchoJumpSound, transform.position);

            if (animator != null) animator.SetTrigger("Jump");
        }

        if (isControlled && Input.GetButtonUp("Jump") && velocity.y > 0f && !feel.Flung && !isZiplining)
        {
            velocity.y *= jumpCutMultiplier;
        }

        if (isDodging || isZiplining || currentHealth <= 0) feel.Stop();
        if (!isZiplining) feel.Move(ref velocity, Time.deltaTime);
        feel.Animate(Time.deltaTime);
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (feel != null) feel.OnHit(hit);
    }

    // ==============================================================================
    // === EN NET VE KARARLI ADIM SESİ RADARI ===
    // ==============================================================================
    public void PlayFootstepSound()
    {
        // 1. Klavye Tuş Kontrolü (W, A, S, D basılıyor mu?)
        float inputX = Input.GetAxisRaw("Horizontal");
        float inputZ = Input.GetAxisRaw("Vertical");
        bool isMovingInput = (Mathf.Abs(inputX) > 0.05f || Mathf.Abs(inputZ) > 0.05f);

        // 2. Karakterin Gerçek Fiziksel Hızı (W'dan elini çektiğin an hız 0.0f olur)
        bool isPhysicallyMoving = controller != null && controller.velocity.magnitude > 0.1f;

        // EĞER HAVADA DEĞİLSEK VE (TUŞA BASILIYORSA VEYA KARAKTER HAREKET EDİYORSA) SES ÇAL!
        // W'dan elini çektiğin an isMovingInput false olur, velocity de 0'a düşer ve ses ANINDA KESİLİR.
        if (!isGrounded || (!isMovingInput && !isPhysicallyMoving))
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.StopFootsteps();
            }
            return;
        }

        RaycastHit hit;
        if (Physics.Raycast(groundCheck.position, Vector3.down, out hit, 1f, groundMask, QueryTriggerInteraction.Ignore))
        {
            string hitTag = hit.collider.gameObject.tag;

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayFootstep(hitTag, transform.position);
            }
        }
    }

    void OnEnable()
    {
        if (feel != null && currentHealth <= 0f) StartCoroutine(SanchoRespawnRoutine()); // ölürken kapanan karakter doğmadan kalmasın
        turnSmoothVelocity = 0f;
        if (Camera.main != null) referenceYaw = Camera.main.transform.eulerAngles.y;

        activePlatform = null;

        if (normalCamera != null)
        {
            normalCamera.Follow = this.transform;
            normalCamera.LookAt = this.transform;
            normalCamera.PreviousStateIsValid = false;
        }
    }

    void OnDisable()
    {
        // Karakter devre dışı kaldığında döngüsel ses devam etmesin kanka
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSound();
        }
    }

    private bool CeilingAbove() => Physics.SphereCast(transform.position, 0.3f, Vector3.up, out _, 0.9f, feel.Mask, QueryTriggerInteraction.Ignore);

    public void ExternalJump(float bounceHeight)
    {
        velocity.y = feel.Fling(bounceHeight);
        jumpCount = 1;

        // --- SES ENTEGRASYONU (SANCHO ZIPLAMA SESİNE BAĞLANDI) ---
        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.sanchoJumpSound, transform.position);

        if (animator != null) animator.SetTrigger("Jump");
    }

    public void TakeDamage(float damageAmount)
    {
        if (currentHealth <= 0) return;

        bool fatal = damageAmount >= 9000f; // boşluk: hasar sonrası dokunulmazlık veya kalkan kurtarmaz, yoksa haritanın altına düşüp kalıyor
        if (iFrames > 0 && !fatal) return;

        currentHealth -= damageAmount;

        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateSanchoHealth(currentHealth, maxHealth);
        }

        iFrames = 0.8f;
        isDodging = false;

        HitFeedback.Play(transform, currentHealth / maxHealth);

        // --- GÜNCELLENDİ: AKILLI HASAR VE ÖLÜM SES SİSTEMİ BAĞLANTISI ---
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayCharacterDamageOrDeath("Sancho", currentHealth, transform.position);
        }

        if (animator != null && currentHealth > 0) animator.SetTrigger("Damage");

        Debug.Log("🩸 Sancho HASAR ALDI! Kalan Can: " + currentHealth);

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    void Die()
    {
        Debug.Log($"💀 {gameObject.name} ÖLDÜ! Tüm animasyonlar temizlenip ölüm zorla oynatılıyor...");

        isControlled = false;
        velocity = Vector3.zero;

        if (animator != null)
        {
            animator.ResetTrigger("Jump");
            animator.ResetTrigger("Damage");
            animator.ResetTrigger("Land");
            animator.ResetTrigger("RepairStart");

            animator.SetBool("isWalking", false);
            animator.SetBool("isAiming", false);
            animator.SetBool("isDodging", false);
            animator.SetBool("isHoldingBox", false);
            animator.SetBool("isRepairing", false);

            animator.SetTrigger("Death");
        }

        StartCoroutine(SanchoRespawnRoutine());
    }

    private IEnumerator SanchoRespawnRoutine()
    {
        isControlled = false;

        CombatAreaTrigger.ResetAllCombatArenas();

        Debug.Log("💀 Sancho Öldü! Ölüm animasyonu oynuyor, 2 saniye bekleniyor...");

        yield return new WaitForSeconds(2f);

        Debug.Log("🔄 2 saniye bitti, Sancho için checkpoint sıfırlamaları yapılıyor...");

        isDrinking = false;
        isRepairing = false;
        isHoldingBox = false;
        isDodging = false;

        if (CheckpointManager.Instance != null)
        {
            CheckpointManager.Instance.RespawnResetStats();
            currentHealth = sanchoData != null ? sanchoData.currentHealth : maxHealth;
        }
        else
        {
            currentHealth = maxHealth;
        }

        if (DualRealityManager.Instance != null)
        {
            DualRealityManager.Instance.ResetAllHealth();
        }

        velocity = Vector3.zero;

        Vector3 respawnPos = CheckpointManager.Instance != null ? CheckpointManager.Instance.GetLastCheckpoint() : spawnPosition;
        if (TwinRoom.Instance != null) respawnPos = TwinRoom.Instance.SanchoSpawn;

        controller.enabled = false;
        transform.position = respawnPos;
        controller.Move(Vector3.zero);
        controller.enabled = true;

        velocity = Vector3.zero;

        if (animator != null)
        {
            animator.Play("Locomotion", 0, 0f);
            animator.SetBool("isWalking", false);
        }

        isControlled = true;

        if (CheckpointManager.Instance != null)
        {
            CheckpointManager.Instance.UpdateAllUI();
        }
    }

    public void UseHealthPotion()
    {
        if (!isGrounded || isDrinking || isZiplining || isHoldingBox || isRepairing || isDodging) return;

        if (healthPotionCount > 0 && currentHealth < maxHealth)
        {
            StartCoroutine(DrinkPotionRoutine(true));
        }
        else if (currentHealth >= maxHealth)
        {
            // UI Bildirimi Çağrılıyor
            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ShowWarning("Health Already Full");
            }
        }
        else
        {
            // İksir bittiğinde de uyarı vermek istersen:
            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.ShowWarning("No Health Potion");
            }
        }
    }

    public void UseSlowPotion()
    {
        if (!isGrounded || isDrinking || isZiplining || isHoldingBox || isRepairing || isDodging) return;

        if (slowPotionCount > 0 && !DonMovement.isTimePotionActive)
        {
            StartCoroutine(DrinkPotionRoutine(false));
        }
        else if (DonMovement.isTimePotionActive)
        {
            Debug.Log("Zaman zaten yavaş kanka!");
        }
        else
        {
            Debug.Log("Hiç zaman iksirin kalmamış!");
        }
    }

    private System.Collections.IEnumerator DrinkPotionRoutine(bool isHealthPotion)
    {
        isDrinking = true;

        velocity.x = 0f;
        velocity.z = 0f;

        if (animator != null) animator.SetTrigger("DrinkPotion");

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.drinkPotionSound, transform.position);

        yield return new WaitForSeconds(2f);

        if (isHealthPotion)
        {
            healthPotionCount--;
            currentHealth += healthPotionHealAmount;
            if (currentHealth > maxHealth) currentHealth = maxHealth;

            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.UpdateSanchoHealth(currentHealth, maxHealth);
                HUDManager.Instance.UpdateSanchoPotions(healthPotionCount, slowPotionCount);
            }

            Debug.Log("💚 İksir İçildi! Yeni Can: " + currentHealth + " | Kalan İksir: " + healthPotionCount);
        }
        else
        {
            slowPotionCount--;

            if (HUDManager.Instance != null)
            {
                HUDManager.Instance.UpdateSanchoPotions(healthPotionCount, slowPotionCount);
            }

            (DualRealityManager.Instance != null ? (MonoBehaviour)DualRealityManager.Instance : this).StartCoroutine(SlowTimeRoutine());
            Debug.Log("⏳ Sancho Zaman İksiri İçti! Kalan İksir: " + slowPotionCount);
        }

        isDrinking = false;
    }

    private System.Collections.IEnumerator SlowTimeRoutine()
    {
        DonMovement.isTimePotionActive = true;
        Time.timeScale = slowTimeAmount;
        Time.fixedDeltaTime = 0.02f * Time.timeScale;

        yield return new WaitForSecondsRealtime(slowTimeDuration);

        DonMovement.isTimePotionActive = false;

        if (!Input.GetMouseButton(1))
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        Debug.Log("⏳ Zaman normale döndü!");
    }

    public void StartRepairing()
    {
        if (!isGrounded || isRepairing || isDrinking || isZiplining || isHoldingBox || isDodging) return;

        isRepairing = true;

        velocity.x = 0f;
        velocity.z = 0f;

        if (AudioManager.Instance != null) AudioManager.Instance.PlaySound(AudioManager.Instance.leverSound, transform.position);

        if (animator != null)
        {
            animator.SetTrigger("RepairStart");
            animator.SetBool("isRepairing", true);
        }

        Debug.Log("🔧 Sancho tamir etmeye başladı!");
    }

    public void StopRepairing()
    {
        if (!isRepairing) return;

        isRepairing = false;

        if (animator != null)
        {
            animator.SetBool("isRepairing", false);
        }

        Debug.Log("✅ Sancho tamiri bitirdi (veya bıraktı)!");
    }

    public void UseStamina(float amount)
    {
        currentStamina -= amount;
        if (currentStamina < 0f) currentStamina = 0f;
        staminaRegenTimer = staminaRegenDelay;
        if (HUDManager.Instance != null)
        {
            HUDManager.Instance.UpdateSanchoStamina(currentStamina, maxStamina);
        }
    }

    public void ResetCharacterStates()
    {
        if (isGrounded)
        {
            velocity = Vector3.zero;
        }
        currentSpeed = speed;

        isDrinking = false;
        isRepairing = false;
        isHoldingBox = false;
        isDodging = false;
        isCrawling = false;
        isCrouchToggled = false;
        isZiplining = false;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopLoopingSound();
        }

        if (sanchoCombat != null)
        {
            sanchoCombat.isAttacking = false;
            sanchoCombat.isAiming = false;
        }

        if (animator != null)
        {
            animator.SetBool("isAttacking", false);
            animator.SetBool("isAiming", false);
            animator.SetBool("isHoldingBox", false);
            animator.SetBool("isRepairing", false);
            animator.SetFloat("Speed", 0f);

            animator.ResetTrigger("Attack1");
            animator.ResetTrigger("Attack2");
            animator.ResetTrigger("Damage");
            animator.ResetTrigger("FireArrow");
        }
    }
}