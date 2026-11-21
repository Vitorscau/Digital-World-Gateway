using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Regras do spawn de Digimons selvagens (editadas em Tools/Digimon Nexus/Controle de Spawn).
/// Fica em Resources/Spawn/ConfigSpawn.asset; sem o asset, valem os valores padrão daqui.
/// - Densidade e tempo: quantos pontos de spawn existem, quanto tempo cada Digimon fica, raio visível.
/// - Estágios: peso no sorteio, faixa de nível e nível do Tamer para começar a aparecer.
/// - Espécies: ligar/desligar, multiplicar o peso, e trocar habitat ou período (senão vêm do elemento).
/// </summary>
[CreateAssetMenu(menuName = "Digimon Nexus/Config de Spawn")]
public class ConfigSpawn : ScriptableObject
{
    [Serializable]
    public class Estagio
    {
        public DigimonStage estagio;
        [Tooltip("Peso no sorteio (relativo aos outros).")]
        public float peso;
        public Vector2Int nivel;
        [Tooltip("Nível do Tamer a partir do qual aparece com frequência normal (antes disso, quase nunca).")]
        public int tamerMinimo;
    }

    [Serializable]
    public class Especie
    {
        public string nome;
        public bool desligado;
        [Tooltip("Multiplica o peso do estágio (2 = duas vezes mais comum).")]
        public float multiplicador = 1f;
        public bool habitatProprio;
        public HabitatDigimon habitats = HabitatDigimon.Todos;
        public bool periodoProprio;
        public PeriodoDoDia periodo = PeriodoDoDia.Sempre;
    }

    [Header("Densidade")]
    [Range(0f, 1f)] public float chanceDePonto = 0.35f;
    [Range(1, 6)] public int pontosPorCelula = 3;
    [Header("Tempo")]
    public int cicloMinutos = 60;
    public int duracaoMinutos = 30;
    [Header("Distância")]
    public float raioVisivelMetros = 200f;
    [Header("Sorteio")]
    [Tooltip("Quem vive só em alguns lugares aparece tantas vezes mais no lugar dele.")]
    public float bonusHabitat = 2f;

    public List<Estagio> estagios = new List<Estagio>
    {
        new Estagio { estagio = DigimonStage.Fresh, peso = 0.02f, nivel = new Vector2Int(1, 3) },
        new Estagio { estagio = DigimonStage.InTraining, peso = 0.025f, nivel = new Vector2Int(1, 5) },
        new Estagio { estagio = DigimonStage.Rookie, peso = 0.02f, nivel = new Vector2Int(3, 12) },
        new Estagio { estagio = DigimonStage.Champion, peso = 0.008f, nivel = new Vector2Int(10, 22), tamerMinimo = 3 },
        new Estagio { estagio = DigimonStage.Armor, peso = 0.008f, nivel = new Vector2Int(10, 22), tamerMinimo = 3 },
        new Estagio { estagio = DigimonStage.Ultimate, peso = 0.003f, nivel = new Vector2Int(20, 35), tamerMinimo = 8 },
        new Estagio { estagio = DigimonStage.Mega, peso = 0.001f, nivel = new Vector2Int(35, 50), tamerMinimo = 15 },
    };

    public List<Especie> especies = new List<Especie>();

    // ------------------------------------------------------------ Acesso

    private static ConfigSpawn _atual;

    /// <summary>A configuração do jogo (o asset em Resources, ou uma com os valores padrão).</summary>
    public static ConfigSpawn Atual
    {
        get
        {
            if (_atual == null) _atual = Resources.Load<ConfigSpawn>("Spawn/ConfigSpawn");
            if (_atual == null) _atual = CreateInstance<ConfigSpawn>();
            return _atual;
        }
    }

    private Dictionary<string, Especie> _porNome;

