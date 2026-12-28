using UnityEngine;

public class BreakableIllusionPlatform : MonoBehaviour
{
    [Header("--- Level Designer Ayarlarý ---")]
    public float breakTime = 2f;
    public bool respawnAfterBreak = true;
    public float respawnTime = 3f;

    [Header("--- Görseller ---")]
    public GameObject solidModel;
    public GameObject ghostModel;
    public ParticleSystem breakEffect;

    private bool isBroken = false;
    private bool isBreaking = false; // YENÝ: Platform tetiklendi mi? (Geri dönüþü yok)
    private float currentBreakTimer = 0f;
    private float currentRespawnTimer = 0f;
    private bool currentlyDonActive = true;

    void Start()
    {
        breakTime = Mathf.Max(breakTime, 1.4f); // inince ziplamaya vakit kalsin (bazilari 0.5 sn idi)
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

        // YENÝ: Kýrýlma süreci baþladýysa, karakter üstünde olmasa bile sayacý artýr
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
        // Don platforma deðdiðinde ve platform henüz kýrýlma sürecine girmemiþse
        if (other.CompareTag("Player") && currentlyDonActive && !isBroken && !isBreaking)
        {
            GameAudio.Play("platform_crack", transform.position, 0.7f);
            isBreaking = true; // Süreci baþlat, artýk durdurulamaz!
        }
    }

    // DÝKKAT: OnTriggerExit fonksiyonunu TAMAMEN SÝLDÝK. 
    // Artýk platformdan inmesi sayacý sýfýrlamayacak.

    public void UpdatePerception(bool isDonActive)
    {
        currentlyDonActive = isDonActive;

        if (isBroken) return;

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

    void BreakPlatform()
    {
        GameAudio.Play("platform_break", transform.position, 0.8f);
        Vfx.Dust(transform.position, 1f, 12);
        isBroken = true;
        isBreaking = false; // Kýrýlma süreci tamamlandý

        if (solidModel != null) solidModel.SetActive(false);
        if (ghostModel != null) ghostModel.SetActive(false);

        if (breakEffect != null) breakEffect.Play();

        currentRespawnTimer = 0f;
        currentBreakTimer = 0f;
    }

    void ResetPlatform()
    {
        isBroken = false;
        isBreaking = false; // Yeniden doðduðunda tehlike sýfýrlanýr
        currentBreakTimer = 0f;
        UpdatePerception(currentlyDonActive);
    }
}