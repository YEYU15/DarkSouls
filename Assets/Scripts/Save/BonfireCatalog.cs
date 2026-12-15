using UnityEngine;

/// <summary>登记正式关卡中的三座篝火定义（墓地、石像、教堂门前），并提供场景路径与最近篝火编号的中文名称解析。</summary>
public static class BonfireCatalog
{
    /// <summary>单座篝火的固定存档编号、中文名称、区域说明、复活站位坐标与篝火模型摆放坐标。</summary>
    public readonly struct BonfireEntry
    {
        /// <summary>写入存档litBonfireIds与lastBonfireId的固定唯一英文编号。</summary>
        public readonly string Id;

        /// <summary>篝火菜单、传送列表与读档界面显示的篝火中文名称。</summary>
        public readonly string DisplayName;

        /// <summary>篝火传送列表底部显示的所在位置补充说明。</summary>
        public readonly string Description;

        /// <summary>该篝火所属关卡场景的完整工程路径。</summary>
        public readonly string ScenePath;

        /// <summary>玩家休息、复活或传送到达该篝火时的净空地面站立世界坐标。</summary>
        public readonly Vector3 PlayerSpawnPosition;

        /// <summary>玩家休息、复活或传送到达该篝火时的水平朝向向量。</summary>
        public readonly Vector3 PlayerSpawnForward;

        /// <summary>场景中实体篝火模型相对于地表的预设世界平面位置。</summary>
        public readonly Vector3 BonfireWorldPosition;

        /// <summary>构造一条完整的篝火静态定义记录。</summary>
        public BonfireEntry(
            string id,
            string displayName,
            string description,
            string scenePath,
            Vector3 playerSpawnPosition,
            Vector3 playerSpawnForward,
            Vector3 bonfireWorldPosition)
        {
            Id = id;
            DisplayName = displayName;
            Description = description;
            ScenePath = scenePath;
            PlayerSpawnPosition = playerSpawnPosition;
            PlayerSpawnForward = playerSpawnForward;
            BonfireWorldPosition = bonfireWorldPosition;
        }

        /// <summary>返回玩家在该篝火复活或传送落地时的目标世界旋转。</summary>
        public Quaternion PlayerSpawnRotation
        {
            get
            {
                Vector3 planar = Vector3.ProjectOnPlane(PlayerSpawnForward, Vector3.up);
                return planar.sqrMagnitude > 0.001f
                    ? Quaternion.LookRotation(planar.normalized, Vector3.up)
                    : Quaternion.identity;
            }
        }
    }

    /// <summary>独立开始标题界面场景的固定工程路径。</summary>
    public const string TitleScenePath = "Assets/Scenes/TitleScreen.unity";

    /// <summary>正式主关卡《灰烬墓地》的固定工程路径。</summary>
    public const string MainLevelScenePath = "Assets/Scenes/Levels/Cemetery_Of_Ash.unity";

    /// <summary>《灰烬墓地》关卡内的三座正式篝火定义数组，按推进路线从前到后排列。</summary>
    public static readonly BonfireEntry[] Entries =
    {
        new BonfireEntry(
            "cemetery",
            "墓地",
            "中央墓园主路入口石板平台",
            MainLevelScenePath,
            new Vector3(-54.20f, 0.15f, -0.50f),
            Vector3.right,
            new Vector3(-52.45f, 0.12f, 0.65f)),
        new BonfireEntry(
            "golem",
            "石像",
            "S形山道尽头石像守卫圆台前",
            MainLevelScenePath,
            new Vector3(-5.80f, -1.55f, -68.60f),
            new Vector3(-0.424f, 0f, -0.906f),
            new Vector3(-6.45f, -1.58f, -70.35f)),
        new BonfireEntry(
            "cathedral_front",
            "教堂门前",
            "山巅北方主教堂十一级宽石阶前庭",
            MainLevelScenePath,
            new Vector3(2.80f, 1.55f, 106.90f),
            new Vector3(-0.80f, 0f, 0.60f),
            new Vector3(1.35f, 1.55f, 108.15f))
    };

    /// <summary>按篝火固定编号查找对应的篝火定义；找到时返回true，未找到时返回false。</summary>
    public static bool TryGetById(string bonfireId, out BonfireEntry entry)
    {
        if (!string.IsNullOrEmpty(bonfireId))
        {
            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].Id == bonfireId)
                {
                    entry = Entries[i];
                    return true;
                }
            }
        }

        entry = default;
        return false;
    }

    /// <summary>把存档记录的场景路径转换为界面展示的中文关卡区域名称。</summary>
    public static string GetSceneDisplayName(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath)) return "未知区域";
        if (scenePath.Contains("Cemetery_Of_Ash")) return "灰烬墓地";
        if (scenePath.Contains("Cemetery_Nave")) return "墓地礼拜堂";
        if (scenePath.Contains("AcademyWard")) return "学院外区";
        if (scenePath.Contains("SampleScene")) return "试炼场地";
        return System.IO.Path.GetFileNameWithoutExtension(scenePath);
    }

    /// <summary>根据存档记录解析最近休息篝火或当前出生区域的中文名称，供多存档读取界面展示。</summary>
    public static string GetCheckpointDisplayName(SaveData data)
    {
        if (data == null) return "—";
        if (TryGetById(data.lastBonfireId, out BonfireEntry byId))
            return byId.DisplayName;

        if (data.checkpoint != null && !string.IsNullOrEmpty(data.checkpoint.scenePath))
        {
            // 兼容没有写入lastBonfireId的旧检查点记录：按最近距离匹配三座篝火名称。
            float bestDistSq = 64f;
            string bestName = null;
            for (int i = 0; i < Entries.Length; i++)
            {
                if (Entries[i].ScenePath != data.checkpoint.scenePath) continue;
                float distSq = (Entries[i].PlayerSpawnPosition - data.checkpoint.position).sqrMagnitude;
                if (distSq < bestDistSq)
                {
                    bestDistSq = distSq;
                    bestName = Entries[i].DisplayName;
                }
            }
            return bestName ?? "已记录休息点";
        }

        return "地下墓室起点";
    }

    /// <summary>将累计游玩秒数格式化为HH:MM:SS字符串，供多存档槽位卡片与详情栏共用。</summary>
    public static string FormatPlayTime(float totalSeconds)
    {
        int clamped = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
        int hours = clamped / 3600;
        int minutes = (clamped % 3600) / 60;
        int seconds = clamped % 60;
        return $"{hours:D2}:{minutes:D2}:{seconds:D2}";
    }
}
