using UnityEngine;
using Cinemachine;

public class LevelSwitchManager : MonoBehaviour
{
    [Header("Sahnedeki Karakterler")]
    public DonMovement donMovement;
    public SanchoMovement sanchoMovement;

    [Header("Kameralar")]
    public CinemachineFreeLook donCamera;
    public CinemachineFreeLook sanchoCamera;

    [Header("Ayarlar")]
    public bool startWithDon = true;

    void Awake()
    {
        // Karakterler kendi kameralarÄ±nÄ± kullansÄ±n (niÅŸan ve yÃ¶n doÄŸru Ã§alÄ±ÅŸsÄ±n)
        if (donCamera != null) donMovement.normalCamera = donCamera;
        if (sanchoCamera != null)
        {
            sanchoMovement.normalCamera = sanchoCamera;
            SanchoCombat bow = sanchoMovement.GetComponent<SanchoCombat>();
            if (bow != null) bow.normalCamera = sanchoCamera;
        }
        donMovement.isControlled = startWithDon;
        sanchoMovement.isControlled = !startWithDon;
    }

    System.Collections.IEnumerator Start()
    {
        yield return null; // karakterlerin Start'Ä± kamera Ã¶nceliÄŸini deÄŸiÅŸtiriyor
        SwitchCharacter(startWithDon);
    }

    void Update()
    {
        // TAB tuþuna basýldýðýnda kontrolü diðerine devret
        if (Input.GetKeyDown(KeyCode.Tab) && Time.timeScale > 0f && (donMovement.isControlled || sanchoMovement.isControlled))
        {
            SwitchCharacter(!donMovement.isControlled);
        }
    }

    private void SwitchCharacter(bool switchToDon)
    {
        if (HUDManager.Instance != null) HUDManager.Instance.SwitchHUD(switchToDon);
        GameAudio.PlayUI("switch_world", 0.45f);

        if (switchToDon)
        {
            donMovement.isControlled = true;
            sanchoMovement.isControlled = false;

            // Kamera Don Kiþot'a uçar
            if (donCamera != null) donCamera.Priority = 10;
            if (sanchoCamera != null) sanchoCamera.Priority = 0;
        }
        else
        {
            sanchoMovement.isControlled = true;
            donMovement.isControlled = false;

            // Kamera Sancho'ya uçar
            if (sanchoCamera != null) sanchoCamera.Priority = 10;
            if (donCamera != null) donCamera.Priority = 0;
        }
    }
}