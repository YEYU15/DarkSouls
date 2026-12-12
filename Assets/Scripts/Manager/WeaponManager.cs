using System;
using UnityEngine;

public class WeaponManager : ActorManagerInterface
{
    /// <summary>左手武器挂点上的武器控制器。</summary>
    public WeaponController weaponControllerLeft;
    /// <summary>右手武器挂点上的武器控制器。</summary>
    public WeaponController weaponControllerRight;
    /// <summary>左手武器模型的挂点物体，由Awake查找。</summary>
    public GameObject WeaponHandleLeft;
    /// <summary>右手武器模型的挂点物体，由Awake查找。</summary>
    public GameObject WeaponHandleRight;

    /// <summary>正在双手持握的装备槽；null表示单手持握。</summary>
    public string TwoHandSide { get; private set; }

    /// <summary>当前共持盾牌的模型。切回单手时恢复它在挂点下的位置。</summary>
    private Transform twoHandShieldModel;
    /// <summary>当前是否正在共持一面实际挂载的盾牌。</summary>
    internal bool IsTwoHandShield => twoHandShieldModel != null;
    /// <summary>当前是否正在双手持握一件武器。</summary>
    public bool IsTwoHanded => TwoHandSide != null;

    /// <summary>单手持握时实际使用的盾牌槽；双手持剑时没有可用盾牌。未初始化的旧角色沿用左手盾配置。</summary>
    internal string ShieldSide
    {
        get
        {
            if (IsTwoHanded) return null;
            InventoryManager inventory = actorManager.inventoryManager;
            if (inventory == null || !inventory.EquipmentInitialized)
                return actorManager.actorController.leftIsShield ? "L" : null;
            if (inventory.GetHeldWeapon("L")?.handEquipmentType == HandEquipmentType.Shield) return "L";
            if (inventory.GetHeldWeapon("R")?.handEquipmentType == HandEquipmentType.Shield) return "R";
            return null;
        }
    }

    /// <summary>当前左手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    private Collider weaponColliderLeft;
    /// <summary>当前右手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    [SerializeField]
    private Collider weaponColliderRight;

    /// <summary>当前跃劈窗口中临时缩小到刀身中点的武器碰撞体。</summary>
    private BoxCollider midpointAttackCollider;

    /// <summary>跃劈窗口开启前的刀身碰撞体尺寸，用于关窗或更换武器时恢复。</summary>
    private Vector3 fullBladeColliderSize;

    /// <summary>沿用原生触发器的旧大剑模型在跃劈时只检测中央 35% 的刀身。</summary>
    private const float MidpointBladeFraction = 0.35f;

    /// <summary>人物模型、装备记录和库存都改好后，执行登记在这里的监听方法；参数为L/R、旧WeaponData和新WeaponData。</summary>
    public event Action<string, WeaponData, WeaponData> OnWeaponChanged;

#if UNITY_EDITOR
    /// <summary>攻击测试假人在武器碰撞体实际开启时记录对应的攻击和动画帧。</summary>
    internal event Action<Collider> AttackColliderOpened;
#endif

    // 这里得用 awake ,否则 GameManager 的 start 获取不到
    void Awake()
    {
        WeaponHandleLeft = transform.DeepSeek("WeaponHandleLeft").gameObject;
        WeaponHandleRight = transform.DeepSeek("WeaponHandleRight").gameObject;

        weaponColliderLeft = WeaponHandleLeft.GetComponentInChildren<Collider>();
        weaponColliderRight = WeaponHandleRight.GetComponentInChildren<Collider>();

        weaponControllerLeft = BindWeaponController(WeaponHandleLeft);
        weaponControllerRight = BindWeaponController(WeaponHandleRight);
    }

    public void UpdateWeaponCollider(string side, Collider collider)
    {
        if (side == "L")
        {
            weaponColliderLeft = collider;
        }
        else if (side == "R")
        {
            // 更换右手武器时先结束旧武器可能仍在进行的跃劈窗口。
            if (midpointAttackCollider != null && midpointAttackCollider != collider)
            {
                midpointAttackCollider.enabled = false;
                RestoreBladeCollider();
            }
            weaponColliderRight = collider;
        }
    }

