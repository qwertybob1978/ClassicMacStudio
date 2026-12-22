using System.Text;

namespace ClassicMacIde.Core.Assets;

/// <summary>The family of rules a level pack follows.</summary>
public enum RulesKind
{
    /// <summary>Push crates onto goals (warehouse puzzles). Levels are drawn with # space . $ * @ +.</summary>
    Sokoban,

    /// <summary>Slide numbered tiles into order next to one blank. Levels are drawn with 1-9, a-f and a space for the blank.</summary>
    SlidingTiles,

    /// <summary>A board game: a grid of pieces. Piece glyphs are declared in <see cref="RulesPack.Pieces"/>; '.' is empty.</summary>
    Board,

    /// <summary>A card game: deck, hand size, players and rule text (no grid levels).</summary>
    Cards,
}

public sealed class RulesLevel
{
    public string Name { get; set; } = "Level";

    public List<string> Rows { get; set; } = [];

    /// <summary>The best known move count set from the solver; 0 when unknown.</summary>
    public int ParMoves { get; set; }
}

/// <summary>A piece type of a board game.</summary>
public sealed class BoardPiece
{
    public string Name { get; set; } = "Piece";

    public string Glyph { get; set; } = "P";

    /// <summary>Free-text move rule that the game code implements (kept with the data for the manual and export comments).</summary>
    public string Moves { get; set; } = string.Empty;
}

/// <summary>Deck and deal rules of a card game.</summary>
public sealed class CardRules
{
    public List<string> Suits { get; set; } = ["Clubs", "Diamonds", "Hearts", "Spades"];

    public List<string> Ranks { get; set; } = ["A", "2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K"];

    public int Jokers { get; set; }

    public int Players { get; set; } = 2;

    public int HandSize { get; set; } = 5;

    public int DeckSize => (Suits.Count * Ranks.Count) + Jokers;
}

/// <summary>
/// A puzzle, board or card rules pack: the rule family, its levels or deal rules, and a few named integer rules.
/// Stored as versioned JSON (.cmrules) and exported as C tables; <see cref="RulesChecker"/> proves puzzle levels solvable.
/// </summary>
public sealed class RulesPack
{
    public const int CurrentVersion = 1;
    public const string FileExtension = ".cmrules";
    public const int MaxLevels = 255;
    public const int MaxCells = 64;

    public int Version { get; set; } = CurrentVersion;

    public string Name { get; set; } = "puzzle1";

    public RulesKind Kind { get; set; }

    public int Width { get; set; } = 9;

    public int Height { get; set; } = 7;

    /// <summary>Named integer rules the game code reads (for example move limits); exported as defines.</summary>
    public Dictionary<string, int> Rules { get; set; } = [];

    public List<RulesLevel> Levels { get; set; } = [];

    public List<BoardPiece> Pieces { get; set; } = [];

    public CardRules Cards { get; set; } = new();

    public string ToJson() => System.Text.Json.JsonSerializer.Serialize(this, GameAssetJson.Options);

    public static RulesPack FromJson(string json) => GameAssetJson.Read<RulesPack>(json, "rules pack", p => p.Version, CurrentVersion);

