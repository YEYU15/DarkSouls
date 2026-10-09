/// <summary>按装备重量占上限的比例划分四档；本批用于背包显示，实际动作效果在S8b接入。</summary>
public enum EquipLoadLevel
{
    /// <summary>重量比小于30%。</summary>
    Light,
    /// <summary>重量比达到30%，但小于70%。</summary>
    Medium,
    /// <summary>重量比达到70%，但不超过100%。</summary>
    Heavy,
    /// <summary>重量比超过100%；仍允许装备，动作限制在S8b接入。</summary>
    Overloaded
}