    /// <summary>卸下指定手的旧模型：立即关闭伤害碰撞体并清空引用，再请求销毁挂点下的模型；空手重复卸下不会报错。</summary>
    public void UnloadWeapon(string side)
    {
        // 侧别不是L或R：武器管理器不修改任何一只手。
        if (side != "L" && side != "R") return;

        Collider oldCollider = side == "L" ? weaponColliderLeft : weaponColliderRight;
        WeaponController controller = side == "L" ? weaponControllerLeft : weaponControllerRight;
        GameObject handle = side == "L" ? WeaponHandleLeft : WeaponHandleRight;

        // Destroy不会立即移除模型；武器管理器先关闭旧碰撞体，避免卸下当帧仍产生伤害。
        if (oldCollider != null) oldCollider.enabled = false;

        // 挂点下没有模型时也要清空旧引用，不能把清理操作放在遍历子物体的循环里面。
        UpdateWeaponCollider(side, null);
        if (controller != null) controller.weaponData = null;
        if (handle == null) return;

        // 武器管理器只销毁选中手的模型，保留挂点和挂点上的WeaponController供下次使用。
        foreach (Transform tran in handle.transform)
        {
            // 旧模型立即隐藏，避免Destroy延迟到帧末时与新模型重叠显示。
            tran.gameObject.SetActive(false);
            Destroy(tran.gameObject);
        }
    }

    /// <summary>
    /// 武器管理器查询指定手的WeaponData引用；side为L表示左手，R表示右手。
    /// 非法侧别、对应控制器不存在或该手没有武器数据时返回null；本方法不创建模型或修改装备。
    /// </summary>
    public WeaponData GetWeaponData(string side)
    {
        WeaponController controller = side == "L" ? weaponControllerLeft : side == "R" ? weaponControllerRight : null;
        return controller == null ? null : controller.weaponData;
    }

    /// <summary>
    /// InventoryEquipment.Change调用本方法，更换或卸下指定手的模型。
    /// item非空时先创建并暂时隐藏新模型；模型准备失败时返回false，保留旧模型。手部引用和工厂已经在初始化时确认。
    /// 新模型准备好后，UnloadWeapon关闭旧碰撞体并隐藏、请求销毁旧模型，AttachModel放入新模型，UpdateHandState更新单手动画及防御状态。
    /// item为空时只卸下并更新状态。本方法不改库存或装备字典，也不执行变化监听方法；卸下旧模型后的操作如果抛异常，不会自动恢复原装备。
    /// </summary>
    internal bool TryReplaceWeapon(string side, EquipmentData item, WeaponFactory factory)
    {
        GameObject prepared = null;
        try
        {
            if (item != null)
            {
                prepared = factory.CreateWeapon(item.weaponName, Vector3.zero, Quaternion.identity);
                if (prepared == null) return false;
                prepared.SetActive(false);
            }
        }
        catch (Exception exception)
        {
            if (prepared != null) Destroy(prepared);
            Debug.LogWarning("准备装备模型失败，保留原装备：" + exception, this);
            return false;
        }

        // 新模型已经准备好，TryReplaceWeapon才卸下旧模型；新模型还没有放到手部挂点下，不会被UnloadWeapon一起销毁。
        UnloadWeapon(side);
        if (prepared != null) AttachModel(side, prepared, item);
        UpdateHandState(side, item);
        return true;
    }