    public static RulesPack Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    /// <summary>Problems that make the pack unusable; empty when valid. Puzzle solvability is checked by <see cref="RulesChecker"/>.</summary>
    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!GameAssetJson.IsIdentifier(Name))
        {
            errors.Add("The pack name must be a C identifier.");
        }

        foreach (var (key, _) in Rules.Where(rule => !GameAssetJson.IsIdentifier(rule.Key)))
        {
            errors.Add($"Rule name '{key}' is not a C identifier.");
        }

        if (Kind == RulesKind.Cards)
        {
            ValidateCards(errors);
            return errors;
        }

        if (Width < 2 || Height < 2 || Width * Height > MaxCells)
        {
            errors.Add($"The grid must be at least 2x2 and at most {MaxCells} cells.");
            return errors;
        }

        if (Levels.Count is < 1 or > MaxLevels)
        {
            errors.Add($"A pack needs 1 to {MaxLevels} levels.");
        }

        if (Kind == RulesKind.Board)
        {
            if (Pieces.Count is < 1 or > 32)
            {
                errors.Add("A board game needs 1 to 32 piece types.");
            }

            if (Pieces.Any(piece => piece.Glyph.Length != 1 || piece.Glyph[0] == '.' || piece.Glyph[0] < 33 || piece.Glyph[0] > 126))
            {
                errors.Add("Each piece glyph must be one printable character other than '.'.");
            }

            if (Pieces.GroupBy(piece => piece.Glyph).Any(group => group.Count() > 1))
            {
                errors.Add("Piece glyphs must be unique.");
            }
        }

        for (var i = 0; i < Levels.Count; i++)
        {
            var level = Levels[i];
            var label = $"Level {i + 1} ({level.Name})";
            if (string.IsNullOrWhiteSpace(level.Name) || level.Name.Length > 16)
            {
                errors.Add($"{label}: use a name of 1 to 16 characters.");
            }

            if (level.Rows.Count != Height || level.Rows.Any(row => row.Length != Width))
            {
                errors.Add($"{label}: needs {Height} rows of {Width} characters.");
                continue;
            }

            if (LevelProblem(level) is { } problem)
            {
                errors.Add($"{label}: {problem}");
            }
        }

        return errors;
    }

    private void ValidateCards(List<string> errors)
    {
        var cards = Cards;
        if (cards.Suits.Count < 1 || cards.Ranks.Count < 1)
        {
            errors.Add("A deck needs at least one suit and one rank.");
            return;
        }

        if (cards.DeckSize > 255)
        {
            errors.Add("A deck can hold at most 255 cards.");
        }

        if (cards.Players is < 1 or > 8 || cards.HandSize < 1)
        {
            errors.Add("Use 1 to 8 players and a positive hand size.");
        }
        else if (cards.Players * cards.HandSize > cards.DeckSize)
        {
            errors.Add($"The deal needs {cards.Players * cards.HandSize} cards but the deck has {cards.DeckSize}.");
        }
    }

    private string? LevelProblem(RulesLevel level)
    {
        switch (Kind)
        {
            case RulesKind.Sokoban:
                return RulesChecker.ParseSokoban(this, level, out _) ;
            case RulesKind.SlidingTiles:
                return RulesChecker.ParseSliding(this, level, out _);
            default:
                var glyphs = Pieces.Select(piece => piece.Glyph[0]).Append('.').ToHashSet();
                var bad = level.Rows.SelectMany(row => row).FirstOrDefault(c => !glyphs.Contains(c));
                return bad == default ? null : $"unknown piece glyph '{bad}'.";
        }
    }

    /// <summary>Exports the pack as portable C89 tables (the same text on every platform; 8-bit targets get a size note).</summary>
    public string ToC(string platformId)
    {
        var problems = Validate();
        if (problems.Count > 0)
        {
            throw new ArgumentException("The rules pack is not valid: " + problems[0]);
        }

        var name = Name;
        var prefix = GameAssetJson.Upper(name);
        var text = new StringBuilder();
        text.AppendLine($"/* {platformId}: {Kind} rules pack '{name}' (generated by the Rules editor) */");
        text.AppendLine($"#define {prefix}_KIND {(int)Kind} /* 0 sokoban, 1 sliding tiles, 2 board, 3 cards */");
        foreach (var (key, value) in Rules.OrderBy(rule => rule.Key, StringComparer.Ordinal))
        {
            text.AppendLine($"#define {prefix}_RULE_{GameAssetJson.Upper(key)} {value}");
        }

        if (Kind == RulesKind.Cards)
        {
            text.AppendLine($"#define {prefix}_SUITS {Cards.Suits.Count}");
            text.AppendLine($"#define {prefix}_RANKS {Cards.Ranks.Count}");
            text.AppendLine($"#define {prefix}_JOKERS {Cards.Jokers}");
            text.AppendLine($"#define {prefix}_DECK {Cards.DeckSize}");
            text.AppendLine($"#define {prefix}_PLAYERS {Cards.Players}");
            text.AppendLine($"#define {prefix}_HAND {Cards.HandSize}");
            text.Append(GameAssetJson.Strings(name + "_suits", Cards.Suits));
            text.Append(GameAssetJson.Strings(name + "_ranks", Cards.Ranks));
            return text.ToString();
        }

        var cells = Levels.SelectMany(level => level.Rows.SelectMany(row => row)).Select(c => (byte)c).ToArray();
        text.AppendLine($"#define {prefix}_WIDTH {Width}");
        text.AppendLine($"#define {prefix}_HEIGHT {Height}");
        text.AppendLine($"#define {prefix}_LEVELS {Levels.Count}");
        if (GameAssetJson.IsEightBit(platformId) && cells.Length > 6000)
        {
            text.AppendLine($"/* warning: {cells.Length} bytes of level data is large for an 8-bit target. */");
        }

        text.AppendLine($"/* {name}_cells: level after level, row-major, one ASCII character per cell */");
        text.Append(GameAssetJson.Bytes(name + "_cells", cells, Width));
        text.AppendLine($"/* {name}_par: shortest known solution in moves (0 = unknown, capped at 255) */");
        text.Append(GameAssetJson.Bytes(name + "_par", Levels.Select(level => (byte)Math.Min(level.ParMoves, 255)).ToArray()));
        text.Append(GameAssetJson.Strings(name + "_names", Levels.Select(level => level.Name).ToArray()));
        if (Kind == RulesKind.Board)
        {
            text.AppendLine($"#define {prefix}_PIECES {Pieces.Count}");
            text.AppendLine("/* piece glyphs; rules: " + string.Join("; ", Pieces.Select(piece => $"{piece.Glyph} {piece.Name}: {piece.Moves}".Replace("*/", "* /"))) + " */");
            text.Append(GameAssetJson.Bytes(name + "_piece_glyphs", Pieces.Select(piece => (byte)piece.Glyph[0]).ToArray()));
        }

        return text.ToString();
    }

    public static RulesPack SampleSokoban() => new()
    {
        Name = "depot",
        Kind = RulesKind.Sokoban,
        Width = 9,
        Height = 7,
        Rules = { ["move_limit"] = 200 },
        Levels =
        [
            new() { Name = "First push", Rows = ["#########", "#       #", "#  $ .  #", "#   @   #", "#       #", "#       #", "#########"] },
            new() { Name = "Two crates", Rows = ["#########", "# .   . #", "#  $ $  #", "#   @   #", "#       #", "#       #", "#########"] },
        ],
    };

    public static RulesPack SampleSliding() => new()
    {
        Name = "slide",
        Kind = RulesKind.SlidingTiles,
        Width = 3,
        Height = 3,
        Levels = [new() { Name = "Warm up", Rows = ["123", "4 6", "758"] }],
    };

    public static RulesPack SampleBoard() => new()
    {
        Name = "checkers",
        Kind = RulesKind.Board,
        Width = 8,
        Height = 8,
        Pieces = [new() { Name = "Red man", Glyph = "r", Moves = "diagonal forward, jump to capture" }, new() { Name = "Blue man", Glyph = "b", Moves = "diagonal forward, jump to capture" }],
        Levels = [new() { Name = "Opening", Rows = [".b.b.b.b", "b.b.b.b.", ".b.b.b.b", "........", "........", "r.r.r.r.", ".r.r.r.r", "r.r.r.r."] }],
    };

    public static RulesPack SampleCards() => new() { Name = "cards", Kind = RulesKind.Cards, Rules = { ["aces_high"] = 1 } };
}
