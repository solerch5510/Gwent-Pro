// ExportCards: lee los ScriptableObjects de cartas del proyecto Unity (.asset, en YAML)
// y genera engine/data/cards.json. Unity sigue siendo la fuente de verdad de los datos.
//
// Uso:  dotnet run --project tools/ExportCards -- "<ruta a Deck Cards Prefabs>" "<salida cards.json>"

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

string assetsDir = args.Length > 0 ? args[0] : Path.Combine("..", "Gwent Pro", "Assets", "Prefabs", "Deck Cards Prefabs");
string output = args.Length > 1 ? args[1] : Path.Combine("data", "cards.json");

if (!Directory.Exists(assetsDir))
{
    Console.Error.WriteLine($"No existe la carpeta de cartas: {assetsDir}");
    return 1;
}

var raw = Directory.EnumerateFiles(assetsDir, "*.asset", SearchOption.AllDirectories)
    .OrderBy(p => p, StringComparer.Ordinal)
    .Select(ReadAsset)
    .ToList();

var groups = raw.GroupBy(c => (c.Faction, c.Name)).ToList();
var cards = new List<CardJson>();

foreach (var g in groups)
{
    var first = g.First();
    // Todas las copias de una carta deberían tener los mismos datos de juego.
    foreach (var other in g.Skip(1))
    {
        if (other with { File = first.File, Description = first.Description } != first)
        {
            Console.Error.WriteLine($"Aviso: '{first.Name}' tiene copias distintas ({first.File} / {other.File}); uso la primera.");
        }
    }
    cards.Add(ToJson(first, g.Count()));
}

cards = cards.OrderBy(c => c.Faction).ThenBy(c => c.Kind).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
var options = new JsonSerializerOptions
{
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
};
File.WriteAllText(output, JsonSerializer.Serialize(cards, options) + Environment.NewLine);

foreach (var f in cards.GroupBy(c => c.Faction))
{
    int deck = f.Where(c => c.Kind != "Leader").Sum(c => c.Count);
    Console.WriteLine($"{f.Key}: {deck} cartas de mazo, {f.Count(c => c.Kind == "Leader")} líder(es)");
}
Console.WriteLine($"Escrito {output} ({cards.Count} cartas distintas, {raw.Count} archivos .asset)");
return 0;

static RawCard ReadAsset(string path)
{
    var fields = new Dictionary<string, string>();
    foreach (var line in File.ReadLines(path))
    {
        // Solo nos interesan los campos de primer nivel de la clase Card2 ("  campo: valor").
        if (!line.StartsWith("  ") || line.StartsWith("   ")) continue;
        int colon = line.IndexOf(':');
        if (colon < 0) continue;
        string key = line.Substring(2, colon - 2);
        string value = line.Substring(colon + 1).Trim();
        if (value.Length >= 2 && value[0] == '\'' && value[^1] == '\'')
            value = value[1..^1].Replace("''", "'");
        fields[key] = value;
    }

    string Get(string k) => fields.TryGetValue(k, out var v) ? v : "";
    int GetInt(string k) => int.TryParse(Get(k), out var v) ? v : 0; // Unity omite los valores por defecto (0)

    return new RawCard(
        Name: Get("name").Trim(),
        Power: GetInt("basedPower"),
        Effect: GetInt("whichEffectIs"),
        Zone: Get("Zone").Trim(),
        Faction: GetInt("playerID") == 1 ? "Paladins" : "Monsters",
        ClassCard: Get("classCard").Trim(),
        Description: Get("description").Trim(),
        File: Path.GetFileName(path));
}

static CardJson ToJson(RawCard c, int count)
{
    string kind, rarity = "Silver";
    string? row = null, ability = null, leaderAbility = null;

    switch (c.ClassCard)
    {
        case "SilverCard":
        case "GoldenCard":
            kind = "Unit";
            rarity = c.ClassCard == "GoldenCard" ? "Gold" : "Silver";
            row = c.Zone;
            ability = c.Effect switch
            {
                0 => "None",
                1 => "KillWeakestEnemy",
                2 => "KillStrongest",
                3 => "Draw1",
                4 => "KillSmallestRow",
                5 => "Average",
                6 or 7 => "SameCardMultiplier", // 6 = J1, 7 = J2: es el mismo efecto
                9 => "Dsl",
                10 => "Minus5Strongest",
                _ => throw new InvalidDataException($"Efecto desconocido {c.Effect} en {c.File}"),
            };
            break;
        case "Clima" when c.Name == "Sale el Sol":
            kind = "Clear";
            break;
        case "Clima":
            kind = "Weather";
            row = c.Zone switch
            {
                "C(M)" => "Melee",
                "C(R)" => "Range",
                "C(S)" => "Siege",
                _ => throw new InvalidDataException($"Zona de clima desconocida {c.Zone} en {c.File}"),
            };
            break;
        case "Buff":
            kind = "Buff";
            break;
        case "Decoy Card":
            kind = "Decoy";
            break;
        case "MasterCard":
            kind = "Leader";
            // Las habilidades de los líderes estaban escritas a mano en GameManager / Points_Counter2.
            leaderAbility = c.Name switch
            {
                "Ethernythus" => "WinsTies",
                "Lord del Caos" => "KeepsRandomUnit",
                _ => "None",
            };
            break;
        default:
            throw new InvalidDataException($"classCard desconocida '{c.ClassCard}' en {c.File}");
    }

    return new CardJson(
        Id: $"{c.Faction.ToLowerInvariant()}.{Slug(c.Name)}",
        Name: c.Name,
        Faction: c.Faction,
        Kind: kind,
        Rarity: rarity,
        Row: row,
        Power: c.Power,
        Ability: ability,
        LeaderAbility: leaderAbility,
        Count: kind == "Leader" ? 1 : count,
        Description: c.Description);
}

static string Slug(string name)
{
    var chars = name.ToLowerInvariant()
        .Normalize(System.Text.NormalizationForm.FormD)
        .Where(ch => char.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
        .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-');
    return string.Join('-', new string(chars.ToArray()).Split('-', StringSplitOptions.RemoveEmptyEntries));
}

record RawCard(string Name, int Power, int Effect, string Zone, string Faction, string ClassCard, string Description, string File);

record CardJson(string Id, string Name, string Faction, string Kind, string Rarity, string? Row, int Power,
                string? Ability, string? LeaderAbility, int Count, string Description);
