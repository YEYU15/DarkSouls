using UnityEngine;

/// <summary>为 B2 测试场景提供手动动作、假人位置和暂停控制。</summary>
public sealed class GreatswordB2TestPanel : MonoBehaviour
{
    /// <summary>手动控制的大剑兵。</summary>
    public GreatswordEnemyController swordsman;

    /// <summary>使用正式受击判定的目标角色。</summary>
    public ActorManager target;

    /// <summary>显示大剑兵受击前后血量。</summary>
    public ActorManager swordsmanActor;

    /// <summary>用于验证贴墙和隔墙情况的实体障碍物。</summary>
    public GameObject wall;

    /// <summary>当前持有向前移动请求的截止游戏时间。</summary>
    private float moveUntil;

    /// <summary>招式面板的滚动位置。</summary>
    private Vector2 scroll;

    /// <summary>最近一次请求的反馈。</summary>
    private string result;

    /// <summary>每帧把短时间的手动前进请求交给动作控制器。</summary>
    private void Update()
    {
        swordsman.SetMovement(Time.time < moveUntil ? swordsman.PlayerModel.transform.forward : Vector3.zero);
    }

    /// <summary>显示可重复操作的动作和测试布置。</summary>
    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(12, 12, 300, Screen.height - 24), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label($"大剑兵 {swordsmanActor.stateManager.HP:0} HP   假人 {target.stateManager.HP:0} HP");
        if (GUILayout.Button("前进一步")) RequestStep();
        if (GUILayout.Button("单刀")) swordsman.TryStartMove("Combo_Attack_01_01");
        if (GUILayout.Button("两段连斩")) swordsman.TryStartMove("Combo_Attack_01_Two");
        if (GUILayout.Button("奔袭斩")) swordsman.TryStartMove("Run_Attack_01");
        if (GUILayout.Button("布置：奔袭目标")) Arrange(3);
        if (GUILayout.Button("让大剑兵受击")) StrikeSwordsman(false);
        if (GUILayout.Button("让大剑兵死亡")) StrikeSwordsman(true);
        if (GUILayout.Button("布置：正面目标")) Arrange(0);
        if (GUILayout.Button("布置：空挥")) Arrange(1);
        if (GUILayout.Button("布置：隔墙目标")) Arrange(2);
        if (GUILayout.Button(Time.timeScale == 0f ? "恢复" : "暂停")) Time.timeScale = Time.timeScale == 0f ? 1f : 0f;
        if (GUILayout.Button("起跳")) swordsman.TryStartJump();
        if (GUILayout.Button("落地")) swordsman.TryLand();
        if (GUILayout.Button("布置：空中目标")) PlaceAirTarget(new Vector3(.45f, .15f, 1.15f));
        if (GUILayout.Button("模拟弹反成功")) swordsman.ArmCounter();
        if (GUILayout.Button("将假人设为 20 HP")) PrepareExecution();
        if (GUILayout.Button("重开场景"))
        {
            Time.timeScale = 1f;
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            #if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters());
            #else
            UnityEngine.SceneManagement.SceneManager.LoadScene(scene.name);
            #endif
        }
        if (!string.IsNullOrEmpty(result)) GUILayout.Label(result);
        foreach (var move in swordsman.moveCatalog.moves)
        {
            if (GUILayout.Button(move.label))
                result = swordsman.TryStartMove(move.id, (GreatswordEnemyController)target.actorController)
                    ? move.label : move.label + "：当前条件不满足";
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    /// <summary>空中等待期间只移动假人，保留大剑兵的高度和朝向。</summary>
    public void PlaceAirTarget(Vector3 localOffset)
    {
        if (!swordsman.CheckState("GreatswordAirReady") || target.actorController.IsDead) return;
        target.transform.position = swordsman.transform.TransformPoint(localOffset);
        target.stateManager.HP = target.stateManager.MaxHP;
        wall.SetActive(false);
        Physics.SyncTransforms();
    }

    /// <summary>把活着的假人放在正面并降到可处决血量。</summary>
    public void PrepareExecution()
    {
        Arrange(0);
        if (!target.actorController.IsDead) target.stateManager.HP = 20f;
    }

    /// <summary>短时间向前移动，以便检查走路中发起攻击。</summary>
    public void RequestStep()
    {
        if (Time.timeScale > 0f) moveUntil = Time.time + 0.45f;
    }

    /// <summary>从假人的武器发起一次实际伤害结算，用于手动验证受击和致死打断。</summary>
    public void StrikeSwordsman(bool lethal)
    {
        if (Time.timeScale == 0f) return;
        var source = target.weaponManager.weaponControllerRight;
        float multiplier = lethal ? swordsmanActor.stateManager.MaxHP / source.GetAtk() : 1f;
        swordsmanActor.HitOrDie(source, true, swordsman.transform.position + Vector3.up, Vector3.forward, multiplier);
    }

    /// <summary>摆放正面目标、远离攻击的目标或墙后目标，并将剑兵移回起点。</summary>
    public void Arrange(int layout)
    {
        if (swordsman.IsInAttackState() || swordsman.IsDead || target.actorController.IsDead) return;
        moveUntil = 0f;
        var body = swordsman.GetComponent<Rigidbody>();
        body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        body.linearVelocity = Vector3.zero;
        swordsman.PlayerModel.transform.localRotation = Quaternion.identity;
        var targetBody = target.GetComponent<Rigidbody>();
        targetBody.transform.position = layout switch
        {
            1 => new Vector3(4f, 0f, 5f),
            3 => new Vector3(0.35f, 0f, 2.8f),
            _ => new Vector3(0.35f, 0f, 1.8f)
        };
        wall.SetActive(layout == 2);
        Physics.SyncTransforms();
    }

    /// <summary>离开场景前恢复测试面板的暂停状态。</summary>
    private void OnDisable()
    {
        Time.timeScale = 1f;
    }
}
