using System.Collections.Generic;
using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class CameraController : MonoBehaviour
{
    /// <summary>镜头控制器读取的角色输入接口，与角色控制器使用同一个输入对象。</summary>
    public UserInputInterface PI;
    /// <summary>水平视角输入转换为镜头旋转时使用的速度倍率。</summary>
    public float HorizontalSpeed = 100.0f;
    /// <summary>纵向视角输入转换为镜头俯仰旋转时使用的速度倍率。</summary>
    public float VerticalSpeed = 80.0f;
    /// <summary>玩家锁定目标时显示在目标位置的界面图片。</summary>
    public Image LockDot;
    /// <summary>镜头当前是否处于目标锁定状态。</summary>
    public bool LockState = false;
    /// <summary>当前镜头控制器是否用于敌人，影响目标扫描层和玩家镜头操作。</summary>
    public bool IsEnemy = false;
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
    /// <summary>镜头控制器缓存的角色胶囊碰撞体。</summary>
    private new CapsuleCollider collider;
    /// <summary>当前扫描到并排序后的锁定目标候选列表。</summary>
    private List<LockTarget> lockCandidates = new List<LockTarget>();

    /// <summary>【新增】用来独立记录上下俯仰角的变量，避开 Unity 底层 0-360 度的转换陷阱</summary>
    private float tempEulerX = 0f;
    /// <summary>角色控制器指定的视觉模型，用于朝向和锁定位置计算。</summary>
    private GameObject model;
    /// <summary>玩家使用的主摄像机物体，敌人镜头控制器不操作它。</summary>
    private new GameObject camera;
    /// <summary>当前锁定目标及其定位信息，没有锁定目标时为空。</summary>
    [SerializeField]
    protected LockTarget lockTarget;

    // 这里要写成 Start 而不是 Awake, 否则会获取不到 PI, 因为会和 ActorController 同时执行
    void Start()
    {
        cameraHandle = transform.parent.gameObject;
        playerHandle = cameraHandle.transform.parent.gameObject;
        collider = playerHandle.GetComponent<CapsuleCollider>();
        ActorController actorController = playerHandle.GetComponent<ActorController>();
        model = actorController.PlayerModel;
        PI = actorController.PI;
        if (IsEnemy == false)
        {
            camera = Camera.main.gameObject;
            LockDot.enabled = false;
            // 鼠标光标隐藏并锁定在屏幕中心        
            // Cursor.lockState = CursorLockMode.Locked;
        }
    }

    void FixedUpdate()
    {
        // 没有输入源时不执行视角控制（例如敌人身上可能挂了 CameraController 但没有分配 PI）
        if (PI == null) return;

        if (lockTarget == null)
        {
            // 玩家输入提供镜头方向；敌人没有这组字段，按原来没有视角输入的情况使用0。
            PlayerInputInterface playerInput = PI as PlayerInputInterface;
            float horizontalInput = playerInput != null ? playerInput.JRight : 0;
            float verticalInput = playerInput != null ? playerInput.JForward : 0;

            // 避免视角转动导致模型转动
            Vector3 tempModelEuler = model.transform.eulerAngles;

            // 左右旋转身体 
            playerHandle.transform.Rotate(Vector3.up, horizontalInput * HorizontalSpeed * Time.fixedDeltaTime);

            // 计算上下旋转 (X轴)
            tempEulerX += verticalInput * VerticalSpeed * Time.fixedDeltaTime;

            // 安全地限制角度
            tempEulerX = Mathf.Clamp(tempEulerX, -40f, 30f);

            // 使用 localEulerAngles 赋值给 CameraHandle
            // 保证它的 Y 和 Z 在父物体（Player）内部保持为 0
            cameraHandle.transform.localEulerAngles = new Vector3(tempEulerX, 0, 0);

            // 防止视线转动强行拉着身体一起转
            model.transform.eulerAngles = tempModelEuler;
        }
        else
        {
            // 计算从玩家模型中心指向锁定目标的向量
            // 如果 Layer 设置的是 Enemy, 第一个锁定的就会是自己, 导致 tempForward 为0, 报错
            Vector3 tempForward = lockTarget.gameObject.transform.position - model.transform.position;

            // 将 Y 轴（高度差）归零
            tempForward.y = 0;

            // 将玩家控制柄水平方向平滑转向锁定目标
            // 使用 RotateTowards 保证以固定角速度旋转，避免瞬间跳变
            if (tempForward.sqrMagnitude > 0.0001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(tempForward);
                playerHandle.transform.rotation = Quaternion.RotateTowards(
                    playerHandle.transform.rotation,
                    targetRotation,
                    LockRotateSpeed * Time.fixedDeltaTime
                );
            }

            // 黑魂锁定时人物会看向敌人的脚底
            // cameraHandle.transform.LookAt(lockTarget.gameObject.transform.position);
        }

        if (IsEnemy == false)
        {
            // 这里可以用 smoothDamp ，就是要改成 FixedUpdate
            camera.transform.position = transform.position;
            // 被 LookAt 覆盖了
            // camera.transform.eulerAngles = transform.eulerAngles;

            camera.transform.LookAt(cameraHandle.transform);
        }
    }

    void Update()
    {
        if (lockTarget != null)
        {
            if (IsEnemy == false)
            {
                // 获取被锁定对象的世界坐标位置, 在Y轴方向上偏移目标高度的一半
                // 通过主摄像机将世界坐标转换为屏幕坐标
                // 将转换后的屏幕坐标赋值给锁定框UI元素，实现UI跟随3D目标的效果
                // RectTransform 是 Unity 中 UI 元素专用的变换组件
                LockDot.rectTransform.position = Camera.main.WorldToScreenPoint(lockTarget.gameObject.transform.position + new Vector3(0, lockTarget.HalfHeight, 0));
            }

            // 距离过远时取消锁定
            if (Vector3.Distance(model.transform.position, lockTarget.gameObject.transform.position) > LockRange)
            {
                LockOff();
                return;
            }

            // 敌人死亡后取消锁定
            if (lockTarget.actorManager != null && lockTarget.actorManager.stateManager.IsDie)
            {
                LockOff();
            }
        }

        // 上面的目标死亡和距离检查仍供玩家与敌人共用；下面的滚轮、右摇杆切换只读取玩家输入。
        PlayerInputInterface playerInput = PI as PlayerInputInterface;
        if (playerInput == null) return;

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

        /// <summary>与玩家正前方在水平面上的夹角，用于候选排序</summary>
        public float angle;
        /// <summary>与玩家在水平面上的距离，用于夹角相同时的次级排序</summary>
        public float distance;

        public LockTarget(GameObject _gameObject, float _halfHeight, float _angle = 0, float _distance = 0)
        {
            gameObject = _gameObject;
            HalfHeight = _halfHeight;
            actorManager = _gameObject.GetComponent<ActorManager>();
            angle = _angle;
            distance = _distance;
        }
    }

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
