using System.Collections;
using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>İpe tırmanma sinematiği. Odanın çıkışında ve geri dönülen bölümde kullanılır.</summary>
public class RopeClimb : MonoBehaviour
{
    /// <summary>Sahnede "ReturnRope" adlı ip varsa ve oyuncu ipten geldiyse, tırmanarak giriş oynar.</summary>
    public static bool arriving;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        arriving = false;
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    private static void OnLoaded(Scene s, LoadSceneMode m)
    {
        if (!arriving) return;
        GameObject rope = GameObject.Find("ReturnRope");
        if (rope == null) { if (s.name != "LoadingScene") arriving = false; return; }
        arriving = false;
        rope.AddComponent<RopeClimb>();
    }

    private IEnumerator Start()
    {
        // Kayıt sistemi karakterleri yerine koysun
        yield return new WaitForEndOfFrame();
        yield return null;
        DonMovement don = FindObjectOfType<DonMovement>(true);
        SanchoMovement sancho = FindObjectOfType<SanchoMovement>(true);
        yield return new WaitForSeconds(0.8f); // yükleme ekranı açılsın
        float ledge = transform.position.y;
        yield return Play(this, don, sancho, transform.position, ledge - 6.5f, ledge - 0.4f, transform.forward, 4.2f, false);
    }

    /// <param name="forward">Karakterlerin baktığı yön (ipe / duvara doğru)</param>
    public static IEnumerator Play(MonoBehaviour host, DonMovement don, SanchoMovement sancho, Vector3 ropeTop, float fromY, float toY, Vector3 forward, float seconds, bool leaving)
    {
        Camera cam = Camera.main;
        CinemachineBrain brain = cam.GetComponent<CinemachineBrain>();
        if (brain != null) brain.enabled = false;
        bool donWas = don.isControlled, sanchoWas = sancho.isControlled;
        don.isControlled = sancho.isControlled = false;
        if (DualRealityManager.Instance != null) DualRealityManager.Instance.canSwitch = false;

        CinematicOverlay overlay = CinematicOverlay.Create();
        overlay.ShowBars(true);
        overlay.Say(leaving ? "<b>Sancho:</b> Hold tight, master! Do not look down!" : "<b>Don Quixote:</b> A true knight... never... tires! *huff*");

        ClimbPose top = Dummy(don.GetComponentInChildren<Animator>(true)), low = Dummy(sancho.GetComponentInChildren<Animator>(true));
        Renderer[] real = Hide(don, sancho);
        low.phase = Mathf.PI;

        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 at = new Vector3(ropeTop.x, 0f, ropeTop.z) - forward * 0.62f;
        float gap = 2.85f, step = 0f;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            // Çek - dinlen ritmi
            float climb = k + Mathf.Sin(k * seconds * ClimbPose.Speed) / (seconds * ClimbPose.Speed) * 0.7f;
            float y = Mathf.LerpUnclamped(fromY, toY, climb);
            float sway = Mathf.Sin(t * 1.7f) * 0.07f;
            top.Place(at + side * sway + Vector3.up * (y + gap), forward);
            low.Place(at + side * sway * 1.5f + Vector3.up * y, forward);
            Vector3 mid = at + Vector3.up * (y + gap * 0.5f + 0.4f);
            // Yandan bak: eller ve ayaklar görünsün
            cam.fieldOfView = 58f;
            cam.transform.position = mid + side * Mathf.Lerp(7.6f, 6.4f, k) - forward * Mathf.Lerp(2.2f, 5.2f, k) + Vector3.up * Mathf.Lerp(-1.6f, 1.6f, k);
            cam.transform.LookAt(mid + Vector3.up * 0.5f);
            if ((step -= Time.deltaTime) <= 0f) { step = Mathf.PI / ClimbPose.Speed; GameAudio.Play("enemy_step", mid, 0.5f, Random.Range(0.75f, 0.95f)); }
            yield return null;
        }

        if (leaving)
        {
            overlay.Flash(1f); // Işığa çıkıyorlar
            yield return new WaitForSeconds(0.15f);
            yield break; // sahne değişiyor
        }

        // Kenara çıkış: Don atlar, Sancho arkasından
        Vector3 land = at + forward * 2.6f;
        yield return Hop(top, land + side * 0.9f + Vector3.up * (ropeTop.y + 0.02f), forward, 0.45f);
        yield return Hop(low, land - side * 0.9f + Vector3.up * (ropeTop.y + 0.02f), forward, 0.5f);
        yield return new WaitForSeconds(0.35f);

        Vector3 spot = land + side * 0.9f + Vector3.up * (ropeTop.y + 1.1f);
        Teleport(don.gameObject, spot, forward);
        Teleport(sancho.gameObject, spot, forward);
        foreach (Renderer r in real) if (r != null) r.enabled = true;
        Destroy(top.gameObject);
        Destroy(low.gameObject);
        if (brain != null) brain.enabled = true;
        don.isControlled = donWas;
        sancho.isControlled = sanchoWas;
        if (!donWas && !sanchoWas) don.isControlled = true;
        if (DualRealityManager.Instance != null) DualRealityManager.Instance.canSwitch = true;
        host.StartCoroutine(overlay.Close());
    }

    private static IEnumerator Hop(ClimbPose p, Vector3 to, Vector3 forward, float seconds)
    {
        Vector3 from = p.transform.position;
        to += Quaternion.LookRotation(forward) * p.offset;
        for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
        {
            p.transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.1f;
            p.weight = 1f - k;
            yield return null;
        }
        p.transform.position = to;
        p.Stand();
        Vfx.Dust(to - p.offset, 0.4f, 7);
        GameAudio.Play("enemy_step", to, 0.8f, 0.8f);
    }

    private static void Teleport(GameObject g, Vector3 p, Vector3 forward)
    {
        CharacterController cc = g.GetComponent<CharacterController>();
        cc.enabled = false;
        g.transform.SetPositionAndRotation(p, Quaternion.LookRotation(forward));
        cc.enabled = true;
    }

    private static ClimbPose Dummy(Animator source)
    {
        GameObject g = Instantiate(source.gameObject);
        foreach (MonoBehaviour b in g.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(b);
        g.transform.SetParent(null);
        g.transform.localScale = source.transform.lossyScale;
        g.SetActive(true);
        ClimbPose p = g.AddComponent<ClimbPose>();
        // Modelin karaktere göre duruşu (ayak = karakter merkezi - 1)
        p.turn = source.transform.localRotation;
        p.offset = Vector3.up + Vector3.Scale(source.transform.localPosition, source.transform.parent.lossyScale);
        return p;
    }

    private static Renderer[] Hide(DonMovement don, SanchoMovement sancho)
    {
        var list = new System.Collections.Generic.List<Renderer>();
        foreach (Component c in new Component[] { don, sancho })
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) { r.enabled = false; list.Add(r); }
        return list.ToArray();
    }
}
