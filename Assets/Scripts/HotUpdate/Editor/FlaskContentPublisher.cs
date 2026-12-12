using System;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

/// <summary>将原素瓶各版内容和清单发布到本机服务器的文件目录。</summary>
/// <remarks>
/// 这是热更新流程的"发布端"：把选中版本的源文件（Lua + bundle）复制到服务器目录，
/// 生成 manifest.json 供客户端下载。与 BuiltInFlaskContentBuilder（制作随包 V1）不同，
/// 这里产出的是"服务器上的热更内容"。
/// </remarks>
internal static class FlaskContentPublisher
{
    /// <summary>在 Unity 项目下找到本次发布所需的文件，并报告发布结果。</summary>
    [MenuItem("Tools/热更新系统/发布原素瓶 V2")]
    private static void PublishV2()
    {
        PublishVersion("V2");
    }

    /// <summary>发布新的详情图标，沿用 V2 已验证的 Lua。</summary>
    [MenuItem("Tools/热更新系统/发布原素瓶 V3（换图标）")]
    private static void PublishV3() => PublishVersion("V3");

    /// <summary>菜单选择内容版本，发布失败时在 Console 给出原因。</summary>
    private static void PublishVersion(string version)
    {
        string project = Directory.GetParent(Application.dataPath).FullName;
        try
        {
            string manifest = Publish(project, version);
            Debug.Log($"原素瓶 {version} 已发布，服务器清单：{manifest}");
        }
        catch (Exception error)
        {
            Debug.LogError($"原素瓶 {version} 发布失败：{error.Message}");
        }
    }

    /// <summary>先写出本版所有文件，核对已发布版本，再用新清单替换服务器入口。</summary>
    private static string Publish(string project, string version)
    {
        // 服务器目录结构：
        //   服务器/发布内容/manifest.json       ← 客户端读的入口
        //   服务器/发布内容/V2/                 ← 本版本内容
        //   服务器/源文件/V2/FlaskDetail.lua    ← 发布源头（不动）
        string server = Path.Combine(project, "Docs", "热更新系统", "服务器");
        string publish = Path.Combine(server, "发布内容");
        string release = Path.Combine(publish, version);
        // V3 刻意沿用 V2 的 Lua 字节。即便只加一行注释，指纹也会变化。
        string lua = Path.Combine(server, "源文件", "V2", "FlaskDetail.lua");
        string bundle = version switch
        {
            "V2" => Path.Combine(Application.streamingAssetsPath, "HotUpdate", "V1", "flask-icons.bundle"),
            "V3" => Path.Combine(server, "源文件", "V3", "flask-icons.bundle"),
            _ => throw new InvalidDataException($"未知发布版本 {version}")
        };
        if (!File.Exists(bundle)) throw new FileNotFoundException($"缺少 {version} 发布所需图标包", bundle);

        Directory.CreateDirectory(publish);

        // 用随机 GUID 建临时暂存区，避免并发/重跑互相踩
        string staging = Path.Combine(server, ".publish-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            // 先核对源文件副本。如果已经发过同一版本，任何字节变化都会要求使用新版本号。
            string[] sources = { lua, bundle };
            var files = new object[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                string name = Path.GetFileName(sources[i]);
                string copy = Path.Combine(staging, name);
                File.Copy(sources[i], copy);
                string hash = GetHash(copy);

                // 如果同名版本对应两套内容，玩家的缓存和服务器就会产生歧义。这里拒绝覆盖。
                if (Directory.Exists(release) && GetHash(Path.Combine(release, name)) != hash)
                    throw new InvalidDataException($"已发布的 {version}/{name} 与本次不同，请使用新版本号。");

                // 匿名对象，字段名 = 清单里的 JSON 字段名
                files[i] = new { name, url = version + "/" + name, bytes = new FileInfo(copy).Length, sha256 = hash };
            }

            // 清单对象：版本号 + 平台 + 协议版本 + 文件列表
            var manifest = new { contentVersion = version, platform = "Windows64", clientApiVersion = version == "V2" ? 1 : 2, files };

            // pending 是临时清单文件；latest 是客户端读的入口
            string pending = Path.Combine(server, Path.GetFileName(staging) + ".json");
            string latest = Path.Combine(publish, "manifest.json");
            try
            {
                // ① 先写临时清单（客户端还看不到）
                File.WriteAllText(pending, JsonConvert.SerializeObject(manifest, Formatting.Indented));

                // ② 内容目录改名到位。此时入口仍是旧清单，玩家不会读到只放了一半的新版本。
                if (!Directory.Exists(release)) Directory.Move(staging, release);

                // ③ 最后才切换入口清单：已存在用原子替换，首次发布用改名
                if (File.Exists(latest)) File.Replace(pending, latest, null);
                else File.Move(pending, latest);

                return latest;
            }
            finally
            {
                // pending 可能已被 Replace/Move 消耗掉，Delete 对不存在文件不报错
                File.Delete(pending);
            }
        }
        finally
        {
            // staging 若还在（失败/首次成功后已经移入版本目录）→ 递归删掉
            // 这个目录是随机名建的，里面只有副本，删了安全
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    /// <summary>根据文件的完整内容计算 SHA-256，供客户端比较和校验下载。</summary>
    private static string GetHash(string path)
    {
        // 流式计算，大文件不会一次性读进内存
        // 输出 64 位小写十六进制，和客户端 Compare 的格式一致
        using (var stream = File.OpenRead(path))
        using (var sha256 = SHA256.Create())
            return BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
}