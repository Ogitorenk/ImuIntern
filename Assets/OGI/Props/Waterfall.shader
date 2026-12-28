// Duvardaki oluklardan akan ince şelale
Shader "ImuIntern/Waterfall"
{
    Properties { _Color ("Renk", Color) = (0.45,0.85,0.92,0.75) _Foam ("Köpük", Color) = (0.9,1,1,0.95) _Speed ("Hız", Float) = 1.6 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            fixed4 _Color, _Foam; float _Speed;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float y : TEXCOORD1; UNITY_FOG_COORDS(2) };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; o.y = mul(unity_ObjectToWorld, v.vertex).y; UNITY_TRANSFER_FOG(o, o.pos); return o; }
            float h (float2 p) { return frac(sin(dot(p, float2(12.9898,78.233))) * 43758.5453); }
            float n (float2 p) { float2 i = floor(p), f = frac(p); f = f*f*(3-2*f); return lerp(lerp(h(i), h(i+float2(1,0)), f.x), lerp(h(i+float2(0,1)), h(i+1), f.x), f.y); }
            fixed4 frag (v2f i) : SV_Target
            {
                float s = n(float2(i.uv.x * 9, i.y * 0.55 + _Time.y * _Speed * 2.2));
                float side = abs(i.uv.x - 0.5) * 2 + (s - 0.5) * 0.35;
                fixed4 c = lerp(_Color, _Foam, step(0.62, s));
                c = lerp(c, _Foam, smoothstep(0.12, 0.0, i.uv.y + (s - 0.5) * 0.1));
                c.a *= step(side, 0.92);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
