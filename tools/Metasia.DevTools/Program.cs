using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Text;
using Metasia.Editor.Plugin.Contract;

if (args.Length == 0 || args[0] is "-h" or "--help")
{
    PrintUsage();
    return 0;
}

try
{
    return args[0] switch
    {
        "zip" => Zip(args[1..]),
        "remove" => Remove(args[1..]),
        "contract-update" => ContractUpdate(args[1..]),
        "doctor" => Doctor(),
        "set-version" => SetVersion(args[1..]),
        "set-plist-version" => SetPlistVersion(args[1..]),
        _ => Unknown(args[0]),
    };
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static void PrintUsage()
{
    Console.WriteLine("""
        使い方: Metasia.DevTools <command> [args]
          zip <archive> <sourceDir> [--include-root]  ディレクトリをzipにまとめる
          remove <path>...                            ファイルとディレクトリを削除する
          contract-update [snapshotPath]              プラグイン契約スナップショットを書き出す
          doctor                                      実行環境と任意ツールの有無を表示する
          set-version <property> <version>            versions.propsの指定プロパティを書き換える
          set-plist-version <plistPath> <version>     Info.plistのバージョンを書き換える
        """);
}

static int Unknown(string command)
{
    Console.Error.WriteLine($"不明なコマンドです: {command}");
    PrintUsage();
    return 2;
}

static int Zip(string[] args)
{
    bool includeRoot = args.Contains("--include-root");
    string[] positional = args.Where(arg => arg != "--include-root").ToArray();
    if (positional.Length != 2)
    {
        Console.Error.WriteLine("使い方: zip <archive> <sourceDir> [--include-root]");
        return 2;
    }

    string archive = Path.GetFullPath(positional[0]);
    string source = Path.GetFullPath(positional[1]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
    if (!Directory.Exists(source))
    {
        throw new DirectoryNotFoundException($"zipするディレクトリがありません: {source}");
    }

    string? archiveDirectory = Path.GetDirectoryName(archive);
    if (!string.IsNullOrEmpty(archiveDirectory))
    {
        Directory.CreateDirectory(archiveDirectory);
    }
    if (File.Exists(archive))
    {
        File.Delete(archive);
    }

    ZipFile.CreateFromDirectory(source, archive, CompressionLevel.Optimal, includeRoot);
    Console.WriteLine($"作成: {archive}");
    return 0;
}

static int Remove(string[] args)
{
    if (args.Length == 0)
    {
        Console.Error.WriteLine("使い方: remove <path>...");
        return 2;
    }

    foreach (string arg in args)
    {
        string path = Path.GetFullPath(arg);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, true);
            Console.WriteLine($"削除: {arg}");
        }
        else if (File.Exists(path))
        {
            File.Delete(path);
            Console.WriteLine($"削除: {arg}");
        }
    }

    return 0;
}

static int ContractUpdate(string[] args)
{
    string outputPath = Path.GetFullPath(args.Length > 0
        ? args[0]
        : Path.Combine("Metasia.Editor.Plugin.Contract", "PluginContract.snapshot.txt"));
    File.WriteAllText(outputPath, ContractSnapshotBuilder.BuildText(), new UTF8Encoding(false));
    Console.WriteLine($"更新: {outputPath}");
    return 0;
}

static int Doctor()
{
    Console.WriteLine($".NET: {RuntimeInformation.FrameworkDescription}");
    Console.WriteLine($"OS: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})");
    foreach (string tool in new[] { "ffmpeg", "ffprobe" })
    {
        string? path = FindOnPath(tool);
        Console.WriteLine($"{tool}: {path ?? "見つかりません（関連機能を使う確認のときだけ必要です）"}");
    }

    ReportGitHooks();
    return 0;
}

static void ReportGitHooks()
{
    string? repositoryRoot = FindRepositoryRoot();
    if (repositoryRoot is null)
    {
        Console.WriteLine("gitフック: リポジトリ外で実行されているため確認できません");
        return;
    }

    (int ExitCode, string Output, string Error) result;
    try
    {
        result = ReadLocalGitConfig(repositoryRoot, "core.hooksPath");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"gitフック: gitを実行できないため確認できません（{ex.Message}）");
        return;
    }

    if (result.ExitCode == 1 && result.Output.Length == 0 && result.Error.Length == 0)
    {
        Console.WriteLine("gitフック: 未設定（task hook:install で有効にできます）");
        return;
    }

    if (result.ExitCode != 0)
    {
        string detail = result.Error.Length > 0 ? result.Error : $"終了コード {result.ExitCode}";
        Console.WriteLine($"gitフック: 確認できません（{detail}）");
        return;
    }

    if (result.Output.Length == 0)
    {
        Console.WriteLine("gitフック: 未設定（task hook:install で有効にできます）");
        return;
    }

    StringComparison pathComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    string expectedPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(repositoryRoot, ".githooks")));
    string configuredPath = Path.TrimEndingDirectorySeparator(Path.IsPathRooted(result.Output)
        ? Path.GetFullPath(result.Output)
        : Path.GetFullPath(Path.Combine(repositoryRoot, result.Output)));
    bool pointsToRepositoryHooks = string.Equals(configuredPath, expectedPath, pathComparison);
    Console.WriteLine(pointsToRepositoryHooks
        ? "gitフック: 有効"
        : $"gitフック: {result.Output}（このリポジトリではtask hook:installで.githooksを設定できます）");
}

