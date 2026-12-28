// Kale altındaki su: derinliğe göre renk, kenarlarda köpük, yavaş dalga, zıplayan ışık.
Shader "ImuIntern/MoatWater"
{
    Properties
    {
        [HideInInspector] _MainTex ("Doku (kullanılmıyor)", 2D) = "white" {}
        _Shallow ("Sığ renk", Color) = (0.25,0.72,0.72,0.72)
        _Deep ("Derin renk", Color) = (0.06,0.31,0.43,0.95)
        _Foam ("Köpük", Color) = (0.85,0.97,1,1)
        _Depth ("Derinlik", Float) = 7
        _FoamWidth ("Köpük genişliği", Float) = 0.9
        _Scale ("Dalga boyu", Float) = 0.2
        _Speed ("Hız", Float) = 0.55
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Shallow, _Deep, _Foam; float _Depth, _FoamWidth, _Scale, _Speed;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            struct v2f { float4 pos : SV_POSITION; float4 sp : TEXCOORD0; float3 w : TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert (appdata_base v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.sp = ComputeScreenPos(o.pos); COMPUTE_EYEDEPTH(o.sp.z); UNITY_TRANSFER_FOG(o, o.pos); return o;
            }
            float2 h2 (float2 p) { p = float2(dot(p, float2(127.1,311.7)), dot(p, float2(269.5,183.3))); return frac(sin(p) * 43758.5453); }
            float cell (float2 p, float t)
            {
                float2 n = floor(p), f = frac(p); float a = 8, b = 8;
                for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j), o = 0.5 + 0.45 * sin(t + 6.2831 * h2(n + g)); float d = length(g + o - f);
                    if (d < a) { b = a; a = d; } else if (d < b) b = d;
                }
                return b - a;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Speed;
                float2 p = i.w.xz * _Scale;
                p += 0.18 * float2(sin(p.y * 2.1 + t), cos(p.x * 1.9 + t * 0.8));
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.sp)));
                float d = max(0, scene - i.sp.z);
                fixed4 c = lerp(_Shallow, _Deep, saturate(d / _Depth));
                float e1 = cell(p, t), e2 = cell(p * 0.43 + 7.3, t * 0.7);
                float fade = saturate(1.2 - i.sp.z / 160);
                c.rgb += _Foam.rgb * (smoothstep(0.10, 0.02, e1) * 0.07 + smoothstep(0.06, 0.01, e2) * 0.09) * fade;
                float edge = 1 - saturate(d / _FoamWidth);
                float foam = step(0.55, edge + (0.35 - e1) * 0.7) * step(0.02, edge);
                c = lerp(c, _Foam, foam * 0.75);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
