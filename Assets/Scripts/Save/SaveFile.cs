using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>同步读写一个本地JSON存档；只处理SaveData和文件，不查询背包、不恢复场景，也不自动调用保存。</summary>
public static class SaveFile
{
    /// <summary>正式存档的完整路径；Unity把这个目录放在当前用户的持久数据位置。</summary>
    public static string SavePath => Path.Combine(Application.persistentDataPath, "save.json");
    /// <summary>上一份有效正式存档的备份路径；正式档读取失败时尝试读取它。</summary>
    public static string BackupPath => SavePath + ".bak";
    /// <summary>写入期间使用的临时文件路径；临时文件写完后才替换正式档，读取入口不使用未提交的临时文件。</summary>
    private static string TemporaryPath => SavePath + ".tmp";

    /// <summary>
    /// 调用方传入已经采集完整的SaveData；本方法检查格式，写临时文件，再替换正式档。
    /// 正式档有效时把旧档留作备份；正式档损坏时保留已有备份，避免把坏文件复制过去。
    /// 成功返回true，失败返回false并通过message说明原因；本方法不改变游戏数据。
    /// </summary>
    public static bool TrySave(SaveData data, out string message)
    {
        // 先校验数据合法性。若校验失败，ValidateData 会设置 message，直接返回失败。
        if (!ValidateData(data, out message)) return false;

        try
        {
            // 正式存档是否已经存在，决定后续是“替换旧档”还是“首次移动”。
            bool hasSave = File.Exists(SavePath);

            // 读取现有正式档只为决定它能否作为备份，不把它恢复进游戏。
            // 不支持的格式会从 TryRead 抛出异常，在下面返回失败，保留原文件。
            // 若旧档存在且可正常读取，则 backupCurrent = true，替换时会生成备份文件。
            bool backupCurrent = hasSave && TryRead(SavePath, out _, out _);

            // 将数据序列化为带缩进的 JSON，并转换为无 BOM 的 UTF-8 字节数组。
            byte[] bytes = new UTF8Encoding(false).GetBytes(JsonUtility.ToJson(data, true));

            // 确保 Unity 持久化数据目录存在，避免因目录不存在导致写入失败。
            Directory.CreateDirectory(Application.persistentDataPath);

            // 先写入临时文件，避免直接覆盖正式存档时中途失败导致存档损坏。
            // FileShare.None 表示独占打开临时文件，防止其他进程同时读写。
            using (FileStream stream = new FileStream(TemporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);

                // 请求把缓冲数据写入磁盘；using 结束后关闭临时文件，再执行替换。
                stream.Flush(true);
            }

            // 根据是否存在旧档，选择原子替换或直接移动。
            if (hasSave)
            {
                // File.Replace 会用临时文件替换正式档；
                // 若旧档可读，则更新BackupPath备份；否则保留原来已有的备份，不把损坏的旧档复制过去。
                // 源文件：用来替换目标文件的新文件
                // 目标文件：将被替换掉的文件
                // 备份文件：保存目标文件原始内容的路径，可为 null
                File.Replace(TemporaryPath, SavePath, backupCurrent ? BackupPath : null);
            }
            else
            {
                // 首次保存：直接把临时文件移动为正式存档。
                File.Move(TemporaryPath, SavePath);
            }

            message = string.Empty;
            return true;
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException || exception is NotSupportedException)
        {
            // 只捕获预期的文件、路径、权限等异常，其他异常继续向上抛出。
            // 不改用“删除旧档再复制”的方式重试；临时文件留待下次保存覆盖，不作为成功存档读取。
            message = "保存失败：" + exception.Message;
            return false;
        }
    }

    /// <summary>
    /// 调用方请求读取时，先读正式档，失败再读备份；成功只返回SaveData，不立即改库存或人物。
    /// 使用备份时返回true，message说明正式档失败及已读取备份；全部失败返回false，data为null。
    /// 遇到不支持的版本直接返回失败，不退回旧备份后覆盖其他版本的进度。
    /// </summary>
    public static bool TryLoad(out SaveData data, out string message)
    {
        data = null;
        if (!File.Exists(SavePath) && !File.Exists(BackupPath))
        {
            message = "没有存档文件。";
            return false;
        }
        try
        {
            if (TryRead(SavePath, out data, out message)) return true;
            string saveError = message;
            if (TryRead(BackupPath, out data, out message))
            {
                message = "正式存档无法读取，已读取上一份备份，进度可能较早。" + saveError;
                return true;
            }
            message = "存档与备份均无法读取。正式存档：" + saveError + "；备份：" + message;
            return false;
        }
        catch (NotSupportedException exception)
        {
            message = exception.Message;
            return false;
        }
    }

