using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

/// <summary>控制玩家自由视角旋转、目标锁定切换，并在角色与理想机位之间存在环境阻挡时前移摄像机防止穿墙。</summary>
[DefaultExecutionOrder(200)]
public class CameraController : MonoBehaviour
{
    /// <summary>镜头控制器读取的角色输入接口，与角色控制器使用同一个输入对象。</summary>
    public UserInputInterface PI;
    /// <summary>水平视角输入转换为镜头旋转时使用的速度倍率。</summary>
    public float HorizontalSpeed = 100.0f;
    /// <summary>纵向视角输入转换为镜头俯仰旋转时使用的速度倍率。</summary>
    public float VerticalSpeed = 80.0f;
    /// <summary>鼠标单帧位移输入转换为镜头旋转角度的比例系数；鼠标输入本身已是单帧位移增量，不乘帧时间步长以避免随帧率波动。</summary>
    [Header("鼠标单帧位移倍率")]
    public float MouseDeltaScale = 0.004f;
    /// <summary>玩家锁定目标时显示在目标位置的界面图片。</summary>
    public Image LockDot;
    /// <summary>镜头当前是否处于目标锁定状态。</summary>
    public bool LockState = false;
    /// <summary>当前镜头控制器是否用于敌人，影响目标扫描层和玩家镜头操作。</summary>
    public bool IsEnemy = false;
    /// <summary>固定视角时保留场景相机的位置，并暂停自由视角对角色控制方向的影响。</summary>
    public bool fixedView;
    /// <summary>寻找及维持锁定目标的最大距离。</summary>
    [Header("锁定设置")]
    public float LockRange = 10.0f;
    /// <summary>寻找锁定候选目标时允许的总水平视角，扫描使用它的一半作为左右边界。</summary>
    [Range(0, 360)]
    public float LockViewAngle = 180.0f;
    /// <summary>锁定状态下玩家/镜头水平转向锁定目标的最大角速度（度/秒）</summary>
    public float LockRotateSpeed = 720.0f;

    /// <summary>右摇杆水平输入超过这个绝对值时，允许切换一次锁定目标。</summary>
    [Header("右摇杆切换设置")]
    [Range(0, 1)]
    public float RStickSwitchThreshold = 0.7f;
    /// <summary>右摇杆水平输入回到这个绝对值以内时，允许下一次切换目标。</summary>
    [Range(0, 1)]
    public float RStickSwitchDeadZone = 0.3f;
    /// <summary>当前这次推动右摇杆是否已经切换过目标，回到死区后清除。</summary>
    private bool rStickSwitchTriggered = false;

    /// <summary>镜头层级中的角色根物体。</summary>
    private GameObject playerHandle;
    /// <summary>控制镜头水平朝向的父物体。</summary>
    private GameObject cameraHandle;
    /// <summary>缓存的角色控制器，用于识别处决等暂停镜头接管的状态。</summary>
    private ActorController actorController;
    /// <summary>镜头控制器缓存的角色胶囊碰撞体。</summary>
    private new CapsuleCollider collider;
    /// <summary>当前扫描到并排序后的锁定目标候选列表。</summary>
    private List<LockTarget> lockCandidates = new List<LockTarget>();

    /// <summary>【新增】用来独立记录上下俯仰角的变量，避开 Unity 底层 0-360 度的转换陷阱</summary>
    private float tempEulerX = 0f;
    /// <summary>独立记录角色根物体的镜头水平偏航角（度），防止开启刚体插值后帧头旋转覆盖带偏子模型朝向。</summary>
    private float tempEulerY = 0f;
    /// <summary>镜头水平偏航角是否已在Start阶段完成初始化。</summary>
    private bool yawInitialized = false;
    /// <summary>缓存的玩家键鼠输入组件，用于读取游玩期间按住Alt呼出鼠标及验收面板宽度状态。</summary>
    private KeyboardInput playerKeyboardInput;
    /// <summary>缓存的玩家背包管理器，用于判断背包或一级菜单是否处于打开状态。</summary>
    private InventoryManager playerInventoryManager;
    /// <summary>光标刚从自由状态重新锁回屏幕中央后需要忽略鼠标位移脉冲的剩余渲染帧数，防止系统重置光标坐标引起镜头瞬移甩头。</summary>
    private int suppressMouseFramesAfterLock = 0;
    /// <summary>角色控制器指定的视觉模型，用于朝向和锁定位置计算。</summary>
    private GameObject model;
    /// <summary>玩家使用的主摄像机物体，敌人镜头控制器不操作它。</summary>
    private new GameObject camera;
    /// <summary>当前锁定目标及其定位信息，没有锁定目标时为空。</summary>
    [SerializeField]
    protected LockTarget lockTarget;
    /// <summary>当前被锁定的目标物体，未锁定或目标无效时为空，供小怪血条等UI查询锁定状态。</summary>
    public GameObject LockedTargetObject => LockState && lockTarget != null ? lockTarget.gameObject : null;

