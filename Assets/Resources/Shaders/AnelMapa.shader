// Anel do chão (Ripple) dos Digimon do mapa: aparece mesmo atrás das construções (ZTest Always).
// Fica numa fila antes dos Digimon (CorDificuldade sobe a fila deles), então o Digimon continua por cima do anel.
// Cor da partícula x textura, mistura normal (alfa).
Shader "DigimonNexus/AnelMapa"
{
    Properties
    {
        _MainTex ("Textura", 2D) = "white" {}
        _Forca ("Força", Float) = 1.5
    }
    SubShader
    {
        Tags { "Queue"="Geometry+400" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float _Forca;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                c.a = saturate(c.a * _Forca);
                return c;
            }
            ENDCG
        }
    }
}
