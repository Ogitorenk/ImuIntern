using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Jump Here" odası: iki karakter aynı anda sahnede.
/// 1) Sancho su üstündeki taş yolu görür, Don görmeden üstünde yürür.
/// 2) Sancho şalterlerle Don'a taş çıkarır (kendisi saydam görür, basamaz).
/// 3) Don arenadaki düşmanları yener, köprü çıkar, Sancho gelir.
/// 4) Don duvarı kırar, Sancho ipi görür, ikisi yukarı tırmanır.
/// </summary>
public class TwinRoom : MonoBehaviour
{
    [System.Serializable]
    public class StonePath
    {
        public UniversalLever lever;
        public Transform[] stones;
    }

    public static TwinRoom Instance;

    [Header("Karakterler")]
    public DonMovement don;
    public SanchoMovement sancho;
    public Transform[] donSpawns;
    public Transform[] sanchoSpawns;

    [Header("Sadece Sancho'nun gördükleri")]
    public Renderer[] hiddenPath;
    public Renderer[] rope;

    [Header("Şalterle çıkan taşlar")]
    public StonePath[] paths;
    public Material ghost;
    public float stoneDrop = 6f;

    [Header("Arena ve köprü")]
    public CombatAreaTrigger arena;
    public Transform bridge;
    public float bridgeDrop = 9f;

    [Header("Çıkış")]
    public GameObject crackedWall;
    public Transform ropeFoot;
    public Transform ropeTop;
    public string exitScene = "Left_Section2";
    public Vector3 exitPosition = new Vector3(121f, 6f, 161f);

    private readonly Dictionary<Renderer, Material[]> solid = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Transform, Vector3> up = new Dictionary<Transform, Vector3>();
    private int donStage, sanchoStage;
    private bool viewDon = true, bridgeUp, leaving, wallHint;
    private CinematicOverlay overlay;

    public Transform EnemyTarget => don != null ? don.transform : null;
    public Vector3 DonSpawn => donSpawns[donStage].position;
    public Vector3 SanchoSpawn => sanchoSpawns[sanchoStage].position;

    void Awake()
    {
        Instance = this;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        DonMovement.isTimePotionActive = false;
    }

