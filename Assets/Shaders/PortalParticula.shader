// Quadradinhos de dados saindo do portal de raid: quadrado brilhante na cor da partícula (soma de luz).
Shader "Digimon/PortalParticula"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Entrada { float4 pos : POSITION; half4 cor : COLOR; float2 uv : TEXCOORD0; };
            struct Saida { float4 pos : SV_POSITION; half4 cor : COLOR; float2 uv : TEXCOORD0; };

            Saida vert(Entrada e)
            {
                Saida s;
                s.pos = TransformObjectToHClip(e.pos.xyz);
                s.cor = e.cor;
                s.uv = e.uv;
                return s;
            }

            half4 frag(Saida s) : SV_Target
            {
                // Miolo cheio com a borda um pouco mais forte (quadrado de pixel brilhando).
                float2 d = abs(s.uv - 0.5);
                float borda = step(0.38, max(d.x, d.y));
                half4 c = s.cor;
                c.rgb *= 1.0 + borda * 0.6;
                return c;
            }
            ENDHLSL
        }
    }
}
