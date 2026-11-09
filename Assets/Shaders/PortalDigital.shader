// Portal de raid: rasgo digital ciano (anel brilhante, blocos de pixel quebrando em volta, linhas de circuito
// girando em espiral e o centro branco). Tudo procedural, num quad virado para a câmera.
// Mistura pré-multiplicada: o miolo escurece o fundo (dá profundidade no mapa claro) e o brilho soma por cima.
Shader "Digimon/PortalDigital"
{
    Properties
    {
        _Cor ("Cor", Color) = (0.25, 0.85, 1, 1)
        _Fundo ("Fundo do miolo", Color) = (0.02, 0.12, 0.25, 1)
        _Brilho ("Brilho", Float) = 1.6
        _Velocidade ("Velocidade", Float) = 1
        _Alfa ("Alfa", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Cor;
                half4 _Fundo;
                half _Brilho;
                half _Velocidade;
                half _Alfa;
            CBUFFER_END

            struct Entrada { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct Saida { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            Saida vert(Entrada e)
            {
                Saida s;
                s.pos = TransformObjectToHClip(e.pos.xyz);
                s.uv = e.uv;
                return s;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // Linhas de circuito: a área é dividida em células polares; cada célula desenha um traço radial ou um arco.
            float Circuito(float r, float a, float t)
            {
                const float TAU = 6.2831853;
                float giro = a / TAU + t * 0.06 + r * 0.35; // espiral girando
                float2 grade = float2(giro * 22.0, r * 9.0 - t * 0.35);
                float2 cel = floor(grade);
                float2 f = frac(grade);
                float h = Hash(cel);
                float linha = 0;
                if (h < 0.35) linha = smoothstep(0.08, 0.0, abs(f.x - 0.5)) * step(0.15, f.y) * step(f.y, 0.85);   // traço radial
                else if (h < 0.7) linha = smoothstep(0.1, 0.0, abs(f.y - 0.5)) * step(0.1, f.x) * step(f.x, 0.9); // arco
                // Pontinho (nó) na ponta de alguns traços.
                linha = max(linha, step(0.85, h) * smoothstep(0.18, 0.08, length(f - 0.5)));
                return linha;
            }

            half4 frag(Saida s) : SV_Target
            {
                const float TAU = 6.2831853;
                float t = _Time.y * _Velocidade;
                float2 p = s.uv * 2.0 - 1.0;
                float r = length(p);
                float a = atan2(p.y, p.x);

                float3 cor = 0;
                float alfa = 0;

                // Miolo: fundo azul-escuro que clareia para o centro, com as linhas de circuito e o núcleo branco.
                const float R_ANEL = 0.74;
                float dentro = smoothstep(R_ANEL + 0.01, R_ANEL - 0.02, r);
                float claro = saturate(1.0 - r / R_ANEL);
                float3 miolo = lerp(_Fundo.rgb, _Cor.rgb * 0.7, pow(claro, 1.2));
                float linhas = Circuito(r, a, t) * (0.35 + 0.65 * smoothstep(0.1, 0.6, r));
                miolo += _Cor.rgb * linhas * 0.9;
                // Ondas descendo para o centro (o "funil" do rasgo).
                miolo += _Cor.rgb * 0.25 * pow(0.5 + 0.5 * sin(r * 26.0 + t * 4.0), 6.0) * claro;
                float nucleo = exp(-r * r * 22.0);
                miolo = lerp(miolo, float3(1, 1, 1), saturate(nucleo));
                cor += miolo * dentro;
                alfa += dentro * 0.92;

                // Anel brilhante (branco no meio, ciano em volta) e um halo suave.
                float d = r - R_ANEL;
                float anel = exp(-d * d / 0.00035);
                float halo = exp(-d * d / 0.006);
                cor += (float3(1, 1, 1) * anel * 1.2 + _Cor.rgb * halo * 0.9);
                alfa = max(alfa, anel * 0.6);

                // Blocos de pixel quebrando em volta do anel (mais raros para fora, piscando).
                float rb = (r - (R_ANEL + 0.03)) / 0.055;
                if (rb > 0 && rb < 4.5)
                {
                    float faixa = floor(rb);
                    float ab = (a / TAU + 0.5 + t * 0.012 * (fmod(faixa, 2) * 2 - 1)) * (70.0 - faixa * 6.0);
                    float2 cel = float2(floor(ab), faixa);
                    float2 f = float2(frac(ab), frac(rb));
                    float h = Hash(cel + floor(t * 2.0 + Hash(cel) * 7.0) * 0.137);
                    float limite = 0.3 + faixa * 0.17;
                    float tem = step(limite, h);
                    float quadrado = step(0.12, f.x) * step(f.x, 0.88) * step(0.12, f.y) * step(f.y, 0.88);
                    float b = tem * quadrado * (1.0 - faixa / 4.5);
                    float3 cb = lerp(_Cor.rgb, float3(1, 1, 1), step(0.93, h));
                    cor += cb * b * 0.9;
                    alfa = max(alfa, b * 0.55);
                }

                cor *= _Brilho * _Alfa;
                alfa *= _Alfa;
                return half4(cor, saturate(alfa));
            }
            ENDHLSL
        }
    }
}
