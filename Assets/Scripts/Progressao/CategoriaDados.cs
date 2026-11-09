using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Categoria de um Encrypted Data pelo tipo do lugar no mapa (OpenStreetMap): cada uma tem uma cor no mapa e dá
/// itens que combinam com o lugar (mercado = comida, farmácia = cura, academia = discos de batalha...).
/// </summary>
public class CategoriaDados
{
    public string Id;
    public string Nome;          // nome mostrado na tela ("Market")
    public string Dica;          // "Food and fruits"
    public Color Cor;            // cor do ponto no mapa e do QR
    public string[] Itens;       // itens típicos (sorteados pela chance de cada um)
    public int BitsExtra;        // bits a mais (bancos, lojas)
    public string[] Tipos;       // tipos do OpenStreetMap que caem nesta categoria

    /// <summary>Dos 3 itens, quantos saem da lista típica (o resto é sorteio geral).</summary>
    public const int ItensTipicos = 2;

    public static readonly CategoriaDados Geral = new CategoriaDados
    {
        Id = "geral", Nome = "Data lost on the map", Dica = "Random items", Cor = Color.white, Itens = new string[0], Tipos = new string[0]
    };

    public static readonly CategoriaDados[] Todas =
    {
        new CategoriaDados { Id = "mercado", Nome = "Market", Dica = "Food: meat, fruits and fish", Cor = new Color(0.45f, 0.9f, 0.35f),
            Tipos = new[] { "grocery", "supermarket", "convenience", "marketplace", "greengrocer", "butcher", "deli" },
            Itens = new[] { "meat", "giant_meat", "sirloin", "blue_apple", "red_berry", "big_berry", "orange_banana", "digitrout", "digisnapper", "digicatfish", "supercarrot", "spiny_green", "hawk_radish" } },
        new CategoriaDados { Id = "padaria", Nome = "Bakery", Dica = "Sweet treats that cheer up", Cor = new Color(1f, 0.75f, 0.4f),
            Tipos = new[] { "bakery", "pastry", "confectionery" },
            Itens = new[] { "sweet_nut", "big_berry", "calm_berry", "happymushroom", "red_berry", "gold_acorn" } },
        new CategoriaDados { Id = "farmacia", Nome = "Pharmacy", Dica = "Healing items and medicine", Cor = new Color(0.35f, 0.95f, 0.8f),
            Tipos = new[] { "pharmacy", "chemist", "hospital", "clinic", "doctors", "dentist", "veterinary" },
            Itens = new[] { "bandage", "small_recovery", "medium_recovery", "large_recovery", "medicine", "double_floppy", "super_recovery" } },
        new CategoriaDados { Id = "restaurante", Nome = "Restaurant", Dica = "Hearty meals", Cor = new Color(1f, 0.5f, 0.35f),
            Tipos = new[] { "restaurant", "fast_food", "food_court", "cafe", "ice_cream", "bar", "pub", "beer" },
            Itens = new[] { "sirloin", "giant_meat", "deluxe_mushroom", "chain_melon", "ice_mushroom", "digiseabass", "black_trout", "happymushroom" } },
        new CategoriaDados { Id = "escola", Nome = "School", Dica = "Study: INT and SP", Cor = new Color(0.55f, 0.65f, 1f),
            Tipos = new[] { "school", "college", "university", "kindergarten", "library", "museum", "art_gallery", "gallery" },
            Itens = new[] { "training_manual", "brain_chip", "hawk_radish", "mp_floppy", "medium_mp", "large_mp" } },
        new CategoriaDados { Id = "esporte", Nome = "Sports", Dica = "Battle disks and training", Cor = new Color(1f, 0.35f, 0.4f),
            Tipos = new[] { "stadium", "sports_centre", "pitch", "sport", "fitness_centre", "gym", "swimming_pool" },
            Itens = new[] { "offense_disk", "defense_disk", "speed_disk", "offense_chip", "defense_chip", "quick_chip", "supercarrot", "spiny_green", "protection" } },
        new CategoriaDados { Id = "parque", Nome = "Park", Dica = "Fruits, mushrooms and Digilures", Cor = new Color(0.25f, 0.8f, 0.45f),
            Tipos = new[] { "park", "garden", "playground", "nature_reserve", "zoo" },
            Itens = new[] { "red_berry", "blue_apple", "calm_berry", "digimushroom", "ice_mushroom", "gold_acorn", "sweet_nut", global::Itens.Digilure } },
        new CategoriaDados { Id = "templo", Nome = "Landmark", Dica = "Rare items", Cor = new Color(0.85f, 0.55f, 1f),
            Tipos = new[] { "place_of_worship", "church", "christian", "monument", "memorial", "statue", "artwork", "attraction", "viewpoint", "theatre", "cinema", "town_hall", "townhall", "courthouse" },
            Itens = new[] { "omni_disk", "protection", "double_floppy", "gold_acorn", "large_mp", global::Itens.Digilure, "omnipotent" } },
        new CategoriaDados { Id = "loja", Nome = "Shop", Dica = "Extra bits and care items", Cor = new Color(1f, 0.85f, 0.3f), BitsExtra = 60,
            Tipos = new[] { "shop", "clothes", "clothing_store", "mall", "department_store", "bank", "atm", "electronics", "hardware" },
            Itens = new[] { "port_potty", "rest_pillow", "mp_floppy", "small_recovery", "offense_disk", "defense_disk" } },
        new CategoriaDados { Id = "estacao", Nome = "Station", Dica = "Energy for the journey", Cor = new Color(0.4f, 0.8f, 1f),
            Tipos = new[] { "fuel", "bus", "bus_stop", "station", "railway", "lodging", "hotel" },
            Itens = new[] { "orange_banana", "digimushroom", "blue_apple", "rest_pillow", "mp_floppy" } },
    };

    private static Dictionary<string, CategoriaDados> _porTipo;

    /// <summary>A categoria do tipo de lugar (ou <see cref="Geral"/>).</summary>
    public static CategoriaDados De(string tipo)
    {
        if (string.IsNullOrEmpty(tipo)) return Geral;
        if (_porTipo == null)
        {
            _porTipo = new Dictionary<string, CategoriaDados>();
            foreach (var c in Todas) foreach (var t in c.Tipos) _porTipo[t] = c;
        }
        return _porTipo.TryGetValue(tipo, out var cat) ? cat : Geral;
    }

    /// <summary>Sorteia um item típico do lugar, pela chance de cada um no nível do Tamer.</summary>
    public string SortearTipico(System.Random rnd, int nivelTamer)
    {
        if (Itens.Length == 0) return global::Itens.Sortear(rnd, nivelTamer);
        var pesos = new float[Itens.Length];
        var total = 0f;
        for (var i = 0; i < Itens.Length; i++)
        {
            var def = global::Itens.Buscar(Itens[i]);
            if (def == null) continue;
            // Itens fortes demais para o nível continuam possíveis aqui, só bem raros.
            var w = global::Itens.PesoNoNivel(def, nivelTamer);
            if (w <= 0f) w = def.Peso * 0.08f;
            if (def.Id == global::Itens.Digilure) w = 0.6f;
            pesos[i] = w;
            total += w;
        }
        if (total <= 0f) return global::Itens.Sortear(rnd, nivelTamer);
        var r = rnd.NextDouble() * total;
        for (var i = 0; i < Itens.Length; i++)
        {
            r -= pesos[i];
            if (r <= 0) return Itens[i];
        }
        return Itens[Itens.Length - 1];
    }
}
