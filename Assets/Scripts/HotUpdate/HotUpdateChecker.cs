using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;

/// <summary>Windows 客户端启动后，对照服务器清单检查随包 V1 的两个原素瓶文件。</summary>
/// <remarks>先恢复本地可用版本，再比较服务器的两个文件，成套试用并记住新版本。</remarks>
internal static class HotUpdateChecker
{
    /// <summary>本机演示服务公开的最新清单地址。</summary>
    private const string ManifestUrl = "http://127.0.0.1:18765/manifest.json";

    /// <summary>进入首个场景前先加载本地可用内容，然后异步检查服务器。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static async void CheckOnStartup()
    {
        // 只在 Windows 平台执行；其它平台直接跳过
        if (Application.platform != RuntimePlatform.WindowsEditor && Application.platform != RuntimePlatform.WindowsPlayer) return;

        // 游戏退出时自动触发取消，避免请求挂着
        CancellationToken exit = Application.exitCancellationToken;
        FlaskDetailContent.LoadBuiltIn();
        string folder = Path.Combine(Application.streamingAssetsPath, "HotUpdate", "V1");
        string root = Path.Combine(Application.persistentDataPath, "HotUpdate");
        Manifest active = RestoreLocal(folder, root);
        string current = active?.contentVersion ?? "V1";
        try
        {
            using (var client = new HttpClient(new HttpClientHandler { UseProxy = false }))
            {
                client.Timeout = TimeSpan.FromSeconds(5);
                // 带取消令牌的 GET；4xx/5xx 由 EnsureSuccessStatusCode 抛异常
                using (var response = await client.GetAsync(ManifestUrl, exit))
                {
                    response.EnsureSuccessStatusCode();
                    string json = await response.Content.ReadAsStringAsync();
                    // 读完再确认一次：如果已经取消就不要继续比较了
                    exit.ThrowIfCancellationRequested();
                    string report = await PrepareDownloads(client, folder, root, json, active, exit);
                    exit.ThrowIfCancellationRequested();
                    Debug.Log(report);
                }
            }
        }
        catch (Exception error)
        {
            // 检查失败是可降级情况：继续用启动时已加载的版本
            // 用户主动关游戏导致的取消，不报错
            if (!exit.IsCancellationRequested)
                Debug.LogWarning($"原素瓶未完成联网更新，本次继续使用 {current}。{error.Message}");
        }
    }

    /// <summary>直接读取上次启用的清单并检查本地文件。失败时继续使用启动时准备的 V1。</summary>
    private static Manifest RestoreLocal(string folder, string root)
    {
        // 第一项是最近启用的版本，第二项是上次更新前已实际加载成功的版本。
        // 两份清单都有问题时，LoadBuiltIn 准备的图标和 Lua 仍可用。
        foreach (string name in new[] { "active.json", "previous.json" })
        {
            string record = Path.Combine(root, name);
            if (!File.Exists(record)) continue;
            try
            {
                Manifest saved = ReadManifest(File.ReadAllText(record));
                string report = ActivateVerified(folder, root, saved, null);
                Debug.Log($"原素瓶：已从本地恢复 {saved.contentVersion}（{name}）。\n{report}");
                return saved;
            }
            catch (Exception error)
            {
                Debug.LogWarning($"原素瓶本地记录 {name} 未能恢复，尝试备用内容。{error.Message}");
            }
        }
        return null;
    }

    /// <summary>本地和服务器使用相同的清单格式。先检查平台、版本目录和两个文件条目。</summary>
    private static Manifest ReadManifest(string json)
    {
        Manifest remote = JsonConvert.DeserializeObject<Manifest>(json);
        if (remote == null || string.IsNullOrWhiteSpace(remote.contentVersion) || remote.files == null)
            throw new InvalidDataException("版本清单缺少内容版本或文件列表。");
        if (remote.platform != "Windows64" || (remote.clientApiVersion < 1 || remote.clientApiVersion > 2))
            throw new InvalidDataException($"版本 {remote.contentVersion} 与当前客户端不兼容。");
        if (!System.Text.RegularExpressions.Regex.IsMatch(remote.contentVersion, @"\AV[1-9][0-9]*\z"))
            throw new InvalidDataException("版本目录应为 V 加正整数。");

        var expected = new HashSet<string> { "FlaskDetail.lua", "flask-icons.bundle" };
        foreach (Entry file in remote.files)
        {
            // Remove 成功表示文件名属于预期列表，而且之前还没有出现过。
            if (file == null || !expected.Remove(file.name) || file.bytes < 0 || file.url != remote.contentVersion + "/" + file.name ||
                file.sha256 == null || file.sha256.Length != 64 || !Array.TrueForAll(file.sha256.ToCharArray(), Uri.IsHexDigit))
                throw new InvalidDataException("版本清单的文件记录无效。");
        }
        if (expected.Count != 0) throw new InvalidDataException("版本清单没有列全原素瓶内容。");
        return remote;
    }

