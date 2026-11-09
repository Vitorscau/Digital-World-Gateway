using System;
using UnityEngine;

/// <summary>
/// Materiais-modelo para os materiais criados por código (arena, partículas, efeitos sem luz).
///
/// No celular, o Unity só leva para o build as variações de shader que algum material salvo usa. Um material montado
/// por código (Shader.Find + transparência/aditivo ligados na hora) pedia variações que não iam no build, e aparecia
/// sem textura. Os modelos ficam em Resources/MateriaisBuild (sempre no build), com as mesmas opções ligadas; aqui o
/// código copia o modelo em vez de montar do zero. Os modelos são gerados antes de cada build
/// (Editor/GerarMateriaisBuild.cs) e também pelo menu Tools/Digimon Nexus/Gerar materiais do build.
/// </summary>
public static class MateriaisBuild
{
    public const string Pasta = "MateriaisBuild";

    /// <summary>Cópia do modelo salvo com este nome; se não houver modelo, monta com <paramref name="criar"/>.</summary>
    public static Material Copia(string nome, Func<Material> criar)
    {
        var modelo = Resources.Load<Material>(Pasta + "/" + nome);
        var m = modelo != null ? new Material(modelo) : criar();
        if (m != null) m.name = nome;
        return m;
    }
}
