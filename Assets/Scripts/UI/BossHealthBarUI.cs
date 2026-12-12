using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>在屏幕下方居中绘制与《艾尔登法环》图11–13一致的首领长血条、左对齐名称、延迟金黄残影与右上方累计伤害数字。</summary>
[DefaultExecutionOrder(125)]
public sealed class BossHealthBarUI : MonoBehaviour
{
    /// <summary>所有首领底部血条共用的UI容器，位于小怪血条之上、背包与主菜单之下。</summary>
    private static RectTransform _sharedContainer;
    /// <summary>共享容器所属的Canvas组件。</summary>
    private static Canvas _sharedCanvas;
    /// <summary>缓存场景中的玩家HUD，用于查询背包开合状态和复用字体资产。</summary>
    private static QuickbarHUD _cachedHud;
    /// <summary>缓存玩家镜头控制器，用于检查玩家是否已锁定该首领。</summary>
    private static CameraController _playerCamera;

    /// <summary>首领血条左上角显示的称号；留空时自动从物体名称提取中文部分或使用默认称号。</summary>
    [Header("首领血条设置")]
    public string bossDisplayName = string.Empty;
    /// <summary>血条在1600×900逻辑分辨率下的总宽度（对齐调研报告第15.2节表格848像素，约占屏幕宽度53%）。</summary>
    [Min(300f)] public float barWidth = 848f;
    /// <summary>血条在1600×900逻辑分辨率下的高度（对齐调研报告第15.2节表格约11至11.5像素）。</summary>
    [Min(8f)] public float barHeight = 11.5f;
    /// <summary>血条底边距离屏幕下缘的逻辑像素高度（1600×900下约167，对应顶部y=722、底部y=733）。</summary>
    [Min(40f)] public float bottomMargin = 167f;

    /// <summary>首领的状态管理器，提供实时生命值与上限。</summary>
    private StateManager _state;
    /// <summary>首领的角色控制器，用于读取死亡状态。</summary>
    private ActorController _actor;
    /// <summary>大剑首领的战斗大脑，用于查询是否已进入正式首领战。</summary>
    private GreatswordCombatBrain _brain;

    /// <summary>本首领在屏幕下方创建的血条面板根节点。</summary>
    private RectTransform _panelRoot;
    /// <summary>控制开战淡入与击败淡出的CanvasGroup。</summary>
    private CanvasGroup _canvasGroup;
    /// <summary>复用的法环长血条驱动器（含暗绯红主填充、暖金黄延迟残影与末端暖白切边）。</summary>
    private ResourceBarWidget _barWidget;
    /// <summary>血条左上方的首领称号文本。</summary>
    private TMP_Text _nameText;
    /// <summary>血条右上方的累计伤害数字文本。</summary>
    private TMP_Text _damageText;

    /// <summary>本场战斗是否已触发首领血条显现，进入战斗后保持显示直到首领被击败。</summary>
    private bool _encounterActive;
    /// <summary>当前面板平滑插值后的不透明度。</summary>
    private float _currentAlpha;
    /// <summary>上一帧记录的生命值，用于检测受击并累加伤害数字。</summary>
    private float _lastHP = -1f;
    /// <summary>短时间连续受击累积的总伤害数值。</summary>
    private float _accumulatedDamage;
    /// <summary>累计伤害数字自动隐去的游戏时间。</summary>
    private float _damageTextHideAt;
    /// <summary>首领死亡时的游戏时间戳，负值表示尚未死亡。</summary>
    private float _diedAt = -1f;

    /// <summary>首领血条开战淡入速度（每秒不透明度增量）。</summary>
    private const float FadeInSpeed = 3.0f;
    /// <summary>连续命中累计伤害数字在最后一次命中后保留显示的秒数。</summary>
    private const float DamageNumberDuration = 1.8f;
    /// <summary>首领被击败后血条保持显示以播完延迟残影的秒数。</summary>
    private const float DeathHoldDuration = 1.4f;
    /// <summary>死亡停顿结束后血条平滑淡出的秒数。</summary>
    private const float DeathFadeDuration = 0.6f;

