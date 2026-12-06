using ConsoleApp1;

namespace ConsoleApp1.Tests;

public class GameEngineTests
{
    /// <summary>验证棋盘尺寸固定为 12×16，并拒绝其他尺寸。</summary>
    [Fact]
    public void BoardIsFixedAtTwelveBySixteen()
    {
        // state：新建的默认游戏状态。
        var state = new GameState();
        Assert.Equal(12, state.Width);
        Assert.Equal(16, state.Height);
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameState(10, 20));
    }

    /// <summary>验证碰撞检测能识别墙外位置、占用格和可用空格。</summary>
    [Fact]
    public void PlacementRejectsWallAndOccupiedCell()
    {
        // state：测试用棋盘；先占用左上角一格。
        var state = new GameState();
        state.SetCell(0, 0);
        // engine：将测试棋盘交给逻辑引擎进行位置判断。
        var engine = new GameEngine(state, randomSeed: 1);
        Assert.False(engine.CanPlace(new bool[,] { { true } }, -1, 0));
        Assert.False(engine.CanPlace(new bool[,] { { true } }, 0, 0));
        Assert.True(engine.CanPlace(new bool[,] { { true } }, 1, 0));
    }

    /// <summary>验证活动方块能横移，且顺时针旋转后矩阵行列互换。</summary>
    [Fact]
    public void PieceCanMoveAndRotate()
    {
        // engine：固定为 T 方块开局，避免随机结果影响断言。
        var engine = new GameEngine(randomSeed: 1, pieceSequence: ["T", "O"]);
        // originalX：移动前活动方块左上角列坐标，用来比较移动距离。
        int originalX = engine.State.ActiveX;
        Assert.True(engine.MoveLeft());
        Assert.Equal(originalX - 1, engine.State.ActiveX);
        Assert.True(engine.RotateClockwise());
        Assert.Equal(3, engine.State.CurrentShape!.GetLength(0));
        Assert.Equal(2, engine.State.CurrentShape.GetLength(1));
    }

    /// <summary>用双行测试布局验证消行压缩、统计和 MultiLineBonus 得分。</summary>
    [Fact]
    public void HardDropClearsTwoRowsAndAwardsFourHundredPoints()
    {
        // state：需要预先填充底部两行的测试棋盘。
        var state = new GameState();
        // y：底部两行的行坐标；x：棋盘列坐标；第 5、6 列留给 O 方块。
        for (int y = 14; y < 16; y++)
            for (int x = 0; x < 12; x++)
                if (x is not (5 or 6)) state.SetCell(x, y);
        // config：明确选择按表计分的 MultiLineBonus 方案。
        var config = new GameConfig { ActiveScoringMode = "MultiLineBonus" };
        // engine：固定 O 方块，使其落到底部空位并同时补满两行。
        var engine = new GameEngine(state, config, randomSeed: 1, pieceSequence: ["O", "T"]);

        engine.HardDrop();

        Assert.Equal(2, engine.RowsClearedLastAction);
        Assert.Equal(2, state.LinesCleared);
        Assert.Equal(400, state.Score);
        Assert.Equal(1, state.Level);
        Assert.All(Enumerable.Range(0, 12), x => Assert.False(state.CellAt(x, 15)));
    }

    /// <summary>验证复制状态后只改副本的棋盘不会影响原状态。</summary>
    [Fact]
    public void GameStateCloneCopiesBoardAndActivePieceIndependently()
    {
        // engine：提供一个包含活动方块的有效状态。
        var engine = new GameEngine(randomSeed: 2);
        engine.State.SetCell(0, 15);
        // copy：GameState.Clone 产生的独立深拷贝。
        var copy = engine.State.Clone();
        copy.SetCell(1, 15);

        Assert.NotSame(engine.State, copy);
        Assert.True(engine.State.CellAt(0, 15));
        Assert.False(engine.State.CellAt(1, 15));
        Assert.Equal(0, engine.State.Score);
    }

    /// <summary>验证无效棋盘尺寸会被拒绝，且新增方块定义可以加入配置。</summary>
    [Fact]
    public void ConfigRejectsInvalidBoardAndAcceptsExtensiblePieceList()
    {
        Assert.False(GameConfig.Validate(new GameConfig { Width = 10 }));
        // config：在内置方块中追加十字形 Plus 的 0/1 矩阵。
        var config = new GameConfig
        {
            Pieces = [.. GameConfig.Default.Pieces, new PieceDefinition { Name = "Plus", Rows = ["010", "111", "010"] }]
        };
        Assert.True(GameConfig.Validate(config));
        // engine：按名称固定 Plus 方块，验证新形状进入引擎配置。
        var engine = new GameEngine(config, randomSeed: 1, pieceSequence: ["Plus", "I"]);
        Assert.Equal("Plus", engine.State.ActivePieceName);
    }

    /// <summary>验证暂停期间 Tick 不移动方块，恢复后 Tick 会下落一格。</summary>
    [Fact]
    public void PauseStopsMovementAndTickUntilResumed()
    {
        // engine：供暂停/恢复测试的游戏引擎。
        var engine = new GameEngine(randomSeed: 3);
        // y：暂停前活动方块的行坐标。
        int y = engine.State.ActiveY;
        engine.TogglePause();
        engine.Tick();
        Assert.Equal(y, engine.State.ActiveY);
        engine.TogglePause();
        engine.Tick();
        Assert.Equal(y + 1, engine.State.ActiveY);
    }

    /// <summary>验证 XML 最高分可以读取、写入，并且低分不会覆盖高分。</summary>
    [Fact]
    public void HighScoreStoreReadsAndWritesXml()
    {
        // directory：本测试专属的临时目录，避免影响用户真实成绩文件。
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        // path：临时 XML 存档路径。
        string path = Path.Combine(directory, "highscore.xml");
        try
        {
            // store：对临时 XML 文件执行读写的存档对象。
            var store = new HighScoreStore(path);
            Assert.Equal(0, store.Load());
            Assert.True(store.SaveIfHigher(1234));
            Assert.Equal(1234, store.Load());
            Assert.True(store.SaveIfHigher(100));
            Assert.Equal(1234, store.Load());
            Assert.Contains("<HighScore>", File.ReadAllText(path));
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }

    /// <summary>验证损坏的 XML 被当作 0 分处理，并可保存新记录替换损坏文件。</summary>
    [Fact]
    public void HighScoreStoreTreatsDamagedXmlAsZero()
    {
        // directory：本测试独立的临时目录。
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        // path：写入损坏 XML 的临时文件。
        string path = Path.Combine(directory, "highscore.xml");
        try
        {
            File.WriteAllText(path, "<HighScore><Score>damaged");
            // store：负责读取并覆盖修复后的临时最高分文件。
            var store = new HighScoreStore(path);
            Assert.Equal(0, store.Load());
            Assert.True(store.SaveIfHigher(50));
            Assert.Equal(50, store.Load());
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }

    /// <summary>验证限时目标玩法在达成消行目标后进入胜利结束状态。</summary>
    [Fact]
    public void TimedTargetModeWinsWhenTargetLinesAreCleared()
    {
        // state：底部有两行待补满的双行消除测试棋盘。
        var state = new GameState();
        // y/x：填充底部两行，给 O 方块留出两列空位。
        for (int y = 14; y < 16; y++)
            for (int x = 0; x < 12; x++)
                if (x is not (5 or 6)) state.SetCell(x, y);
        // config：创建目标 2 行、时限 30 秒的自定义 Sprint 玩法。
        var config = new GameConfig
        {
            ActiveMode = "Sprint",
            Modes = [new GameModeDefinition { Name = "Sprint", TargetLines = 2, TimeLimitSeconds = 30 }]
        };
        // engine：固定 O 方块让本次动作达到目标，不依赖随机形状。
        var engine = new GameEngine(state, config, randomSeed: 1, pieceSequence: ["O", "T"]);

        engine.HardDrop();

        Assert.True(state.IsGameOver);
        Assert.True(state.IsVictory);
        Assert.Equal(2, state.LinesCleared);
    }

    /// <summary>验证倒计时到期会失败，暂停期间经过的时间不会计入限时。</summary>
    [Fact]
    public void TimedModeEndsAtDeadlineAndPauseStopsClock()
    {
        // config：创建 1 秒限时、目标 10 行的 Sprint 玩法。
        var config = new GameConfig
        {
            ActiveMode = "Sprint",
            Modes = [new GameModeDefinition { Name = "Sprint", TargetLines = 10, TimeLimitSeconds = 1 }]
        };
        // engine：使用自定义限时玩法创建一局游戏。
        var engine = new GameEngine(config, randomSeed: 2);

        engine.AdvanceTime(TimeSpan.FromMilliseconds(750));
        Assert.Equal(1, engine.State.RemainingSeconds);
        engine.TogglePause();
        engine.AdvanceTime(TimeSpan.FromSeconds(2));
        Assert.False(engine.State.IsGameOver);
        engine.TogglePause();
        engine.AdvanceTime(TimeSpan.FromMilliseconds(250));

        Assert.True(engine.State.IsGameOver);
        Assert.False(engine.State.IsVictory);
        Assert.Equal(0, engine.State.RemainingSeconds);
    }

    /// <summary>验证 JSON 可以选择自定义玩法，并把起始等级、目标和时间传给引擎。</summary>
    [Fact]
    public void JsonCanSelectTimedTargetMode()
    {
        // directory：临时配置目录，测试结束后删除，不修改项目或用户配置。
        string directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        // path：临时 JSON 配置文件路径。
        string path = Path.Combine(directory, "game-config.json");
        try
        {
            File.WriteAllText(path, """
                { "ActiveMode": "Sprint", "Modes": [
                  { "Name": "Classic" },
                  { "Name": "Sprint", "StartingLevel": 2, "TargetLines": 12, "TimeLimitSeconds": 90 }
                ] }
                """);

            // config：从临时 JSON 反序列化并校验出的规则集合。
            var config = GameConfig.Load(path);
            // engine：由 JSON 选择 Sprint 并建立对应状态。
            var engine = new GameEngine(config, randomSeed: 3);

            Assert.Equal("Sprint", engine.State.ModeName);
            Assert.Equal(12, config.SelectedMode.TargetLines);
            Assert.Equal(90, engine.State.RemainingSeconds);
            Assert.Equal(2, engine.State.Level);
        }
        finally { if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true); }
    }
}