    /// <summary>镜头防穿墙球形检测的半径（米）；小于玩家胶囊体半径（0.5米），避免检测起点嵌入墙体导致漏检。</summary>
    [Header("镜头防穿墙设置")]
    public float CameraCollisionRadius = 0.22f;
    /// <summary>镜头遇到环境阻挡时额外向角色方向缩回的安全余量（米），防止摄像机近裁剪面切穿墙面。</summary>
    public float CameraWallOffset = 0.08f;
    /// <summary>镜头被墙体推近时与cameraHandle保留的最小距离（米），保证LookAt始终具有有效朝向。</summary>
    public float MinCameraDistance = 0.25f;
    /// <summary>环境遮挡解除后镜头平滑退回理想机位的速度（米/秒）；撞墙立即前移，离墙平滑恢复。</summary>
    public float CameraRecoverSpeed = 12.0f;
    /// <summary>参与镜头防穿墙检测的环境物理层掩码；默认检测Default、Ground与Obstacle层，忽略角色与触发器。</summary>
    public LayerMask CameraCollisionLayers = (1 << 0) | (1 << 6) | (1 << 12);
    /// <summary>镜头当前与cameraHandle实际保持的距离（米），用于遮挡解除后的平滑回退。</summary>
    private float currentCameraDistance;
    /// <summary>镜头枢轴经过微起伏纵向平滑后的世界Y坐标，用于滤除跨过细小地形接缝时的镜头上下颠簸。</summary>
    private float smoothedPivotY;
    /// <summary>镜头枢轴纵向平滑高度是否已在首帧对齐到cameraHandle初始位置。</summary>
    private bool pivotYInitialized;

    /// <summary>在ActorController完成Awake初始化输入引用后，缓存镜头层级物体、角色模型与主摄像机初始距离。</summary>
    // 这里要写成 Start 而不是 Awake, 否则会获取不到 PI, 因为会和 ActorController 同时执行
    void Start()
    {
        cameraHandle = transform.parent.gameObject;
        playerHandle = cameraHandle.transform.parent.gameObject;
        collider = playerHandle.GetComponent<CapsuleCollider>();
        actorController = playerHandle.GetComponent<ActorController>();
        model = actorController.PlayerModel;
        PI = actorController.PI;
        tempEulerY = playerHandle.transform.eulerAngles.y;
        yawInitialized = true;
        if (IsEnemy == false)
        {
            camera = Camera.main.gameObject;
            playerKeyboardInput = PI is InputManager manager ? manager.keyboardInput : PI as KeyboardInput;
            ActorManager ownerActorManager = playerHandle.GetComponent<ActorManager>();
            playerInventoryManager = ownerActorManager != null ? ownerActorManager.inventoryManager : playerHandle.GetComponent<InventoryManager>();
            currentCameraDistance = Vector3.Distance(cameraHandle.transform.position, transform.position);
            smoothedPivotY = cameraHandle.transform.position.y;
            pivotYInitialized = true;
            CombatHudStyle.ApplyLockOnReticle(LockDot);
            LockDot.enabled = false;
            UpdateGameplayCursorState();
        }
    }

