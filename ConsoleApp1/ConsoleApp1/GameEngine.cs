namespace ConsoleApp1;

/// <summary>纯数据形式的游戏快照；不持有控制台或窗口对象，可以单独创建和复制。</summary>
public sealed class GameState
{
    // _board：固定 16 行、12 列的已落地方块占用表；活动方块不写入此表。
    private readonly bool[,] _board;

    /// <summary>棋盘列数。</summary>
    public int Width { get; }
    /// <summary>棋盘行数。</summary>
    public int Height { get; }
    /// <summary>本局累计分数。</summary>
    public long Score { get; internal set; }
    /// <summary>本局累计消除行数。</summary>
    public int LinesCleared { get; internal set; }
    /// <summary>当前等级，等级越高下落越快。</summary>
    public int Level { get; internal set; } = 1;
    /// <summary>当前是否暂停。</summary>
    public bool IsPaused { get; internal set; }
    /// <summary>当前局是否结束，包括失败和目标达成。</summary>
    public bool IsGameOver { get; internal set; }
    /// <summary>限时目标玩法是否已达成。</summary>
    public bool IsVictory { get; internal set; }
    /// <summary>当前局是否使用了 JSON 测试开局。</summary>
    public bool IsTestSetup { get; internal set; }
    /// <summary>当前玩法名称，例如 Classic 或 TimedTarget。</summary>
    public string ModeName { get; internal set; } = "Classic";
    /// <summary>限时玩法剩余秒数；没有时间限制时为 null。</summary>
    public int? RemainingSeconds { get; internal set; }
    // ElapsedMilliseconds：限时玩法已运行的毫秒数，不计暂停时间。
    internal long ElapsedMilliseconds { get; set; }
    /// <summary>当前正在下落的方块名称。</summary>
    public string? ActivePieceName { get; internal set; }
    /// <summary>当前预览区显示的下一个方块名称。</summary>
    public string? NextPieceName { get; internal set; }
    /// <summary>以副本形式公开当前方块形状，避免外部直接改动引擎内部矩阵。</summary>
    public bool[,]? CurrentShape => ActiveCells is null ? null : (bool[,])ActiveCells.Clone();
    /// <summary>当前方块矩阵左上角的棋盘列坐标。</summary>
    public int ActiveX { get; internal set; }
    /// <summary>当前方块矩阵左上角的棋盘行坐标。</summary>
    public int ActiveY { get; internal set; }
    // ActiveCells：活动方块的局部布尔矩阵；true 表示该局部格子有方块。
    internal bool[,]? ActiveCells { get; set; }

    /// <summary>创建指定尺寸的空棋盘；正式游戏棋盘固定为 12×16。</summary>
    /// <param name="width">棋盘列数，必须为 12。</param>
    /// <param name="height">棋盘行数，必须为 16。</param>
    public GameState(int width = 12, int height = 16)
    {
        // width 和 height：验证调用方创建的棋盘尺寸符合题目固定规格。
        if (width != 12 || height != 16)
            throw new ArgumentOutOfRangeException(nameof(width), "棋盘必须为 12 列 × 16 行。");
        // 保存棋盘尺寸，后续碰撞检测和界面渲染都读取这两个值。
        Width = width;
        Height = height;
        // _board 的 bool 默认值为 false，即新棋盘中的格子全部为空。
        _board = new bool[height, width];
    }

    /// <summary>复制另一份游戏状态的全部数据；内部数组分别复制，不共享可变内存。</summary>
    /// <param name="source">要复制的源状态。</param>
    private GameState(GameState source)
    {
        // width/height 由源棋盘决定，本项目的源状态始终为 12×16。
        Width = source.Width;
        Height = source.Height;
        // Clone 创建独立的棋盘数组，副本上的改格不会影响源状态。
        _board = (bool[,])source._board.Clone();
        // 复制标量状态：分数、消行数、等级和暂停/结束标记。
        Score = source.Score;
        LinesCleared = source.LinesCleared;
        Level = source.Level;
        IsPaused = source.IsPaused;
        IsGameOver = source.IsGameOver;
        IsVictory = source.IsVictory;
        IsTestSetup = source.IsTestSetup;
        ModeName = source.ModeName;
        RemainingSeconds = source.RemainingSeconds;
        ElapsedMilliseconds = source.ElapsedMilliseconds;
        ActivePieceName = source.ActivePieceName;
        NextPieceName = source.NextPieceName;
        ActiveX = source.ActiveX;
        ActiveY = source.ActiveY;
        // 活动方块矩阵也单独复制；空值表示当前没有活动方块。
        ActiveCells = source.ActiveCells is null ? null : (bool[,])source.ActiveCells.Clone();
    }

