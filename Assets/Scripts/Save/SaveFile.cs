using System;
using System.IO;
using System.Text;
using UnityEngine;

/// <summary>单个存档槽位在标题与读取界面中使用的状态快照，区分空槽位、正常正式档、备份恢复档与损坏存档。</summary>
public sealed class SaveSlotSummary
{
    /// <summary>零起始的存档槽位编号（0至2对应界面上的存档1至存档3）。</summary>
    public int slotIndex;

    /// <summary>磁盘上是否存在该槽位的正式存档或备份文件。</summary>
    public bool exists;

    /// <summary>该槽位是否成功解析出了有效的SaveData记录（含从备份解析成功的情况）。</summary>
    public bool isValid;

    /// <summary>正式存档读取失败、改由备份文件成功解析出数据时为true，读取前需弹出备份确认提示。</summary>
    public bool usesBackup;

    /// <summary>备份提示或读取失败原因文本；正常正式档为空字符串。</summary>
    public string statusMessage = string.Empty;

    /// <summary>供界面展示的最后保存时间文本。</summary>
    public string displaySavedTime = string.Empty;

    /// <summary>解析成功时的完整存档数据对象；空槽或彻底损坏时为null。</summary>
    public SaveData data;
}

/// <summary>管理三个本地JSON存档槽位的同步与后台分步读写、旧单文件save.json自动迁移、槽位摘要读取及删除操作。</summary>
public static class SaveFile
{
    /// <summary>游戏支持的固定存档槽位总数（存档1至存档3）。</summary>
    public const int SlotCount = 3;

    /// <summary>在PlayerPrefs中记录最近一次进入游戏的存档槽位编号的键名。</summary>
    private const string LastActiveSlotPrefsKey = "DarkSouls_LastActiveSaveSlot";

    /// <summary>旧版单存档模式使用的正式文件名，首次检测到且槽位0为空时自动迁移至save_0.json。</summary>
    private const string LegacySingleSaveFileName = "save.json";

    /// <summary>串行化后台线程与主线程退出兜底的文件读写操作，防止同一时刻竞争写入临时文件或正式存档。</summary>
    private static readonly object FileIoLock = new object();

    /// <summary>无字节序标记（Byte Order Mark，简称BOM）的UTF-8编码实例缓存，避免每次保存重复构造编码对象。</summary>
    private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

    /// <summary>标记本次运行是否已检查过旧版单文件save.json向第0号槽位的自动迁移。</summary>
    private static bool _checkedLegacyMigration;

    /// <summary>兼容旧编辑器工具的默认第0号槽位正式存档路径。</summary>
    public static string SavePath => GetSavePath(0);

    /// <summary>兼容旧编辑器工具的默认第0号槽位备份存档路径。</summary>
    public static string BackupPath => GetBackupPath(0);

    /// <summary>返回指定槽位正式存档文件的完整磁盘路径。</summary>
    public static string GetSavePath(int slotIndex)
    {
        EnsureLegacySingleSaveMigrated();
        int clamped = ClampSlot(slotIndex);
        return Path.Combine(Application.persistentDataPath, $"save_{clamped}.json");
    }

    /// <summary>返回指定槽位上一份有效存档备份文件的完整磁盘路径。</summary>
    public static string GetBackupPath(int slotIndex)
    {
        return GetSavePath(slotIndex) + ".bak";
    }

    /// <summary>返回指定槽位写入期间临时文件的完整磁盘路径。</summary>
    public static string GetTemporaryPath(int slotIndex)
    {
        return GetSavePath(slotIndex) + ".tmp";
    }

    /// <summary>把传入的槽位下标限制在0至SlotCount-1的有效范围内。</summary>
    public static int ClampSlot(int slotIndex)
    {
        return Mathf.Clamp(slotIndex, 0, SlotCount - 1);
    }

    /// <summary>记录玩家最近一次启动或读取的存档槽位下标，供标题界面“继续游戏”定位最近进度。</summary>
    public static void SetLastActiveSlot(int slotIndex)
    {
        PlayerPrefs.SetInt(LastActiveSlotPrefsKey, ClampSlot(slotIndex));
        PlayerPrefs.Save();
    }

    /// <summary>首次访问存档路径时执行一次：若存在旧版单文件save.json且槽位0尚无存档，则把旧档与旧备份无损迁移为槽位0。</summary>
    public static void EnsureLegacySingleSaveMigrated()
    {
        if (_checkedLegacyMigration) return;
        _checkedLegacyMigration = true;

        string dir = Application.persistentDataPath;
        string legacySave = Path.Combine(dir, LegacySingleSaveFileName);
        string legacyBak = legacySave + ".bak";
        string slot0Save = Path.Combine(dir, "save_0.json");
        string slot0Bak = slot0Save + ".bak";

        lock (FileIoLock)
        {
            if (File.Exists(slot0Save) || File.Exists(slot0Bak))
                return;

            try
            {
                if (File.Exists(legacySave))
                    File.Copy(legacySave, slot0Save, overwrite: false);
                if (File.Exists(legacyBak))
                    File.Copy(legacyBak, slot0Bak, overwrite: false);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogWarning("迁移旧版save.json至槽位0失败：" + exception.Message);
            }
        }
    }

