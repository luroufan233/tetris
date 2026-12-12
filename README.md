# 俄罗斯方块（C# / .NET 10）

## 环境

- Windows 10/11
- Visual Studio 2022（安装“.NET 桌面开发”工作负载）
- .NET 10 SDK

## Visual Studio 中运行

1. 打开 `ConsoleApp1/Tetris12x16.sln`。
2. 在解决方案资源管理器中右键 `ConsoleApp1` 项目，选择“设为启动项目”。
3. 按 `F5`（调试）或 `Ctrl+F5`（不调试）启动。

## 键盘操作

- `A` / `←`：左移
- `D` / `→`：右移
- `W` / `↑`：顺时针旋转
- `S` / `↓`：软降一格
- `空格`：直接落到底
- `P`：暂停 / 继续
- `Q`：退出

棋盘为 12 列 × 16 行。计分方式由 JSON 的 `ActiveScoringMode` 选择：`Linear` 保留原公式 `PointsPerLine × k`（默认每行 100 分），`MultiLineBonus` 按对应规则表计分；当前规则是一次消除 1/2/3/4 行分别得 100/400/800/1600 分。分数以 8 位十六进制显示。每消除 10 行升一级并加快下落速度。最高分按计分方式分别保存在 `%LOCALAPPDATA%\Tetris12x16\highscore-Linear.xml` 和 `highscore-multilinebonus.xml`；游戏界面显示当前计分方式对应的记录。旧版通用 `highscore.xml` 首次启动时会迁移到当前选择的计分方式。缺失或损坏的 XML 会按 0 分处理，写入失败不会导致程序崩溃。

## 配置扩展

运行目录中的 `game-config.json` 可调整计分方式、计分表、升级行数和下落速度，也可新增方块和游戏模式。计分配置用 `ActiveScoringMode` 和 `ScoringModes` 选择，结构与游戏模式类似：

```json
"ActiveScoringMode": "MultiLineBonus",
"ScoringModes": [
  { "Name": "Linear", "PointsPerLine": 100, "Rules": [] },
  { "Name": "MultiLineBonus", "PointsPerLine": 100, "Rules": [
    { "Lines": 1, "Points": 100 },
    { "Lines": 2, "Points": 400 },
    { "Lines": 3, "Points": 800 },
    { "Lines": 4, "Points": 1600 }
  ] }
]
```

把 `ActiveScoringMode` 设为 `Linear` 可切回原有 100×k 规则；设为 `MultiLineBonus` 可使用计分表。要调整查表计分，只改对应的 `Points`。保存后重启游戏即可生效。未列出的消行数会使用该模式的 `PointsPerLine × 消行数`。方块形状用等宽的 `0`/`1` 字符行表示，例如：

```json
{ "Name": "Plus", "Rows": ["010", "111", "010"] }
```

模式通过 `ActiveMode` 选择。默认提供经典模式和限时目标模式；限时模式在规定时间内达到目标消行数即获胜，时间耗尽则失败。要切换到限时模式，把 `ActiveMode` 改为 `TimedTarget`，保存文件并重启游戏：

```json
"ActiveMode": "TimedTarget",
"Modes": [
  { "Name": "Classic", "StartingLevel": 1, "TargetLines": 0, "TimeLimitSeconds": 0 },
  { "Name": "TimedTarget", "StartingLevel": 1, "TargetLines": 10, "TimeLimitSeconds": 120 }
]
```

`TargetLines` 是目标行数，`TimeLimitSeconds` 是限时秒数，`StartingLevel` 是开局等级。改回 `"ActiveMode": "Classic"` 可切回经典模式。暂停时倒计时停止。配置文件在发布目录和 exe 放在一起；改完后重启生效。

### 测试开局

`TestSetup` 可固定初始棋盘和开局方块。把 `Enabled` 改为 `true` 后，`InitialRowsFromBottom` 表示要填充的底部行数，`InitialRowPattern` 是每行的 12 格模板；`1` 是白色已占用格，`0` 是空格。比如行数为 2，模板会重复填充最下面两行。`StartingPiece` 是开局正在下落的方块，`NextPiece` 是它之后的下一个方块。默认示例便于测试双行消除：

```json
"TestSetup": {
  "Enabled": true,
  "InitialRowsFromBottom": 2,
  "InitialRowPattern": "111111111111",
  "StartingPiece": "I",
  "NextPiece": "O"
}
```

示例中最下面两行已填满白色格，I 方块开局后直落并锁定时会触发这两行的消除；把 `StartingPiece` 改成 `Pieces` 里的其他名称即可测试其他方块。`NextPiece` 控制下一个落下来的方块。关闭测试开局只需把 `Enabled` 改回 `false`。

配置错误或无法读取时程序会使用内置默认配置。棋盘尺寸按要求固定为 12 × 16。

## 构建、测试与发布

在此 README 所在目录打开 PowerShell：

```powershell
dotnet build .\ConsoleApp1\Tetris12x16.sln -c Release
dotnet test .\ConsoleApp1\Tetris12x16.sln -c Release
dotnet publish .\ConsoleApp1\ConsoleApp1\ConsoleApp1.csproj -c Release -r win-x64 --self-contained true -o .\publish\win-x64
```

发布后双击 `publish\win-x64\Tetris12x16.exe` 即可运行；旁边的 `game-config.json` 可编辑。若 Visual Studio 提示缺少 .NET 10 SDK，请通过 Visual Studio Installer 安装对应的 .NET 10 SDK/目标组件，或使用上述命令行构建。
