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
    /// <summary>串行化后台线程与主线程退出兜底的文件读写操作，防止同一时刻竞争写入临时文件或正式存档。</summary>
    private static readonly object FileIoLock = new object();
    /// <summary>无 BOM 的 UTF-8 编码实例缓存，避免每次保存重复构造编码对象。</summary>
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>主线程调用：校验待保存数据并序列化为 UTF-8 字节数组，同时解析本次写盘所需的全部磁盘路径，不执行任何硬盘读写。</summary>
    public static bool TryPrepareSavePayload(
        SaveData data,
        out byte[] bytes,
        out string directoryPath,
        out string tempPath,
        out string savePath,
        out string backupPath,
        out string message)
    {
        bytes = null;
        directoryPath = null;
        tempPath = null;
        savePath = null;
        backupPath = null;
        if (!ValidateData(data, out message)) return false;

        directoryPath = Application.persistentDataPath;
        savePath = Path.Combine(directoryPath, "save.json");
        backupPath = savePath + ".bak";
        tempPath = savePath + ".tmp";
        bytes = Utf8NoBom.GetBytes(JsonUtility.ToJson(data, true));
        message = string.Empty;
        return true;
    }

    /// <summary>后台线程调用：仅使用纯 System.IO 检查正式档是否存在并读取其文本，用于主线程判断是否可作为备份。</summary>
    public static void ReadExistingTextForBackup(string savePath, out bool hasSave, out string existingJson)
    {
        lock (FileIoLock)
        {
            hasSave = File.Exists(savePath);
            if (!hasSave)
            {
                existingJson = null;
                return;
            }

            try
            {
                existingJson = File.ReadAllText(savePath, Encoding.UTF8);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is NotSupportedException)
            {
                existingJson = null;
            }
        }
    }

    /// <summary>主线程调用：用 JsonUtility 校验后台读回的旧档文本是否合法；遇到不支持的高版本时返回 false 以阻止覆盖原档。</summary>
    public static bool TryCheckBackupEligibilityOnMainThread(string existingJson, out bool backupCurrent, out string errorMessage)
    {
        backupCurrent = false;
        errorMessage = string.Empty;
        if (string.IsNullOrEmpty(existingJson)) return true;

        try
        {
            backupCurrent = TryParseAndValidateJson(existingJson, out _, out _);
            return true;
        }
        catch (NotSupportedException exception)
        {
            errorMessage = "保存失败：" + exception.Message;
            return false;
        }
    }

    /// <summary>后台线程调用：执行创建目录、写入临时文件、强制刷盘与原子替换备份，完全不调用 Unity 主线程接口。</summary>
    public static bool TryWritePreparedBytesOnWorker(
        byte[] bytes,
        string directoryPath,
        string tempPath,
        string savePath,
        string backupPath,
        bool hasSave,
        bool backupCurrent,
        out string message)
    {
        lock (FileIoLock)
        {
            try
            {
                Directory.CreateDirectory(directoryPath);
                using (FileStream stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (hasSave)
                {
                    File.Replace(tempPath, savePath, backupCurrent ? backupPath : null);
                }
                else
                {
                    File.Move(tempPath, savePath);
                }

                message = string.Empty;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
                exception is ArgumentException || exception is NotSupportedException)
            {
                message = "保存失败：" + exception.Message;
                return false;
            }
        }
    }

    /// <summary>
    /// 调用方传入已经采集完整的SaveData；本方法检查格式，写临时文件，再替换正式档。
    /// 正式档有效时把旧档留作备份；正式档损坏时保留已有备份，避免把坏文件复制过去。
    /// 成功返回true，失败返回false并通过message说明原因；本方法不改变游戏数据。
    /// </summary>
    public static bool TrySave(SaveData data, out string message)
    {
        // 先校验数据合法性并序列化为字节数组；若校验失败，直接返回失败。
        if (!TryPrepareSavePayload(data, out byte[] bytes, out string directoryPath, out string tempPath,
                out string savePath, out string backupPath, out message))
            return false;

        ReadExistingTextForBackup(savePath, out bool hasSave, out string existingJson);
        if (!TryCheckBackupEligibilityOnMainThread(existingJson, out bool backupCurrent, out message))
            return false;

        return TryWritePreparedBytesOnWorker(bytes, directoryPath, tempPath, savePath, backupPath, hasSave, backupCurrent, out message);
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
            string jsonText = File.ReadAllText(path, Encoding.UTF8);
            return TryParseAndValidateJson(jsonText, out data, out message);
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

    /// <summary>在主线程将已读取的 JSON 文本反序列化为 SaveData 并校验版本与核心字段完整性。</summary>
    private static bool TryParseAndValidateJson(string jsonText, out SaveData data, out string message)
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
            JsonUtility.FromJsonOverwrite(jsonText, loaded);
            // activatedLeverIds是后来新增的可选记录，未预先清空；旧版本1存档没有这个字段时沿用空列表。
            // 当前只支持版本1；0表示文件缺少版本，稍后由ValidateData作为格式错误处理，允许尝试备份。
            // 其他版本视为不支持的格式，抛出 NotSupportedException。
            if (loaded.version != 0 && loaded.version != 1)
                throw new NotSupportedException("存档版本" + loaded.version + "暂不支持，原文件保持不变。");

            if (!ValidateData(loaded, out message)) return false;

            data = loaded;
            return true;
        }
        catch (ArgumentException exception)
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
            data.equipmentSlots == null || data.quickbar == null ||
            (data.quickbar.Length != InventoryManager.MainQuickbarColumns &&
                data.quickbar.Length != InventoryManager.MainQuickbarSlotCount) ||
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