static string? FindRepositoryRoot()
{
    DirectoryInfo? directory = new(Environment.CurrentDirectory);
    while (directory is not null)
    {
        string gitEntry = Path.Combine(directory.FullName, ".git");
        if (Directory.Exists(gitEntry) || File.Exists(gitEntry))
        {
            return directory.FullName;
        }

        directory = directory.Parent;
    }

    return null;
}

static (int ExitCode, string Output, string Error) ReadLocalGitConfig(string repositoryRoot, string key)
{
    var startInfo = new ProcessStartInfo("git")
    {
        WorkingDirectory = repositoryRoot,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    };
    startInfo.ArgumentList.Add("config");
    startInfo.ArgumentList.Add("--local");
    startInfo.ArgumentList.Add("--get");
    startInfo.ArgumentList.Add(key);

    using var process = Process.Start(startInfo)
        ?? throw new InvalidOperationException("gitを起動できませんでした。");
    Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
    Task<string> errorTask = process.StandardError.ReadToEndAsync();
    process.WaitForExit();
    return (process.ExitCode, outputTask.GetAwaiter().GetResult().Trim(), errorTask.GetAwaiter().GetResult().Trim());
}

static int SetVersion(string[] args)
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine("使い方: set-version <property> <version>");
        return 2;
    }

    string property = args[0];
    string version = args[1];
    string[] allowedProperties =
    [
        "MetasiaEditorVersion",
        "MetasiaCoreVersion",
        "MetasiaAbstractionsVersion",
        "MetasiaPluginVersion",
    ];
    if (!allowedProperties.Contains(property, StringComparer.Ordinal))
    {
        throw new ArgumentException($"未知のバージョンプロパティです: {property}");
    }
    if (string.IsNullOrWhiteSpace(version) || version.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '+')))
    {
        throw new ArgumentException($"バージョンの形式が不正です: {version}");
    }

    string path = Path.GetFullPath("versions.props");
    if (!File.Exists(path))
    {
        throw new FileNotFoundException("versions.props が見つかりません", path);
    }

    string text = File.ReadAllText(path);
    string pattern = $"<{property}>[^<]*</{property}>";
    if (!Regex.IsMatch(text, pattern))
    {
        throw new InvalidOperationException($"{property} が versions.props にありません");
    }

    text = Regex.Replace(text, pattern, $"<{property}>{version}</{property}>");
    File.WriteAllText(path, text, new UTF8Encoding(false));
    Console.WriteLine($"更新: {property}={version}");
    return 0;
}

static int SetPlistVersion(string[] args)
{
    if (args.Length != 2)
    {
        Console.Error.WriteLine("使い方: set-plist-version <plistPath> <version>");
        return 2;
    }

    string path = Path.GetFullPath(args[0]);
    string version = args[1];
    if (!File.Exists(path))
    {
        throw new FileNotFoundException("Info.plist が見つかりません", path);
    }

    string text = File.ReadAllText(path);
    text = ReplacePlistString(text, "CFBundleVersion", version);
    text = ReplacePlistString(text, "CFBundleShortVersionString", version);
    File.WriteAllText(path, text, new UTF8Encoding(false));
    Console.WriteLine($"更新: {path} version={version}");
    return 0;
}

static string ReplacePlistString(string text, string key, string value)
{
    string pattern = $"(<key>\\s*{Regex.Escape(key)}\\s*</key>\\s*<string>)[^<]*(</string>)";
    if (!Regex.IsMatch(text, pattern))
    {
        throw new InvalidOperationException($"Info.plist に {key} が見つかりません");
    }

    return Regex.Replace(text, pattern, match => match.Groups[1].Value + value + match.Groups[2].Value);
}

static string? FindOnPath(string tool)
{
    string? path = Environment.GetEnvironmentVariable("PATH");
    if (string.IsNullOrEmpty(path))
    {
        return null;
    }

    string[] extensions = OperatingSystem.IsWindows()
        ? (Environment.GetEnvironmentVariable("PATHEXT") ?? ".EXE;.CMD;.BAT").Split(';', StringSplitOptions.RemoveEmptyEntries)
        : [""];

    foreach (string directory in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
    {
        foreach (string extension in extensions)
        {
            string candidate = Path.Combine(directory, tool + extension.ToLowerInvariant());
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    return null;
}