    /// <summary>读取棋盘中一个格子是否已被锁定方块占据。</summary>
    /// <param name="x">目标格的列坐标，从左向右由 0 开始。</param>
    /// <param name="y">目标格的行坐标，从上向下由 0 开始。</param>
    /// <returns>已占用返回 true，空格返回 false。</returns>
    public bool CellAt(int x, int y)
    {
        // x/y：先检查索引范围，避免非法坐标访问数组时造成不可读错误。
        if ((uint)x >= Width || (uint)y >= Height) throw new ArgumentOutOfRangeException();
        // 二维数组按“行、列”访问，因此索引顺序是 [y, x]。
        return _board[y, x];
    }

    /// <summary>设置一个棋盘格的占用状态；主要用于配置测试开局和单元测试。</summary>
    /// <param name="x">目标格的列坐标。</param>
    /// <param name="y">目标格的行坐标。</param>
    /// <param name="occupied">true 表示填入白色占用格，false 表示清空。</param>
    public void SetCell(int x, int y, bool occupied = true)
    {
        // x/y：防止测试或外部调用写入棋盘范围之外。
        if ((uint)x >= Width || (uint)y >= Height) throw new ArgumentOutOfRangeException();
        // occupied：要写入的格子状态。
        _board[y, x] = occupied;
    }

    /// <summary>创建当前状态的深拷贝，副本可独立交给其他逻辑或界面使用。</summary>
    public GameState Clone() => new(this);
    // Board：只在本程序集内供引擎碰撞、合并和消行使用的底层数组。
    internal bool[,] Board => _board;
}

/// <summary>执行俄罗斯方块规则；不读取键盘，也不调用控制台绘图 API。</summary>
public sealed class GameEngine
{
    // _config：经过校验的整体游戏设置。
    private readonly GameConfig _config;
    // _mode：当前选中的玩法规则，例如计时上限和目标消行数。
    private readonly GameModeDefinition _mode;
    // _pieces：按名称索引方块定义，便于测试开局按名称选方块。
    private readonly Dictionary<string, PieceDefinition> _pieces;
    // _random：正常游戏中产生随机方块的随机数源。
    private readonly Random _random;
    // _sequence：测试时可注入的确定性方块序列；用完后回到随机选择。
    private readonly IEnumerator<string>? _sequence;
    // _state：当前正在被引擎更新的游戏状态。
    private readonly GameState _state;

    /// <summary>公开只读引用，界面读取它来显示游戏当前状态。</summary>
    public GameState State => _state;
    /// <summary>最近一次锁定方块动作清掉的行数；没有消行时为 0。</summary>
    public int RowsClearedLastAction { get; private set; }

    /// <summary>创建空状态并启动一局游戏。</summary>
    /// <param name="config">游戏规则；null 时使用程序默认值。</param>
    /// <param name="randomSeed">随机种子；用于可重复的自动化测试。</param>
    /// <param name="pieceSequence">测试用固定方块名称序列；null 时使用随机方块。</param>
    public GameEngine(GameConfig? config = null, int? randomSeed = null, IEnumerable<string>? pieceSequence = null)
        : this(new GameState(), config ?? GameConfig.Default, randomSeed, pieceSequence) { }

