using System.IO.Compression;
using System.Runtime.InteropServices;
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
    return 0;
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