    /// <summary>
    /// InventoryEquipment.TryRestore读档时调用；先创建并隐藏需要的左右手模型，两只手都准备好后才卸下旧模型。
    /// 任一模型准备失败时清理本次新模型并返回false，保留原来两只手；空装备不创建模型，成功时对应手保持空手。
    /// 沿用AttachModel放置模型与右手盾的对称姿态，再恢复单手持握；本方法不改库存或装备记录，也不执行变化监听方法。
    /// </summary>
    internal bool TryRestoreWeapons(EquipmentData left, EquipmentData right, WeaponFactory factory)
    {
        GameObject leftModel = null;
        GameObject rightModel = null;
        bool prepared = false;
        try
        {
            if (left != null)
            {
                leftModel = factory.CreateWeapon(left.weaponName, Vector3.zero, Quaternion.identity);
                if (leftModel == null) return false;
                leftModel.SetActive(false);
            }
            if (right != null)
            {
                rightModel = factory.CreateWeapon(right.weaponName, Vector3.zero, Quaternion.identity);
                if (rightModel == null) return false;
                rightModel.SetActive(false);
            }
            prepared = true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("读档装备模型准备失败，保留原装备：" + exception, this);
            return false;
        }
        finally
        {
            // 右手准备失败时，左手的新模型也必须清理；旧模型在准备期间始终没有卸下。
            if (!prepared)
            {
                if (leftModel != null) { leftModel.SetActive(false); Destroy(leftModel); }
                if (rightModel != null) { rightModel.SetActive(false); Destroy(rightModel); }
            }
        }

        UnloadWeapon("L");
        UnloadWeapon("R");
        if (leftModel != null) AttachModel("L", leftModel, left);
        if (rightModel != null) AttachModel("R", rightModel, right);
        UpdateHandState("L", left);
        return true;
    }

    /// <summary>
    /// TryInitializeWeapons在游戏启动时准备左右手模型；先检查挂点、控制器、资源和已有模型，没有模型的手才需要创建。
    /// 场景已有的有效模型继续使用并保留原姿态，例如右手场景预设武器；创建失败时隐藏并请求销毁本次已经新建的模型，返回false。
    /// 两只手都准备好后，为模型写入WeaponData攻击力及Weapon标签、关闭伤害碰撞体，再把数据交给对应控制器并更新单手动画和防御状态。
    /// 本方法不改库存或装备字典，也不执行变化监听方法；InventoryEquipment.Initialize收到true后才记录左右手装备。
    /// </summary>
    internal bool TryInitializeWeapons(EquipmentData left, EquipmentData right, WeaponFactory factory)
    {
        if (!HasHandReferences("L") || !HasHandReferences("R") || factory == null || left == null || right == null ||
            !factory.TryReadWeaponDefinition(left.weaponName, out _, out float leftAttack) ||
            !factory.TryReadWeaponDefinition(right.weaponName, out _, out float rightAttack)) return false;

        Transform leftHandle = WeaponHandleLeft.transform;
        Transform rightHandle = WeaponHandleRight.transform;
        if (!CanRegisterExistingModel(leftHandle) || !CanRegisterExistingModel(rightHandle)) return false;
        GameObject leftModel = leftHandle.childCount == 0 ? null : leftHandle.GetChild(0).gameObject;
        GameObject rightModel = rightHandle.childCount == 0 ? null : rightHandle.GetChild(0).gameObject;
        bool createLeft = leftModel == null;
        bool createRight = rightModel == null;
        bool prepared = false;
        try
        {
            // 先补齐缺少的模型；右手创建失败时，不给已有左盾写入数据或生成第二个盾。
            if (createLeft) leftModel = factory.CreateWeapon(left.weaponName, Vector3.zero, Quaternion.identity);
            if (createRight) rightModel = factory.CreateWeapon(right.weaponName, Vector3.zero, Quaternion.identity);
            if (leftModel == null || rightModel == null) return false;
            if (createLeft) leftModel.SetActive(false);
            if (createRight) rightModel.SetActive(false);
            prepared = true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("初始装备模型准备失败：" + exception, this);
            return false;
        }
        finally
        {
            if (!prepared)
            {
                if (createLeft && leftModel != null) { leftModel.SetActive(false); Destroy(leftModel); }
                if (createRight && rightModel != null) { rightModel.SetActive(false); Destroy(rightModel); }
            }
        }

        // 场景已有模型继续使用，补齐攻击力和标签；缺失的手持模型由武器工厂创建。
        factory.InitializeWeapon(leftModel, leftAttack);
        factory.InitializeWeapon(rightModel, rightAttack);
        leftModel.GetComponentInChildren<Collider>(true).tag = "Weapon";
        rightModel.GetComponentInChildren<Collider>(true).tag = "Weapon";
        AttachModel("L", leftModel, left, !createLeft);
        AttachModel("R", rightModel, right, !createRight);
        // AttachModel已经放好左右手模型；UpdateHandState设置左手是否拿盾，同时清除防御和弹反状态，因此这里只调用一次。
        UpdateHandState("L", left);
        return true;
    }

