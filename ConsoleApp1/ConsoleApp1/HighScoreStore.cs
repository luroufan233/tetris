using System.Globalization;
using System.Xml.Linq;

namespace ConsoleApp1;

/// <summary>读写 XML 格式的最高分；每个实例只负责一个计分模式的记录文件。</summary>
public sealed class HighScoreStore(string path)
{
    /// <summary>当前最高分 XML 文件路径。</summary>
    public string Path { get; } = path;

    /// <summary>按计分模式名称创建独立存档，避免不同规则的分数互相覆盖。</summary>
    /// <param name="directory">应用数据目录。</param>
    /// <param name="scoringMode">当前计分模式名称。</param>
    /// <returns>文件名安全且专属于该模式的最高分存储对象。</returns>
    public static HighScoreStore ForScoringMode(string directory, string scoringMode)
    {
        // safeName：去掉文件名不允许的字符并转换为小写，防止模式名改变存档路径。
        string safeName = new string(scoringMode
            .Where(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')
            .Select(char.ToLowerInvariant)
            .ToArray());
        // 空名称也要得到可用文件名，避免生成空文件名。
        if (string.IsNullOrWhiteSpace(safeName)) safeName = "default";
        return new HighScoreStore(System.IO.Path.Combine(directory, $"highscore-{safeName}.xml"));
    }

    /// <summary>优先读取本模式存档；若不存在，则把旧版共用存档迁移到当前模式。</summary>
    /// <param name="legacyPath">旧版所有计分模式共用的 highscore.xml 路径。</param>
    /// <returns>当前模式读取到的最高分。</returns>
    public long LoadOrMigrateFrom(string legacyPath)
    {
        // 本模式已有文件或旧文件不存在时，不需要迁移。
        if (File.Exists(Path) || !File.Exists(legacyPath)) return Load();

        // legacyScore：旧版共用存档中的分数；旧 XML 损坏时 Load 会安全返回 0。
        long legacyScore = new HighScoreStore(legacyPath).Load();
        // 有有效旧分数时先保存到当前模式；保存失败则暂时显示旧成绩并保留旧文件。
        if (legacyScore > 0 && !SaveIfHigher(legacyScore)) return legacyScore;

        // 文件已迁移后改名留档，避免后续切换到其他模式时重复继承这条旧记录。
        try { File.Move(legacyPath, legacyPath + ".migrated", true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return Math.Max(legacyScore, Load());
    }

    /// <summary>从当前 XML 文件读取分数；缺失、损坏或不可读时返回 0。</summary>
    /// <returns>非负最高分，错误时为 0。</returns>
    public long Load()
    {
        try
        {
            // 没有存档代表该模式还没有历史成绩。
            if (!File.Exists(Path)) return 0;
            // document：XML 文档对象；Score 节点保存十进制分数值。
            var document = XDocument.Load(Path);
            // score：成功解析且非负的分数；非法文本按损坏存档处理。
            return long.TryParse(document.Root?.Element("Score")?.Value, NumberStyles.None,
                CultureInfo.InvariantCulture, out long score) && score >= 0 ? score : 0;
        }
        // 磁盘/权限/XML 解析错误视为没有有效记录，游戏仍可继续。
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return 0;
        }
    }

    /// <summary>只有新分数更高时才原子替换 XML 记录。</summary>
    /// <param name="score">本局结束或退出时的当前分数。</param>
    /// <returns>完成保存或无需更新时为 true；存储失败时为 false。</returns>
    public bool SaveIfHigher(long score)
    {
        // 负数非法；不高于现有纪录也无需写文件。
        if (score < 0 || score <= Load()) return true;
        // directory：存档所在目录；根路径没有目录部分时为空。
        string? directory = System.IO.Path.GetDirectoryName(Path);
        // tempPath：先写入临时文件，再移动覆盖正式文件以减少半写入风险。
        string tempPath = Path + ".tmp";
        try
        {
            // 第一次保存时自动创建数据目录。
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            // 构造结构清晰的 XML：根节点 HighScore，子节点 Score。
            new XDocument(new XElement("HighScore",
                new XElement("Score", score.ToString(CultureInfo.InvariantCulture))))
                .Save(tempPath);
            // overwrite=true 让原记录被完整替换，而不是逐字节修改旧文件。
            File.Move(tempPath, Path, true);
            return true;
        }
        // 保存失败不向游戏循环抛异常，调用方据返回值决定是否更新内存纪录。
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return false;
        }
        finally
        {
            // 无论保存成功与否都清理遗留临时文件；清理权限问题也不影响游戏。
            try { if (File.Exists(tempPath)) File.Delete(tempPath); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
