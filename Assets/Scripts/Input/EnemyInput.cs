using UnityEngine;

/// <summary>保存敌人的方向和普通动作字段，供ActorController读取；状态和追击判断由EnemyController负责。</summary>
public class EnemyInput : UserInputInterface
{
    /// <summary>输入组件启用时清除原占位攻击信号和移动方向，不在这里选择敌人状态。</summary>
    private void OnEnable()
    {
        RB = false;
        StopMovement();
    }

    /// <summary>输入组件停用时清除移动方向；EnemyController会在物理更新前阻止继续普通追击。</summary>
    private void OnDisable()
    {
        StopMovement();
    }

    /// <summary>保存EnemyController算好的单位世界方向，并填写共用动画和移动代码读取的强度、本地方向。</summary>
    public void SetMoveDirection(Vector3 direction)
    {
        // 敌人控制器已经计算单位水平方向，这里不使用键盘或摇杆的方形转圆形算法。
        DirectionVector = direction;
        DirectionMagnitude = 1;
        Vector3 localDirection = transform.InverseTransformDirection(direction);
        DirectionForward = localDirection.z;
        DirectionRight = localDirection.x;
    }

    // 停止时一并清除奔跑请求。
    /// <summary>清除普通移动的方向和强度；本方法不移动物体，也不修改刚体速度。</summary>
    public void StopMovement()
    {
        run = false;
        DirectionForward = DirectionRight = DirectionMagnitude = 0;
        DirectionVector = Vector3.zero;
    }
}
