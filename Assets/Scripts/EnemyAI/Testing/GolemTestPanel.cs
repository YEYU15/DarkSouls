using UnityEngine;

/// <summary>在验收场景手动选择石像动作、布置目标并检查韧性。</summary>
public sealed class GolemTestPanel : MonoBehaviour
{
    /// <summary>场景中的石像。</summary>
    public GolemEnemyController golem;
    /// <summary>供石像实际命中及模拟反击的目标。</summary>
    public ActorManager target;
    /// <summary>验收遮挡使用的墙体。</summary>
    public GameObject wall;
    /// <summary>面板的滚动位置。</summary>
    private Vector2 scroll;
    /// <summary>短距离移动方向。</summary>
    private Vector3 direction;
    /// <summary>手动走步停止的游戏时间。</summary>
    private float moveUntil;
    private string result;
    private bool useAttackLayout;

    /// <summary>在短时段内持续提交走路方向。</summary>
    private void Update()
    {
        golem.SetMove(Time.time < moveUntil ? direction : Vector3.zero);
    }

    /// <summary>显示招式、韧性及测试按钮。</summary>
    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(12, 12, 305, Screen.height - 24), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label($"石像 {golem.Actor.stateManager.HP:0} HP   假人 {target.stateManager.HP:0} HP");
        GUILayout.Label($"韧性 {golem.Poise:0}/{golem.PoiseLimit:0}" + (golem.IsStaggered ? "   失衡" : ""));
        if (GUILayout.Button("向前走")) Step(golem.PlayerModel.transform.forward);
        if (GUILayout.Button("向左横移")) Step(-golem.PlayerModel.transform.right);
        if (GUILayout.Button("向右横移")) Step(golem.PlayerModel.transform.right);
        if (GUILayout.Button("向左转身")) Turn(-90f);
        if (GUILayout.Button("向右转身")) Turn(90f);
        if (GUILayout.Button("布置：正面目标")) Place(new Vector3(0.25f, 0f, 1.7f));
        if (GUILayout.Button("布置：背后目标")) Place(new Vector3(0.25f, 0f, -1.4f));
        if (GUILayout.Button("布置：远处目标")) Place(new Vector3(0.25f, 0f, 4f));
        if (GUILayout.Button("布置：适合所选攻击的目标")) useAttackLayout = !useAttackLayout;
        GUILayout.Label(useAttackLayout ? "选攻击时自动摆放假人" : "选攻击时保留假人的位置");
        if (GUILayout.Button("布置：隔墙目标")) Place(new Vector3(0.25f, 0f, 2.5f), true);
        if (GUILayout.Button("打石像一刀（20 HP）")) Hit(20f);
        if (GUILayout.Button("正面倒地死亡")) Kill(false);
        if (GUILayout.Button("后仰死亡")) Kill(true);
        if (GUILayout.Button(Time.timeScale == 0f ? "恢复" : "暂停"))
            Time.timeScale = Time.timeScale == 0f ? 1f : 0f;
        if (GUILayout.Button("重开场景"))
        {
            Time.timeScale = 1f;
#if UNITY_EDITOR
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters());
#endif
        }
        if (!string.IsNullOrEmpty(result)) GUILayout.Label(result);
        foreach (var move in golem.moves)
        {
            if (!GUILayout.Button(move.label)) continue;
            if (useAttackLayout && move.attack) Place(AttackTarget(move.id));
            result = golem.TryStartMove(move.id, target) ? move.label : "当前无法执行：" + move.label;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    /// <summary>选择死亡片段后提交致死伤害。</summary>
    private void Kill(bool alternate)
    {
        if (Time.timeScale == 0f || golem.IsDead) return;
        golem.animator.SetInteger("GolemDeathStyle", alternate ? 1 : 0);
        Hit(golem.Actor.stateManager.HP);
    }

    /// <summary>将假人的攻击力换算成指定的伤害，走现有命中与韧性入口。</summary>
    public void Hit(float amount)
    {
        if (Time.timeScale == 0f) return;
        var source = target.weaponManager.weaponControllerRight;
        golem.Actor.HitOrDie(source, true, golem.transform.position + Vector3.up,
            Vector3.back, amount / source.GetAtk());
    }

    /// <summary>根据拳脚轨迹布置验收假人。实际出招不会自动移动目标。</summary>
    public static Vector3 AttackTarget(string move) => move switch
    {
        "atk_back01" => new Vector3(.25f, 0f, -1.4f),
        "atk_ground" => new Vector3(.06f, 0f, .93f),
        "atk_L_foot" => new Vector3(-.72f, 0f, .47f),
        "atk_R_foot" => new Vector3(.72f, 0f, .47f),
        "atk_dash" => new Vector3(-.12f, 0f, 2.35f),
        "atk_jump" or "atk_jumpZ1" => new Vector3(.96f, 0f, .65f),
        "atk_throwstone" => new Vector3(.15f, 0f, 4f),
        _ => new Vector3(.25f, 0f, 1.7f)
    };

    /// <summary>将石像与活着的假人移到测试位置。</summary>
    public void Place(Vector3 position, bool behindWall = false)
    {
        if (!golem.IsReady || target.actorController.IsDead) return;
        moveUntil = 0f;
        var body = golem.GetComponent<Rigidbody>();
        body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        body.linearVelocity = Vector3.zero;
        golem.PlayerModel.transform.localRotation = Quaternion.identity;
        target.transform.position = position;
        target.stateManager.HP = target.stateManager.MaxHP;
        wall.SetActive(behindWall);
        Physics.SyncTransforms();
    }

    /// <summary>短时间沿给定方向移动。</summary>
    private void Step(Vector3 move)
    {
        direction = move;
        moveUntil = Time.time + .7f;
    }

    /// <summary>地面可行动时旋转身体朝向。</summary>
    private void Turn(float degrees)
    {
        if (golem.IsReady) golem.transform.Rotate(Vector3.up, degrees);
    }

    /// <summary>退出场景恢复游戏时间。</summary>
    private void OnDisable() => Time.timeScale = 1f;
}