    /// <summary>判断指定槽位在磁盘上是否存在正式存档文件或备份存档文件。</summary>
    public static bool HasSlotFile(int slotIndex)
    {
        string savePath = GetSavePath(slotIndex);
        return File.Exists(savePath) || File.Exists(savePath + ".bak");
    }

    /// <summary>判断全部三个槽位中是否至少存在一个存档或备份文件，决定标题画面是否显示“继续游戏”和“读取游戏”。</summary>
    public static bool HasAnySaveSlot()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            if (HasSlotFile(i)) return true;
        }
        return false;
    }

    /// <summary>查找“继续游戏”应当读取的最近槽位下标；优先使用记录的最近游玩槽位，其次按文件最新修改时间选择，无任何存档时返回-1。</summary>
    public static int FindMostRecentSlotIndex()
    {
        EnsureLegacySingleSaveMigrated();
        if (PlayerPrefs.HasKey(LastActiveSlotPrefsKey))
        {
            int preferred = ClampSlot(PlayerPrefs.GetInt(LastActiveSlotPrefsKey, 0));
            if (HasSlotFile(preferred))
                return preferred;
        }

        int bestSlot = -1;
        DateTime latestUtc = DateTime.MinValue;
        for (int i = 0; i < SlotCount; i++)
        {
            string savePath = GetSavePath(i);
            string bakPath = savePath + ".bak";
            DateTime time = DateTime.MinValue;
            if (File.Exists(savePath))
                time = File.GetLastWriteTimeUtc(savePath);
            else if (File.Exists(bakPath))
                time = File.GetLastWriteTimeUtc(bakPath);
            else
                continue;

            if (bestSlot < 0 || time > latestUtc)
            {
                latestUtc = time;
                bestSlot = i;
            }
        }

        return bestSlot;
    }

    /// <summary>读取指定槽位的状态与数据摘要，供标题界面的多存档列表、右侧装备预览与备份恢复判断使用。</summary>
    public static SaveSlotSummary InspectSlot(int slotIndex)
    {
        int slot = ClampSlot(slotIndex);
        var summary = new SaveSlotSummary { slotIndex = slot };
        string savePath = GetSavePath(slot);
        string bakPath = savePath + ".bak";
        bool hasPrimary = File.Exists(savePath);
        bool hasBackup = File.Exists(bakPath);

        if (!hasPrimary && !hasBackup)
        {
            summary.exists = false;
            return summary;
        }

        summary.exists = true;
        if (TryLoadSlot(slot, out SaveData loaded, out bool usedBackup, out string msg))
        {
            summary.isValid = true;
            summary.usesBackup = usedBackup;
            summary.statusMessage = msg;
            summary.data = loaded;
            if (!string.IsNullOrEmpty(loaded.lastSavedTimeText))
            {
                summary.displaySavedTime = loaded.lastSavedTimeText;
            }
            else
            {
                string timeSource = (!usedBackup && hasPrimary) ? savePath : bakPath;
                summary.displaySavedTime = File.Exists(timeSource)
                    ? File.GetLastWriteTime(timeSource).ToString("yyyy-MM-dd HH:mm")
                    : "—";
            }
        }
        else
        {
            summary.isValid = false;
            summary.statusMessage = msg;
        }

        return summary;
    }

    /// <summary>删除指定槽位的正式档、备份档与临时文件；玩家在读取界面确认删除记录后调用。</summary>
    public static bool TryDeleteSlot(int slotIndex, out string message)
    {
        int slot = ClampSlot(slotIndex);
        string savePath = GetSavePath(slot);
        string bakPath = savePath + ".bak";
        string tmpPath = savePath + ".tmp";

        lock (FileIoLock)
        {
            try
            {
                if (File.Exists(savePath)) File.Delete(savePath);
                if (File.Exists(bakPath)) File.Delete(bakPath);
                if (File.Exists(tmpPath)) File.Delete(tmpPath);
                // 若删除的是槽位0，同时清理可能残留在磁盘上的旧版单文件save.json，避免下次重启又被重复迁移回来。
                if (slot == 0)
                {
                    string legacy = Path.Combine(Application.persistentDataPath, LegacySingleSaveFileName);
                    if (File.Exists(legacy)) File.Delete(legacy);
                    if (File.Exists(legacy + ".bak")) File.Delete(legacy + ".bak");
                }
                message = string.Empty;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                message = "删除存档失败：" + exception.Message;
                return false;
            }
        }
    }

    /// <summary>兼容旧单参调用：默认按第0号槽位校验并准备保存字节数据。</summary>
    public static bool TryPrepareSavePayload(
        SaveData data,
        out byte[] bytes,
        out string directoryPath,
        out string tempPath,
        out string savePath,
        out string backupPath,
        out string message)
    {
        return TryPrepareSavePayload(0, data, out bytes, out directoryPath, out tempPath, out savePath, out backupPath, out message);
    }

    /// <summary>主线程调用：按指定槽位校验待保存数据并序列化为UTF-8字节数组，同时解析本次写盘所需的全部磁盘路径，不执行硬盘读写。</summary>
    public static bool TryPrepareSavePayload(
        int slotIndex,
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

        EnsureLegacySingleSaveMigrated();
        int clamped = ClampSlot(slotIndex);
        directoryPath = Application.persistentDataPath;
        savePath = Path.Combine(directoryPath, $"save_{clamped}.json");
        backupPath = savePath + ".bak";
        tempPath = savePath + ".tmp";
        bytes = Utf8NoBom.GetBytes(JsonUtility.ToJson(data, true));
        message = string.Empty;
        return true;
    }

    /// <summary>后台线程调用：仅使用纯System.IO检查正式档是否存在并读取其文本，用于主线程判断是否可作为备份。</summary>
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

    /// <summary>主线程调用：用JsonUtility校验后台读回的旧档文本是否合法；遇到不支持的高版本时返回false以阻止覆盖原档。</summary>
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

    /// <summary>后台线程调用：执行创建目录、写入临时文件、强制刷盘与原子替换备份，完全不调用Unity主线程接口。</summary>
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

    /// <summary>兼容旧单槽位调用入口：默认保存到第0号槽位。</summary>
    public static bool TrySave(SaveData data, out string message)
    {
        return TrySaveSlot(0, data, out message);
    }

    /// <summary>将已经采集完整的SaveData同步写入指定槽位；旧正式档有效时保留为备份，旧档损坏时不覆盖已有备份。</summary>
    public static bool TrySaveSlot(int slotIndex, SaveData data, out string message)
    {
        int clamped = ClampSlot(slotIndex);
        if (!TryPrepareSavePayload(clamped, data, out byte[] bytes, out string directoryPath, out string tempPath,
                out string savePath, out string backupPath, out message))
            return false;

        ReadExistingTextForBackup(savePath, out bool hasSave, out string existingJson);
        if (!TryCheckBackupEligibilityOnMainThread(existingJson, out bool backupCurrent, out message))
            return false;

        bool ok = TryWritePreparedBytesOnWorker(bytes, directoryPath, tempPath, savePath, backupCurrent: backupCurrent, backupPath: backupPath, hasSave: hasSave, message: out message);
        if (ok)
            SetLastActiveSlot(clamped);
        return ok;
    }

    /// <summary>兼容旧单槽位读取入口：默认读取第0号槽位。</summary>
    public static bool TryLoad(out SaveData data, out string message)
    {
        return TryLoadSlot(0, out data, out _, out message);
    }

    /// <summary>按指定槽位读取存档：先读正式档，失败再尝试同槽位备份；usedBackup指示本次是否通过备份恢复。</summary>
    public static bool TryLoadSlot(int slotIndex, out SaveData data, out bool usedBackup, out string message)
    {
        data = null;
        usedBackup = false;
        message = "备份存档不存在。";
        string savePath = GetSavePath(slotIndex);
        string backupPath = savePath + ".bak";
        if (!File.Exists(savePath) && !File.Exists(backupPath))
        {
            message = "该槽位没有存档文件。";
            return false;
        }
        try
        {
            if (File.Exists(savePath) && TryRead(savePath, out data, out message))
                return true;

            string saveError = File.Exists(savePath) ? message : "正式存档不存在。";
            if (File.Exists(backupPath) && TryRead(backupPath, out data, out message))
            {
                usedBackup = true;
                message = "正式存档无法读取，已读取上一份有效备份，进度可能较早。";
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

    /// <summary>读取指定路径的JSON存档文件并校验版本与核心数据完整性；失败时不返回半份数据。</summary>
    private static bool TryRead(string path, out SaveData data, out string message)
    {
        data = null;
        try
        {
            string jsonText = File.ReadAllText(path, Encoding.UTF8);
            return TryParseAndValidateJson(jsonText, out data, out message);
        }
        catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException ||
            exception is ArgumentException)
        {
            message = exception.Message;
            return false;
        }
    }

    /// <summary>在主线程将已读取的JSON文本反序列化为SaveData并校验版本与核心字段完整性。</summary>
    private static bool TryParseAndValidateJson(string jsonText, out SaveData data, out string message)
    {
        data = null;
        try
        {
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
            if (loaded.litBonfireIds == null)
                loaded.litBonfireIds = new System.Collections.Generic.List<string>();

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

    /// <summary>TrySave与TryRead共用的文件格式检查；检查版本、主要记录、玩家场景路径及两栏长度。</summary>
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
        if (string.IsNullOrEmpty(data.player.scenePath))
        {
            message = "存档没有记录玩家所在场景。";
            return false;
        }
        message = string.Empty;
        return true;
    }
}