    public Estagio DoEstagio(DigimonStage s)
    {
        foreach (var e in estagios) if (e.estagio == s) return e;
        // Estágios sem linha (Hybrid, Burst...): como o Mega.
        foreach (var e in estagios) if (e.estagio == DigimonStage.Mega) return e;
        return new Estagio { estagio = s, peso = 0.001f, nivel = new Vector2Int(35, 50), tamerMinimo = 15 };
    }

    public Especie DaEspecie(string nome, bool criar = false)
    {
        if (_porNome == null || _porNome.Count != especies.Count)
        {
            _porNome = new Dictionary<string, Especie>();
            foreach (var e in especies) if (e != null && !string.IsNullOrEmpty(e.nome)) _porNome[CatalogoDigimon.Normalizar(e.nome)] = e;
        }
        var k = CatalogoDigimon.Normalizar(nome);
        if (_porNome.TryGetValue(k, out var esp) || !criar) return esp;
        esp = new Especie { nome = nome };
        especies.Add(esp);
        _porNome[k] = esp;
        return esp;
    }

    private void OnValidate() => _porNome = null;

    public static HabitatDigimon HabitatPadrao(DigimonAttribute a)
    {
        switch (a)
        {
            case DigimonAttribute.Water: return HabitatDigimon.Agua;
            case DigimonAttribute.Plant: return HabitatDigimon.Parque;
            case DigimonAttribute.Earth:
            case DigimonAttribute.Wind: return HabitatDigimon.Parque | HabitatDigimon.Urbano;
            case DigimonAttribute.Fire:
            case DigimonAttribute.Electric:
            case DigimonAttribute.Steel: return HabitatDigimon.Urbano;
            default: return HabitatDigimon.Todos;
        }
    }

    public static PeriodoDoDia PeriodoPadrao(DigimonAttribute a) =>
        a == DigimonAttribute.Dark ? PeriodoDoDia.Noite : a == DigimonAttribute.Light ? PeriodoDoDia.Dia : PeriodoDoDia.Sempre;

    // ------------------------------------------------------------ Regras

    /// <summary>Preenche a entrada de spawn da espécie: peso, habitat, período, nível e nível mínimo do Tamer.</summary>
    public void Aplicar(GameObjectProbability e, DigimonBase f)
    {
        if (e == null || f == null) return;
        var est = DoEstagio(f.Stage);
        var esp = DaEspecie(f.name);
        e.nivel = est.nivel;
        e.tamerMinimo = est.tamerMinimo;
        e.habitats = esp != null && esp.habitatProprio ? esp.habitats : HabitatPadrao(f.Atribute);
        e.periodo = esp != null && esp.periodoProprio ? esp.periodo : PeriodoPadrao(f.Atribute);
        e.bonusHabitat = bonusHabitat;
        e.pesoEfetivo = esp != null && esp.desligado ? 0f : Mathf.Max(0f, est.peso * (esp != null ? esp.multiplicador : 1f));
    }

    /// <summary>Peso desta entrada no sorteio agora (0 = não aparece aqui/agora).</summary>
    public static float Peso(GameObjectProbability e, HabitatDigimon habitat, bool ehDia, int nivelTamer)
    {
        if (e == null) return 0f;
        if ((e.habitats & habitat) == 0) return 0f;
        if (e.periodo == PeriodoDoDia.Dia && !ehDia) return 0f;
        if (e.periodo == PeriodoDoDia.Noite && ehDia) return 0f;
        var peso = e.pesoEfetivo >= 0f ? e.pesoEfetivo : e.probability;
        if (peso <= 0f) return 0f;
        // Especialistas (que não vivem em todo lugar) aparecem mais no habitat deles.
        if (e.habitats != HabitatDigimon.Todos) peso *= Mathf.Max(1f, e.bonusHabitat);
        // Estágios fortes vão aparecendo conforme o Tamer sobe de nível (quase nunca antes disso).
        if (e.tamerMinimo > 0) peso *= Mathf.Clamp((nivelTamer - e.tamerMinimo + 1) / 3f, 0.02f, 1f);
        return peso;
    }
}