    /// <summary>比较服务器与当前版本，只下载缺少的文件；试读成功后保存本次启用的清单。</summary>
    private static async Task<string> PrepareDownloads(HttpClient client, string folder, string root, string json, Manifest active, CancellationToken exit)
    {
        Manifest remote = ReadManifest(json);
        string current = active?.contentVersion ?? "V1";
        string version = remote.contentVersion;
        // 版本号没有前导零，先比较长度再比较数字字符即可判断顺序。
        if (version.Length < current.Length || (version.Length == current.Length && string.CompareOrdinal(version, current) < 0))
            return $"原素瓶服务器版本 {version} 较旧，继续使用 {current}。";
        // 成功恢复过的版本已经检查过实际文件。相同版本只核对服务器清单，无需再请求图标和 Lua。
        if (version == current)
        {
            if (active != null && Array.Exists(remote.files, file => !Array.Exists(active.files, old =>
                old.name == file.name && old.bytes == file.bytes && string.Equals(old.sha256, file.sha256, StringComparison.OrdinalIgnoreCase))))
                throw new InvalidDataException($"同一版本 {version} 的内容已改变，请使用新的版本号发布。");
            return $"原素瓶当前已是 {current}，预计下载 0 个文件，共 0 字节。";
        }

        var lines = new List<string> { $"原素瓶更新检查：当前 {current}，服务器 {version}。" };
        string staging = Path.Combine(root, "Downloads", version);
        var pending = new List<Entry>();
        long total = 0;
        // Downloads 中每个版本各留完整的差异文件。与随包相同的内容直接使用安装目录。
        foreach (Entry file in remote.files)
        {
            if (Matches(Path.Combine(folder, file.name), file))
            {
                lines.Add($"可以复用随包文件：{file.name}");
            }
            else if (Matches(Path.Combine(staging, file.name), file))
                lines.Add($"可以复用已下载文件：{file.name}");
            else if (active != null && Matches(Path.Combine(root, "Downloads", current, file.name), file))
            {
                // 例如从 V2 到 V3：Lua 完全一样。复制本地已校验的副本到 V3，服务器只需发图标。
                Directory.CreateDirectory(staging);
                string dest = Path.Combine(staging, file.name);
                string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.Copy(Path.Combine(root, "Downloads", current, file.name), temp);
                    CommitVerified(temp, dest, file, exit);
                }
                finally { File.Delete(temp); }
                lines.Add($"复用 {current} 已下载文件：{file.name}");
            }
            else
            {
                lines.Add($"需要更新：{file.name}（{file.bytes} 字节）");
                total = checked(total + file.bytes);
                pending.Add(file);
            }
        }
        lines.Add($"预计下载 {pending.Count} 个文件，共 {total} 字节。");
        foreach (Entry file in pending)
        {
            string path = Path.Combine(staging, file.name);
            await DownloadVerified(client, file, path, exit);
            lines.Add($"已下载并校验：{file.name}（{file.bytes} 字节）。保存到：{path}");
        }
        exit.ThrowIfCancellationRequested();
        lines.Add(ActivateVerified(folder, root, remote, () => SaveActive(root, json, active)));
        lines.Add($"已记住 {version}，下次启动可离线使用。");
        return string.Join("\n", lines);
    }

    /// <summary>用同一份清单解析图标和 Lua 的本地位置。持有只读文件直至 Unity 和 xLua 完成试读。</summary>
    private static string ActivateVerified(string folder, string root, Manifest manifest, Action afterTrial)
    {
        Entry script = Array.Find(manifest.files, file => file.name == "FlaskDetail.lua");
        Entry icon = Array.Find(manifest.files, file => file.name == "flask-icons.bundle");
        string cache = Path.Combine(root, "Downloads", manifest.contentVersion);
        string builtInIcon = Path.Combine(folder, icon.name);
        bool useBuiltInIcon = Matches(builtInIcon, icon);
        string iconPath = useBuiltInIcon ? builtInIcon : Path.Combine(cache, icon.name);
        string scriptPath = Path.Combine(folder, script.name);
        if (!Matches(scriptPath, script)) scriptPath = Path.Combine(cache, script.name);
        using (var iconStream = File.OpenRead(iconPath))
        using (var scriptStream = File.OpenRead(scriptPath))
        {
            if (!Matches(iconStream, icon) || !Matches(scriptStream, script))
                throw new InvalidDataException("原素瓶图标或 Lua 的大小或指纹与清单不符。");
            // 计算指纹已读到文件末尾，回到开头才能让 xLua 收到完整脚本。
            scriptStream.Position = 0;
            using (var reader = new StreamReader(scriptStream))
                return FlaskDetailContent.Activate(iconPath, useBuiltInIcon ? "builtin" : icon.sha256.ToLowerInvariant(),
                    reader.ReadToEnd(), manifest.contentVersion, afterTrial);
        }
    }

    /// <summary>先留下实际可用的旧清单，再写新版清单。恢复到了备用版本时也只备份该可用版本。</summary>
    private static void SaveActive(string root, string json, Manifest active)
    {
        Directory.CreateDirectory(root);
        if (active != null)
            WriteRecord(Path.Combine(root, "previous.json"), JsonConvert.SerializeObject(active, Formatting.Indented));
        WriteRecord(Path.Combine(root, "active.json"), json);
    }

    /// <summary>先完成临时文件再替换正式记录，中途退出时读到的是完整的旧记录或新记录。</summary>
    private static void WriteRecord(string record, string json)
    {
        string temp = record + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, json);
            if (File.Exists(record)) File.Replace(temp, record, null);
            else File.Move(temp, record);
        }
        finally { File.Delete(temp); }
    }

    /// <summary>根据文件长度和 SHA-256 确认本地文件可以复用。</summary>
    private static bool Matches(string path, Entry file)
    {
        var local = new FileInfo(path);
        if (!local.Exists || local.Length != file.bytes) return false;
        using (var stream = local.OpenRead())
            return Matches(stream, file);
    }

    /// <summary>从文件开头读取实际内容，核对清单里的大小和指纹。</summary>
    private static bool Matches(Stream stream, Entry file)
    {
        if (stream.Length != file.bytes) return false;
        using (var sha = SHA256.Create())
        {
            string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            return string.Equals(hash, file.sha256, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>下载到临时文件，校验成功才替换下载目录里的副本；中断时清理本次临时文件。</summary>
    private static async Task DownloadVerified(HttpClient client, Entry file, string path, CancellationToken exit)
    {
        var url = new Uri(new Uri(ManifestUrl), file.url);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            // 本课的清单和两份文件都很小；GetAsync 等待整个响应，遵循客户端超时和退出取消。
            using (var response = await client.GetAsync(url, exit))
            {
                response.EnsureSuccessStatusCode();
                using (var input = await response.Content.ReadAsStreamAsync())
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
                    await input.CopyToAsync(output, 81920, exit);
            }
            CommitVerified(temp, path, file, exit);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>网络下载和本地复制都走这一步。校验成功才替换目标文件，避免留下半份资源包。</summary>
    private static void CommitVerified(string temp, string path, Entry file, CancellationToken exit)
    {
        if (!Matches(temp, file))
            throw new InvalidDataException($"{file.name} 的大小或 SHA-256 与服务器清单不符。");
        exit.ThrowIfCancellationRequested();
        if (File.Exists(path)) File.Replace(temp, path, null);
        else File.Move(temp, path);
    }

    /// <summary>发布工具写入的版本、兼容条件和内容列表。</summary>
    [Serializable]
    private sealed class Manifest
    {
        /// <summary>本次发布的内容版本。</summary>
        [JsonRequired] public string contentVersion { get; set; }
        /// <summary>内容包对应的目标平台。</summary>
        [JsonRequired] public string platform { get; set; }
        /// <summary>读取本版内容所用的客户端接口版本。</summary>
        [JsonRequired] public int clientApiVersion { get; set; }
        /// <summary>本版需要的文件列表。</summary>
        [JsonRequired] public Entry[] files { get; set; }
    }

    /// <summary>一个发布文件的比较依据。</summary>
    [Serializable]
    private sealed class Entry
    {
        /// <summary>原素瓶内容文件名。</summary>
        [JsonRequired] public string name { get; set; }
        /// <summary>服务器发布目录下的相对下载地址。</summary>
        [JsonRequired] public string url { get; set; }
        /// <summary>发布文件的实际长度。</summary>
        [JsonRequired] public long bytes { get; set; }
        /// <summary>发布文件的 SHA-256 指纹。</summary>
        [JsonRequired] public string sha256 { get; set; }
    }
}