    /// <summary>使用调用方创建的状态启动引擎，体现逻辑状态可脱离界面创建。</summary>
    /// <param name="state">引擎要维护的状态对象。</param>
    /// <param name="config">游戏规则；无效时安全回退到默认设置。</param>
    /// <param name="randomSeed">随机种子，可固定方块顺序以复现问题。</param>
    /// <param name="pieceSequence">可选的固定方块顺序，供测试和复现使用。</param>
    public GameEngine(GameState state, GameConfig? config = null, int? randomSeed = null, IEnumerable<string>? pieceSequence = null)
    {
        // state：null 无法作为可更新状态，因此立即报告调用错误。
        _state = state ?? throw new ArgumentNullException(nameof(state));
        // 只保留已校验的配置，防止非法 JSON 规则进入核心循环。
        _config = GameConfig.Validate(config) ? config! : GameConfig.Default;
        // _mode：缓存当前玩法，消行和倒计时可以直接读取。
        _mode = _config.SelectedMode;
        // 按名称查找方块时忽略大小写，让 JSON 中名字不受大小写影响。
        _pieces = _config.Pieces.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        // 提供种子则固定随机序列，否则共享系统随机数源。
        _random = randomSeed.HasValue ? new Random(randomSeed.Value) : Random.Shared;
        // 缓存可选的测试序列枚举器。
        _sequence = pieceSequence?.GetEnumerator();
        // 把所选玩法的信息写进状态，渲染器不必重新推导玩法。
        _state.ModeName = _mode.Name;
        _state.IsTestSetup = _config.TestSetup.Enabled;
        _state.Level = _mode.StartingLevel;
        _state.RemainingSeconds = _mode.TimeLimitSeconds > 0 ? _mode.TimeLimitSeconds : null;
        if (_config.TestSetup.Enabled)
        {
            // row：从棋盘底部开始的行偏移；x：当前列坐标。
            for (int row = 0; row < _config.TestSetup.InitialRowsFromBottom; row++)
                for (int x = 0; x < _state.Width; x++)
                    _state.SetCell(x, _state.Height - 1 - row, _config.TestSetup.InitialRowPattern[x] == '1');
            // 测试开局时固定活动方块和它后面的预览方块；未指定的名称仍随机产生。
            _state.NextPieceName = FindPieceName(_config.TestSetup.StartingPiece) ?? DrawPiece().Name;
            SpawnNextPiece(FindPieceName(_config.TestSetup.NextPiece));
        }
        else
        {
            // 普通开局不预填棋盘，两个方块均由随机数源选择。
            _state.NextPieceName = DrawPiece().Name;
            SpawnNextPiece();
        }
    }

    /// <summary>判断给定方块矩阵放在指定坐标时是否没有越界且没有撞上已落方块。</summary>
    /// <param name="cells">待检测方块的局部布尔矩阵。</param>
    /// <param name="x">矩阵左上角的棋盘列坐标。</param>
    /// <param name="y">矩阵左上角的棋盘行坐标。</param>
    /// <returns>可以放置返回 true；越界或碰撞返回 false。</returns>
    public bool CanPlace(bool[,] cells, int x, int y)
    {
        // cy/cx：遍历方块矩阵的局部行和列。
        for (int cy = 0; cy < cells.GetLength(0); cy++)
            for (int cx = 0; cx < cells.GetLength(1); cx++)
            {
                if (!cells[cy, cx]) continue;
                // bx/by：将局部格坐标转换为棋盘绝对坐标。
                int bx = x + cx, by = y + cy;
                if (bx < 0 || bx >= _state.Width || by < 0 || by >= _state.Height || _state.Board[by, bx])
                    return false;
            }
        return true;
    }

    /// <summary>尝试让活动方块向左移动一列。</summary>
    public bool MoveLeft() => Move(-1);
    /// <summary>尝试让活动方块向右移动一列。</summary>
    public bool MoveRight() => Move(1);

    /// <summary>按 dx 的方向移动一格；先检测新位置，成功后才更新坐标。</summary>
    /// <param name="dx">列方向变化量，-1 表示左移，1 表示右移。</param>
    /// <returns>移动成功时为 true。</returns>
    private bool Move(int dx)
    {
        if (!CanControl() || _state.ActiveCells is null || !CanPlace(_state.ActiveCells, _state.ActiveX + dx, _state.ActiveY)) return false;
        _state.ActiveX += dx;
        return true;
    }

    /// <summary>将活动方块顺时针旋转 90 度，必要时尝试左右微调避开墙壁。</summary>
    /// <returns>旋转成功返回 true；暂停、结束或所有位置均碰撞时返回 false。</returns>
    public bool RotateClockwise()
    {
        if (!CanControl() || _state.ActiveCells is null) return false;
        // rotated：旋转后的候选矩阵；只有通过碰撞检查后才会替换活动矩阵。
        var rotated = Rotate(_state.ActiveCells);
        // kick：旋转失败时试探的横向偏移格数，解决靠墙旋转被卡住的问题。
        foreach (int kick in new[] { 0, -1, 1, -2, 2 })
        {
            if (!CanPlace(rotated, _state.ActiveX + kick, _state.ActiveY)) continue;
            _state.ActiveCells = rotated;
            _state.ActiveX += kick;
            return true;
        }
        return false;
    }

