using System;
using System.IO;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

/// <summary>
/// Notificações do celular sobre o parceiro (fome, tristeza, sujeira, ferimento, HP e energia cheios, saudade).
/// Ao sair do jogo (ou mandar para segundo plano) agenda os avisos previstos por <see cref="CuidadoDigimon.Previsao"/>;
/// ao voltar, cancela tudo (o jogo já mostra as necessidades na tela). Não manda nada de madrugada (23h às 8h).
/// Liga/desliga em Settings. O ícone grande é a sprite pixel art do parceiro (PNG gerado em persistentDataPath).
/// </summary>
public class NotificacoesCuidado : MonoBehaviour
{
    private const string Canal = "cuidado_parceiro";
    private const int HoraAcordar = CuidadoDigimon.HoraAcordar, HoraDormir = CuidadoDigimon.HoraDormir;
    private const double HorasMaximas = 72;

    private static NotificacoesCuidado _instancia;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Criar()
    {
        if (_instancia != null) return;
        var go = new GameObject("NotificacoesCuidado");
        DontDestroyOnLoad(go);
        _instancia = go.AddComponent<NotificacoesCuidado>();
    }

    private void Start()
    {
        RegistrarCanal();
        PrepararIcone();
        PerfilJogador.Mudou += PrepararIcone; // digivolveu ou trocou de parceiro: gera o ícone novo
        Cancelar();
        if (PerfilJogador.Atual.notificacoes) PedirPermissao();
    }

    private void OnDestroy() => PerfilJogador.Mudou -= PrepararIcone;

    private void OnApplicationPause(bool pausado)
    {
        if (pausado) Agendar();
        else Cancelar();
    }

    private void OnApplicationQuit() => Agendar();

    /// <summary>Settings: ligou as notificações (pede a permissão do Android 13+ se ainda não tiver).</summary>
    public static void AoLigar() => PedirPermissao();

    // ------------------------------------------------------------ Agendar

    private static void Agendar()
    {
        Cancelar();
        var p = PerfilJogador.Atual;
        var d = p?.Parceiro;
        if (p == null || !p.notificacoes || d == null) return;
        var nome = d.Ficha != null ? d.Ficha.Name.Trim() : d.especie;
        var agora = DateTime.Now;
        var icone = CaminhoIcone(d.Ficha);
        if (!File.Exists(icone)) icone = null;
        foreach (var a in CuidadoDigimon.Previsao(d, nome))
        {
            if (a.Horas > HorasMaximas) continue;
            Enviar(a.Titulo, a.Texto, ForaDaMadrugada(agora.AddHours(a.Horas)), icone);
        }
    }

    /// <summary>Aviso que cairia de madrugada vai para as 8h.</summary>
    private static DateTime ForaDaMadrugada(DateTime t)
    {
        if (t.Hour >= HoraDormir) return t.Date.AddDays(1).AddHours(HoraAcordar);
        if (t.Hour < HoraAcordar) return t.Date.AddHours(HoraAcordar);
        return t;
    }

    // ------------------------------------------------------------ Ícone (sprite do parceiro)

    private static string CaminhoIcone(DigimonBase f) =>
        f == null ? "" : Path.Combine(Application.persistentDataPath, "notificacao_" + CatalogoDigimon.Normalizar(f.name) + ".png");

    /// <summary>
    /// Gera (uma vez por espécie) o PNG do ícone: o primeiro quadro da sprite pixel art ampliado sem borrar; sem sprite,
    /// o retrato 3D. Feito com o jogo aberto (no pause o Android pode não deixar desenhar).
    /// </summary>
    private static void PrepararIcone()
    {
        var f = PerfilJogador.Atual?.Parceiro?.Ficha;
        if (f == null) return;
        var caminho = CaminhoIcone(f);
        if (File.Exists(caminho)) return;
        try
        {
            Texture fonte;
            Rect r;
            var quadros = SpritesDigimon.Quadros(f);
            if (quadros != null && quadros.Length > 0) { fonte = quadros[0].texture; r = quadros[0].textureRect; }
            else
            {
                fonte = RetratoDigimon.Obter(f, 256);
                if (fonte == null) return;
                r = new Rect(0, 0, fonte.width, fonte.height);
            }
            var rt = RenderTexture.GetTemporary(fonte.width, fonte.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(fonte, rt);
            var antes = RenderTexture.active;
            RenderTexture.active = rt;
            int w = (int)r.width, h = (int)r.height;
            var leitura = new Texture2D(w, h, TextureFormat.RGBA32, false);
            leitura.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
            leitura.Apply();
            RenderTexture.active = antes;
            RenderTexture.ReleaseTemporary(rt);

            // Pixel art: amplia sem borrar até uns 192 px, com uma margem transparente.
            var escala = Mathf.Max(1, 192 / Mathf.Max(w, h));
            const int margem = 1;
            int lw = (w + 2 * margem) * escala, lh = (h + 2 * margem) * escala;
            var saida = new Texture2D(lw, lh, TextureFormat.RGBA32, false);
            var px = new Color32[lw * lh];
            var orig = leitura.GetPixels32();
            for (var y = 0; y < lh; y++)
            for (var x = 0; x < lw; x++)
            {
                int ox = x / escala - margem, oy = y / escala - margem;
                px[y * lw + x] = ox >= 0 && oy >= 0 && ox < w && oy < h ? orig[oy * w + ox] : new Color32(0, 0, 0, 0);
            }
            saida.SetPixels32(px);
            saida.Apply();
            File.WriteAllBytes(caminho, saida.EncodeToPNG());
            Destroy(leitura);
            Destroy(saida);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Notificação] Não consegui gerar o ícone: {e.Message}");
        }
    }

    // ------------------------------------------------------------ Android

    private static void RegistrarCanal()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(
            Canal, "Partner care", "When your Digimon is hungry, sad, dirty or wounded", Importance.Default));
#endif
    }

    private static void PedirPermissao()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed)
            new PermissionRequest();
#endif
    }

    private static void Enviar(string titulo, string texto, DateTime quando, string icone)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var n = new AndroidNotification
        {
            Title = titulo,
            Text = texto,
            FireTime = quando,
            ShouldAutoCancel = true,
        };
        if (!string.IsNullOrEmpty(icone)) n.LargeIcon = icone; // sprite do parceiro
        AndroidNotificationCenter.SendNotification(n, Canal);
#else
        Debug.Log($"[Notificação] {quando:dd/MM HH:mm} · {titulo} · {texto}");
#endif
    }

    private static void Cancelar()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        AndroidNotificationCenter.CancelAllNotifications();
#endif
    }
}