    /// <summary>
    /// TryLoad读取正式档和备份、TrySave检查旧档时共用本方法。
    /// 读取文件，转换JSON，再检查版本和主要数据是否齐全；失败时不返回半份数据。
    /// 不支持的版本交给上层停止操作，其余文件读取或解析失败返回false供TryLoad尝试备份。
    /// </summary>
    private static bool TryRead(string path, out SaveData data, out string message)
    {
        data = null;
        try
        {
            // 先把必需字段设为空，才能识别JSON中缺少字段的情况。
            // 如果直接使用SaveData的默认列表，只有version的文件也可能被误认为完整的空背包。
            SaveData loaded = new SaveData
            {
                version = 0,
                player = null,
                checkpoint = null,
                inventorySlots = null,
                equipmentSlots = null,
                quickbar = null,
                pouch = null,
                collectedPickupIds = null,
                openedChestIds = null,
                droppedItems = null
            };
            // 读取文件全部文本（UTF-8），并覆盖到 loaded 对象上。
            // 若文件不存在、无法访问或 JSON 格式非法，可能抛出 IOException、
            // UnauthorizedAccessException 或 ArgumentException，由下方 catch 处理。
            JsonUtility.FromJsonOverwrite(File.ReadAllText(path, Encoding.UTF8), loaded);
            // activatedLeverIds是后来新增的可选记录，未预先清空；旧版本1存档没有这个字段时沿用空列表。
            // 当前只支持版本1；0表示文件缺少版本，稍后由ValidateData作为格式错误处理，允许尝试备份。
            // 其他版本视为不支持的格式，抛出 NotSupportedException。
            // 该异常不会被本方法的 catch 过滤器捕获，会向上传播给调用方（如 TrySave），
            // 由调用方决定如何处理，并保留原文件不变。
            if (loaded.version != 0 && loaded.version != 1)
                throw new NotSupportedException("存档版本" + loaded.version + "暂不支持，原文件保持不变。");

            // 校验数据完整性（如必需字段是否为 null、列表是否有效等）。
            // 若校验失败，ValidateData 会设置 message，此时 data 仍为 null，直接返回 false。
            if (!ValidateData(loaded, out message)) return false;

            // 校验通过，输出解析后的数据并返回成功。
            data = loaded;
            return true;
        }
        // 仅捕获预期的文件、路径、权限及 JSON 参数相关异常。
        // NotSupportedException 等版本异常不在此捕获，继续向上抛出。
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException)
        {
            message = exception.Message;
            return false;
        }
    }

    /// <summary>TrySave与TryRead共用的文件格式检查；检查版本、主要记录、玩家场景路径及两栏长度，不检查物品定义、堆叠或装备资格。</summary>
    private static bool ValidateData(SaveData data, out string message)
    {
        if (data == null || data.version != 1)
        {
            message = "存档数据为空、缺少版本，或版本不是当前支持的1。";
            return false;
        }
        if (data.player == null || data.checkpoint == null || data.inventorySlots == null ||
            data.equipmentSlots == null || data.quickbar == null || data.quickbar.Length != 5 ||
            data.pouch == null || data.pouch.Length != 6 || data.collectedPickupIds == null ||
            data.openedChestIds == null || data.droppedItems == null)
        {
            message = "存档缺少必要记录，或主栏、随身包的格数不正确。";
            return false;
        }
        // 默认new SaveData也有完整字段，但还没有采集玩家场景，不能作为可恢复的存档。
        // 读取时拒绝这种空记录，让TryLoad尝试备份；写入时也拒绝，避免覆盖已有进度。
        if (string.IsNullOrEmpty(data.player.scenePath))
        {
            message = "存档没有记录玩家所在场景。";
            return false;
        }
        message = string.Empty;
        return true;
    }
}
