using UnityEngine;

/// <summary>Zipline duruşunun üstüne el-el, ayak-ayak tırmanma hareketi ekler.</summary>
public class ClimbPose : MonoBehaviour
{
    public const float Speed = 7f;
    public float phase, weight = 1f;
    public Vector3 offset;

    private Animator anim;
    private Transform armL, armR, foreL, foreR, thighL, thighR, shinL, shinR;
    private bool standing;

    void Awake()
    {
        anim = GetComponent<Animator>();
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.applyRootMotion = false;
        anim.SetBool("isGrounded", false);
        anim.SetBool("isZiplining", true);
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

    public void Place(Vector3 feet, Vector3 forward) => transform.SetPositionAndRotation(feet - offset, Quaternion.LookRotation(forward));

    public void Stand()
    {
        standing = true;
        anim.SetBool("isZiplining", false);
        anim.SetBool("isGrounded", true);
        anim.SetBool("isNearGround", true);
        anim.SetFloat("Speed", 0f);
        anim.Play("Locomotion", 0, 0f);
    }

    void LateUpdate()
    {
        if (standing) return;
        float s = Mathf.Sin(Time.time * Speed + phase);
        Vector3 x = transform.right;
        Bend(armL, x, 26f * s); Bend(armR, x, -26f * s);
        Bend(foreL, x, -14f + 14f * s); Bend(foreR, x, -14f - 14f * s);
        Bend(thighL, x, -42f - 26f * s); Bend(thighR, x, -42f + 26f * s);
        Bend(shinL, x, 62f + 22f * s); Bend(shinR, x, 62f - 22f * s);
    }

    private void Bend(Transform t, Vector3 axis, float degrees)
    {
        if (t != null) t.rotation = Quaternion.AngleAxis(degrees * weight, axis) * t.rotation;
    }
}