    void Start()
    {
        for (int i = 0; i < paths.Length; i++)
        {
            int k = i;
            paths[i].lever.onActivate.AddListener(() => StartCoroutine(Raise(paths[k])));
            foreach (Transform s in paths[i].stones)
            {
                up[s] = s.position;
                s.position += Vector3.down * stoneDrop;
                foreach (Renderer r in s.GetComponentsInChildren<Renderer>()) solid[r] = r.sharedMaterials;
            }
        }
        // Düşmanlar adada yürüyebilsin
        foreach (var surface in GetComponentsInChildren<Unity.AI.Navigation.NavMeshSurface>()) surface.BuildNavMesh();
        up[bridge] = bridge.position;
        bridge.position += Vector3.down * bridgeDrop;
        SetView(true);
        StartCoroutine(Opening());
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private IEnumerator Opening()
    {
        yield return new WaitForSeconds(0.8f);
        overlay = CinematicOverlay.Create();
        yield return Line("<b>Don Quixote:</b> Water! Nothing but water... Sancho, where are you?", 3.6f);
        yield return Line("<b>Sancho:</b> Over here, master! There is a stone path between us. I can see it!", 4f);
        yield return Line("TAB: look through the other one's eyes", 4f);
    }

    private IEnumerator Line(string text, float seconds)
    {
        if (overlay == null) yield break;
        overlay.Say(text);
        yield return new WaitForSeconds(seconds);
        if (overlay != null) overlay.Say("");
    }

    void Update()
    {
        if (leaving) return;
        if (don.isControlled) { if (!viewDon) SetView(true); }
        else if (sancho.isControlled && viewDon) SetView(false);

        Advance(don.transform.position, donSpawns, ref donStage, don.isGrounded);
        Advance(sancho.transform.position, sanchoSpawns, ref sanchoStage, true);

        if (!bridgeUp && arena.IsCleared)
        {
            bridgeUp = true;
            StartCoroutine(RaiseBridge());
        }

        if (crackedWall != null)
        {
            if (bridgeUp && !wallHint && (don.transform.position - crackedWall.transform.position).sqrMagnitude < 64f)
            {
                wallHint = true;
                StartCoroutine(Line("<b>Don Quixote:</b> This wall is cracked. One brave charge will do! (E)", 4f));
            }
            return;
        }

        if (sancho.isControlled && (sancho.transform.position - ropeFoot.position).sqrMagnitude < 9f)
        {
            if (HUDManager.Instance != null && !wallHintRope) { wallHintRope = true; StartCoroutine(Line("<b>Sancho:</b> A rope! Master, come, we can climb out! (F)", 5f)); }
            if (Input.GetKeyDown(KeyCode.F)) StartCoroutine(Leave());
        }
    }
    private bool wallHintRope;

    private static void Advance(Vector3 p, Transform[] points, ref int stage, bool ok)
    {
        if (!ok) return;
        for (int i = points.Length - 1; i > stage; i--)
            if ((p - points[i].position).sqrMagnitude < 20f) { stage = i; GameAudio.PlayUI("checkpoint", 0.5f); return; }
    }

    private void SetView(bool asDon)
    {
        viewDon = asDon;
        foreach (Renderer r in hiddenPath) r.enabled = !asDon;
        foreach (Renderer r in rope) r.enabled = !asDon;
        foreach (var pair in solid)
        {
            if (asDon) { pair.Key.sharedMaterials = pair.Value; continue; }
            Material[] m = new Material[pair.Value.Length];
            for (int i = 0; i < m.Length; i++) m[i] = ghost;
            pair.Key.sharedMaterials = m;
        }
    }

    private IEnumerator Raise(StonePath path)
    {
        GameAudio.Play("gate", path.stones[0].position, 0.9f, 0.8f, 0.4f);
        foreach (Transform s in path.stones)
        {
            StartCoroutine(MoveUp(s, 1.1f));
            yield return new WaitForSeconds(0.35f);
        }
    }

    private IEnumerator MoveUp(Transform t, float seconds)
    {
        Vector3 from = t.position, to = up[t];
        if ((from - to).sqrMagnitude < 0.01f) yield break;
        Vfx.Burst(to + Vector3.down * 2f, new Color(0.8f, 0.97f, 1f), 16, 0.25f, 4f, 0.8f, 1.5f, true, 1.2f);
        for (float k = 0f; k < 1f; k += Time.deltaTime / seconds)
        {
            float e = 1f - Mathf.Pow(1f - k, 3f);
            t.position = Vector3.Lerp(from, to, e);
            yield return null;
        }
        t.position = to;
    }

    private IEnumerator RaiseBridge()
    {
        GameAudio.Play("mill_break", bridge.position, 0.7f, 0.7f, 0.3f);
        StartCoroutine(Line("<b>Sancho:</b> A bridge! Wait for me, master!", 4f));
        for (int i = 0; i < 5; i++) Vfx.Dust(up[bridge] + new Vector3(0f, -1f, -8f + i * 4f), 1.6f, 10);
        yield return MoveUp(bridge, 2.6f);
    }

    private void StopAllLines()
    {
        if (overlay != null) Destroy(overlay.gameObject);
        overlay = null;
    }

    private IEnumerator Leave()
    {
        leaving = true;
        StopAllLines();
        SetView(false);
        yield return RopeClimb.Play(this, don, sancho, ropeTop.position, ropeFoot.position.y + 0.6f, ropeFoot.position.y + 11f, ropeFoot.forward, 5.2f, true);
        RopeClimb.arriving = true;
        CheckpointManager.OverrideNextSpawn(exitPosition);
        if (LoadingManager.Instance != null) LoadingManager.Instance.LoadScene(exitScene);
        else UnityEngine.SceneManagement.SceneManager.LoadScene(exitScene);
    }
}
