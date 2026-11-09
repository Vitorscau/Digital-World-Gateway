using UnityEngine;

namespace Niantic.Lightship.Maps.SampleAssets
{
    /// <summary>
    /// Para onde o celular está apontando (graus a partir do norte, sentido horário), lido da bússola do aparelho e
    /// suavizado (a leitura crua treme). No mapa, o norte é +Z, então Quaternion.Euler(0, Graus, 0) olha para onde o
    /// celular aponta. Sem bússola (editor, aparelho sem sensor), <see cref="Disponivel"/> fica falso.
    /// </summary>
    public static class DirecaoCelular
    {
        private static bool _ligado;
        private static float _graus;
        private static int _ultimoQuadro = -1;
        private static bool _temLeitura;

        /// <summary>Liga a bússola (chamado por quem vai usar a direção).</summary>
        public static void Ligar()
        {
            if (_ligado) return;
            _ligado = true;
            Input.compass.enabled = true;
        }

        /// <summary>A bússola já deu alguma leitura (no editor e sem sensor, nunca).</summary>
        public static bool Disponivel
        {
            get
            {
                Atualizar();
                return _temLeitura;
            }
        }

        /// <summary>Direção suavizada do celular, em graus (0 = norte, 90 = leste).</summary>
        public static float Graus
        {
            get
            {
                Atualizar();
                return _graus;
            }
        }

        private static void Atualizar()
        {
            if (!_ligado || _ultimoQuadro == Time.frameCount) return;
            _ultimoQuadro = Time.frameCount;
            var c = Input.compass;
            if (!c.enabled || c.timestamp <= 0) return;
            // Norte verdadeiro quando o GPS está ligado (corrige a declinação magnética); senão, o magnético.
            var leitura = Input.location.status == LocationServiceStatus.Running && c.trueHeading > 0f ? c.trueHeading : c.magneticHeading;
            if (!_temLeitura)
            {
                _graus = leitura;
                _temLeitura = true;
                return;
            }
            // Suaviza (a bússola pula alguns graus de uma leitura para outra).
            _graus = Mathf.Repeat(Mathf.LerpAngle(_graus, leitura, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime)), 360f);
        }
    }
}
