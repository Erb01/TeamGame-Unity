Shader "DeliveryDash/AlmatySky"
{
 Properties { _Horizon("Horizon",Color)=(.7,.81,.9,1) _Zenith("Zenith",Color)=(.14,.4,.69,1) _Night("Night",Range(0,1))=0 }
 SubShader
 {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass
  {
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   float4 _Horizon, _Zenith;
   float _Night;
   struct appdata { float4 vertex:POSITION; };
   struct v2f { float4 position:SV_POSITION; float3 direction:TEXCOORD0; };
   v2f vert(appdata v) { v2f o; o.position=UnityObjectToClipPos(v.vertex); o.direction=v.vertex.xyz; return o; }
   fixed4 frag(v2f i):SV_Target
   {
    float3 d=normalize(i.direction);
    float t=pow(saturate(d.y),.65);
    float3 color=lerp(_Horizon.rgb,_Zenith.rgb,t);
    float sun=pow(saturate(dot(d,normalize(float3(.35,.45,.82)))),600);
    float glow=pow(saturate(dot(d,normalize(float3(.35,.45,.82)))),16);
    color+=sun*lerp(float3(1,.84,.55),float3(.4,.5,.7),_Night)+glow*.09*(1-_Night);
    return fixed4(color,1);
   }
   ENDCG
  }
 }
}
