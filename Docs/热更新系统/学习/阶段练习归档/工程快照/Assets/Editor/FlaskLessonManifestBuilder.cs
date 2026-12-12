using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using XLua;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

/// <summary>给已验证的原素瓶 Lua 文件和图标包生成一份本地版本清单。</summary>
internal static class FlaskLessonManifestBuilder
{
    /// <summary>读取本课的两个外部文件，将它们的相对路径、大小和指纹写入清单。</summary>
    [MenuItem("Tools/热更新练习/生成本地版本清单")]
    private static void BuildManifest()
    {
        string folder = Path.Combine(Application.persistentDataPath, "FlaskLesson");
        var manifest = ReadManifest(folder, "V1");
        if (manifest == null) return;
        string output = Path.Combine(folder, "manifest.json");
        File.WriteAllText(output, JsonConvert.SerializeObject(manifest, Formatting.Indented));
        Debug.Log($"原素瓶本地版本清单已生成：{output}");
    }

    /// <summary>保存当前文件的 V2 清单，对照已有 V1 清单列出下载和复用的文件。</summary>
    [MenuItem("Tools/热更新练习/生成 V2 并对比 V1")]
    private static void CompareWithV1()
    {
        string folder = Path.Combine(Application.persistentDataPath, "FlaskLesson");
        Manifest previous = ReadBaseline(folder);
        if (previous == null) return;

        Manifest current = ReadManifest(folder, "V2");
        if (current == null) return;
        string output = Path.Combine(folder, "manifest-v2.json");
        File.WriteAllText(output, JsonConvert.SerializeObject(current, Formatting.Indented));

        LogUpdateList(previous, current);
    }

    /// <summary>读取玩家先前保存的 V1 清单，作为比较依据。</summary>
    private static Manifest ReadBaseline(string folder)
    {
        string baseline = Path.Combine(folder, "manifest.json");
        if (!File.Exists(baseline))
        {
            Debug.LogError("请先生成本地版本清单，保存 V1。");
            return null;
        }

        Manifest previous = JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(baseline));
        if (previous?.contentVersion != "V1" || previous.files == null)
        {
            Debug.LogError("manifest.json 缺少 V1 文件记录。");
            return null;
        }

