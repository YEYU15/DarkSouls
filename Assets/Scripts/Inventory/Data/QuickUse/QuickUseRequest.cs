using System;

/// <summary>
/// 一条快捷使用意图：请求使用哪一栏的哪一格。
/// 普通不可变数据对象，不挂到GameObject，不创建资产，也不执行物品效果。
/// 不保存ItemData副本或背包格下标；当前使用流程直接传入栏内下标，本类型尚无生产调用方，用户已取消道具动作缓冲。
/// </summary>
public sealed class QuickUseRequest
{
    /// <summary>
    /// 请求所属的栏，创建后不能更改。
    /// </summary>
    public QuickUseBarType BarType { get; }

    /// <summary>
    /// 栏内从0开始的格下标：主栏0–4，随身包0–5，不是背包列表下标。
    /// </summary>
    public int SlotIndex { get; }

    /// <summary>
    /// 创建一条有效请求；未知栏类型或越界下标会明确抛出异常，不静默改成另一格。
    /// 创建对象只记录意图，不扣数量、不回血、不读取输入。
    /// </summary>
    public QuickUseRequest(QuickUseBarType barType, int slotIndex)
    {
        int slotCount;
        switch (barType)
        {
            case QuickUseBarType.Main:
                slotCount = 5;
                break;
            case QuickUseBarType.Pouch:
                slotCount = 6;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(barType), barType, "未知的快捷栏类型。");
        }

        if (slotIndex < 0 || slotIndex >= slotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slotIndex), slotIndex, "快捷栏格下标超出范围。");
        }

        BarType = barType;
        SlotIndex = slotIndex;
    }
}
