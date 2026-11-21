using UnityEditor;
using UnityEngine;

/// <summary>
/// Configuração dos áudios ao importar (para o APK não crescer muito e o celular não travar):
/// - Resources/Sons (efeitos e vozes, curtos): mono, Vorbis, descomprime ao carregar.
/// - Resources/Musica: Vorbis, toca em streaming (não fica inteira na memória).
/// </summary>
public class ImportarSons : AssetPostprocessor
{
    private void OnPreprocessAudio()
    {
        var caminho = assetPath.Replace('\\', '/');
        var sons = caminho.StartsWith("Assets/Resources/Sons/");
        var musica = caminho.StartsWith("Assets/Resources/Musica/");
        if (!sons && !musica) return;

        var imp = (AudioImporter)assetImporter;
        imp.forceToMono = sons;
        imp.loadInBackground = musica;
        var cfg = imp.defaultSampleSettings;
        cfg.compressionFormat = AudioCompressionFormat.Vorbis;
        cfg.quality = musica ? 0.6f : 0.45f;
        cfg.loadType = musica ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        cfg.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
        imp.defaultSampleSettings = cfg;
    }
}