    /// <summary>尝试软降一格；若下方被挡，则锁定方块并继续开出下一个。</summary>
    /// <returns>实际下降一格返回 true；碰到底并锁定时返回 false。</returns>
    public bool SoftDrop()
    {
        if (!CanControl() || _state.ActiveCells is null) return false;
        if (CanPlace(_state.ActiveCells, _state.ActiveX, _state.ActiveY + 1))
        {
            _state.ActiveY++;
            return true;
        }
        LockAndContinue();
        return false;
    }

    /// <summary>把活动方块直接下落到最低可放位置，再锁定、消行和产生下一个方块。</summary>
    public void HardDrop()
    {
        if (!CanControl() || _state.ActiveCells is null) return;
        while (CanPlace(_state.ActiveCells, _state.ActiveX, _state.ActiveY + 1)) _state.ActiveY++;
        LockAndContinue();
    }

    /// <summary>执行一次游戏循环下落步；由 Program 按配置的时间间隔调用。</summary>
    public void Tick()
    {
        if (!CanControl()) return;
        SoftDrop();
    }

    /// <summary>切换暂停状态；已经结束的游戏不能再次暂停或继续。</summary>
    public void TogglePause()
    {
        if (!_state.IsGameOver) _state.IsPaused = !_state.IsPaused;
    }

    /// <summary>推进限时玩法时钟；暂停、无限时玩法和无效时间差不会改变计时。</summary>
    /// <param name="elapsed">自上一帧以来真实经过的时间。</param>
    public void AdvanceTime(TimeSpan elapsed)
    {
        if (!CanControl() || _mode.TimeLimitSeconds <= 0 || elapsed <= TimeSpan.Zero) return;
        _state.ElapsedMilliseconds += (long)elapsed.TotalMilliseconds;
        // limitMilliseconds：本玩法允许的总时长，换算成毫秒。
        long limitMilliseconds = (long)_mode.TimeLimitSeconds * 1000;
        // remainingMilliseconds：总时长减去已经经过的时长，最小为 0。
        long remainingMilliseconds = Math.Max(0, limitMilliseconds - _state.ElapsedMilliseconds);
        _state.RemainingSeconds = (int)Math.Ceiling(remainingMilliseconds / 1000d);
        if (_state.ElapsedMilliseconds >= limitMilliseconds)
        {
            _state.IsGameOver = true;
            _state.IsVictory = false;
        }
    }

    /// <summary>按等级计算当前自动下落间隔，结果不会低于配置下限。</summary>
    public int DropIntervalMilliseconds => Math.Max(_config.MinimumDropMilliseconds,
        _config.BaseDropMilliseconds - (_state.Level - 1) * _config.SpeedupMillisecondsPerLevel);

    /// <summary>集中判断当前游戏是否允许玩家执行操作。</summary>
    private bool CanControl() => !_state.IsPaused && !_state.IsGameOver;

    /// <summary>把当前方块并入棋盘，清除满行，更新成绩/等级，再产生下一个方块。</summary>
    private void LockAndContinue()
    {
        // cells：当前活动方块的局部占用矩阵。
        var cells = _state.ActiveCells!;
        // y/x：遍历活动矩阵，把占用格转换到棋盘绝对位置。
        for (int y = 0; y < cells.GetLength(0); y++)
            for (int x = 0; x < cells.GetLength(1); x++)
                if (cells[y, x]) _state.Board[_state.ActiveY + y, _state.ActiveX + x] = true;

        // RowsClearedLastAction：清行函数返回的本次消除行数。
        RowsClearedLastAction = ClearFullRows();
        if (RowsClearedLastAction > 0)
        {
            _state.LinesCleared += RowsClearedLastAction;
            _state.Score += _config.ScoreForLines(RowsClearedLastAction);
            _state.Level = _mode.StartingLevel + _state.LinesCleared / _config.LinesPerLevel;
        }
        // 达到玩法目标则标记胜利并结束，不再生成新方块。
        if (_mode.TargetLines > 0 && _state.LinesCleared >= _mode.TargetLines)
        {
            _state.IsVictory = true;
            _state.IsGameOver = true;
            _state.ActiveCells = null;
            return;
        }
        SpawnNextPiece();
    }

