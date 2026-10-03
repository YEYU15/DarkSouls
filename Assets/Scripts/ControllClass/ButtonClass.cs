using System.Threading;
using UnityEngine;

/// <summary>
/// 按键状态管理类，用于将连续的输入信号转换为具体的按键动作状态。
/// </summary>
public class ButtonClass
{
    [Header("按键状态输出信号")]
    // IsPressing  : 当前是否处于持续按下状态 (用于持续动作，如连发、蓄力中)
    // OnPressed   : 当前帧是否刚刚触发按下动作 (仅单帧有效，用于单次触发动作，如起跳)
    // OnReleased  : 当前帧是否刚刚触发抬起动作 (仅单帧有效，用于释放动作，如蓄力释放)
    // IsExtending : 是否处于允许判定双击的时间窗口内
    // IsDelaying  : 按下按键后的延迟状态 (按下后的一小段时间内为 true，常用于区分短按和长按，或指令输入缓冲)
    // OnLongPress : 按下超过 DelayingDuration 后，每段按压只触发一次
    public bool IsPressing = false;
    public bool OnPressed = false;
    public bool OnReleased = false;
    public bool IsExtending = false;
    public bool IsDelaying = false;
    public bool OnLongPress = false;

    [Header("按键状态内部记录")]
    // ExtendingDuration : 允许判定双击的时间窗口，决定按键松开后 IsExtending 能保持多久的 true
    // DelayingDuration  : 延迟状态的持续时间，决定按键按下后 IsDelaying 能保持多久的 true
    // currentState : 记录当前帧的原始输入状态
    // lastState    : 记录上一帧的原始输入状态 (用于状态比对和边缘检测)
    // extendingTimer : 延展计时器实例，用于计算按键松开后的流逝时间
    // delayingTimer  : 延迟计时器实例，用于计算按键按下后的流逝时间
    public float ExtendingDuration = 0.3f;
    public float DelayingDuration = 0.3f;
    private bool currentState = false;
    private bool lastState = false;
    private bool longPressTriggered = false;

    private TimerClass extendingTimer = new TimerClass();
    private TimerClass delayingTimer = new TimerClass();

    public void Tick(bool input)
    {
        // 默认版本：使用受时间缩放影响的 deltaTime
        Tick(input, Time.deltaTime);
    }

    /// <summary>使用指定时间步长更新按键；旧调用不变，长按随身包可传unscaledDeltaTime。</summary>
    public void Tick(bool input, float deltaTime)
    {
        // 推进计时器（每帧更新时间）
        extendingTimer.Tick(deltaTime);
        delayingTimer.Tick(deltaTime);

        // 1. 同步当前状态与长按状态
        currentState = input;
        IsPressing = currentState;

        // 2. 重置瞬时触发状态，确保其仅在发生改变的第一帧为 true
        OnPressed = false;
        OnReleased = false;
        IsExtending = false;
        IsDelaying = false;
        OnLongPress = false;

        // 3. 状态比对（边缘检测）：若当前状态与上一帧不一致，说明按键动作发生变更
        if (currentState != lastState)
        {
            if (currentState == true)
            {
                // 状态由 false 变为 true，判定为按下瞬间
                OnPressed = true;

                // 按下瞬间，启动计时器，激活延迟状态
                StartTimer(delayingTimer, DelayingDuration);
            }
            else
            {
                // 状态由 true 变为 false，判定为抬起瞬间
                OnReleased = true;

                // 按键抬起瞬间，启动计时器，激活延展状态
                StartTimer(extendingTimer, ExtendingDuration);
            }
        }

        // 4. 存储当前状态，作为下一帧状态比对的基准
        lastState = currentState;

        // 5. 更新延展状态标志位
        // 如果计时器正在运行中，说明还处在延展缓冲时间内，IsExtending 保持 true
        if (extendingTimer.state == TimerClass.STATE.RUN)
        {
            IsExtending = true;
        }

        // 更新延迟状态标志位
        // 如果计时器正在运行中，说明还处在按下后的延迟时间内，IsDelaying 保持 true
        if (delayingTimer.state == TimerClass.STATE.RUN)
        {
            IsDelaying = true;
        }

        // 6. 长按判定
        // 按下时间超过 DelayingDuration 后，每段按压只触发一次
        if (IsPressing && !IsDelaying && !longPressTriggered)
        {
            OnLongPress = true;
            longPressTriggered = true;
        }

        if (!IsPressing)
        {
            longPressTriggered = false;
        }
    }

    /// <summary>
    /// [新增] 辅助方法：设置并启动计时器
    /// </summary>
    private void StartTimer(TimerClass timerClass, float duration)
    {
        timerClass.duration = duration;
        timerClass.Go();
    }
}
