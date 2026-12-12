using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在屏幕空间为普通小怪绘制与图5一致的头顶血条、延迟金黄残影与累计伤害数字。</summary>
[DefaultExecutionOrder(120)]
public sealed class EnemyHealthBarUI : MonoBehaviour
{
    /// <summary>所有小怪头顶血条共用的底层UI容器，避免遮挡背包、菜单和锁定标记。</summary>
    private static RectTransform _sharedContainer;
    /// <summary>共享容器所属的Canvas组件，用于屏幕坐标到局部坐标的转换。</summary>
    private static Canvas _sharedCanvas;
    /// <summary>缓存场景中的玩家HUD，用于查询背包打开状态和复用字体模板。</summary>
    private static QuickbarHUD _cachedHud;
    /// <summary>缓存玩家镜头控制器，用于判断当前小怪是否正在被玩家锁定。</summary>
    private static CameraController _playerCamera;

    /// <summary>血条在1600×900参考分辨率下的逻辑宽度（对齐调研报告第15.3节与图5实测117像素）。</summary>
    [Header("显示设置")]
    [Min(40f)] public float barWidth = 117f;
    /// <summary>血条在1600×900参考分辨率下的逻辑高度（对齐调研报告第15.3节与图5实测9像素）。</summary>
    [Min(6f)] public float barHeight = 9f;
    /// <summary>血条相对敌人头部锚点的垂直偏移（米）。</summary>
    public float headVerticalOffset = 0.24f;
    /// <summary>允许显示小怪头顶血条的最大摄像机距离（米）。</summary>
    [Min(5f)] public float maxVisibleDistance = 26f;

    /// <summary>所属敌人的状态管理器，提供实时HP与MaxHP。</summary>
    private StateManager _state;
    /// <summary>所属敌人的角色控制器，用于查询模型与死亡标记。</summary>
    private ActorController _actor;
    /// <summary>所属敌人的碰撞体，用于估算头顶世界高度。</summary>
    private CapsuleCollider _capsule;
    /// <summary>人形骨骼的头部Transform，存在时用于更贴合姿态的头顶定位。</summary>
    private Transform _headBone;
    /// <summary>主视觉模型的SkinnedMeshRenderer，用于非人形怪物的实时头顶高度计算。</summary>
    private Renderer _modelRenderer;

    /// <summary>本小怪在共享Canvas下创建的血条根节点。</summary>
    private RectTransform _barRoot;
    /// <summary>用于控制死亡淡出与可见性的CanvasGroup。</summary>
    private CanvasGroup _canvasGroup;
    /// <summary>复用的法环资源条驱动器（含主红条、延迟金黄残影与末端亮线）。</summary>
    private ResourceBarWidget _barWidget;
    /// <summary>血条右上方的累计伤害数字文本。</summary>
    private TMP_Text _damageText;

    /// <summary>上一帧记录的HP，用于检测受击并累加伤害数字。</summary>
    private float _lastHP = -1f;
    /// <summary>短时间连续受击累积的总伤害值。</summary>
    private float _accumulatedDamage;
    /// <summary>累计伤害数字停止显示的游戏时间。</summary>
    private float _damageTextHideAt;
    /// <summary>受击后保持血条可见的截止时间。</summary>
    private float _combatVisibleUntil;
    /// <summary>敌人进入死亡状态的时间戳，负值表示尚未死亡。</summary>
    private float _diedAt = -1f;

    /// <summary>连续受击伤害数字在最后一次命中后保留显示的秒数。</summary>
    private const float DamageNumberDuration = 1.6f;
    /// <summary>敌人死亡后血条保持不透明以播完残影的秒数。</summary>
    private const float DeathHoldDuration = 0.9f;
    /// <summary>死亡停顿结束后血条平滑淡出的秒数。</summary>
    private const float DeathFadeDuration = 0.35f;

