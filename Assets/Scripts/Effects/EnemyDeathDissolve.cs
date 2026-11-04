using System.Collections;
using UnityEngine;

/// <summary>敌人死亡后等待死亡动画播完，再播放消融与火星，最后隐藏敌人；休息或复活时由场景重载重新生成。</summary>
public class EnemyDeathDissolve : MonoBehaviour
{
    /// <summary>敌人模型上的Animator，用于确认基础层已经进入Die状态且完整播放一次。</summary>
    [SerializeField]
    private Animator animator = null;

    /// <summary>同一敌人的正式消融组件，负责身体与装备的独立材质进度。</summary>
    [SerializeField]
    private CharacterDissolve dissolve = null;

    /// <summary>ActorManager.Die在敌人死亡时调用，开始等待动画；离开镜头后仍更新动画，保证消融时序继续执行。</summary>
    public void PlayAfterDeath()
    {
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        StartCoroutine(DissolveAfterAnimation());
    }

    /// <summary>PlayAfterDeath启动的协程：等待死亡动画完成，停止控制和碰撞，播放消融，再等最后出生的火星消散后隐藏整个敌人。</summary>
    private IEnumerator DissolveAfterAnimation()
    {
        // Die触发器不会立即切换动画，必须先等基础层进入Die，再等播放进度达到1。
        // normalizedTime是动画播放比例，达到1表示完整播放一次；不使用固定秒数猜动画长度。
        while (true)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Die") && state.normalizedTime >= 1f)
                break;
            // 只等一帧。这一帧检查条件不满足，就让出去，下一帧再检查
            yield return null;
        }

        // 死亡姿势已经完成，不再运行敌人的移动代码，也不让消融中的尸体挡住玩家。
        // 先停控制器再把刚体设为运动学，避免控制器继续向运动学刚体写入速度。
        GetComponent<EnemyController>().enabled = false;
        GetComponent<Rigidbody>().isKinematic = true;
        foreach (Collider bodyCollider in GetComponentsInChildren<Collider>())
            bodyCollider.enabled = false;

        dissolve.PlayDissolve();
        while (dissolve.DissolveAmount < 1f)
            yield return null;

        // 消融结束时停止出生，但已有火星仍需飘散；使用原生模块配置的最长寿命等待，不额外维护另一份秒数。
        // 明确读取余烬节点，不能误取同一角色新增加的血液粒子系统。
        ParticleSystem sparks = GetComponentInChildren<DissolveEmbers>().GetComponent<ParticleSystem>();
        yield return new WaitForSeconds(sparks.main.startLifetime.constantMax);

        // 同时隐藏身体、装备、传感器和火星；当前复活由重载场景完成，不在这里重新启用尸体。
        gameObject.SetActive(false);
    }
}
