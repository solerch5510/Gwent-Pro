using System.Text.Json;
using System.Text.Json.Serialization;
using Gwent.Engine;

namespace Gwent.Data;

/// <summary>Carga data/cards.json (generado por tools/ExportCards) y arma los mazos de cada facción.</summary>
public sealed class CardCatalog
{
    private readonly List<(CardDef Def, int Count)> _entries;

    private CardCatalog(List<(CardDef, int)> entries) => _entries = entries;

    public IEnumerable<CardDef> All => _entries.Select(e => e.Def);

    public static CardCatalog Load(string path)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter() },
        };
        var raw = JsonSerializer.Deserialize<List<CardJson>>(File.ReadAllText(path), options)
                  ?? throw new InvalidDataException($"{path} está vacío.");

        var entries = raw.Select(c => (new CardDef(
            c.Id, c.Name, c.Faction, c.Kind, c.Rarity, c.Row, c.Power,
            c.Ability ?? Ability.None, c.LeaderAbility ?? LeaderAbility.None, c.Description ?? ""), c.Count)).ToList();
        return new CardCatalog(entries);
    }

    /// <summary>Busca data/cards.json subiendo desde el directorio actual (para tests y consola).</summary>
    public static CardCatalog LoadDefault()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var candidate = Path.Combine(dir.FullName, "data", "cards.json");
            if (File.Exists(candidate)) return Load(candidate);
            dir = dir.Parent;
        }
        throw new FileNotFoundException("No encuentro data/cards.json; ejecuta tools/ExportCards.");
    }

    public CardDef Get(string id) => _entries.First(e => e.Def.Id == id).Def;

    /// <summary>El mazo completo de una facción: todas sus cartas con sus copias, y su líder.</summary>
    public Deck DeckFor(Faction faction)
    {
        var leader = _entries.Single(e => e.Def.Faction == faction && e.Def.Kind == CardKind.Leader).Def;
        var cards = _entries
            .Where(e => e.Def.Faction == faction && e.Def.Kind != CardKind.Leader)
            .SelectMany(e => Enumerable.Repeat(e.Def, e.Count))
            .ToList();
        return new Deck(faction, leader, cards);
    }

    private sealed record CardJson(
        string Id, string Name, Faction Faction, CardKind Kind, Rarity Rarity, RowType? Row, int Power,
        Ability? Ability, LeaderAbility? LeaderAbility, int Count, string? Description);
}