    /// <summary>缓存首领状态、控制器与战斗大脑引用，并预先构建隐藏的底部血条面板。</summary>
    private void Start()
    {
        _state = GetComponent<StateManager>();
        _actor = GetComponent<ActorController>();
        _brain = GetComponent<GreatswordCombatBrain>();
        if (_state != null) _lastHP = _state.HP;
        EnsurePanelCreated();
    }

    /// <summary>每帧在角色与战斗更新后同步首领血量、伤害数字、开战显现和击败淡出。</summary>
    private void LateUpdate()
    {
        if (_state == null) return;
        if (_panelRoot == null && !EnsurePanelCreated()) return;

        float currentHP = _state.HP;
        float maxHP = _state.MaxHP;
        float now = Time.time;

        if (_lastHP < 0f) _lastHP = currentHP;
        if (currentHP < _lastHP - 0.01f)
        {
            float delta = _lastHP - currentHP;
            _accumulatedDamage = now < _damageTextHideAt ? _accumulatedDamage + delta : delta;
            _damageTextHideAt = now + DamageNumberDuration;
            _encounterActive = true;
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

        if (!_encounterActive && !isDead)
        {
            bool brainEngaged = _brain != null && _brain.IsEngaged;
            bool damaged = maxHP > 0f && currentHP < maxHP - 0.01f;
            bool locked = IsLockedByPlayer();
            if (brainEngaged || damaged || locked) _encounterActive = true;
        }

        float ratio = maxHP > 0f ? currentHP / maxHP : 0f;
        _barWidget.UpdateRatio(ratio, Time.deltaTime);

        // 背包或主菜单打开时暂时隐藏首领血条，避免穿透覆盖菜单界面。
        if (_cachedHud != null && _cachedHud.inventory != null && _cachedHud.inventory.IsOpen)
        {
            _panelRoot.gameObject.SetActive(false);
            return;
        }

        float targetAlpha = ComputeTargetAlpha(isDead, now);
        if (targetAlpha > _currentAlpha)
            _currentAlpha = Mathf.MoveTowards(_currentAlpha, targetAlpha, FadeInSpeed * Time.deltaTime);
        else
            _currentAlpha = targetAlpha;

        bool visible = _currentAlpha > 0.001f;
        _panelRoot.gameObject.SetActive(visible);
        if (visible) _canvasGroup.alpha = _currentAlpha;
    }

    /// <summary>组件停用时隐藏底部首领血条。</summary>
    private void OnDisable()
    {
        if (_panelRoot != null) _panelRoot.gameObject.SetActive(false);
    }

    /// <summary>首领销毁时释放动态创建的底部血条面板。</summary>
    private void OnDestroy()
    {
        if (_panelRoot != null) Destroy(_panelRoot.gameObject);
    }

    /// <summary>根据开战与死亡状态计算首领血条当前应达到的目标不透明度。</summary>
    private float ComputeTargetAlpha(bool isDead, float now)
    {
        if (!_encounterActive) return 0f;
        if (!isDead) return 1f;

        float elapsed = now - _diedAt;
        if (elapsed <= DeathHoldDuration) return 1f;
        float fadeT = (elapsed - DeathHoldDuration) / DeathFadeDuration;
        return fadeT >= 1f ? 0f : 1f - fadeT;
    }

    /// <summary>检查玩家主镜头当前是否正锁定在本首领身上。</summary>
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

    /// <summary>解析要显示在血条左上角的首领称号，优先使用Inspector配置，否则从物体名中提取中文部分。</summary>
    private string ResolveDisplayName()
    {
        if (!string.IsNullOrWhiteSpace(bossDisplayName)) return bossDisplayName.Trim();
        int sep = gameObject.name.IndexOf('_');
        if (sep >= 0 && sep + 1 < gameObject.name.Length)
        {
            string suffix = gameObject.name.Substring(sep + 1).Trim();
            if (!string.IsNullOrEmpty(suffix)) return suffix;
        }
        return "圣堂骑士亚斯特拉罕";
    }

    /// <summary>在共享容器底部居中构建首领长血条、左对齐称号文本与右对齐累计伤害文本。</summary>
    private bool EnsurePanelCreated()
    {
        if (_panelRoot != null) return true;
        if (!EnsureSharedContainer()) return false;

        const float headerHeight = 28f;
        float totalHeight = headerHeight + barHeight;

        var rootObj = new GameObject($"BossBar_{gameObject.name}", typeof(RectTransform), typeof(CanvasGroup));
        rootObj.transform.SetParent(_sharedContainer, false);
        _panelRoot = (RectTransform)rootObj.transform;
        _panelRoot.anchorMin = _panelRoot.anchorMax = new Vector2(0.5f, 0f);
        _panelRoot.pivot = new Vector2(0.5f, 0f);
        _panelRoot.anchoredPosition = new Vector2(0f, bottomMargin);
        _panelRoot.sizeDelta = new Vector2(barWidth, totalHeight);

        _canvasGroup = rootObj.GetComponent<CanvasGroup>();
        _canvasGroup.blocksRaycasts = false;
        _canvasGroup.interactable = false;
        _canvasGroup.alpha = 0f;

        _barWidget = CombatHudStyle.CreateBossBar(_panelRoot, "BossHealthBar", 0f, headerHeight, barWidth, barHeight);
        if (_state != null && _state.MaxHP > 0f)
            _barWidget.SetImmediate(_state.HP / _state.MaxHP);

        // 左上方左对齐首领名称，左缘与血条内部红条左端（11.5px）严格齐平，字高20px，距血条顶边约5px（对齐调研报告第15.2节）。
        _nameText = CreateHeaderText("BossName", 11.5f, 1.5f, barWidth - 180f, 24f, 20f, TextAlignmentOptions.BottomLeft);
        _nameText.text = ResolveDisplayName();

        // 右上方右对齐累计伤害数字，右缘与血条内部右端（barWidth - 7.2px）严格齐平。
        _damageText = CreateHeaderText("BossDamageNumber", barWidth - 187.2f, 2f, 180f, 24f, 19.5f, TextAlignmentOptions.BottomRight);
        _damageText.text = string.Empty;
        _damageText.gameObject.SetActive(false);

        _panelRoot.gameObject.SetActive(false);
        return true;
    }

    /// <summary>创建带轻微深色投影的衬线标题文本，确保在明暗石面与火焰背景上都清晰可读。</summary>
    private TMP_Text CreateHeaderText(string name, float x, float y, float width, float height, float fontSize, TextAlignmentOptions alignment)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        obj.transform.SetParent(_panelRoot, false);
        TMP_Text text = obj.GetComponent<TextMeshProUGUI>();
        if (_cachedHud != null && _cachedHud.currentItemLabel != null)
            text.font = _cachedHud.currentItemLabel.font;
        InventoryPageStyle.ReferenceRect(text.transform, x, y, width, height);
        InventoryPageStyle.ReferenceText(text, fontSize, alignment);
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        Shadow shadow = obj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.88f);
        shadow.effectDistance = new Vector2(1.2f, -1.2f);
        return text;
    }

    /// <summary>查找主HUD画布并创建统一的首领血条容器。</summary>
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

        Transform existing = _sharedCanvas.transform.Find("BossHealthBars");
        if (existing is RectTransform existingRect)
        {
            _sharedContainer = existingRect;
            return true;
        }

        var containerObj = new GameObject("BossHealthBars", typeof(RectTransform));
        containerObj.transform.SetParent(_sharedCanvas.transform, false);
        // 排在小怪血条容器之上（索引1），仍位于背包面板和主菜单之下。
        int targetIndex = _sharedCanvas.transform.Find("EnemyHealthBars") != null ? 1 : 0;
        containerObj.transform.SetSiblingIndex(targetIndex);
        _sharedContainer = (RectTransform)containerObj.transform;
        _sharedContainer.anchorMin = Vector2.zero;
        _sharedContainer.anchorMax = Vector2.one;
        _sharedContainer.offsetMin = Vector2.zero;
        _sharedContainer.offsetMax = Vector2.zero;
        return true;
    }
}
