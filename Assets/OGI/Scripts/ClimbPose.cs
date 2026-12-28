using UnityEngine;

/// <summary>Dik duruşun üstüne el-el, ayak-ayak tırmanma hareketi ekler.</summary>
public class ClimbPose : MonoBehaviour
{
    public const float Speed = 7f;
    public float phase, weight = 1f;
    public Vector3 offset;
    public Quaternion turn = Quaternion.identity;

    private Animator anim;
    private Transform armL, armR, foreL, foreR, thighL, thighR, shinL, shinR;
    private bool standing;
    private Vector3 right => (transform.rotation * Quaternion.Inverse(turn)) * Vector3.right;

    void Awake()
    {
        anim = GetComponent<Animator>();
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.applyRootMotion = false;
        anim.SetBool("isGrounded", true);
        anim.SetBool("isNearGround", true);
        anim.SetFloat("Speed", 0f);
        anim.Play("Locomotion", 0, 0f);
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            switch (t.name)
            {
                case "DEF-upper_arm.L": armL = t; break;
                case "DEF-upper_arm.R": armR = t; break;
                case "DEF-forearm.L": foreL = t; break;
                case "DEF-forearm.R": foreR = t; break;
                case "DEF-thigh.L": thighL = t; break;
                case "DEF-thigh.R": thighR = t; break;
                case "DEF-shin.L": shinL = t; break;
                case "DEF-shin.R": shinR = t; break;
            }
    }

    public void Place(Vector3 feet, Vector3 forward) => transform.SetPositionAndRotation(feet + Quaternion.LookRotation(forward) * offset, Quaternion.LookRotation(forward) * turn);

    public void Stand()
    {
        standing = true;
    }

    void LateUpdate()
    {
        if (standing) return;
        float s = Mathf.Sin(Time.time * Speed + phase);
        Vector3 x = right;
        Bend(armL, x, -138f + 27f * s); Bend(armR, x, -138f - 27f * s); // kollar yukarıda, sırayla uzanır
        Bend(foreL, x, -22f - 20f * s); Bend(foreR, x, -22f + 20f * s);
        Bend(thighL, x, -46f - 24f * s); Bend(thighR, x, -46f + 24f * s);
        Bend(shinL, x, 66f + 22f * s); Bend(shinR, x, 66f - 22f * s);
    }

    private void Bend(Transform t, Vector3 axis, float degrees)
    {
        if (t != null) t.rotation = Quaternion.AngleAxis(degrees * weight, axis) * t.rotation;
    }
}
