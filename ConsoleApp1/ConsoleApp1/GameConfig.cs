using System.Text.Json;

namespace ConsoleApp1;

public sealed class PieceDefinition
{
    /// <summary>方块名称，在开局测试设置中用作方块标识。</summary>
    public string Name { get; init; } = "Piece";
    /// <summary>方块矩阵的逐行字符；1 表示有方块，0 表示空白。</summary>
    public string[] Rows { get; init; } = [];

    /// <summary>把 JSON 中的字符串矩阵转换为碰撞检测使用的布尔矩阵。</summary>
    public bool[,] ToCells()
    {
        // 空矩阵或空行无法表示有效方块。
        if (Rows.Length == 0 || Rows.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException($"方块 {Name} 没有有效形状。");

        // width：形状矩阵的列数；所有行都必须有相同宽度。
        int width = Rows[0].Length;
        // 只允许 0/1 且至少包含一个 1，防止空方块进入游戏循环。
        if (width == 0 || Rows.Any(row => row.Length != width || row.Any(ch => ch is not ('0' or '1')))
            || Rows.All(row => row.All(ch => ch == '0')))
            throw new InvalidDataException($"方块 {Name} 的形状格式无效。");

        // cells：与 Rows 对应的二维碰撞矩阵，true 表示方块实体占据该格。
        var cells = new bool[Rows.Length, width];
        // y：当前遍历的矩阵行；x：当前遍历的矩阵列。
        for (int y = 0; y < Rows.Length; y++)
            for (int x = 0; x < width; x++)
                cells[y, x] = Rows[y][x] == '1';
        return cells;
    }
}

public sealed class GameConfig
{
    /// <summary>游戏区域列数，按作业要求固定为 12。</summary>
    public int Width { get; init; } = 12;
    /// <summary>游戏区域行数，按作业要求固定为 16。</summary>
    public int Height { get; init; } = 16;
    /// <summary>每升一级需要清除的累计行数。</summary>
    public int LinesPerLevel { get; init; } = 10;
    /// <summary>第一级方块自动下落的时间间隔，单位毫秒。</summary>
    public int BaseDropMilliseconds { get; init; } = 700;
    /// <summary>每升一级减少的下落间隔，单位毫秒。</summary>
    public int SpeedupMillisecondsPerLevel { get; init; } = 60;
    /// <summary>等级加速后的最小下落间隔，单位毫秒。</summary>
    public int MinimumDropMilliseconds { get; init; } = 90;
    /// <summary>本局使用的计分方案名称，必须能在 ScoringModes 中找到。</summary>
    public string ActiveScoringMode { get; init; } = "Linear";
    /// <summary>可供 JSON 选择的计分方案集合。</summary>
    public ScoringModeDefinition[] ScoringModes { get; init; } = DefaultScoringModes();
    /// <summary>所有可配置的方块形状集合。</summary>
    public PieceDefinition[] Pieces { get; init; } = DefaultPieces();
    /// <summary>本局使用的玩法名称，必须能在 Modes 中找到。</summary>
    public string ActiveMode { get; init; } = "Classic";
    /// <summary>经典、限时目标等玩法的规则集合。</summary>
    public GameModeDefinition[] Modes { get; init; } = DefaultModes();
    /// <summary>用于固定棋盘内容和方块顺序的测试开局设置。</summary>
    public TestSetupDefinition TestSetup { get; init; } = new();

    /// <summary>返回名称与 ActiveMode 相符的玩法；非法配置回退到经典模式。</summary>
    public GameModeDefinition SelectedMode => Modes.FirstOrDefault(mode =>
        string.Equals(mode.Name, ActiveMode, StringComparison.OrdinalIgnoreCase)) ?? DefaultModes()[0];

    /// <summary>返回名称与 ActiveScoringMode 相符的计分方案；找不到时回退到线性计分。</summary>
    public ScoringModeDefinition SelectedScoringMode => ScoringModes.FirstOrDefault(mode =>
        string.Equals(mode.Name, ActiveScoringMode, StringComparison.OrdinalIgnoreCase)) ?? DefaultScoringModes()[0];