    /// <summary>缓存敌人自身状态、骨骼与碰撞体引用，并在主UI画布上创建血条节点。</summary>
    private void Start()
    {
        _state = GetComponent<StateManager>();
        _actor = GetComponent<ActorController>();
        _capsule = GetComponent<CapsuleCollider>();
        if (_actor != null && _actor.animator != null && _actor.animator.isHuman)
            _headBone = _actor.animator.GetBoneTransform(HumanBodyBones.Head);
        if (_actor != null && _actor.PlayerModel != null)
            _modelRenderer = _actor.PlayerModel.GetComponentInChildren<SkinnedMeshRenderer>();

        if (_state != null) _lastHP = _state.HP;
        EnsureBarCreated();
    }

    /// <summary>角色和镜头完成本帧更新后，刷新血量、伤害数字与屏幕空间投影位置。</summary>
    private void LateUpdate()
    {
        if (_state == null) return;
        if (_barRoot == null && !EnsureBarCreated()) return;

        float currentHP = _state.HP;
        float maxHP = _state.MaxHP;
        float now = Time.time;

        // 首次记录或复活回血时重置历史值，避免误报伤害。
        if (_lastHP < 0f) _lastHP = currentHP;
        if (currentHP < _lastHP - 0.01f)
        {
            float delta = _lastHP - currentHP;
            _accumulatedDamage = now < _damageTextHideAt ? _accumulatedDamage + delta : delta;
            _damageTextHideAt = now + DamageNumberDuration;
            _combatVisibleUntil = now + 6.0f;
            if (_damageText != null)
            {
                _damageText.text = Mathf.RoundToInt(_accumulatedDamage).ToString();
                _damageText.gameObject.SetActive(true);
            }
        }
        else if (currentHP > _lastHP + 0.01f && currentHP >= maxHP - 0.01f)
        {
            _diedAt = -1f;
            _accumulatedDamage = 0f;
            _damageTextHideAt = 0f;
        }
        _lastHP = currentHP;

        if (_damageText != null && _damageText.gameObject.activeSelf && now >= _damageTextHideAt)
        {
            _accumulatedDamage = 0f;
            _damageText.gameObject.SetActive(false);
        }

        bool isDead = currentHP <= 0f || _state.IsDie || (_actor != null && _actor.IsDead);
        if (isDead && _diedAt < 0f) _diedAt = now;
        else if (!isDead) _diedAt = -1f;

        float ratio = maxHP > 0f ? currentHP / maxHP : 0f;
        _barWidget.UpdateRatio(ratio, Time.deltaTime);

        float alpha = ComputeVisibilityAlpha(isDead, currentHP, maxHP, now);
        if (alpha <= 0.001f)
        {
            _barRoot.gameObject.SetActive(false);
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            _barRoot.gameObject.SetActive(false);
            return;
        }

        Vector3 bodyWorld = GetBodyReferenceWorldPosition();
        float dist = Vector3.Distance(cam.transform.position, bodyWorld);
        Vector3 bodyScreen = cam.WorldToScreenPoint(bodyWorld);
        if (dist > maxVisibleDistance
            || bodyScreen.z <= 0.10f
            || bodyScreen.x < -Screen.width * 0.15f
            || bodyScreen.x > Screen.width * 1.15f)
        {
            _barRoot.gameObject.SetActive(false);
            return;
        }

        Vector3 headWorld = GetHeadAnchorWorldPosition();
        Vector3 screenPos = cam.WorldToScreenPoint(headWorld);
        if (screenPos.z <= 0.10f)
        {
            // 玩家极近身贴脸大型敌人导致头顶锚点退至镜头近平面后方时，回退使用胸口屏幕X与画面上缘安全区显示。
            screenPos = new Vector3(bodyScreen.x, Screen.height - 42f, bodyScreen.z);
        }

        Camera uiCam = _sharedCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _sharedCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_sharedContainer, screenPos, uiCam, out Vector2 localPoint))
        {
            _barRoot.gameObject.SetActive(false);
            return;
        }

        // 近距离仰视高大敌人（如石像守卫）时将血条钳制在画面顶部安全边距内，防止冲出屏幕上缘看不见。
        Rect containerRect = _sharedContainer.rect;
        if (containerRect.height > 80f)
        {
            float halfH = containerRect.height * 0.5f;
            float halfW = containerRect.width * 0.5f;
            localPoint.y = Mathf.Clamp(localPoint.y, -halfH + 36f, halfH - 36f);
            localPoint.x = Mathf.Clamp(localPoint.x, -halfW + barWidth * 0.6f, halfW - barWidth * 0.6f);
        }

        _barRoot.gameObject.SetActive(true);
        _barRoot.anchoredPosition = localPoint;
        _canvasGroup.alpha = alpha;
    }

    /// <summary>组件停用时隐藏对应血条，避免敌人被关闭后头顶残留UI。</summary>
    private void OnDisable()
    {
        if (_barRoot != null) _barRoot.gameObject.SetActive(false);
    }

    /// <summary>敌人销毁时释放动态创建的头顶血条节点。</summary>
    private void OnDestroy()
    {
        if (_barRoot != null) Destroy(_barRoot.gameObject);
    }

    /// <summary>计算当前帧血条应呈现的不透明度：菜单打开或未交战未锁定时为0，死亡后停顿再淡出。</summary>
    private float ComputeVisibilityAlpha(bool isDead, float currentHP, float maxHP, float now)
    {
        if (_cachedHud != null && _cachedHud.inventory != null && _cachedHud.inventory.IsOpen) return 0f;

        if (isDead)
        {
            float elapsed = now - _diedAt;
            if (elapsed <= DeathHoldDuration) return 1f;
            float fadeT = (elapsed - DeathHoldDuration) / DeathFadeDuration;
            return fadeT >= 1f ? 0f : 1f - fadeT;
        }

        bool lockedByPlayer = IsLockedByPlayer();
        bool damaged = maxHP > 0f && currentHP < maxHP - 0.01f;
        bool recentCombat = now < _combatVisibleUntil;
        return (lockedByPlayer || damaged || recentCombat) ? 1f : 0f;
    }

    /// <summary>检查玩家当前主镜头是否正锁定在本敌人身上。</summary>
    private bool IsLockedByPlayer()
    {
        if (_playerCamera == null)
        {
            foreach (CameraController cam in FindObjectsByType<CameraController>(FindObjectsInactive.Exclude))
            {
                if (!cam.IsEnemy)
                {
                    _playerCamera = cam;
                    break;
                }
            }
        }
        return _playerCamera != null && _playerCamera.LockedTargetObject == gameObject;
    }

    /// <summary>获取敌人躯干中心世界坐标，用于近身交战时的视野可见性判断。</summary>
    private Vector3 GetBodyReferenceWorldPosition()
    {
        if (_capsule != null) return _capsule.bounds.center;
        return transform.position + Vector3.up * 1.2f;
    }

    /// <summary>获取敌人头顶血条的世界锚点，排除举起武器或巨石造成的包围盒暴涨，并对超大型怪物限制最大锚点高度。</summary>
    private Vector3 GetHeadAnchorWorldPosition()
    {
        float baseY = transform.position.y;
        float anchorY;
        if (_headBone != null)
        {
            // 人形或带头部骨骼怪物直接跟踪头部高度，避免举剑或投石动画撑高SkinnedMeshRenderer包围盒把血条顶飞。
            anchorY = Mathf.Min(_headBone.position.y + 0.22f, baseY + 2.55f);
        }
        else if (_capsule != null)
        {
            float cappedHeight = Mathf.Min(_capsule.bounds.max.y - baseY, 2.35f);
            anchorY = baseY + cappedHeight;
        }
        else if (_modelRenderer != null)
        {
            anchorY = Mathf.Min(_modelRenderer.bounds.max.y, baseY + 2.35f);
        }
        else
        {
            anchorY = baseY + 1.85f;
        }

        Vector3 center = _capsule != null ? _capsule.bounds.center : transform.position;
        return new Vector3(center.x, anchorY + headVerticalOffset, center.z);
    }

    /// <summary>确保共享容器与本小怪的血条及伤害数字已创建在主UI画布底层。</summary>
    private bool EnsureBarCreated()
    {
        if (_barRoot != null) return true;
        if (!EnsureSharedContainer()) return false;

        var rootObj = new GameObject($"EnemyBar_{gameObject.name}", typeof(RectTransform), typeof(CanvasGroup));
        rootObj.transform.SetParent(_sharedContainer, false);
        _barRoot = (RectTransform)rootObj.transform;
        _barRoot.anchorMin = _barRoot.anchorMax = new Vector2(0.5f, 0.5f);
        _barRoot.pivot = new Vector2(0.5f, 0.5f);
        _barRoot.sizeDelta = new Vector2(barWidth, barHeight);
        _canvasGroup = rootObj.GetComponent<CanvasGroup>();
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;

        _barWidget = CombatHudStyle.CreateEnemyBar(_barRoot, "HealthBar", barWidth, barHeight);
        if (_state != null && _state.MaxHP > 0f)
            _barWidget.SetImmediate(_state.HP / _state.MaxHP);

        // 累计伤害数字放在血条右上方右对齐，复刻法环的清晰暖白衬线风格。
        var damageObj = new GameObject("DamageNumber", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        damageObj.transform.SetParent(_barRoot, false);
        _damageText = damageObj.GetComponent<TextMeshProUGUI>();
        if (_cachedHud != null && _cachedHud.currentItemLabel != null)
            _damageText.font = _cachedHud.currentItemLabel.font;
        InventoryPageStyle.ReferenceRect(_damageText.transform, 0f, -20f, barWidth, 18f);
        InventoryPageStyle.ReferenceText(_damageText, 15f, TextAlignmentOptions.BottomRight);
        _damageText.raycastTarget = false;
        _damageText.textWrappingMode = TextWrappingModes.NoWrap;
        _damageText.text = string.Empty;
        Shadow shadow = damageObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1f, -1f);
        _damageText.gameObject.SetActive(false);

        _barRoot.gameObject.SetActive(false);
        return true;
    }

    /// <summary>查找主HUD所在Canvas并在其最底层建立统一的小怪血条容器。</summary>
    private static bool EnsureSharedContainer()
    {
        if (_sharedContainer != null && _sharedCanvas != null) return true;

        _cachedHud = FindFirstObjectByType<QuickbarHUD>(FindObjectsInactive.Include);
        if (_cachedHud != null)
            _sharedCanvas = _cachedHud.GetComponentInParent<Canvas>();
        if (_sharedCanvas == null)
        {
            foreach (Canvas candidate in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
            {
                if (candidate.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    _sharedCanvas = candidate;
                    break;
                }
            }
        }
        if (_sharedCanvas == null) return false;

        Transform existing = _sharedCanvas.transform.Find("EnemyHealthBars");
        if (existing is RectTransform existingRect)
        {
            _sharedContainer = existingRect;
            return true;
        }

        var containerObj = new GameObject("EnemyHealthBars", typeof(RectTransform));
        containerObj.transform.SetParent(_sharedCanvas.transform, false);
        containerObj.transform.SetSiblingIndex(0);
        _sharedContainer = (RectTransform)containerObj.transform;
        _sharedContainer.anchorMin = Vector2.zero;
        _sharedContainer.anchorMax = Vector2.one;
        _sharedContainer.offsetMin = Vector2.zero;
        _sharedContainer.offsetMax = Vector2.zero;
        return true;
    }
}
