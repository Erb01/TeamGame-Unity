Shader "DeliveryDash/CourierLit"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "white" {}
        _EmissionColor ("Emission", Color) = (0,0,0,1)
        _Ambient ("Ambient fill", Range(0,1)) = .45
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            // No LightMode tag: the pass is drawn in both Built-in and URP projects.
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Color, _EmissionColor;
            float _Ambient;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 N = normalize(i.normal);
                float3 L = normalize(float3(0.42, 0.82, -0.38));
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 H = normalize(L + V);

                float hemi = N.y * 0.5 + 0.5;
                float3 ambientCol = lerp(float3(0.55, 0.62, 0.72), float3(1.0, 0.98, 0.95), hemi);

                float ndotl = max(0.0, dot(N, L));
                float diffuse = _Ambient + (1.0 - _Ambient) * (ndotl * 0.85 + 0.15);
                float spec = pow(max(0.0, dot(N, H)), 28.0) * 0.18;
                float rim = pow(1.0 - saturate(dot(N, V)), 3.2) * 0.22;

                float3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float3 color = albedo * ambientCol * diffuse
                    + spec * float3(1.0, 0.97, 0.92)
                    + rim * float3(0.35, 0.85, 1.0) * 0.45
                    + _EmissionColor.rgb;

                fixed4 col = fixed4(color, 1.0);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