    /// <summary>
    /// 检查side是否为L/R，以及对应挂点和武器控制器是否启用；控制器必须挂在该手的挂点上，weaponManager必须指向当前管理器。
    /// 同时要求角色管理器、角色控制器和Animator引用存在；本方法不检查装备类型、资源或库存。
    /// </summary>
    private bool HasHandReferences(string side)
    {
        if (side != "L" && side != "R") return false;
        GameObject handle = side == "L" ? WeaponHandleLeft : WeaponHandleRight;
        WeaponController controller = side == "L" ? weaponControllerLeft : weaponControllerRight;
        return handle != null && handle.activeInHierarchy && controller != null && controller.isActiveAndEnabled &&
            controller.gameObject == handle && controller.weaponManager == this && actorManager != null &&
            actorManager.actorController != null && actorManager.actorController.animator != null;
    }

    /// <summary>
    /// 检查手部挂点下原来的模型能否继续使用；没有子模型时返回true，由TryInitializeWeapons创建模型。
    /// 已有模型时要求挂点只有一个直接子物体，模型及碰撞体所在物体启用，模型层级恰好有一个触发器碰撞体、至多一份WeaponData。
    /// 本方法只检查，不创建或修改模型；TryInitializeWeapons随后为已有模型补上Weapon标签和数据。
    /// </summary>
    private static bool CanRegisterExistingModel(Transform handle)
    {
        if (handle.childCount == 0) return true;
        if (handle.childCount != 1) return false;
        GameObject model = handle.GetChild(0).gameObject;
        Collider[] colliders = model.GetComponentsInChildren<Collider>(true);
        return model.activeInHierarchy && colliders.Length == 1 && colliders[0].isTrigger &&
            colliders[0].gameObject.activeInHierarchy && model.GetComponentsInChildren<WeaponData>(true).Length <= 1;
    }

    /// <summary>
    /// 把模型的WeaponData交给指定手的WeaponController，把碰撞体交给WeaponManager保存；关闭伤害碰撞体并显示模型。
    /// preservePose为false时，把模型放到对应挂点下并重置局部位置和旋转；为true时保留已有模型的父物体和姿态。
    /// 新建的右手盾使用左手盾的对称位置和朝向；item用于判断模型是否为盾牌，不修改共享预制体。
    /// 调用前必须已经检查控制器、WeaponData和碰撞体；本方法不创建模型、不从库存取出或放回物品，也不执行变化监听方法。
    /// </summary>
    private void AttachModel(string side, GameObject model, EquipmentData item, bool preservePose = false)
    {
        WeaponController controller = side == "L" ? weaponControllerLeft : weaponControllerRight;
        if (!preservePose)
        {
            model.transform.parent = controller.transform;
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            // 当前盾牌预制体按左手摆放。右手使用沿挂点局部X轴对称的位置和旋转，保持模型尺寸不变。
            if (side == "R" && item.handEquipmentType == HandEquipmentType.Shield)
            {
                foreach (Transform part in model.transform)
                {
                    Vector3 position = part.localPosition;
                    part.localPosition = new Vector3(-position.x, position.y, position.z);
                    Quaternion rotation = part.localRotation;
                    part.localRotation = new Quaternion(rotation.x, -rotation.y, -rotation.z, rotation.w);
                }
            }
        }
        controller.weaponData = model.GetComponentInChildren<WeaponData>(true);
        Collider collider = model.GetComponentInChildren<Collider>(true);
        collider.enabled = false;
        UpdateWeaponCollider(side, collider);
        model.SetActive(true);
    }