    /// <summary>根据本次消行数查当前计分表；没有对应表项时按 PointsPerLine × 行数计分。</summary>
    /// <param name="lines">一次消除的行数。</param>
    /// <returns>本次消行应增加的分数。</returns>
    public long ScoreForLines(int lines)
    {
        // 非正数不是有效消行结果，因此分数为 0。
        if (lines <= 0) return 0;
        // mode：当前被选中的计分方案。
        var mode = SelectedScoringMode;
        // 有对应行数的规则时使用表格分数。
        if (mode.Rules.Length > 0)
        {
            // rule：与本次实际消行数匹配的计分规则；没有则使用线性后备公式。
            var rule = mode.Rules.FirstOrDefault(rule => rule.Lines == lines);
            if (rule is not null) return rule.Points;
        }
        return (long)mode.PointsPerLine * lines;
    }

    public static GameConfig Default => new();

    /// <summary>从 JSON 文件加载设置；缺失、损坏或校验失败时返回内置默认配置。</summary>
    /// <param name="path">JSON 配置文件完整路径。</param>
    public static GameConfig Load(string path)
    {
        try
        {
            // 配置缺失时使用代码中的默认值，不让启动失败。
            if (!File.Exists(path)) return Default;
            // config：反序列化后的设置对象，Deserialize 不会读取或执行任何游戏逻辑。
            var config = JsonSerializer.Deserialize<GameConfig>(File.ReadAllText(path), JsonOptions());
            // 只有整个对象通过约束检查才交给游戏使用。
            return Validate(config) ? config! : Default;
        }
        // IO、权限、JSON 语法或形状数据错误都回退默认值，避免配置错误导致崩溃。
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            return Default;
        }
    }

