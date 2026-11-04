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

    /// <summary>右手武器当前是否使用双手持动画；为true时左手挂点隐藏，但左手装备记录和WeaponData仍保留。</summary>
    public bool IsTwoHanded { get; private set; }

    /// <summary>当前左手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    private Collider weaponColliderLeft;
    /// <summary>当前右手武器的伤害碰撞体，由动画消息控制启用状态。</summary>
    [SerializeField]
    private Collider weaponColliderRight;

    /// <summary>人物模型、装备记录和库存都改好后，执行登记在这里的监听方法；参数为L/R、旧WeaponData和新WeaponData。</summary>
    public event Action<string, WeaponData, WeaponData> OnWeaponChanged;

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
    /// 场景已有的有效模型继续使用并保留原姿态，例如左手Cube盾；创建失败时隐藏并请求销毁本次已经新建的模型，返回false。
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

        // 场景原来的Cube盾没有WeaponData，标签也是Untagged：继续使用这个模型，只补数据和标签，不改变原姿态。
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
    public void WeaponEnable()
    {
        if (actorManager == null || actorManager.actorController == null || actorManager.actorController.animator == null) return;

        // 旧攻击动画在过渡时仍可能发送WeaponEnable；角色已经死亡、停用或被Timeline锁定时，不能重新打开伤害碰撞体。
        ActorController actor = actorManager.actorController;
        if (!actor.isActiveAndEnabled || actor.IsDead || actor.IsExecuting || !actor.PI.isActiveAndEnabled || actor.animator.GetBool("Lock")) return;

        // 武器管理器沿用原判断：AttackTagL选择左手，其他状态选择右手。
        bool leftAttack = actorManager.actorController.CheckStateTag("AttackTagL");
        if (leftAttack && IsTwoHanded) return;
        Collider attackCollider = leftAttack ? weaponColliderLeft : weaponColliderRight;

        // 例如右手已经卸下武器：动画事件直接跳过，不访问空引用，也不打开左手碰撞体。
        if (attackCollider != null) attackCollider.enabled = true;
    }

    /// <summary>关闭左右手现存的伤害碰撞体；任一手为空时跳过该手，另一只手仍正常关闭。</summary>
    public void WeaponDisable()
    {
        // 攻击退出、受击、死亡和处决都会调用这个方法，不能因为一只手为空而漏掉另一只手。
        if (weaponColliderLeft != null) weaponColliderLeft.enabled = false;
        if (weaponColliderRight != null) weaponColliderRight.enabled = false;
    }

    public void CounterBackEnable()
    {
        actorManager.stateManager.SetIsCounterBack(true);
    }

    public void CounterBackDisable()
    {
        actorManager.stateManager.SetIsCounterBack(false);
    }

    /// <summary>切换持握动画并隐藏或恢复左手挂点；关闭伤害、防御和弹反，不取出或放回装备，不发送装备变化事件。</summary>
    public void ChangeDualHands(bool dualOn)
    {
        WeaponDisable();
        IsTwoHanded = dualOn;
        WeaponHandleLeft.SetActive(!dualOn);
        actorManager.ChangeDualHands(dualOn);

        ActorController actor = actorManager.actorController;
        EquipmentData left = actorManager.inventoryManager.GetEquipped(EquipSlotType.WeaponL);
        actor.leftIsShield = !dualOn && left != null && left.handEquipmentType == HandEquipmentType.Shield;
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