    /// <summary>
    /// 左手换成盾牌时，把leftIsShield设为true；换成武器或卸下时设为false。
    /// 任一手换装后都切回单手动画，把Defense参数和防御动画层关闭，并清除StateManager里的防御、弹反及弹反结果。
    /// 本方法不改变另一只手的装备记录；成功换装后退出双手持，重新显示左手挂点。
    /// </summary>
    private void UpdateHandState(string side, EquipmentData item)
    {
        ActorController actor = actorManager.actorController;
        // TryReplaceWeapon已经成功换好模型，才恢复单手持；准备模型失败不会执行这里。
        ChangeDualHands(false);
        // 左手装备记录会在本方法返回后更新，所以这里直接使用本次换入的装备定义。
        if (side == "L") actor.leftIsShield = item != null && item.handEquipmentType == HandEquipmentType.Shield;
    }

    /// <summary>
    /// InventoryEquipment在模型、装备记录和库存都改好后，调用本方法执行OnWeaponChanged中登记的监听方法。
    /// 参数为L/R、旧WeaponData和新WeaponData；首次登记的旧数据、卸下后的新数据可以为null。
    /// 本方法不再次换装或修改库存。
    /// </summary>
    internal void NotifyWeaponChanged(string side, WeaponData oldWeapon, WeaponData newWeapon)
    {
        OnWeaponChanged?.Invoke(side, oldWeapon, newWeapon);
    }

    public void UpdateWeaponDisable()
    {
        // 确保游戏一开始武器没有伤害判定
        // 这样的话盾也会取消, 后面需要改
        WeaponDisable();
    }

    // weaponManager 和 WeaponController 双向连接
    public WeaponController BindWeaponController(GameObject gameObject)
    {
        WeaponController temp = gameObject.GetComponent<WeaponController>();
        if (temp == null)
        {
            temp = gameObject.AddComponent<WeaponController>();
        }
        temp.weaponManager = this;
        return temp;
    }


    /// <summary>动画事件开启当前攻击手的伤害碰撞体；角色死亡、控制器或输入组件停用、Timeline锁定、引用未就绪或选中手为空时不执行。</summary>
    public void WeaponEnable() => EnableAttackCollider(false);

    /// <summary>动画命中帧开启石像对应的拳脚碰撞。</summary>
    public void OpenGolemStrike(AnimationEvent animationEvent)
    {
        ((GolemEnemyController)actorManager.actorController).OpenStrike(animationEvent);
    }

    /// <summary>动画伤害窗口结束时关闭石像的拳脚碰撞。</summary>
    public void CloseGolemStrike()
    {
        ((GolemEnemyController)actorManager.actorController).CloseParts();
    }

    /// <summary>在跃击的起跳帧通知石像刚体。</summary>
    public void LiftGolem(AnimationEvent animationEvent)
    {
        ((GolemEnemyController)actorManager.actorController).Lift(animationEvent);
    }

    /// <summary>右手在地面附近抓握时，通知石像把石块挂到手上。</summary>
    public void PickUpGolemStone()
    {
        ((GolemEnemyController)actorManager.actorController).PickUpStone();
    }

    /// <summary>右手向前挥出时，通知石像释放手中的石块。</summary>
    public void ReleaseGolemStone()
    {
        ((GolemEnemyController)actorManager.actorController).ThrowStone();
    }

    /// <summary>地面强化到达施力帧时通知大剑兵等待收势完成。</summary>
    public void ApplyGreatswordBuff(AnimationEvent animationEvent)
    {
        if (actorManager.actorController is GreatswordEnemyController actor) actor.ApplyBuff(animationEvent);
    }

