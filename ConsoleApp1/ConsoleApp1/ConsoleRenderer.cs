using System.Text;

namespace ConsoleApp1;

/// <summary>仅负责把 GameState 转换成控制台文字；不负责移动或改变游戏规则。</summary>
public sealed class ConsoleRenderer
{
    // PreviewRows：预留的预览形状行数，固定高度可擦除上一帧留下的残影。
    private const int PreviewRows = 4;
    // _config：界面显示当前玩法、计分方案和方块预览所需的只读配置。
    private readonly GameConfig _config;

    /// <summary>创建渲染器；未传配置时使用默认配置。</summary>
    /// <param name="config">与引擎相同的游戏配置。</param>
    public ConsoleRenderer(GameConfig? config = null) => _config = config ?? GameConfig.Default;

    /// <summary>将当前快照绘制到控制台，并覆盖上一帧的行内容。</summary>
    /// <param name="state">需要显示的状态快照。</param>
    /// <param name="highScore">当前计分模式的历史最高分。</param>
    public void Draw(GameState state, long highScore)
    {
        // lines：按固定顺序组成的屏幕行；渲染层只读取状态，不更改状态。
        var lines = new List<string>
        {
            "=== 俄罗斯方块 / Tetris 12×16 ===",
            $"分数: {state.Score:X8}    最高分({_config.SelectedScoringMode.Name}): {highScore:X8}",
            $"等级: {state.Level}    已消行: {state.LinesCleared}",
            BuildModeStatus(state)
        };

        lines.Add("┌" + new string('─', state.Width * 2) + "┐");
        // y：棋盘的显示行索引；每一行都由边框、12 个棋盘格和边框组成。
        for (int y = 0; y < state.Height; y++)
        {
            // row：当前棋盘行的输出缓冲区。
            var row = new StringBuilder("│");
            // x：棋盘列索引；IsOccupied 同时考虑已落方块和活动方块。
            for (int x = 0; x < state.Width; x++) row.Append(IsOccupied(state, x, y) ? "██" : "  ");
            row.Append('│');
            lines.Add(row.ToString());
        }
        lines.Add("└" + new string('─', state.Width * 2) + "┘");
        lines.Add($"下一个方块预览（不在棋盘内）: {state.NextPieceName ?? "-"}");

        // next：配置中与预览名称相符的形状定义，用来画出下一个方块的小图。
        var next = _config.Pieces.FirstOrDefault(piece =>
            string.Equals(piece.Name, state.NextPieceName, StringComparison.OrdinalIgnoreCase));
        // y：预览面板行索引，缺少的行留空以保持界面高度不变。
        for (int y = 0; y < PreviewRows; y++)
        {
            // shapeRow：下一方块当前这一行的白色方块图样。
            string shapeRow = next is not null && y < next.Rows.Length
                ? string.Concat(next.Rows[y].Select(cell => cell == '1' ? "██" : "  "))
                : string.Empty;
            lines.Add("  " + shapeRow);
        }

        lines.Add(BuildStatus(state));
        lines.Add(BuildControls(state));

        // width：本帧实际可写终端宽度，保留最后一列避免自动换行。
        int width = GetSafeWidth();
        // row：屏幕行号；FitToWidth 会按可视宽度截断，避免长提示换行。
        for (int row = 0; row < lines.Count; row++)
        {
            // line：截断到终端宽度以内的当前输出行。
            string line = FitToWidth(lines[row], width);
            try
            {
                Console.SetCursorPosition(0, row);
                Console.Write(line);
                Console.Write(new string(' ', Math.Max(0, width - DisplayWidth(line))));
            }
            catch (IOException) { }
            catch (ArgumentOutOfRangeException) { }
        }
    }