    /// <summary>组件停用或销毁时恢复鼠标光标解锁可见状态，避免退出游玩场景后光标保持隐藏。</summary>
    private void OnDisable()
    {
        if (!IsEnemy)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    /// <summary>按当前游玩与界面状态维护鼠标光标：正常游玩时锁定隐藏在屏幕中央；按住Alt、打开背包或处于暂停菜单时解锁并显示光标。</summary>
    private void UpdateGameplayCursorState()
    {
        if (IsEnemy) return;

        bool inventoryOpen = playerInventoryManager != null && playerInventoryManager.IsOpen;
        bool altOrDebugPanel = playerKeyboardInput != null
            && (playerKeyboardInput.IsCursorOverrideHeld || playerKeyboardInput.combatPanelWidth > 0f);
        bool shouldShowCursor = Time.timeScale <= 0f || inventoryOpen || altOrDebugPanel;

        if (shouldShowCursor)
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
        }
        else
        {
            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                suppressMouseFramesAfterLock = 2;
            }
            if (Cursor.visible)
                Cursor.visible = false;
        }
    }

    /// <summary>在玩家刚体完成本帧帧头位置插值后、各输入与移动脚本Update执行前，将角色根物体水平朝向还原为镜头权威偏航角，保持子模型世界朝向不被刚体旋转插值带偏。</summary>
    internal void RestoreHorizontalYawBeforeUpdate()
    {
        if (IsEnemy || !yawInitialized || playerHandle == null) return;
        if (actorController != null && actorController.IsExecuting) return;
        playerHandle.transform.rotation = Quaternion.Euler(0f, tempEulerY, 0f);
    }

    /// <summary>玩家执行快捷传送或脱离卡死重置朝向与坐标后调用，立即同步镜头水平偏航角与观察枢轴高度。</summary>
    internal void SyncAfterTeleport(float horizontalYaw)
    {
        tempEulerY = horizontalYaw;
        yawInitialized = true;
        if (cameraHandle != null)
        {
            smoothedPivotY = cameraHandle.transform.position.y;
            pivotYInitialized = true;
        }
    }

    /// <summary>每渲染帧在输入汇总与角色动画更新完成后，同步游玩光标锁定状态，并更新自由视角或锁定转向、防穿墙机位以及锁定准星屏幕位置。</summary>
    private void LateUpdate()
    {
        UpdateGameplayCursorState();
        UpdateCameraTransform(Time.deltaTime);
        UpdateLockDotPosition();
    }

    /// <summary>按渲染帧更新镜头旋转与防穿墙机位；鼠标直接按单帧位移增量1:1旋转不丢帧，手柄按持续角速度乘deltaTime平滑旋转。</summary>
    private void UpdateCameraTransform(float deltaTime)
    {
        // 没有输入源或打开背包处于暂停状态（timeScale <= 0）时不更新视角与机位
        if (PI == null || Time.timeScale <= 0f) return;

        if (!TryGetLockedTargetPosition(out Vector3 targetPosition))
        {
            if (LockState) LockOff();
            if (fixedView) return;
            // 玩家输入提供镜头方向；敌人没有这组字段，按原来没有视角输入的情况使用0。
            PlayerInputInterface playerInput = PI as PlayerInputInterface;
            float horizontalInput = playerInput != null ? playerInput.JRight : 0f;
            float verticalInput = playerInput != null ? playerInput.JForward : 0f;

            // 鼠标输入（Keyboard源）本身是当前渲染帧的位移增量，直接按角度系数累加，不乘deltaTime；
            // 手柄右摇杆（Gamepad源）是[-1, 1]的持续推杆比例，按每秒角速度乘deltaTime推进。
            bool isMouseDelta = (PI is InputManager inputManager && inputManager.CurrentSource == InputSource.Keyboard)
                || PI is KeyboardInput;
            if (isMouseDelta && suppressMouseFramesAfterLock > 0)
            {
                suppressMouseFramesAfterLock--;
                horizontalInput = 0f;
                verticalInput = 0f;
            }
            float stepScale = isMouseDelta ? MouseDeltaScale : deltaTime;

            // 避免视角转动导致模型转动
            Quaternion preservedModelRotation = model != null ? model.transform.rotation : Quaternion.identity;

            // 左右旋转角色根物体并同步权威水平角
            tempEulerY = Mathf.Repeat(tempEulerY + horizontalInput * HorizontalSpeed * stepScale, 360f);
            playerHandle.transform.rotation = Quaternion.Euler(0f, tempEulerY, 0f);

            // 计算上下旋转 (X轴) 并安全限制俯仰角
            tempEulerX = Mathf.Clamp(tempEulerX + verticalInput * VerticalSpeed * stepScale, -40f, 30f);

            // 使用 localEulerAngles 赋值给 CameraHandle，保证它的 Y 和 Z 在父物体内部保持为 0
            cameraHandle.transform.localEulerAngles = new Vector3(tempEulerX, 0f, 0f);

            // 防止视线转动强行拉着身体一起转
            if (model != null)
                model.transform.rotation = preservedModelRotation;
        }
        else
        {
            // 计算从玩家模型中心指向锁定目标的向量
            // 如果 Layer 设置的是 Enemy, 第一个锁定的就会是自己, 导致 tempForward 为0, 报错
            Vector3 tempForward = targetPosition - model.transform.position;

            // 将 Y 轴（高度差）归零
            tempForward.y = 0f;

            // 将玩家控制柄水平方向平滑转向锁定目标
            // 使用 RotateTowards 保证以固定角速度旋转，避免瞬间跳变
            if (tempForward.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(tempForward);
                playerHandle.transform.rotation = Quaternion.RotateTowards(
                    playerHandle.transform.rotation,
                    targetRotation,
                    LockRotateSpeed * deltaTime
                );
                tempEulerY = playerHandle.transform.eulerAngles.y;
            }
        }

        if (!IsEnemy && !fixedView && camera != null)
        {
            Vector3 smoothedPivot = ResolveSmoothedCameraPivot(deltaTime);
            camera.transform.position = ResolveCameraPosition(smoothedPivot, deltaTime);
            camera.transform.LookAt(smoothedPivot);
        }
    }

    /// <summary>计算水平零延迟跟随cameraHandle、纵向滤除细小地面接缝高频起伏后的镜头观察枢轴世界坐标。</summary>
    private Vector3 ResolveSmoothedCameraPivot(float deltaTime)
    {
        Vector3 rawPivot = cameraHandle.transform.position;
        if (!pivotYInitialized)
        {
            smoothedPivotY = rawPivot.y;
            pivotYInitialized = true;
            return rawPivot;
        }

        float deltaY = Mathf.Abs(rawPivot.y - smoothedPivotY);
        // 10厘米以内的细小坡口或地表接缝起伏采用柔和收敛速度滤除微抖；上下楼梯、跳跃与下落采用高速跟随并限制最大偏差。
        float followRate = deltaY <= 0.10f ? 12.0f : 26.0f;
        smoothedPivotY = Mathf.Lerp(smoothedPivotY, rawPivot.y, 1.0f - Mathf.Exp(-followRate * deltaTime));
        smoothedPivotY = Mathf.Clamp(smoothedPivotY, rawPivot.y - 0.28f, rawPivot.y + 0.28f);
        return new Vector3(rawPivot.x, smoothedPivotY, rawPivot.z);
    }

    /// <summary>从平滑后的镜头枢轴向理想机位偏移方向发射球形射线；遇到墙体或石柱时立即把镜头前移到遮挡面内侧，离开遮挡后按CameraRecoverSpeed平滑拉回理想距离。</summary>
    private Vector3 ResolveCameraPosition(Vector3 pivot, float deltaTime)
    {
        Vector3 desiredOffset = transform.position - cameraHandle.transform.position;
        float desiredDistance = desiredOffset.magnitude;
        if (desiredDistance <= 0.0001f) return pivot;

        Vector3 direction = desiredOffset / desiredDistance;
        float targetDistance = desiredDistance;

        // 用球形检测模拟摄像机体积，自动忽略所有IsTrigger触发器，避免拾取框或武器判定框把镜头顶近。
        if (Physics.SphereCast(
                pivot,
                CameraCollisionRadius,
                direction,
                out RaycastHit hit,
                desiredDistance,
                CameraCollisionLayers,
                QueryTriggerInteraction.Ignore))
        {
            targetDistance = Mathf.Max(MinCameraDistance, hit.distance - CameraWallOffset);
        }

        // 撞墙时立即前移杜绝单帧穿模；遮挡消失后平滑回退，避免绕过教堂石柱时画面生硬跳变。
        if (targetDistance < currentCameraDistance || currentCameraDistance <= 0f)
            currentCameraDistance = targetDistance;
        else
            currentCameraDistance = Mathf.MoveTowards(currentCameraDistance, targetDistance, CameraRecoverSpeed * deltaTime);

        return pivot + direction * currentCameraDistance;
    }

    /// <summary>每帧检查锁定目标是否仍然有效，并处理鼠标滚轮与手柄右摇杆的目标切换输入。</summary>
    void Update()
    {
        if (LockState)
        {
            if (!TryGetLockedTargetPosition(out Vector3 targetPosition))
            {
                LockOff();
                return;
            }
        }

        // 上面的目标死亡和距离检查仍供玩家与敌人共用；下面的滚轮、右摇杆切换只读取玩家输入。
        PlayerInputInterface playerInput = PI as PlayerInputInterface;
        if (playerInput == null) return;

#if UNITY_EDITOR
        if (!IsEnemy && UnityEngine.InputSystem.Keyboard.current?.f8Key.wasPressedThisFrame == true)
            SetEnemyToHalfHealthForTesting();
#endif

        // 鼠标滚轮切换锁定目标（仅在锁定状态下，滚轮向上为下一个，向下为上一个）
        if (LockState && Mathf.Abs(playerInput.lockOnSwitch) > 0.01f)
        {
            SwitchLockTargetByKeyboard(playerInput.lockOnSwitch > 0 ? 1 : -1);
        }

        // 右摇杆切换锁定目标（仅在锁定状态、使用手柄输入、且水平推过阈值 RStickSwitchThreshold 时触发一次）
        if (LockState && playerInput.UseRightStickLockSwitch)
        {
            // 只取水平输入，避免上下推杆误触发切换
            float absX = Mathf.Abs(playerInput.JRight);

            // 摇杆水平推过触发阈值
            if (absX > RStickSwitchThreshold)
            {
                // 本次推杆还没触发过，才执行切换（防止按住不放连续切换）
                if (!rStickSwitchTriggered)
                {
                    // 标记为已触发，松手回中前不再重复触发
                    rStickSwitchTriggered = true;
                    // 按右摇杆水平方向切换一次锁定目标（向右为下一个，向左为上一个）
                    SwitchLockTargetByController(new Vector2(playerInput.JRight, playerInput.JForward));
                }
            }
            // 摇杆水平回中到死区以内（松手），重置标志，允许下次再触发
            else if (absX < RStickSwitchDeadZone)
            {
                rStickSwitchTriggered = false;
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>按 F8 把锁定的存活敌人设为半血。未锁定时，沿用镜头的选敌顺序挑选一个目标。</summary>
    private void SetEnemyToHalfHealthForTesting()
    {
        ActorManager target;
        if (LockState)
        {
            target = lockTarget.actorManager;
        }
        else
        {
            FindLockCandidates();
            target = lockCandidates.Find(candidate => candidate.actorManager != null &&
                candidate.actorManager.stateManager != null && candidate.actorManager.stateManager.HP > 0f)?.actorManager;
        }

        StateManager health = target != null ? target.stateManager : null;
        if (health == null || health.IsDie || health.HP <= 0f || health.MaxHP <= 0f) return;
        health.HP = health.MaxHP * 0.5f;
    }
#endif

    /// <summary>动画与镜头机位更新完成后，把锁定标记放到目标胸部；角色朝向与距离判断仍用根物体。</summary>
    private void UpdateLockDotPosition()
    {
        if (IsEnemy || !LockState) return;
        if (!TryGetLockedTargetPosition(out _))
        {
            LockOff();
            return;
        }
        Vector3 screenPos = Camera.main.WorldToScreenPoint(lockTarget.AimPosition);
        bool inFront = screenPos.z > 0.05f;
        LockDot.enabled = inFront;
        if (inFront) LockDot.rectTransform.position = screenPos;
    }

    /// <summary>返回仍在锁定范围内的有效目标位置，镜头和特殊攻击共用此判断。</summary>
    internal bool TryGetLockedTargetPosition(out Vector3 position)
    {
        position = default;
        if (!LockState || model == null || lockTarget == null || lockTarget.gameObject == null ||
            !lockTarget.gameObject.activeInHierarchy) return false;

        ActorManager target = lockTarget.actorManager;
        if (target != null && ((target.actorController != null && target.actorController.IsDead) ||
            (target.stateManager != null && target.stateManager.IsDie))) return false;

        position = lockTarget.gameObject.transform.position;
        return Vector3.Distance(model.transform.position, position) <= LockRange;
    }

    /// <summary>
    /// 短按 Q / R3 触发的锁定入口：
    /// 1. 未锁定时，锁定视野内角度最优的敌人
    /// 2. 已经锁定时，短按不再切换或取消，仅由长按和滚轮/右摇杆负责取消与切换
    /// 3. 周围没有敌人时直接清空锁定
    /// </summary>
    public void LockOn()
    {
        FindLockCandidates();

        if (lockCandidates.Count == 0)
        {
            LockOff();
            return;
        }

        // 已经锁定时，短按不再做任何事（切换交给滚轮/右摇杆，取消交给长按）
        if (lockTarget != null)
        {
            return;
        }

        // 没有锁定时，锁定最佳目标
        LockProcess(lockCandidates[0], true, true, IsEnemy);
    }

    /// <summary>
    /// 取消当前锁定：清空目标、隐藏锁定点、关闭锁定状态
    /// 用于长按 Q、目标死亡或跑出范围等场景
    /// </summary>
    public void LockOff()
    {
        LockProcess(null, false, false, IsEnemy);
    }

    /// <summary>
    /// 扫描周围可锁定的目标，并按优先级排序：
    /// 1. 以自身为中心，用 OverlapSphere 在 LockRange 半径内扫描对应 Layer 的碰撞体
    ///    （敌人找 Player 层，玩家找 Enemy 层）
    /// 2. 排除自身、playerHandle、已死亡以及超出视野角度的目标
    /// 3. 在水平面上计算目标与参考方向的夹角和距离
    ///    参考方向：玩家用镜头水平朝向，敌人用自身朝向
    ///    ——这样玩家只要镜头对准敌人即可锁定，无需身体先转向
    /// 4. 按“夹角越小越优先，夹角相同时距离越近越优先”排序
    /// </summary>
    private void FindLockCandidates()
    {
        // 清空上一次的候选列表
        lockCandidates.Clear();

        // 以角色为中心、LockRange 为半径做球形检测，只检测指定 Layer（敌找玩家、玩家找敌）
        Collider[] colliders = Physics.OverlapSphere(model.transform.position, LockRange, LayerMask.GetMask(IsEnemy ? "Player" : "Enemy"));

        // 总视角的一半（用于和"正前方到目标的夹角"比较）
        float halfViewAngle = LockViewAngle * 0.5f;

        // 遍历检测到的每个碰撞体
        foreach (var col in colliders)
        {
            // 排除自己，避免方向向量为 0 导致角度计算异常
            if (col.gameObject == model || col.gameObject == playerHandle)
            {
                continue;
            }

            // 拿到目标的 ActorManager
            ActorManager am = col.GetComponent<ActorManager>();

            // 跳过已死亡目标
            if (am != null && am.stateManager.IsDie)
            {
                continue;
            }

            // 从角色指向目标的方向向量
            Vector3 direction = col.transform.position - model.transform.position;

            // 忽略高度差，只在水平面上比较
            direction.y = 0;

            // 水平距离
            float distance = direction.magnitude;

            // 玩家控制时使用镜头水平朝向作为参考，敌人 AI 使用自身朝向作为参考
            // 这样玩家只要镜头对准敌人就能锁定，不需要身体先转过去
            Vector3 referenceForward = IsEnemy ? model.transform.forward : cameraHandle.transform.forward;
            referenceForward.y = 0;

            // 参考方向与目标方向的夹角
            float angle = Vector3.Angle(referenceForward, direction);

            // 只收录视野范围内的目标
            if (angle <= halfViewAngle)
            {
                // 存入候选：目标对象、半高、角度、距离
                lockCandidates.Add(new LockTarget(col.gameObject, col.bounds.extents.y, angle, distance));
            }
        }

        // 排序：角度小的优先，角度相同则距离近的优先
        lockCandidates.Sort((a, b) =>
        {
            // 先比角度
            int angleCompare = a.angle.CompareTo(b.angle);

            // 角度不同就直接返回结果
            if (angleCompare != 0) return angleCompare;

            // 角度相同再比距离
            return a.distance.CompareTo(b.distance);
        });
    }

    /// <summary>
    /// 根据方向切换当前锁定目标：
    /// 1. 重新扫描候选列表，保证目标状态最新
    /// 2. 找到当前锁定目标在列表中的位置
    /// 3. 按传入的 direction 前后移动索引，循环 wrapping
    /// 4. 没有候选时取消锁定
    /// </summary>
    /// <param name="direction">切换方向，+1 表示下一个目标，-1 表示上一个目标</param>
    private void SwitchLockTargetByKeyboard(int direction)
    {
        FindLockCandidates();

        if (lockCandidates.Count == 0)
        {
            LockOff();
            return;
        }

        int currentIndex = 0;
        if (lockTarget != null)
        {
            currentIndex = lockCandidates.FindIndex(t => t.gameObject == lockTarget.gameObject);
            if (currentIndex < 0) currentIndex = 0;
        }

        int nextIndex = (currentIndex + direction + lockCandidates.Count) % lockCandidates.Count;
        LockProcess(lockCandidates[nextIndex], true, true, IsEnemy);
    }

    /// <summary>
    /// 根据右摇杆推动方向切换锁定目标：
    /// 1. 将摇杆水平输入方向转换为切换方向：向右为下一个（+1），向左为上一个（-1）
    /// 2. 调用与键盘/鼠标滚轮一致的列表循环切换逻辑
    /// </summary>
    /// <param name="input">右摇杆输入，x 为水平、y 为前后</param>
    private void SwitchLockTargetByController(Vector2 input)
    {
        int direction = input.x > 0 ? 1 : -1;
        SwitchLockTargetByKeyboard(direction);
    }

    /// <summary>
    /// 锁定目标的数据封装：
    /// 保存目标对象、用于 UI 跟随的高度偏移、ActorManager 引用，
    /// 以及候选排序时使用的角度和距离信息。
    /// </summary>
    public class LockTarget
    {
        /// <summary>这个锁定候选对应的目标物体。</summary>
        public GameObject gameObject;
        /// <summary>锁定目标的半高，用于把锁定标记放到目标身体位置。</summary>
        public float HalfHeight;
        /// <summary>这个锁定候选所属角色的管理器。</summary>
        public ActorManager actorManager;
        /// <summary>人形目标的胸部骨骼，倒地、起身和处决动画都会更新这个位置。</summary>
        private Transform aimBone;
        /// <summary>当前标记位置；没有人形胸骨时沿用根物体加半高。</summary>
        public Vector3 AimPosition => aimBone != null ? aimBone.position : gameObject.transform.position + Vector3.up * HalfHeight;

        /// <summary>与玩家正前方在水平面上的夹角，用于候选排序</summary>
        public float angle;
        /// <summary>与玩家在水平面上的距离，用于夹角相同时的次级排序</summary>
        public float distance;

        /// <summary>记录锁定候选物体、半高、角色管理器、瞄准胸骨以及排序所需的角度与距离。</summary>
        public LockTarget(GameObject _gameObject, float _halfHeight, float _angle = 0, float _distance = 0)
        {
            gameObject = _gameObject;
            HalfHeight = _halfHeight;
            actorManager = _gameObject.GetComponent<ActorManager>();
            Animator animator = actorManager?.actorController?.animator;
            if (animator != null && animator.isHuman)
                aimBone = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Hips);
            angle = _angle;
            distance = _distance;
        }
    }

    /// <summary>更新当前锁定目标与锁定状态，并在玩家镜头控制器上同步切换锁定标记图片的显示。</summary>
    public void LockProcess(LockTarget _lockTarget, bool _lockDotEnabled, bool _lockState, bool _IsEnemy)
    {
        lockTarget = _lockTarget;
        if (_IsEnemy == false)
        {
            LockDot.enabled = _lockDotEnabled;
        }
        LockState = _lockState;
    }
}