    /// <summary>仅在有效挥砍帧开启大剑碰撞。</summary>
    public void OpenGreatswordWindow(AnimationEvent animationEvent)
    {
        if (actorManager.actorController is not GreatswordEnemyController actor) return;
        bool allowed = actor.CanOpenGreatswordWindow(animationEvent);
        if (allowed && !actor.IsStompWindow) WeaponEnable();
#if UNITY_EDITOR
        BossAttackAudit.OpenWindow(actorManager, animationEvent, allowed,
            actor.IsStompWindow || weaponColliderRight != null && weaponColliderRight.enabled);
#endif
    }

    /// <summary>当前一刀进入前摇时，通知大剑兵记录玩家所在的位置。</summary>
    public void AimGreatswordComboStrike(AnimationEvent animationEvent)
    {
        if (actorManager.actorController is GreatswordEnemyController actor)
            actor.AimComboStrike(animationEvent);
    }

    /// <summary>共持盾挥动时开启伤害碰撞体，适用于两段盾击和跑攻的稳定播放阶段。</summary>
    public void ShieldAttackWeaponEnable() => EnableAttackCollider(true);

    /// <summary>按攻击类型检查装备和状态，开启实际攻击手的碰撞体。</summary>
    private void EnableAttackCollider(bool shieldAttack)
    {
        if (actorManager == null || actorManager.actorController == null || actorManager.actorController.animator == null) return;

        // 旧攻击动画在过渡时仍可能发送WeaponEnable；角色已经死亡、停用或被Timeline锁定时，不能重新打开伤害碰撞体。
        ActorController actor = actorManager.actorController;
        if (!actor.isActiveAndEnabled || actor.IsDead || actor.IsExecuting || !actor.PI.isActiveAndEnabled || actor.animator.GetBool("Lock")) return;

        string side = GetAttackSide();
        Collider attackCollider = side == "L" ? weaponColliderLeft : weaponColliderRight;
        if (attackCollider == null) return;

        if (shieldAttack)
        {
            if (!IsTwoHandShield || !actor.animator.GetBool("IsGround") || actor.animator.IsInTransition(0) ||
                (!actor.CheckState("ShieldAttackA") && !actor.CheckState("ShieldAttackB") && !actor.CheckState("RunAttack"))) return;
        }
        else if (!actor.CanAttackWithHand(side))
        {
            return;
        }

        if (actor is GreatswordEnemyController greatsword && greatsword.UsesBladeMidpoint &&
            attackCollider is BoxCollider blade && !greatsword.HandlesBladeContact(blade) && midpointAttackCollider != blade)
        {
            // 碰撞体的中心已经位于刀身中段，只调整范围。
            midpointAttackCollider = blade;
            fullBladeColliderSize = blade.size;
            // 当前大剑的刀身沿局部 Y 轴延伸。宽度和厚度不扩大，剑尖、剑根不参与这次判定。
            blade.size = new Vector3(fullBladeColliderSize.x, fullBladeColliderSize.y * MidpointBladeFraction, fullBladeColliderSize.z);
        }

        bool wasAlreadyOpen = attackCollider.enabled;
        attackCollider.enabled = true;
        if (!wasAlreadyOpen)
        {
            WeaponController attackController = side == "L" ? weaponControllerLeft : weaponControllerRight;
            if (attackController != null) attackController.BeginSwingWindow(attackCollider);
        }
#if UNITY_EDITOR
        AttackColliderOpened?.Invoke(attackCollider);
#endif
    }

    /// <summary>双手持握按实际武器槽选碰撞体，单手持握按攻击状态选左右手。</summary>
    internal string GetAttackSide()
    {
        ActorController actor = actorManager.actorController;
        if (TwoHandSide != null) return TwoHandSide;
        // 共用的特殊攻击状态不再固定为右手；镜像参数与开启碰撞体使用同一个选择。
        bool sharedAttack = actor.CheckState("JumpHeavyAttack") || actor.CheckState("JumpHeavyLand") || actor.CheckState("HeavyAttack") || actor.CheckState("RunAttack") ||
            actor.CheckState("RollAttack") || actor.CheckState("BackStepAttack") || actor.CheckState("GuardCounter");
        if (sharedAttack) return actor.animator.GetBool("L1R0") ? "L" : "R";
        return actor.CheckStateTag("AttackTagL") || actor.CheckState("JumpAttackLeft") ? "L" : "R";
    }

