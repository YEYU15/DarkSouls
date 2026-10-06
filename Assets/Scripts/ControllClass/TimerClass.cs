using UnityEngine;

public class TimerClass
{
    public enum STATE
    {
        IDLE,
        RUN,
        FINISHED
    }
    /// <summary>计时器当前状态：等待、运行或完成。</summary>
    public STATE state;

    /// <summary>本轮计时需要达到的时长，单位为秒。</summary>
    public float duration = 1.0f;
    /// <summary>本轮计时已经累计的时间，Go调用时清零。</summary>
    private float elapsedTime = 0;

    public void Tick()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>按给定的秒数推进；旧Tick仍使用游戏时间，新输入可传真实时间步长。</summary>
    public void Tick(float deltaTime)
    {
        if (state == STATE.IDLE)
        {

        }
        else if (state == STATE.RUN)
        {
            elapsedTime += deltaTime;
            if (elapsedTime >= duration)
            {
                state = STATE.FINISHED;
            }
        }
        else if (state == STATE.FINISHED)
        {

        }
        else
        {
            Debug.Log("timer error");
        }
    }

    public void Go()
    {
        elapsedTime = 0;
        state = STATE.RUN;
    }
}