    /// <summary>从底向上压缩棋盘：满行跳过，其余行搬到当前写入位置。</summary>
    /// <returns>本次被清除的满行数量。</returns>
    private int ClearFullRows()
    {
        // writeRow：下一条非满行应被复制到的最低可写行。
        int writeRow = _state.Height - 1;
        // cleared：本轮扫描发现的满行数。
        int cleared = 0;
        // readRow：从底向上读取现有棋盘，避免压缩时覆盖尚未处理的行。
        for (int readRow = _state.Height - 1; readRow >= 0; readRow--)
        {
            // full：假设该行填满；发现任意空格后即置为 false。
            bool full = true;
            // x：当前被检查的列坐标。
            for (int x = 0; x < _state.Width; x++) full &= _state.Board[readRow, x];
            if (full) { cleared++; continue; }
            if (writeRow != readRow)
                for (int x = 0; x < _state.Width; x++) _state.Board[writeRow, x] = _state.Board[readRow, x];
            writeRow--;
        }
        // writeRow 以上没有被保留的旧行，统一填空，确保棋盘顶端清空。
        while (writeRow >= 0)
        {
            // x：把剩余顶部行的每一列设为空。
            for (int x = 0; x < _state.Width; x++) _state.Board[writeRow, x] = false;
            writeRow--;
        }
        return cleared;
    }

    /// <summary>把预览方块变为活动方块，并随机抽取新的预览方块。</summary>
    /// <param name="nextPieceOverride">测试开局时指定的预览方块名称；null 时随机抽取。</param>
    private void SpawnNextPiece(string? nextPieceOverride = null)
    {
        // definition：当前预览方块的定义，取出后它将成为活动方块。
        var definition = _pieces[_state.NextPieceName!];
        _state.NextPieceName = nextPieceOverride ?? DrawPiece().Name;
        _state.ActivePieceName = definition.Name;
        _state.ActiveCells = definition.ToCells();
        _state.ActiveX = (_state.Width - _state.ActiveCells.GetLength(1)) / 2;
        _state.ActiveY = 0;
        // 碰撞检查也负责判定开局被棋盘堵住或堆叠到顶端时的游戏结束。
        if (!CanPlace(_state.ActiveCells, _state.ActiveX, _state.ActiveY)) _state.IsGameOver = true;
    }

    /// <summary>按不区分大小写的名称查找方块，并返回配置中的规范名称。</summary>
    /// <param name="name">JSON 指定的方块名；空值表示未指定。</param>
    /// <returns>存在时返回规范名称，否则返回 null。</returns>
    private string? FindPieceName(string? name) => name is not null && _pieces.TryGetValue(name, out var piece) ? piece.Name : null;

    /// <summary>优先读取固定测试序列；没有可用项时从配置方块中随机抽取。</summary>
    /// <returns>被抽中的方块定义。</returns>
    private PieceDefinition DrawPiece()
    {
        // selected：固定序列中当前名字对应的方块，若序列中名称无效则走随机后备。
        if (_sequence is not null && _sequence.MoveNext() && _pieces.TryGetValue(_sequence.Current, out var selected)) return selected;
        // _random.Next 产生 [0, 方块数量) 的索引，避免越界。
        return _config.Pieces[_random.Next(_config.Pieces.Length)];
    }

    /// <summary>创建源矩阵的顺时针 90 度旋转副本。</summary>
    /// <param name="source">原始方块矩阵。</param>
    /// <returns>旋转后的矩阵，行列尺寸互换。</returns>
    private static bool[,] Rotate(bool[,] source)
    {
        // height/width：源矩阵的行数和列数。
        int height = source.GetLength(0), width = source.GetLength(1);
        // result：旋转后的矩阵，尺寸为“源列数×源行数”。
        var result = new bool[width, height];
        // y/x：遍历源矩阵；原坐标映射到 result[x, height-1-y]。
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++) result[x, height - 1 - y] = source[y, x];
        return result;
    }
}