    /// <summary>空中轻击到达挥剑帧时开启对应武器的碰撞体。接地或退出攻击的混合期间关闭伤害。</summary>
    public void JumpAttackWeaponEnable()
    {
        ActorController actor = actorManager?.actorController;
        if (actor == null || actor.animator == null ||
            (!actor.CheckState("JumpAttack") && !actor.CheckState("JumpAttackLeft")) ||
            actor.animator.GetBool("IsGround") || actor.animator.IsInTransition(0)) return;

        WeaponEnable();
    }

    /// <summary>空中跳重在刀刃开始下落时开窗。受击或其他状态的过渡会丢弃残余挥刀事件。</summary>
    public void JumpHeavyWeaponEnable()
    {
        var actor = actorManager?.actorController;
        if (actor != null && actor.CheckState("JumpHeavyAttack") && !actor.animator.IsInTransition(0) &&
            !actor.animator.GetBool("IsGround")) WeaponEnable();
    }

    /// <summary>挥刀事件只在重击仍在执行时开启武器碰撞体，受击等打断后不重新开启。</summary>
    public void HeavyAttackWeaponEnable()
    {
        ActorController actor = actorManager?.actorController;
        if (actor == null || actor.animator == null || !actor.CheckState("HeavyAttack") ||
            !actor.animator.GetBool("IsGround") || actor.animator.IsInTransition(0)) return;

        WeaponEnable();
    }

    /// <summary>跑攻挥刀事件申请开启武器碰撞体。</summary>
    public void RunAttackWeaponEnable() => EnableGroundMovementAttack("RunAttack");

    /// <summary>滚攻挥刀事件申请开启武器碰撞体。</summary>
    public void RollAttackWeaponEnable() => EnableGroundMovementAttack("RollAttack");

    /// <summary>后撤攻击挥刀事件申请开启武器碰撞体。</summary>
    public void BackStepAttackWeaponEnable() => EnableGroundMovementAttack("BackStepAttack");

    /// <summary>格挡反击的挥刀事件申请开启武器碰撞体。</summary>
    public void GuardCounterWeaponEnable() => EnableGroundMovementAttack("GuardCounter");

    /// <summary>地面特殊攻击仍在稳定播放且角色接地时，才允许挥刀事件开启对应武器碰撞体。</summary>
    private void EnableGroundMovementAttack(string state)
    {
        ActorController actor = actorManager?.actorController;
        if (actor == null || actor.animator == null || !actor.CheckState(state) ||
            !actor.animator.GetBool("IsGround") || actor.animator.IsInTransition(0)) return;

        WeaponEnable();
    }

    /// <summary>关闭左右手现存的伤害碰撞体；任一手为空时跳过该手，另一只手仍正常关闭。</summary>
    public void WeaponDisable()
    {
        var sword = actorManager?.actorController as GreatswordEnemyController;
#if UNITY_EDITOR
        if (weaponColliderRight != null && weaponColliderRight.enabled || sword && sword.IsStompWindow)
            BossAttackAudit.CloseWindow(actorManager);
#endif
        if (sword) sword.EndStompWindow();
        // 攻击退出、受击、死亡和处决都会调用这个方法，不能因为一只手为空而漏掉另一只手。
        if (weaponColliderLeft != null) weaponColliderLeft.enabled = false;
        if (weaponColliderRight != null) weaponColliderRight.enabled = false;
        if (weaponControllerLeft != null) weaponControllerLeft.EndSwingWindow();
        if (weaponControllerRight != null) weaponControllerRight.EndSwingWindow();
        RestoreBladeCollider();
    }

    /// <summary>结束跃劈伤害窗口后，恢复武器用于下一次攻击的完整尺寸。</summary>
    private void RestoreBladeCollider()
    {
        if (midpointAttackCollider != null) midpointAttackCollider.size = fullBladeColliderSize;
        midpointAttackCollider = null;
    }

