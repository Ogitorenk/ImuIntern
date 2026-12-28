using UnityEngine;

public class BreakablePlatform : MonoBehaviour
{
    // Hangi karakterlerin durabileceğini seçmek için enum tanımı
    public enum PlatformAccessibility { OnlyDon, Both }

    [Header("--- Level Designer Ayarları ---")]
    public PlatformAccessibility accessibility = PlatformAccessibility.OnlyDon; // Varsayılan olarak Sadece Don
    public float breakTime = 2f;
    public bool respawnAfterBreak = true;
    public float respawnTime = 3f;

    [Header("--- Görseller ---")]
    public GameObject solidModel;
    public GameObject ghostModel;
    public ParticleSystem breakEffect;

    private readonly System.Collections.Generic.List<GameObject> cracks = new System.Collections.Generic.List<GameObject>();
    private bool isBroken = false;
    private bool isBreaking = false; 
    private float currentBreakTimer = 0f;
    private float currentRespawnTimer = 0f;
    private bool currentlyDonActive = true;

    void Start()
    {
        breakTime = Mathf.Max(breakTime, 1.4f); // inince ziplamaya vakit kalsin (bazilari 0.5 sn idi)
        // Çatlak süsleri çarpışmasın (karakter aralarına sıkışıyordu), dal kırılınca da havada kalmasın
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("Crack"))
            {
                cracks.Add(t.gameObject);
                foreach (Collider c in t.GetComponents<Collider>()) c.enabled = false;
            }
        if (DualRealityManager.Instance != null)
        {
            UpdatePerception(DualRealityManager.Instance.isDonActive);
        }
    }

    void Update()
    {
        if (isBroken)
        {
            if (respawnAfterBreak)
            {
                currentRespawnTimer += Time.deltaTime;
                if (currentRespawnTimer >= respawnTime && !PlayerInside())
                {
                    ResetPlatform();
                }
            }
            return;
        }

        if (isBreaking)
        {
            currentBreakTimer += Time.deltaTime;

            if (currentBreakTimer >= breakTime)
            {
                BreakPlatform();
            }
        }
    }

    // Oyuncunun ustunde yeniden dogup icine hapsetmesin
    private bool PlayerInside()
    {
        Collider c = GetComponent<Collider>();
        if (c == null) return false;
        Bounds b = c.bounds;
        return Physics.CheckBox(b.center + Vector3.down * 0.5f, b.extents + new Vector3(0.3f, 0.8f, 0.3f), Quaternion.identity, LayerMask.GetMask("Player_Don", "Player_Sancho"), QueryTriggerInteraction.Ignore);
    }

    private void OnTriggerEnter(Collider other)
    {
        // Karakterin tag kontrolü (Sancho'nun tag'inin de "Player" olduğunu veya doğru tag'e sahip olduğunu varsayıyorum)
        if (other.CompareTag("Player") && !isBroken && !isBreaking)
        {
            // Eğer "Both" seçiliyse her iki karakter de kırılmayı tetikler
            // Eğer "OnlyDon" seçiliyse sadece Don aktifken tetiklenir
            if (accessibility == PlatformAccessibility.Both || (accessibility == PlatformAccessibility.OnlyDon && currentlyDonActive))
            {
                GameAudio.Play("platform_crack", transform.position, 0.7f);
                isBreaking = true; 
            }
        }
    }

    public void UpdatePerception(bool isDonActive)
    {
        currentlyDonActive = isDonActive;

        if (isBroken) return;

        // --- GÖRSEL GÜNCELLEME ---
        // Eğer platform her ikisine de açıksa ("Both"), her iki gerçeklikte de katı (solid) görünmeli.
        if (accessibility == PlatformAccessibility.Both)
        {
            if (solidModel != null) solidModel.SetActive(true);
            if (ghostModel != null) ghostModel.SetActive(false);

            // "Both" durumunda hangi katmanda kalacağı projenizin fizik matrisine bağlıdır. 
            // Eğer "Default" katmanı her iki karakterle de çarpışıyorsa Default yapabilirsin.
            // Veya her iki karakterin de basabilmesi için "World_Don" katmanında bırakabilirsin (Eğer Sancho da bu katmana basabiliyorsa)
            gameObject.layer = LayerMask.NameToLayer("Default"); 
        }
        else // Eğer sadece Don basabiliyorsa ("OnlyDon") eski illüzyon mantığı aynen çalışır
        {
            if (isDonActive)
            {
                if (solidModel != null) solidModel.SetActive(true);
                if (ghostModel != null) ghostModel.SetActive(false);

                gameObject.layer = LayerMask.NameToLayer("World_Don");
            }
            else
            {
                if (solidModel != null) solidModel.SetActive(false);
                if (ghostModel != null) ghostModel.SetActive(true);

                gameObject.layer = LayerMask.NameToLayer("World_Sancho");
            }
        }
    }

    void BreakPlatform()
    {
        GameAudio.Play("platform_break", transform.position, 0.8f);
        Vfx.Dust(transform.position, 1f, 12);
        isBroken = true;
        isBreaking = false; 

        if (solidModel != null) solidModel.SetActive(false);
        if (ghostModel != null) ghostModel.SetActive(false);

        foreach (GameObject c in cracks) c.SetActive(false);
        if (breakEffect != null) breakEffect.Play();

        currentRespawnTimer = 0f;
        currentBreakTimer = 0f;
    }

    void ResetPlatform()
    {
        isBroken = false;
        isBreaking = false; 
        currentBreakTimer = 0f;
        foreach (GameObject c in cracks) c.SetActive(true);
        if (breakEffect != null)
        {
            breakEffect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        UpdatePerception(currentlyDonActive);
    }
}