        return previous;
    }

    /// <summary>按路径和文件指纹比较两份清单，列出需要更新和可以复用的文件。</summary>
    private static List<FileEntry> LogUpdateList(Manifest previous, Manifest current)
    {
        var changed = new List<FileEntry>();
        long downloadBytes = 0;
        foreach (FileEntry file in current.files)
        {
            FileEntry old = Array.Find(previous.files, entry => entry.path == file.path);
            if (old != null && old.sha256 == file.sha256)
            {
                Debug.Log($"可以复用：{file.path}");
                continue;
            }

            changed.Add(file);
            downloadBytes += file.bytes;
            Debug.Log($"需要更新：{file.path}");
        }
        Debug.Log($"{previous.contentVersion} → {current.contentVersion}：需要更新 {changed.Count} 个文件，预计下载 {downloadBytes} 字节。");
        return changed;
    }

    /// <summary>通过 HTTP 读取服务器清单，与本地 V1 清单比较后显示下载名单。</summary>
    [MenuItem("Tools/热更新练习/从服务器读取版本清单")]
    private static async void FetchRemoteManifest()
    {
        await CheckRemote(false);
    }

    /// <summary>下载名单中的文件，并把校验成功的文件保存到 Downloads。</summary>
    [MenuItem("Tools/热更新练习/下载并校验变化文件")]
    private static async void DownloadChangedFiles()
    {
        await CheckRemote(true);
    }

    /// <summary>读取同一份远端清单，按菜单选择只显示名单或实际下载。</summary>
    private static async Task CheckRemote(bool download)
    {
        const string root = "http://127.0.0.1:18765/";
        const string url = root + "manifest-v2.json";
        try
        {
            using (var client = new HttpClient(new HttpClientHandler { UseProxy = false }))
            {
                client.Timeout = TimeSpan.FromSeconds(5);
                string json = await client.GetStringAsync(url);
                Manifest manifest = JsonConvert.DeserializeObject<Manifest>(json);
                if (string.IsNullOrEmpty(manifest?.contentVersion) || manifest.files == null)
                {
                    Debug.LogError("服务器返回的清单缺少版本或文件列表。");
                    return;
                }
                Debug.Log($"已从服务器读到 {manifest.contentVersion} 清单，共 {manifest.files.Length} 个文件。");

                string folder = Path.Combine(Application.persistentDataPath, "FlaskLesson");
                Manifest previous = ReadBaseline(folder);
                if (previous == null) return;
                var changed = LogUpdateList(previous, manifest);
                if (!download) return;
                foreach (FileEntry file in changed)
                    await DownloadFile(client, root, Path.Combine(folder, "Downloads"), file);
                WriteCompleteFile(Path.Combine(folder, "Downloads", "manifest.json"), Encoding.UTF8.GetBytes(json));
            }
        }
        catch (Exception error)
        {
            Debug.LogError($"读取清单或下载文件失败：{error.Message}");
        }
    }

    /// <summary>核对下载内容的长度与指纹，再把完整文件放进练习下载目录。</summary>
    private static async Task DownloadFile(HttpClient client, string root, string folder, FileEntry file)
    {
        if (file.path != "FlaskHint.txt" && file.path != "Bundles/flask-icons.bundle")
            throw new InvalidDataException($"清单包含本课以外的文件：{file.path}");

        byte[] data = await client.GetByteArrayAsync(root + file.path);
        VerifyBytes(file, data);
        string destination = Path.Combine(folder, file.path);
        WriteCompleteFile(destination, data);
        Debug.Log($"{file.path} 下载完成，{data.Length} 字节，校验通过。保存到：{destination}");
    }

    /// <summary>检查已下载的 Lua，试用一瓶和多瓶两种数量，再单独保存本次启用的副本。</summary>
    [MenuItem("Tools/热更新练习/启用已下载的 Lua")]
    private static void ActivateDownloadedLua()
    {
        string folder = Path.Combine(Application.persistentDataPath, "FlaskLesson");
        try
        {
            string downloads = Path.Combine(folder, "Downloads");
            string receipt = Path.Combine(downloads, "manifest.json");
            if (!File.Exists(receipt))
                throw new InvalidDataException("请先点击“下载并校验变化文件”，保存这次下载的清单。");

            Manifest manifest = JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(receipt));
            FileEntry entry = Array.Find(manifest.files, file => file.path == "FlaskHint.txt");
            if (entry == null) throw new InvalidDataException("下载清单中缺少 FlaskHint.txt。");

            byte[] data = File.ReadAllBytes(Path.Combine(downloads, "FlaskHint.txt"));
            VerifyBytes(entry, data);
            using (var probe = new LuaEnv())
            using (var reader = new StreamReader(new MemoryStream(data), Encoding.UTF8))
            {
                probe.DoString(reader.ReadToEnd(), "FlaskHint");
                using (var hint = probe.Global.Get<LuaFunction>("getFlaskHint"))
                {
                    if (hint == null || hint.Func<long, string>(1) == null || hint.Func<long, string>(2) == null)
                        throw new InvalidDataException("getFlaskHint 需要能为一瓶和多瓶返回文字。");
                }
            }

            WriteCompleteFile(Path.Combine(folder, "Active", "FlaskHint.txt"), data);
            Debug.Log("已启用下载的 Lua，下次进入播放时生效。");
        }
        catch (Exception error)
        {
            Debug.LogError($"启用失败，继续使用原来的脚本：{error.Message}");
        }
    }

    /// <summary>对照本次下载的清单检查文件大小和指纹。</summary>
    private static void VerifyBytes(FileEntry file, byte[] data)
    {
        using (var sha256 = SHA256.Create())
        {
            string hash = BitConverter.ToString(sha256.ComputeHash(data)).Replace("-", "");
            if (data.LongLength != file.bytes || !string.Equals(hash, file.sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"{file.path} 的大小或 SHA-256 与清单不符。");
        }
    }

    /// <summary>先把字节写入临时文件，再完整替换目标文件。</summary>
    private static void WriteCompleteFile(string destination, byte[] data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination));
        string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            if (File.Exists(destination)) File.Replace(temp, destination, null);
            else File.Move(temp, destination);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>读取两个练习文件，计算各自的字节数和 SHA-256 指纹。</summary>
    private static Manifest ReadManifest(string folder, string version)
    {
        string[] paths = { "FlaskHint.txt", "Bundles/flask-icons.bundle" };
        var files = new FileEntry[paths.Length];
        using (var sha256 = SHA256.Create())
        {
            for (int i = 0; i < paths.Length; i++)
            {
                string path = Path.Combine(folder, paths[i]);
                if (!File.Exists(path))
                {
                    Debug.LogError($"生成清单需要这个文件：{path}");
                    return null;
                }

                using (var stream = File.OpenRead(path))
                {
                    files[i] = new FileEntry
                    {
                        path = paths[i],
                        bytes = stream.Length,
                        sha256 = BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "").ToLowerInvariant()
                    };
                }
            }
        }

        return new Manifest { contentVersion = version, files = files };
    }

    /// <summary>保存一个内容版本及其需要的文件列表。</summary>
    private sealed class Manifest
    {
        /// <summary>这份清单对应的内容版本。</summary>
        public string contentVersion;
        /// <summary>该版本需要的文件及其指纹。</summary>
        public FileEntry[] files;
    }

    /// <summary>清单中一个文件的记录。</summary>
    private sealed class FileEntry
    {
        /// <summary>相对于 FlaskLesson 目录的文件路径。</summary>
        public string path;
        /// <summary>文件实际占用的字节数。</summary>
        public long bytes;
        /// <summary>根据文件全部内容计算的 SHA-256 指纹。</summary>
        public string sha256;
    }
}