    /// <summary>由模型上的翻滚或后跳动画事件开启无敌。</summary>
    public void DodgeInvincibilityOn(AnimationEvent animationEvent)
    {
        actorManager.stateManager.SetDodgeInvincibility(animationEvent, true);
    }

    /// <summary>由闪避动画事件关闭无敌。</summary>
    public void DodgeInvincibilityOff(AnimationEvent animationEvent)
    {
        actorManager.stateManager.SetDodgeInvincibility(animationEvent, false);
    }

    /// <summary>转发翻滚动画开始起身的事件，由玩家控制器调整起身速度。</summary>
    public void StartRollRecovery()
    {
        if (actorManager.actorController is PlayerController player)
            player.OnRollRecovery();
    }

    /// <summary>翻滚和后跳进入或退出时清掉无敌开关，覆盖动画提前被打断的情况。</summary>
    public void ClearDodgeInvincibility()
    {
        actorManager.stateManager.ClearDodgeInvincibility();
    }

    public void CounterBackEnable()
    {
        actorManager.stateManager.SetIsCounterBack(true);
    }

    public void CounterBackDisable()
    {
        actorManager.stateManager.SetIsCounterBack(false);
    }

    /// <summary>切换持握动画和镜像。共持盾在原手挂点下移动到双手位置，退出时恢复单手摆位。</summary>
    public void ChangeDualHands(bool dualOn, string side = "R", bool shield = false)
    {
        WeaponDisable();
        if (twoHandShieldModel != null)
            twoHandShieldModel.localPosition = Vector3.zero;
        twoHandShieldModel = null;

        if (dualOn && shield)
        {
            Transform handle = (side == "L" ? WeaponHandleLeft : WeaponHandleRight).transform;
            twoHandShieldModel = handle.GetChild(0);
            // 把盾面移向两手之间，退出共持时恢复预制体的单手摆位。
            twoHandShieldModel.localPosition = new Vector3(side == "L" ? -0.059256f : 0.059256f, -0.212473f, -0.056833f);
        }

        // 左槽共持播放左手主握的镜像动作，武器留在原来的左手挂点。
        TwoHandSide = dualOn ? side : null;
        WeaponHandleLeft.SetActive(TwoHandSide != "R");
        WeaponHandleRight.SetActive(TwoHandSide != "L");
        actorManager.ChangeDualHands(dualOn, shield);
        ActorController actor = actorManager.actorController;
        bool mirrored = TwoHandSide == "L";
        // 横移中切换持握时，同步反转已平滑的选片值，避免短暂播放反方向脚步。
        if (actor.animator.GetBool("LeftTwoHand") != mirrored)
            actor.animator.SetFloat("Right", -actor.animator.GetFloat("Right"));
        // 共持第三刀使用自己的起播位置，单手仍保留完整起手；单手三连击原剪辑总帧数较短，放慢至0.86倍使其挥砍节奏与共持1.08倍一致。
        actor.animator.SetBool("TwoHanded", dualOn);
        actor.animator.SetBool("LeftTwoHand", mirrored);
        actor.animator.SetBool("L1R0", mirrored);
        if (actor is PlayerController player)
        {
            actor.animator.SetFloat("LightAttackSpeed", dualOn ? 1.08f : 0.86f);
            player.CancelShieldGuard();
        }
        EquipmentData leftItem = actorManager.inventoryManager.GetHeldWeapon("L");
        actor.leftIsShield = !dualOn && leftItem != null && leftItem.handEquipmentType == HandEquipmentType.Shield;
        actor.animator.SetBool("Defense", false);
        int defenseLayer = actor.animator.GetLayerIndex("Defense");
        if (defenseLayer >= 0) actor.animator.SetLayerWeight(defenseLayer, 0);
        if (actorManager.stateManager != null)
        {
            actorManager.stateManager.IsDefense = false;
            actorManager.stateManager.IsCounterBackSuccess = false;
            actorManager.stateManager.IsCounterBackFailure = false;
            actorManager.stateManager.SetIsCounterBack(false);
        }
    }
}