    /// <summary>配置文件不存在时，把内置默认设置写到指定路径，便于用户查看和编辑。</summary>
    /// <param name="path">应创建的 JSON 文件完整路径。</param>
    public static void WriteDefault(string path)
    {
        try
        {
            // 已有文件可能是用户自定义内容，因此不覆盖。
            if (File.Exists(path)) return;
            File.WriteAllText(path, JsonSerializer.Serialize(Default, JsonOptions()));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>检查棋盘、计分模式、方块、玩法和测试开局字段是否互相匹配。</summary>
    /// <param name="config">待检查的配置对象。</param>
    /// <returns>全部有效时为 true，否则为 false。</returns>
    public static bool Validate(GameConfig? config)
    {
        // 检查必需集合、数字范围、名称唯一性和当前选择是否存在。
        if (config is null || config.Width != 12 || config.Height != 16
            || config.LinesPerLevel < 1
            || config.BaseDropMilliseconds < 1 || config.SpeedupMillisecondsPerLevel < 0
            || config.MinimumDropMilliseconds < 1 || config.MinimumDropMilliseconds > config.BaseDropMilliseconds
            || config.ScoringModes is null || config.ScoringModes.Length == 0
            || config.ScoringModes.Any(mode => mode is null || string.IsNullOrWhiteSpace(mode.Name)
                || mode.PointsPerLine < 1 || mode.Rules is null
                || mode.Rules.Any(rule => rule is null || rule.Lines < 1 || rule.Points < 0)
                || mode.Rules.Select(rule => rule.Lines).Distinct().Count() != mode.Rules.Length)
            || config.ScoringModes.Select(mode => mode.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != config.ScoringModes.Length
            || string.IsNullOrWhiteSpace(config.ActiveScoringMode)
            || !config.ScoringModes.Any(mode => string.Equals(mode.Name, config.ActiveScoringMode, StringComparison.OrdinalIgnoreCase))
            || config.Pieces is null || config.Pieces.Length == 0
            || config.Pieces.Any(piece => piece is null)
            || config.Modes is null || config.Modes.Length == 0
            || string.IsNullOrWhiteSpace(config.ActiveMode)
            || config.Pieces.Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != config.Pieces.Length)
            return false;

        // 检查测试行数、12 格模板和指定方块名称是否合法。
        if (config.TestSetup is null
            || config.TestSetup.InitialRowsFromBottom < 0 || config.TestSetup.InitialRowsFromBottom > config.Height
            || config.TestSetup.InitialRowPattern is null || config.TestSetup.InitialRowPattern.Length != config.Width
            || config.TestSetup.InitialRowPattern.Any(cell => cell is not ('0' or '1'))
            || !string.IsNullOrWhiteSpace(config.TestSetup.StartingPiece)
                && !config.Pieces.Any(piece => string.Equals(piece.Name, config.TestSetup.StartingPiece, StringComparison.OrdinalIgnoreCase))
            || !string.IsNullOrWhiteSpace(config.TestSetup.NextPiece)
                && !config.Pieces.Any(piece => string.Equals(piece.Name, config.TestSetup.NextPiece, StringComparison.OrdinalIgnoreCase)))
            return false;

        // 检查每个玩法的时间、目标行数、起始等级和名称。
        if (config.Modes.Any(mode => mode is null || string.IsNullOrWhiteSpace(mode.Name) || mode.TargetLines < 0
                || mode.TimeLimitSeconds < 0 || mode.StartingLevel < 1)
            || config.Modes.Select(mode => mode.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != config.Modes.Length
            || !config.Modes.Any(mode => string.Equals(mode.Name, config.ActiveMode, StringComparison.OrdinalIgnoreCase)))
            return false;

        try
        {
            // 验证每个方块矩阵都有相同宽度且包含有效的 0/1 数据。
            foreach (var piece in config.Pieces)
                if (string.IsNullOrWhiteSpace(piece.Name) || piece.ToCells().Length == 0) return false;
            return true;
        }
        catch (InvalidDataException) { return false; }
    }

    /// <summary>返回 JSON 读写的通用选项；属性名称大小写不敏感并使用缩进输出。</summary>
    private static JsonSerializerOptions JsonOptions() => new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    /// <summary>创建默认七种俄罗斯方块的名称和形状矩阵。</summary>
    private static PieceDefinition[] DefaultPieces() =>
    [
        new() { Name = "I", Rows = ["1111"] },
        new() { Name = "O", Rows = ["11", "11"] },
        new() { Name = "T", Rows = ["010", "111"] },
        new() { Name = "S", Rows = ["011", "110"] },
        new() { Name = "Z", Rows = ["110", "011"] },
        new() { Name = "J", Rows = ["100", "111"] },
        new() { Name = "L", Rows = ["001", "111"] }
    ];

    /// <summary>创建原始线性计分和多行奖励计分两种方案。</summary>
    private static ScoringModeDefinition[] DefaultScoringModes() =>
    [
        new() { Name = "Linear", PointsPerLine = 100 },
        new() { Name = "MultiLineBonus", PointsPerLine = 100, Rules =
        [
            new() { Lines = 1, Points = 100 },
            new() { Lines = 2, Points = 400 },
            new() { Lines = 3, Points = 800 },
            new() { Lines = 4, Points = 1600 }
        ] }
    ];

    /// <summary>创建不计时的经典玩法和限时目标玩法。</summary>
    private static GameModeDefinition[] DefaultModes() =>
    [
        new() { Name = "Classic", StartingLevel = 1 },
        new() { Name = "TimedTarget", StartingLevel = 1, TargetLines = 10, TimeLimitSeconds = 120 }
    ];
}

public sealed class LineScoreRule
{
    /// <summary>一次消除的行数。</summary>
    public int Lines { get; init; }
    /// <summary>消除该行数时增加的分数。</summary>
    public long Points { get; init; }
}

public sealed class ScoringModeDefinition
{
    /// <summary>计分方案名称，供 ActiveScoringMode 选择。</summary>
    public string Name { get; init; } = "Linear";
    /// <summary>未命中 Rules 表项时，每消一行的后备分数。</summary>
    public int PointsPerLine { get; init; } = 100;
    /// <summary>可选的非线性消行得分表；空表表示始终使用线性公式。</summary>
    public LineScoreRule[] Rules { get; init; } = [];
}

public sealed class TestSetupDefinition
{
    /// <summary>true 时使用以下测试棋盘和指定方块；false 时使用随机空棋盘。</summary>
    public bool Enabled { get; init; }
    /// <summary>从底行向上重复铺设的行数。</summary>
    public int InitialRowsFromBottom { get; init; }
    /// <summary>每行 12 个 0/1 字符的填充模板；1 为占用格，0 为空格。</summary>
    public string InitialRowPattern { get; init; } = "000000000000";
    /// <summary>测试开局的活动方块名称；空值表示随机选择。</summary>
    public string? StartingPiece { get; init; }
    /// <summary>活动方块之后进入的下一个方块名称；空值表示随机选择。</summary>
    public string? NextPiece { get; init; }
}

public sealed class GameModeDefinition
{
    /// <summary>玩法名称，供 ActiveMode 选择。</summary>
    public string Name { get; init; } = "Classic";
    /// <summary>本玩法开始时的等级。</summary>
    public int StartingLevel { get; init; } = 1;
    /// <summary>目标消行数；0 表示没有行数目标。</summary>
    public int TargetLines { get; init; }
    /// <summary>倒计时秒数；0 表示不限时。</summary>
    public int TimeLimitSeconds { get; init; }
}