    /// <summary>拼接玩法名称、目标进度、倒计时和测试开局标记。</summary>
    /// <param name="state">当前游戏状态。</param>
    /// <returns>适合显示在状态栏的一行文字。</returns>
    private string BuildModeStatus(GameState state)
    {
        // result：先写玩法名，再按当前模式追加可选信息。
        string result = $"模式: {state.ModeName}";
        // mode：配置里当前选择的目标行数和限时规则。
        var mode = _config.SelectedMode;
        if (mode.TargetLines > 0)
            result += $"    目标: {Math.Min(state.LinesCleared, mode.TargetLines)}/{mode.TargetLines} 行";
        if (state.RemainingSeconds.HasValue) result += $"    剩余时间: {state.RemainingSeconds} 秒";
        if (state.IsTestSetup) result += "    测试开局";
        return result;
    }

    /// <summary>生成暂停、胜负或结束提示；正常游戏时返回空行。</summary>
    /// <param name="state">当前游戏状态。</param>
    private static string BuildStatus(GameState state)
    {
        if (state.IsGameOver && state.IsVictory) return "目标达成！挑战成功。按 Q 退出。";
        if (state.IsGameOver && state.RemainingSeconds == 0) return "时间到，挑战失败。按 Q 退出。";
        if (state.IsPaused) return "已暂停。按 P 继续。";
        if (state.IsGameOver) return "游戏结束。按 Q 退出。";
        return string.Empty;
    }

    /// <summary>生成单行按键提示，防止终端窄时提示折行叠影。</summary>
    /// <param name="state">用于判断暂停或游戏结束状态。</param>
    private static string BuildControls(GameState state)
    {
        if (state.IsPaused) return "玩法提示：P继续  Q退出";
        if (state.IsGameOver) return "玩法提示：Q退出";
        return "玩法提示：←/→移 W旋转 ↓降 空格落 P暂停 Q退出";
    }

    /// <summary>读取终端宽度；终端在重设尺寸期间报错时使用安全后备宽度。</summary>
    /// <returns>至少为 1 的可绘制列数。</returns>
    private static int GetSafeWidth()
    {
        try { return Math.Max(1, Console.WindowWidth - 1); }
        catch (IOException) { return 79; }
        catch (ArgumentOutOfRangeException) { return 79; }
    }

    /// <summary>按终端显示宽度截断一行文字，避免一行自动折成两行。</summary>
    /// <param name="text">待绘制的文字。</param>
    /// <param name="width">最大显示列数。</param>
    /// <returns>不超过 width 显示列的文本。</returns>
    private static string FitToWidth(string text, int width)
    {
        // used：当前已经占用的终端列数；中日韩文字按双列处理。
        int used = 0;
        // result：累积输出中未超出终端宽度的字符。
        var result = new StringBuilder();
        // character：当前待追加的字符；characterWidth 是其估算显示列数。
        foreach (char character in text)
        {
            // characterWidth：ASCII/方块线条按一列，CJK 字符按两列。
            int characterWidth = CharacterWidth(character);
            if (used + characterWidth > width) break;
            result.Append(character);
            used += characterWidth;
        }
        return result.ToString();
    }

    /// <summary>计算字符串占据的终端列数。</summary>
    private static int DisplayWidth(string text) => text.Sum(CharacterWidth);

    /// <summary>估算单个字符在常见 Windows 终端中的列宽。</summary>
    private static int CharacterWidth(char character) => character >= '\u2E80' ? 2 : 1;

    /// <summary>判断坐标是否被锁定方块或当前下落方块占据。</summary>
    /// <param name="state">当前游戏状态。</param>
    /// <param name="x">棋盘列坐标。</param>
    /// <param name="y">棋盘行坐标。</param>
    /// <returns>需要绘制白色方块时为 true。</returns>
    private static bool IsOccupied(GameState state, int x, int y)
    {
        // 已锁定方块存储在棋盘矩阵中，可直接返回。
        if (state.CellAt(x, y)) return true;
        // cells：活动方块的局部矩阵；null 表示没有活动方块。
        var cells = state.ActiveCells;
        if (cells is null) return false;
        // px/py：将棋盘坐标反算为活动方块内部坐标。
        int px = x - state.ActiveX, py = y - state.ActiveY;
        return px >= 0 && py >= 0 && px < cells.GetLength(1) && py < cells.GetLength(0) && cells[py, px];
    }
}
