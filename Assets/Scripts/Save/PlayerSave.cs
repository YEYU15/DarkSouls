using UnityEngine;

/// <summary>采集和恢复玩家的位置、朝向与生命值；不加载场景，不读写文件，也不挂在Unity物体上。</summary>
public static class PlayerSave
{
    /// <summary>
    /// 保存协调入口在玩家初始化完成后调用；player是玩家根物体上的ActorManager，data是本次保存的普通数据。
    /// 本方法读取玩家所在场景、根物体世界位置、PlayerModel世界旋转和当前生命值，只更新data.player。
    /// </summary>
    public static void Capture(ActorManager player, SaveData data)
    {
        data.player.scenePath = player.gameObject.scene.path;
        data.player.position = player.transform.position;
        // 人物模型独立转向，因此读取模型的旋转，不能用角色根物体的旋转代替。
        data.player.rotation = player.actorController.PlayerModel.transform.rotation;
        data.player.hp = player.stateManager.HP;
    }

    /// <summary>
    /// 继续游戏入口先加载data.player.scenePath对应的场景，等玩家初始化及背包恢复成功后调用本方法。
    /// 必须等StateManager.Start执行完再恢复生命值，因为Start会先把HP设为MaxHP。
    /// 本方法把玩家刚体移到保存位置，清除当前速度，再恢复模型朝向和生命值；不恢复攻击动画、输入或死亡过程。
    /// </summary>
    public static void Restore(ActorManager player, SaveData data)
    {
        // 角色由根物体上的刚体移动，直接设置刚体位置，使物理位置和角色位置一起改变。
        Rigidbody body = player.GetComponent<Rigidbody>();
        body.position = data.player.position;
        // 继续游戏从静止状态开始，不延续场景初始化到恢复之间产生的移动或下落速度。
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        player.actorController.PlayerModel.transform.rotation = data.player.rotation;
        // 最大生命值仍使用角色配置；本方法只恢复保存的当前生命值。
        player.stateManager.HP = data.player.hp;
    }
}
