using Unity.Mathematics;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class CameraController : MonoBehaviour
{
    public UserInputInterface PI;
    public float HorizontalSpeed = 100.0f;
    public float VerticalSpeed = 80.0f;
    public Image LockDot;
    public bool LockState = false;
    public bool IsEnemy = false;
    private GameObject playerHandle;
    private GameObject cameraHandle;
    private new CapsuleCollider collider;

    // 【新增】用来独立记录上下俯仰角的变量，避开 Unity 底层 0-360 度的转换陷阱
    private float tempEulerX = 0f;
    private GameObject model;
    private new GameObject camera;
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
        if (lockTarget == null)
        {
            // 避免视角转动导致模型转动
            Vector3 tempModelEuler = model.transform.eulerAngles;

            // 左右旋转身体 
            playerHandle.transform.Rotate(Vector3.up, PI.JRight * HorizontalSpeed * Time.fixedDeltaTime);

            // 计算上下旋转 (X轴)
            tempEulerX += PI.JForward * VerticalSpeed * Time.fixedDeltaTime;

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

            // 强制将玩家控制柄的正前方对准计算好的水平方向
            playerHandle.transform.forward = tempForward;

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
            if (Vector3.Distance(model.transform.position, lockTarget.gameObject.transform.position) > 10.0f)
            {
                LockProcess(null, false, false, IsEnemy);
                return;
            }

            // 敌人死亡后取消锁定
            if (lockTarget.actorManager != null && lockTarget.actorManager.stateManager.IsDie)
            {
                LockProcess(null, false, false, IsEnemy);
            }
        }
    }

    public void Lock()
    {
        // 获取模型脚底的原点坐标
        Vector3 modelOriginFeet = model.transform.position;

        // 计算出模型眼睛或头部的高度
        Vector3 modelOriginEye = modelOriginFeet + new Vector3(0, collider.height * 0.9f, 0);

        // 确定扫描盒子的中心点：位于角色眼睛正前方 5 米处
        Vector3 boxCenter = modelOriginEye + model.transform.forward * 5.0f;

        // 投射一个半边长为(0.5, 0.5, 5)的检测盒（实际长宽高为 1x1x10）
        // 如果是 Enemy 就检测 Player, 反之亦然，过滤掉墙壁等无关碰撞体, 同时避免 Enemy 锁到自己导致 tempForward 为0
        Collider[] colliders = Physics.OverlapBox(boxCenter, new Vector3(0.5f, 0.5f, 5f), model.transform.rotation, LayerMask.GetMask(IsEnemy ? "Player" : "Enemy"));

        // 如果前方扫描区域内没有任何敌人
        if (colliders.Length == 0)
        {
            // 清空锁定目标
            LockProcess(null, false, false, IsEnemy);
        }
        else
        {
            // 如果检测到了敌人，遍历结果
            foreach (var collider in colliders)
            {
                // 如果当前扫到的敌人已经是被锁定的目标, 则执行【取消锁定】
                if (lockTarget != null && lockTarget.gameObject == collider.gameObject)
                {
                    LockProcess(null, false, false, IsEnemy);
                    break;
                }

                // 否则，将目标锁定为扫描到的第一个敌人
                // 传入该碰撞器边界范围（Bounds）在 Y 轴上的半长（即从中心到顶部的距离）
                LockProcess(new LockTarget(collider.gameObject, collider.bounds.extents.y), true, true, IsEnemy);
                break;
            }
        }
    }

    public class LockTarget
    {
        public GameObject gameObject;
        public float HalfHeight;
        public ActorManager actorManager;

        public LockTarget(GameObject _gameObject, float _halfHeight)
        {
            gameObject = _gameObject;
            HalfHeight = _halfHeight;
            actorManager = _gameObject.GetComponent<ActorManager>();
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