// Stopwatch 用来根据真实经过的时间控制方块下落和限时模式倒计时。
using System.Diagnostics;
// 引用项目命名空间，使用 GameEngine、GameConfig 等类型。
using ConsoleApp1;

// 尝试使用 UTF-8 显示中文和方块字符；不支持设置编码的终端继续用默认编码。
try { Console.OutputEncoding = System.Text.Encoding.UTF8; } catch (IOException) { }
try { Console.InputEncoding = System.Text.Encoding.UTF8; } catch (IOException) { }

// 重定向输入没有键盘按键事件，提示用户改在可交互的终端中运行。
if (Console.IsInputRedirected)
{
    Console.WriteLine("请在 Visual Studio 的终端或 Windows Terminal 中启动游戏，以便读取键盘操作。");
    return;
}

// configPath：游戏配置文件路径，始终指向当前 exe 所在目录。
string configPath = Path.Combine(AppContext.BaseDirectory, "game-config.json");
// 若发布目录没有配置文件，则写出默认配置，方便首次运行后查看和编辑。
GameConfig.WriteDefault(configPath);
// config：读取并校验后的游戏设置；无效配置会回退到程序内置默认值。
GameConfig config = GameConfig.Load(configPath);
// dataDirectory：最高分 XML 的存储目录，优先使用当前 Windows 用户的本地应用数据目录。
string dataDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tetris12x16");
// 如果系统没有提供 LocalApplicationData 路径，则把存档放到程序目录。
if (string.IsNullOrWhiteSpace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))
    dataDirectory = AppContext.BaseDirectory;
// scoringModeName：当前选择的计分方案名；用它区分各方案的最高分文件。
string scoringModeName = config.SelectedScoringMode.Name;
// highScores：负责当前计分方案的 XML 最高分读取、迁移和保存。
var highScores = HighScoreStore.ForScoringMode(dataDirectory, scoringModeName);
// highScore：启动时读取的当前计分方案历史最高分。
long highScore = highScores.LoadOrMigrateFrom(Path.Combine(dataDirectory, "highscore.xml"));
// engine：游戏逻辑和可复制状态的宿主；它不负责读键盘或绘图。
var engine = new GameEngine(config);
// renderer：把游戏状态转换成控制台字符画的界面对象。
var renderer = new ConsoleRenderer(config);
// clock：记录从本局启动开始经过的毫秒数。
var clock = Stopwatch.StartNew();
// previousTick：上次自动下落时的计时点，用来决定何时执行下一次 Tick。
long previousTick = clock.ElapsedMilliseconds;
// previousFrame：上次更新游戏时钟的计时点，用来计算本帧经过时间。
long previousFrame = previousTick;
// quit：主循环是否应退出。
bool quit = false;

// 隐藏光标以避免光标闪烁；终端不支持时忽略异常。
try { Console.CursorVisible = false; } catch (IOException) { }
// 启动时清除上一次终端内容；窗口尺寸改变造成失败时，渲染器会继续尝试绘制。
try { Console.Clear(); } catch (IOException) { }
// 主循环：读取输入、推进计时和游戏逻辑、绘制最新状态。
while (!quit)
{
    // 一帧内处理当前已经排队的所有按键，避免快速按键堆积在控制台输入缓冲区。
    while (Console.KeyAvailable)
    {
        // key：当前取出的控制台按键。
        ConsoleKey key = Console.ReadKey(intercept: true).Key;
        // 把物理按键映射为游戏引擎动作；所有规则仍由 GameEngine 实现。
        switch (key)
        {
            case ConsoleKey.A:
            case ConsoleKey.LeftArrow: engine.MoveLeft(); break;
            case ConsoleKey.D:
            case ConsoleKey.RightArrow: engine.MoveRight(); break;
            case ConsoleKey.W:
            case ConsoleKey.UpArrow: engine.RotateClockwise(); break;
            case ConsoleKey.S:
            case ConsoleKey.DownArrow: engine.SoftDrop(); previousTick = clock.ElapsedMilliseconds; break;
            case ConsoleKey.Spacebar: engine.HardDrop(); previousTick = clock.ElapsedMilliseconds; break;
            case ConsoleKey.P: engine.TogglePause(); previousTick = clock.ElapsedMilliseconds; break;
            case ConsoleKey.Q: quit = true; break;
        }
    }

    // now：当前本局计时毫秒数。
    long now = clock.ElapsedMilliseconds;
    // 用两帧的时间差推进限时模式时钟；引擎会在暂停时忽略这段时间。
    engine.AdvanceTime(TimeSpan.FromMilliseconds(now - previousFrame));
    // 保存本帧时刻，供下一帧计算时间差。
    previousFrame = now;
    // 达到下落间隔时执行一次自动下落；暂停或游戏结束后不再移动方块。
    if (!engine.State.IsPaused && !engine.State.IsGameOver && now - previousTick >= engine.DropIntervalMilliseconds)
    {
        engine.Tick();
        // 记录本次自动下落时刻，重新开始计算间隔。
        previousTick = now;
    }
    // 显示当前状态；本局分数若超过历史记录，也即时显示较高值。
    renderer.Draw(engine.State, Math.Max(highScore, engine.State.Score));
    // 游戏结束且创造新纪录时，立即写入 XML，避免意外退出丢失成绩。
    if (engine.State.IsGameOver && engine.State.Score > highScore)
    {
        if (highScores.SaveIfHigher(engine.State.Score)) highScore = engine.State.Score;
    }
    // 限制循环频率，避免空转占满 CPU；按键读取仍会在下一轮继续处理。
    Thread.Sleep(25);
}

// 用户主动退出时，如果当前分数更高，也尝试保存本计分模式的纪录。
if (engine.State.Score > highScore && highScores.SaveIfHigher(engine.State.Score)) highScore = engine.State.Score;
// 恢复控制台光标，便于用户在游戏退出后继续输入命令。
try { Console.CursorVisible = true; } catch (IOException) { }
// 输出最终成绩和当前计分方案对应的历史最高分。
Console.WriteLine($"\n已退出。最终分数: {engine.State.Score:X8}  历史最高分({scoringModeName}): {highScore:X8}");
