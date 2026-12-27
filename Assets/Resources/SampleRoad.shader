// The sample road: its picture with a little light from above.
Shader "CSLHarness/Road"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Color ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed light : TEXCOORD1; };
            sampler2D _MainTex; fixed4 _Color;
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.light = 0.55 + 0.45 * saturate(dot(v.normal, normalize(float3(0.3, 1, -0.2)))); return o; }
            fixed4 frag (v2f i) : SV_Target { return fixed4(saturate(pow(tex2D(_MainTex, i.uv).rgb, 0.7) * _Color.rgb * i.light * 1.5), 1); }
            ENDCG
        }
    }
}
