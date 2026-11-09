// Esfera de explosão estilizada (Testament): borda bem clara (fresnel), listras em redemoinho rolando pela superfície
// com partes vazadas, e um "corte" que vai comendo a esfera até ela sumir. Transparente, visível por dentro e por fora.
Shader "DigimonNexus/EsferaExplosao"
{
    Properties
    {
        _Ruido ("Ruído (listras)", 2D) = "white" {}
        _Cor ("Cor", Color) = (1, 0.76, 0.12, 1)
        _CorBorda ("Cor da borda", Color) = (1, 0.97, 0.75, 1)
        _CorEscura ("Cor das listras escuras", Color) = (0.55, 0.32, 0.02, 1)
        _Fresnel ("Força da borda", Float) = 2.2
        _Corte ("Corte (0 = cheia, 1 = sumiu)", Range(0, 1)) = 0
        _Rolagem ("Rolagem", Vector) = (0.12, 0.35, -0.08, 0.22)
        _Alfa ("Alfa", Range(0, 5)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _Ruido;
            float4 _Ruido_ST;
            fixed4 _Cor, _CorBorda, _CorEscura;
            float _Fresnel, _Corte, _Alfa;
            float4 _Rolagem;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; };

            v2f vert (appdata i)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(i.vertex);
                o.uv = TRANSFORM_TEX(i.uv, _Ruido);
                o.n = UnityObjectToWorldNormal(i.normal);
                o.v = normalize(WorldSpaceViewDir(i.vertex));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Borda: mais forte onde a superfície fica de lado para a câmera (vale por dentro e por fora).
                float borda = pow(1 - abs(dot(normalize(i.n), normalize(i.v))), _Fresnel);
                // Duas camadas de ruído rolando em sentidos diferentes = listras em redemoinho.
                // Escala esticada na horizontal = faixas que dão a volta (listras), não manchas.
                float a = tex2D(_Ruido, i.uv * float2(2, 1.6) + _Time.y * _Rolagem.xy).r;
                float b = tex2D(_Ruido, i.uv * float2(3, 2.4) + _Time.y * _Rolagem.zw).r;
                // Estica o contraste (o ruído médio fica perto de 0.5) para as listras ficarem nítidas.
                float listra = saturate(((a * 0.6 + b * 0.4) - 0.28) / 0.44);
                // Corte: partes com ruído baixo somem primeiro (vazadas); com o tempo a esfera toda se desfaz.
                float corte = _Corte * _Corte;
                float limite = lerp(0.04, 1.05, corte);
                float cheio = smoothstep(limite, limite + 0.1, listra);
                float bordaCorte = smoothstep(limite, limite + 0.04, listra) - smoothstep(limite + 0.04, limite + 0.12, listra);
                fixed3 cor = lerp(_CorEscura.rgb, _Cor.rgb, smoothstep(0.25, 0.8, listra));
                // Brilho por cima das listras claras (dá o ar de luz, não de chama).
                cor += _CorBorda.rgb * smoothstep(0.75, 1.0, listra) * 0.35;
                cor = lerp(cor, _CorBorda.rgb, saturate(borda * 1.3 + bordaCorte * 1.0));
                // Entre as listras fica um véu dourado claro (a cúpula continua inteira até o corte avançar).
                float veu = (1 - cheio) * 0.32 * (1 - corte);
                cor = lerp(cor, lerp(_Cor.rgb, _CorBorda.rgb, 0.5), (1 - cheio));
                float alfa = saturate((cheio * (0.85 + borda * 0.5) + veu + borda * (1 - corte) * 0.8) * _Alfa);
                return fixed4(cor, alfa);
            }
            ENDCG
        }
    }
}
