using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>一个存档的普通数据；只保存编号、数值和位置，不保存场景物体、组件或ScriptableObject引用。</summary>
[Serializable]
public class SaveData
{
    /// <summary>存档格式版本；当前为1，后续读取文件时用它判断格式是否受支持。</summary>
    public int version = 1;
    /// <summary>本存档是否领过 K21 至 K24 玩家护甲；旧存档缺少此字段时会在进入游戏后领取一次。</summary>
    public bool receivedKnightArmor;
    /// <summary>继续游戏时恢复的玩家场景、位置、朝向和生命值；保存的是退出前最后一次写入的状态。</summary>
    public PlayerSaveData player = new PlayerSaveData();
    /// <summary>最近休息的检查点，由RestAtCheckpoint写入；死亡时从这里复活，场景路径为空时使用场景原始玩家出生位置。</summary>
    public CheckpointSaveData checkpoint = new CheckpointSaveData();
    /// <summary>按真实库存顺序逐格保存；同种物品的多个格子分别记录，读取时不能合并或重新排序。</summary>
    public List<InventorySlotSaveData> inventorySlots = new List<InventorySlotSaveData>();
    /// <summary>按装备位置保存物品编号；空位置使用空编号，已装备物品不再计入inventorySlots。</summary>
    public List<EquipmentSlotSaveData> equipmentSlots = new List<EquipmentSlotSaveData>();
    /// <summary>当前左手武器槽的零起始下标，旧存档默认使用第一个槽。</summary>
    public int leftWeaponIndex;
    /// <summary>当前右手武器槽的零起始下标，旧存档默认使用第一个槽。</summary>
    public int rightWeaponIndex;
    /// <summary>主快捷栏十个位置的物品编号；空绑定使用空编号，数量为0的绑定也保留编号。</summary>
    public string[] quickbar = new string[InventoryManager.MainQuickbarSlotCount];
    /// <summary>随身包六个位置的物品编号；仅保存绑定关系，物品数量仍由库存记录。</summary>
    public string[] pouch = new string[6];
    /// <summary>已经拾取的场景物品编号；场景对象使用包含场景标识的稳定编号，避免重新进入后重复生成。</summary>
    public List<string> collectedPickupIds = new List<string>();
    /// <summary>已经打开的宝箱编号；读档后保留打开状态，不再次发放物品。</summary>
    public List<string> openedChestIds = new List<string>();
    /// <summary>已经完成拉动的场景拉杆编号；旧存档没有这个字段时保留空列表，读档后保持拉动外观并关闭重复交互。</summary>
    public List<string> activatedLeverIds = new List<string>();
    /// <summary>仍留在地面的玩家丢弃物品；退出后保留场景、数量和位置，拾回后从记录中移除。</summary>
    public List<DroppedItemSaveData> droppedItems = new List<DroppedItemSaveData>();
    /// <summary>本存档累计处于非暂停游玩状态的总秒数，供多存档读取界面显示游玩时长；旧存档无此字段时从0开始累加。</summary>
    public float playTimeSeconds;
    /// <summary>最近一次保存时玩家角色的最大生命值，供标题读取界面展示生命值上限；旧存档为0时按当前生命值兜底显示。</summary>
    public float maxHp;
    /// <summary>最近一次保存时玩家角色的基础攻击力，供标题读取界面右侧摘要展示。</summary>
    public float baseAttack = 10f;
    /// <summary>最近一次保存时玩家角色的装备负重上限，供标题读取界面计算负重百分比与档位。</summary>
    public float equipLoadMax = 30f;
    /// <summary>最近一次成功保存的本地时间文本（格式yyyy-MM-dd HH:mm）；旧存档为空时回退读取磁盘文件修改时间。</summary>
    public string lastSavedTimeText = string.Empty;
    /// <summary>玩家最近一次点燃、休息或传送抵达的篝火固定编号，供多存档读取界面显示最近篝火名称。</summary>
    public string lastBonfireId = string.Empty;
    /// <summary>本存档已经点燃的篝火固定编号列表，读档时据此恢复篝火燃烧状态并筛选可传送目标。</summary>
    public List<string> litBonfireIds = new List<string>();
}

/// <summary>继续游戏需要恢复的玩家状态；动画、攻击过程和速度不写入存档。</summary>
[Serializable]
public class PlayerSaveData
{
    /// <summary>玩家最后所在场景的路径；由后续场景恢复入口读取。</summary>
    public string scenePath = string.Empty;
    /// <summary>玩家角色根物体的世界位置，不是独立旋转的模型位置。</summary>
    public Vector3 position;
    /// <summary>玩家视觉模型的世界旋转，保存玩家实际面向的方向。</summary>
    public Quaternion rotation = Quaternion.identity;
    /// <summary>保存时玩家的当前生命值；最大生命值继续从角色配置读取。</summary>
    public float hp;
}

/// <summary>一个真实库存格的文件数据；itemId在读取时转换回ItemData。</summary>
[Serializable]
public class InventorySlotSaveData
{
    /// <summary>格子内物品定义的唯一编号，不使用显示名称或资源路径。</summary>
    public string itemId = string.Empty;
    /// <summary>这一格的物品数量，不是全背包同种物品总数。</summary>
    public int count;
    /// <summary>这一格是否锁定置顶；和列表顺序一起恢复。</summary>
    public bool locked;
}

/// <summary>一个固定装备位置的文件数据；位置编号不依赖列表排列顺序。</summary>
[Serializable]
public class EquipmentSlotSaveData
{
    /// <summary>左右手、防具或护符的实际装备位置，沿用现有EquipSlotType。</summary>
    public EquipSlotType slot;
    /// <summary>该位置装备的物品编号；空编号表示这个位置没有装备。</summary>
    public string itemId = string.Empty;
}

/// <summary>最近休息的检查点；死亡回到这里，继续游戏的位置仍读取player。</summary>
[Serializable]
public class CheckpointSaveData
{
    /// <summary>检查点所在场景的路径。</summary>
    public string scenePath = string.Empty;
    /// <summary>检查点提供的玩家复活世界位置。</summary>
    public Vector3 position;
    /// <summary>检查点提供的玩家复活朝向。</summary>
    public Quaternion rotation = Quaternion.identity;
}

/// <summary>玩家丢弃后仍在地上的一份物品；与库存分开保存，避免读档后重复计数。</summary>
[Serializable]
public class DroppedItemSaveData
{
    /// <summary>这一次掉落的唯一编号；同种物品多次丢弃时各用自己的编号。</summary>
    public string dropId = string.Empty;
    /// <summary>掉落物所在场景的路径。</summary>
    public string scenePath = string.Empty;
    /// <summary>掉落物引用的共享物品定义编号。</summary>
    public string itemId = string.Empty;
    /// <summary>这份掉落物尚可拾取的数量。</summary>
    public int count;
    /// <summary>掉落物的世界位置，重新进入对应场景后在这里生成。</summary>
    public Vector3 position;
    /// <summary>掉落物的世界旋转。</summary>
    public Quaternion rotation = Quaternion.identity;
}
