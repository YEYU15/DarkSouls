using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>协调独立开始界面、三槽位存档新建与读取、篝火点燃休息与传送、死亡复活以及自动保存流程。</summary>
public class SaveGameManager : MonoBehaviour
{
    /// <summary>跨场景保留的唯一存档协调组件实例；重新加载场景时删除场景中新出现的同类对象。</summary>
    public static SaveGameManager Instance { get; private set; }

    /// <summary>恢复存档物品编号与读取界面展示装备图标时共用的物品目录资产。</summary>
    public ItemCatalog catalog;

    /// <summary>直接从关卡场景启动时的兼容提示遮罩界面；从独立TitleScreen启动时保持隐藏。</summary>
    public GameObject menu;

    /// <summary>显示读取进度、失败原因或使用备份提示的文字组件。</summary>
    public TMP_Text messageText;

    /// <summary>直接从关卡启动或加载失败重试时使用的确认按钮。</summary>
    public Button continueButton;

    /// <summary>确认按钮内的说明文字，随读取状态切换为继续、重试或确认。</summary>
    public TMP_Text continueButtonText;

    /// <summary>局内游玩期间显示正在保存或保存失败原因的提示文字，不拦截鼠标射线。</summary>
    public TMP_Text saveStatusText;

    /// <summary>没有物品操作时定期更新玩家位置与游玩时长存档的间隔秒数，默认30秒。</summary>
    [Min(1f)]
    public float positionSaveInterval = 30f;

    /// <summary>当前会话正在读写与自动保存的存档槽位零起始下标（0至2）。</summary>
    public int ActiveSlotIndex { get; private set; }

    /// <summary>当前新游戏或已成功恢复的内存存档记录；自动保存、拉杆激活与篝火交互均更新此对象。</summary>
    public SaveData CurrentData { get; private set; }

    /// <summary>是否已进入局内可操作状态、初始装备准备完成且玩家生命值大于0，满足时才允许自动采集并写盘。</summary>
    public bool CanSave => _hasEnteredGame && _inventory != null && _inventory.EquipmentInitialized &&
                           _player != null && _player.stateManager != null && _player.stateManager.HP > 0f;

    /// <summary>是否正在执行异步场景加载或存档恢复协程，防止重复触发加载。</summary>
    public bool IsTransitioning { get; private set; }

    /// <summary>已经完成新游戏启动或存档恢复并解除菜单暂停时为true。</summary>
    private bool _hasEnteredGame;

    /// <summary>当前关卡场景中的玩家角色管理器；每次关卡场景加载完成后重新获取。</summary>
    private ActorManager _player;

    /// <summary>当前关卡场景原始玩家出生位置与朝向；尚未在任何检查点或篝火休息过时用于死亡复活。</summary>
    private CheckpointSaveData _sceneSpawnPoint;

    /// <summary>篝火休息、传送或死亡复活前采集的完整内存进度，重载场景期间保留并在异常退出时同步兜底写入。</summary>
    [SerializeReference, HideInInspector]
    private SaveData _reloadData;

    /// <summary>当前玩家角色挂载的背包管理器，用于订阅库存、装备与快捷栏变化事件。</summary>
    private InventoryManager _inventory;

    /// <summary>本次游玩会话内的背包获得历史记录，休息或复活重载关卡时继续交给新玩家背包；切换槽位或开新档时重建为空实例。</summary>
    private InventoryAcquisitionHistory _acquisitionHistory = new();

    /// <summary>物品操作、拉杆激活或点燃篝火已经登记了一次待执行的自动保存请求。</summary>
    private bool _saveRequested;

    /// <summary>保存协程正在执行时为true，防止LateUpdate在同一轮写盘完成前重复启动保存。</summary>
    private bool _saveInProgress;

    /// <summary>当前正在后台线程执行的磁盘读写任务，退出游戏或返回标题前先等待它结束。</summary>
    private Task _activeSaveIoTask;

    /// <summary>下一次触发定期位置保存的不受暂停影响时间戳。</summary>
    private float _nextPositionSaveTime;

    /// <summary>自动保存成功后隐藏“正在保存……”文字的不受暂停影响时间戳；0表示无需定时清除。</summary>
    private float _statusHideTime;

    /// <summary>直接从关卡启动且通过备份恢复后等待玩家点击确认时为true。</summary>
    private bool _waitingForConfirmation;

    /// <summary>进入关卡前记录的正常游戏时间缩放值，默认保持为1。</summary>
    private float _gameplayTimeScale = 1f;

    /// <summary>关闭角色普通输入前记录的原始输入启用状态，进入局内操作时恢复。</summary>
    private bool _inputEnabledBeforeMenu = true;

    /// <summary>进入关卡前记录的正常局内鼠标锁定模式。</summary>
    private CursorLockMode _gameplayCursorLock = CursorLockMode.Locked;

    /// <summary>进入关卡前记录的正常局内鼠标可见状态。</summary>
    private bool _gameplayCursorVisible;

    /// <summary>是否由独立开始界面发起了“新的游戏”关卡加载请求，关卡就绪后直接按新进度进入游戏。</summary>
    private bool _startingNewGameTransition;

    /// <summary>Unity创建组件时登记跨场景唯一实例，并根据当前是否处于独立TitleScreen场景初始化时间、光标与遮罩显示。</summary>
    private void Awake()
    {
        if (Instance != null)
        {
            // 若新场景中的重复协调组件带有有效的ItemCatalog而旧实例尚未绑定，先把引用补齐再销毁重复对象。
            if (Instance.catalog == null && catalog != null)
                Instance.catalog = catalog;
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        SaveFile.EnsureLegacySingleSaveMigrated();

        _gameplayTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        bool inTitleScene = IsTitleScene(SceneManager.GetActiveScene());
        if (inTitleScene)
        {
            // 独立标题界面保持正常时间流速供UI动画使用，并解锁显示鼠标光标，隐藏旧版单按钮遮罩。
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetLegacyMenuVisible(false);
        }
        else
        {
            _gameplayCursorLock = Cursor.lockState;
            _gameplayCursorVisible = Cursor.visible;
            Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetLegacyMenuVisible(true);
            if (continueButton != null) continueButton.interactable = false;
            if (messageText != null) messageText.text = "正在准备游戏……";
        }

        if (saveStatusText != null)
            saveStatusText.text = string.Empty;

        SceneManager.sceneLoaded += OnSceneLoaded;
        if (continueButton != null)
            continueButton.onClick.AddListener(ContinueGame);
    }

    /// <summary>判断指定场景是否为独立开始标题界面场景。</summary>
    private static bool IsTitleScene(Scene scene)
    {
        return scene.IsValid() && (scene.path == BonfireCatalog.TitleScenePath || scene.name == "TitleScreen");
    }

    /// <summary>安全切换旧版单按钮遮罩的显示状态；独立标题场景没有绑定旧遮罩时跳过。</summary>
    private void SetLegacyMenuVisible(bool visible)
    {
        if (menu != null)
            menu.SetActive(visible);
    }

    /// <summary>每次场景加载完成时执行：若为标题场景则清理旧玩家引用并保持光标可用；若为关卡场景则绑定新玩家并暂时关闭普通输入。</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        UnsubscribeInventory();
        _hasEnteredGame = false;
        _saveRequested = false;

        if (IsTitleScene(scene))
        {
            _player = null;
            _inventory = null;
            IsTransitioning = false;
            SetLegacyMenuVisible(false);
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            return;
        }

        if (GameManager.Instance == null || GameManager.Instance.weaponManager == null)
            return;

        _player = GameManager.Instance.weaponManager.actorManager;
        _inventory = _player.inventoryManager;
        _inventory.AcquisitionHistory = _acquisitionHistory;
        _sceneSpawnPoint = new CheckpointSaveData
        {
            scenePath = _player.gameObject.scene.path,
            position = _player.transform.position,
            rotation = _player.actorController.PlayerModel.transform.rotation
        };

        _inventory.OnInventoryChanged += RequestSave;
        _inventory.OnActiveHandChanged += RequestSave;
        _inventory.OnQuickbarChanged += HandleBindingChanged;

        _inputEnabledBeforeMenu = _player.actorController.PI.inputEnabled;
        _player.actorController.PI.inputEnabled = false;
        _player.actorController.ResetGameplayForInventory();
    }

    /// <summary>首次启动时执行：若当前在独立标题场景则交由TitleScreenUI接管；若直接在编辑器内运行关卡场景则兼容加载最近存档或启动新档。</summary>
    private IEnumerator Start()
    {
        if (IsTitleScene(SceneManager.GetActiveScene()))
            yield break;

        yield return null;
        int recentSlot = SaveFile.FindMostRecentSlotIndex();
        if (recentSlot < 0)
        {
            ActiveSlotIndex = 0;
            SaveFile.SetLastActiveSlot(0);
            CurrentData = new SaveData();
            RestoreBonfires(CurrentData);
            EnterGame();
            RequestSave();
            yield break;
        }

        ActiveSlotIndex = recentSlot;
        if (menu == null || continueButton == null)
        {
            // 关卡中未配置旧单按钮菜单时，直接载入最近存档槽位进入游戏。
            StartCoroutine(LoadGame(null, ActiveSlotIndex));
            yield break;
        }

        if (messageText != null)
            messageText.text = $"检测到存档 {ActiveSlotIndex + 1}，选择继续游戏恢复上次进度。";
        continueButton.interactable = true;
        continueButton.Select();
    }

    /// <summary>供独立开始界面TitleScreenUI调用：在指定存档槽位创建全新游戏并异步加载正式主关卡。</summary>
    public void StartNewGameInSlot(int slotIndex, string targetScenePath = BonfireCatalog.MainLevelScenePath)
    {
        if (IsTransitioning) return;
        StartCoroutine(StartNewGameRoutine(SaveFile.ClampSlot(slotIndex), targetScenePath));
    }

    /// <summary>执行新游戏初始化协程：清空槽位内存记录、异步加载目标主关卡、同步初始篝火未点燃状态并触发首次自动保存。</summary>
    private IEnumerator StartNewGameRoutine(int slotIndex, string targetScenePath)
    {
        IsTransitioning = true;
        _startingNewGameTransition = true;
        ActiveSlotIndex = slotIndex;
        SaveFile.SetLastActiveSlot(slotIndex);
        _reloadData = null;
        _acquisitionHistory = new InventoryAcquisitionHistory();
        CurrentData = new SaveData();

        yield return SceneManager.LoadSceneAsync(targetScenePath);
        yield return null;

        RestoreBonfires(CurrentData);
        _startingNewGameTransition = false;
        IsTransitioning = false;
        EnterGame();
        RequestSave();
    }

    /// <summary>供独立开始界面TitleScreenUI调用：读取或使用已预读校验过的指定槽位SaveData进入对应关卡场景。</summary>
    public void LoadSlotFromTitle(int slotIndex, SaveData preloadedData = null)
    {
        if (IsTransitioning) return;
        int clamped = SaveFile.ClampSlot(slotIndex);
        ActiveSlotIndex = clamped;
        SaveFile.SetLastActiveSlot(clamped);
        _acquisitionHistory = new InventoryAcquisitionHistory();
        StartCoroutine(LoadGame(preloadedData, clamped, skipBackupPause: preloadedData != null));
    }

    /// <summary>供局内暂停主菜单MainMenuUI的“返回标题画面”按钮调用：等待后台写盘并同步保存当前进度后切回TitleScreen场景。</summary>
    public void SaveAndReturnToTitle()
    {
        if (IsTransitioning) return;
        StartCoroutine(SaveAndReturnToTitleRoutine());
    }

    /// <summary>先完成当前槽位的同步保存并清理局内菜单暂停状态，再异步加载独立开始界面场景。</summary>
    private IEnumerator SaveAndReturnToTitleRoutine()
    {
        IsTransitioning = true;

        if (_activeSaveIoTask != null && !_activeSaveIoTask.IsCompleted)
        {
            while (!_activeSaveIoTask.IsCompleted)
                yield return null;
        }

        if (CanSave)
        {
            if (!SaveNow(out string saveError))
                Debug.LogError(saveError, this);
        }

        if (_inventory != null && _inventory.IsOpen)
            _inventory.Close();
        if (BonfireMenuUI.Instance != null && BonfireMenuUI.Instance.IsOpen)
            BonfireMenuUI.Instance.CloseMenu();

        UnsubscribeInventory();
        _hasEnteredGame = false;
        _reloadData = null;
        _saveRequested = false;
        if (saveStatusText != null)
            saveStatusText.text = string.Empty;

        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        yield return SceneManager.LoadSceneAsync(BonfireCatalog.TitleScenePath);
        IsTransitioning = false;
    }

    /// <summary>旧版单按钮继续菜单点击入口：首次点击读取当前槽位，备份恢复后再次点击确认进入游戏。</summary>
    public void ContinueGame()
    {
        if (_waitingForConfirmation) EnterGame();
        else StartCoroutine(LoadGame(_reloadData, ActiveSlotIndex));
    }

    /// <summary>读取存档、篝火休息、篝火传送或死亡复活共用的核心场景加载与状态恢复协程。</summary>
    private IEnumerator LoadGame(SaveData data = null, int slotIndex = -1, bool skipBackupPause = false)
    {
        IsTransitioning = true;
        if (slotIndex >= 0)
            ActiveSlotIndex = SaveFile.ClampSlot(slotIndex);

        if (continueButton != null) continueButton.interactable = false;
        if (messageText != null) messageText.text = "正在准备进度……";

        string message = string.Empty;
        bool usedBackup = false;
        if (data == null && !SaveFile.TryLoadSlot(ActiveSlotIndex, out data, out usedBackup, out message))
        {
            IsTransitioning = false;
            ShowLoadFailure(message);
            yield break;
        }

        if (!Application.CanStreamedLevelBeLoaded(data.player.scenePath))
        {
            IsTransitioning = false;
            ShowLoadFailure("无法加载存档场景：" + data.player.scenePath + "。请检查场景是否存在并已加入构建列表。");
            yield break;
        }

        string backupMessage = usedBackup ? message : string.Empty;
        if (messageText != null) messageText.text = "正在加载场景……";

        yield return SceneManager.LoadSceneAsync(data.player.scenePath);
        yield return null;

        if (_player == null || _player.inventoryManager == null)
        {
            IsTransitioning = false;
            ShowLoadFailure("目标关卡中未找到玩家角色与背包组件。");
            yield break;
        }

        InventoryManager inventory = _player.inventoryManager;
        if (!inventory.EquipmentInitialized)
        {
            IsTransitioning = false;
            ShowLoadFailure("玩家初始装备准备失败，请检查GameManager的装备与武器资源配置。");
            yield break;
        }

        if (messageText != null) messageText.text = "正在恢复进度……";
        if (!InventorySave.TryRestore(inventory, data, catalog, out message))
        {
            IsTransitioning = false;
            ShowLoadFailure(message);
            yield break;
        }

        PlayerSave.Restore(_player, data);
        // 同步摄像机水平朝向到恢复后的玩家面朝方向，避免传送或读档后镜头背对人物正面。
        if (_player.actorController != null && _player.actorController.cameraController != null)
            _player.actorController.cameraController.SyncAfterTeleport(data.player.rotation.eulerAngles.y);

        inventory.PickupSave.Restore(data);
        inventory.ChestSave.Restore(data);
        RestoreActivatedLevers(data);
        RestoreBonfires(data);

        if (!inventory.DropSave.TryRestore(inventory, data, catalog, out message))
        {
            IsTransitioning = false;
            ShowLoadFailure(message);
            yield break;
        }

        CurrentData = data;
        SaveFile.SetLastActiveSlot(ActiveSlotIndex);
        IsTransitioning = false;

        if (_reloadData != null)
        {
            EnterGame();
            RequestSave();
            yield break;
        }

        if (skipBackupPause || string.IsNullOrEmpty(backupMessage) || menu == null || continueButton == null)
        {
            EnterGame();
        }
        else
        {
            _waitingForConfirmation = true;
            if (messageText != null) messageText.text = backupMessage;
            if (continueButtonText != null) continueButtonText.text = "确认并进入游戏";
            continueButton.interactable = true;
            continueButton.Select();
        }
    }

    /// <summary>读取或恢复失败时显示错误原因；若来自独立标题场景尚未配置旧菜单则输出错误日志并返回标题。</summary>
    private void ShowLoadFailure(string message)
    {
        Debug.LogError("恢复进度失败：" + message, this);
        if (menu != null && continueButton != null)
        {
            menu.SetActive(true);
            if (messageText != null) messageText.text = "恢复进度失败：" + message;
            if (continueButtonText != null) continueButtonText.text = "重试恢复";
            continueButton.interactable = true;
            continueButton.Select();
        }
    }

    /// <summary>关卡初始化或存档恢复全部完成后调用：关闭遮罩，恢复玩家输入、正常时间流速与局内鼠标锁定，并开启自动保存。</summary>
    private void EnterGame()
    {
        _waitingForConfirmation = false;
        _reloadData = null;
        SetLegacyMenuVisible(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (_player != null && _player.actorController != null)
        {
            _player.actorController.ResetGameplayForInventory();
            _player.actorController.PI.inputEnabled = _inputEnabledBeforeMenu;
        }

        Time.timeScale = _gameplayTimeScale > 0f ? _gameplayTimeScale : 1f;
        // 统一沿用局内标准锁定隐藏光标状态，使从独立标题画面进入关卡后可直接转动第三人称视角。
        Cursor.lockState = _gameplayCursorLock == CursorLockMode.None ? CursorLockMode.Locked : _gameplayCursorLock;
        Cursor.visible = false;

        _hasEnteredGame = true;
        GrantKnightArmor();
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;
    }

    /// <summary>新游戏及未领过K21至K24骑士护甲的旧存档各发放一次初始防具。</summary>
    private void GrantKnightArmor()
    {
        if (CurrentData == null || CurrentData.receivedKnightArmor || catalog == null || _inventory == null) return;
        foreach (var item in catalog.items)
        {
            if (item is not EquipmentData armor || armor.armorKit is not ("K21" or "K22" or "K23" or "K24")) continue;
            if (_inventory.GetItemCount(armor) == 0 && _inventory.GetEquipped(armor.compatibleSlots[0]) != armor &&
                _inventory.AddItem(armor, 1) != 1) return;
        }
        CurrentData.receivedKnightArmor = true;
        RequestSave();
    }

    /// <summary>库存变化、快捷绑定变化、拉杆完成或点燃篝火时调用；登记本帧结束后需要执行一次后台写盘。</summary>
    public void RequestSave()
    {
        if (CanSave) _saveRequested = true;
    }

    /// <summary>查询指定固定编号的篝火在当前存档中是否已经被点燃。</summary>
    public bool IsBonfireLit(string bonfireId)
    {
        return CurrentData != null &&
               !string.IsNullOrEmpty(bonfireId) &&
               CurrentData.litBonfireIds != null &&
               CurrentData.litBonfireIds.Contains(bonfireId);
    }

    /// <summary>玩家首次与未点燃篝火交互时调用：登记点燃记录、把该篝火设为最近复活点、播放窜火火星特效并触发自动保存。</summary>
    public void LightBonfire(EventCasterManager bonfireCaster)
    {
        if (!CanSave || bonfireCaster == null || string.IsNullOrEmpty(bonfireCaster.bonfireId)) return;

        if (!CurrentData.litBonfireIds.Contains(bonfireCaster.bonfireId))
            CurrentData.litBonfireIds.Add(bonfireCaster.bonfireId);

        CurrentData.lastBonfireId = bonfireCaster.bonfireId;
        if (bonfireCaster.checkpointSpawnPoint != null)
        {
            CurrentData.checkpoint.scenePath = bonfireCaster.checkpointSpawnPoint.gameObject.scene.path;
            CurrentData.checkpoint.position = bonfireCaster.checkpointSpawnPoint.position;
            CurrentData.checkpoint.rotation = bonfireCaster.checkpointSpawnPoint.rotation;
        }

        if (bonfireCaster.bonfireVisual != null)
            bonfireCaster.bonfireVisual.SetLitState(true, immediate: false);

        RequestSave();
    }

    /// <summary>玩家在篝火菜单中选择“在篝火旁休息”时调用：记录最近篝火编号并复用检查点满血满耐与刷新敌人流程。</summary>
    public void RestAtBonfire(string bonfireId, Transform spawnPoint)
    {
        if (!CanSave || spawnPoint == null) return;
        if (!string.IsNullOrEmpty(bonfireId))
        {
            if (!CurrentData.litBonfireIds.Contains(bonfireId))
                CurrentData.litBonfireIds.Add(bonfireId);
            CurrentData.lastBonfireId = bonfireId;
        }
        RestAtCheckpoint(spawnPoint);
    }

    /// <summary>玩家在篝火菜单中选择“传送”到另一座已点燃篝火时调用：回满状态、更新目标复活点与玩家坐标并重载关卡刷新世界。</summary>
    public void TeleportToBonfire(string targetBonfireId)
    {
        if (!CanSave || !IsBonfireLit(targetBonfireId)) return;
        if (!BonfireCatalog.TryGetById(targetBonfireId, out BonfireCatalog.BonfireEntry target)) return;

        // 若目标篝火就在当前已加载场景中，优先读取场景中真实贴地校准过的checkpointSpawnPoint坐标与朝向。
        string targetScene = target.ScenePath;
        Vector3 targetPos = target.PlayerSpawnPosition;
        Quaternion targetRot = target.PlayerSpawnRotation;

        EventCasterManager[] casters = FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        for (int i = 0; i < casters.Length; i++)
        {
            EventCasterManager c = casters[i];
            if (c != null && c.EventName == "Checkpoint" && c.bonfireId == targetBonfireId && c.checkpointSpawnPoint != null)
            {
                targetScene = c.checkpointSpawnPoint.gameObject.scene.path;
                targetPos = c.checkpointSpawnPoint.position;
                targetRot = c.checkpointSpawnPoint.rotation;
                break;
            }
        }

        _player.stateManager.HP = _player.stateManager.MaxHP;
        _player.stateManager.RestoreFullStamina();
        CaptureCurrentData();

        CurrentData.lastBonfireId = targetBonfireId;
        CurrentData.checkpoint.scenePath = targetScene;
        CurrentData.checkpoint.position = targetPos;
        CurrentData.checkpoint.rotation = targetRot;

        CurrentData.player.scenePath = targetScene;
        CurrentData.player.position = targetPos;
        CurrentData.player.rotation = targetRot;
        CurrentData.player.hp = _player.stateManager.MaxHP;

        StartCoroutine(ReloadCurrentGame(false));
    }

    /// <summary>普通检查点或篝火休息调用：记录固定复活点、恢复满生命值与满耐力，再采集当前进度并重载场景刷新敌人。</summary>
    public void RestAtCheckpoint(Transform spawnPoint)
    {
        if (!CanSave || spawnPoint == null) return;
        CurrentData.checkpoint.scenePath = spawnPoint.gameObject.scene.path;
        CurrentData.checkpoint.position = spawnPoint.position;
        CurrentData.checkpoint.rotation = spawnPoint.rotation;
        _player.stateManager.HP = _player.stateManager.MaxHP;
        _player.stateManager.RestoreFullStamina();
        CaptureCurrentData();
        StartCoroutine(ReloadCurrentGame(false));
    }

    /// <summary>玩家死亡时由ActorManager.Die调用：保留物品与机关进度，将玩家位置改回最近篝火或初始出生点，等待3秒后重载关卡复活。</summary>
    public void Respawn()
    {
        if (!_hasEnteredGame) return;

        CaptureCurrentData();
        CheckpointSaveData point = string.IsNullOrEmpty(CurrentData.checkpoint.scenePath)
            ? _sceneSpawnPoint
            : CurrentData.checkpoint;

        CurrentData.player.scenePath = point.scenePath;
        CurrentData.player.position = point.position;
        CurrentData.player.rotation = point.rotation;
        CurrentData.player.hp = _player.stateManager.MaxHP;

        StartCoroutine(ReloadCurrentGame(true));
    }

    /// <summary>休息、篝火传送与死亡复活共用的场景重载协程。</summary>
    private IEnumerator ReloadCurrentGame(bool afterDeath)
    {
        _reloadData = CurrentData;
        _hasEnteredGame = false;
        _saveRequested = false;
        _statusHideTime = 0f;

        if (afterDeath)
            yield return new WaitForSecondsRealtime(3f);

        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return LoadGame(_reloadData, ActiveSlotIndex, skipBackupPause: true);
    }

    /// <summary>拉杆交互完成后调用：把拉杆固定存档编号写入当前存档并请求自动保存。</summary>
    public void RecordActivatedLever(EventCasterManager lever)
    {
        string id = lever.LeverSaveKey;
        if (string.IsNullOrEmpty(id) || CurrentData.activatedLeverIds.Contains(id)) return;
        CurrentData.activatedLeverIds.Add(id);
        RequestSave();
    }

    /// <summary>关卡加载后恢复所有已激活拉杆的外观并关闭重复交互。</summary>
    private void RestoreActivatedLevers(SaveData data)
    {
        EventCasterManager[] events = FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        foreach (EventCasterManager lever in events)
        {
            if (lever.EventName != "LeverUp" || !data.activatedLeverIds.Contains(lever.LeverSaveKey)) continue;
            lever.Active = false;
            lever.GetComponentInParent<InteractiveObjectController>().RestoreActivatedLever();
        }
    }

    /// <summary>关卡加载后根据存档中的litBonfireIds立即恢复场景内每座篝火的已点燃或未点燃视觉特效状态。</summary>
    private void RestoreBonfires(SaveData data)
    {
        EventCasterManager[] events = FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        foreach (EventCasterManager evt in events)
        {
            if (evt == null || evt.EventName != "Checkpoint" || string.IsNullOrEmpty(evt.bonfireId)) continue;
            BonfireVisualEffect visual = evt.bonfireVisual != null
                ? evt.bonfireVisual
                : evt.GetComponentInParent<BonfireVisualEffect>();
            if (visual == null) continue;

            evt.bonfireVisual = visual;
            bool lit = data != null && data.litBonfireIds != null && data.litBonfireIds.Contains(evt.bonfireId);
            visual.SetLitState(lit, immediate: true);
        }
    }

    /// <summary>主快捷栏或随身包绑定变化时的事件回调，统一登记一次自动保存请求。</summary>
    private void HandleBindingChanged(QuickUseBarType barType, int index)
    {
        RequestSave();
    }

    /// <summary>每帧累加非暂停局内游玩时长、定时隐藏保存提示，并在收到保存请求或定期保存到期时启动后台写盘协程。</summary>
    private void LateUpdate()
    {
        if (_statusHideTime > 0f && Time.unscaledTime >= _statusHideTime)
        {
            if (saveStatusText != null) saveStatusText.text = string.Empty;
            _statusHideTime = 0f;
        }

        if (!CanSave) return;

        // 仅在世界正常运转（未打开背包、主菜单或篝火菜单暂停）时累计真实游玩秒数。
        if (Time.timeScale > 0f && CurrentData != null)
            CurrentData.playTimeSeconds += Time.unscaledDeltaTime;

        if (_saveInProgress) return;

        if (_saveRequested || (Time.timeScale > 0f && Time.unscaledTime >= _nextPositionSaveTime))
            StartCoroutine(SaveAfterFrame());
    }

    /// <summary>先显示保存提示并在主线程完成内存采集与序列化，再将磁盘读写放到后台线程执行，避免自动存档卡顿画面。</summary>
    private IEnumerator SaveAfterFrame()
    {
        _saveInProgress = true;
        _statusHideTime = 0f;
        if (saveStatusText != null)
        {
            saveStatusText.color = InventoryPageStyle.MutedText;
            saveStatusText.text = "正在保存……";
        }

        yield return null;
        if (!CanSave)
        {
            if (saveStatusText != null) saveStatusText.text = string.Empty;
            _saveInProgress = false;
            yield break;
        }

        _saveRequested = false;
        CaptureCurrentData();
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;
        int slotToWrite = ActiveSlotIndex;

        if (!SaveFile.TryPrepareSavePayload(
                slotToWrite,
                CurrentData,
                out byte[] payloadBytes,
                out string directoryPath,
                out string tempPath,
                out string savePath,
                out string backupPath,
                out string message))
        {
            if (saveStatusText != null)
            {
                saveStatusText.color = new Color(1f, 0.45f, 0.35f);
                saveStatusText.text = message;
            }
            Debug.LogError(message, this);
            _saveInProgress = false;
            yield break;
        }

        Task<(bool hasSave, string existingJson)> readTask = Task.Run(() =>
        {
            SaveFile.ReadExistingTextForBackup(savePath, out bool hasSave, out string existingJson);
            return (hasSave, existingJson);
        });
        _activeSaveIoTask = readTask;
        while (!readTask.IsCompleted)
            yield return null;

        var readResult = readTask.Result;
        if (!SaveFile.TryCheckBackupEligibilityOnMainThread(readResult.existingJson, out bool backupCurrent, out message))
        {
            if (saveStatusText != null)
            {
                saveStatusText.color = new Color(1f, 0.45f, 0.35f);
                saveStatusText.text = message;
            }
            Debug.LogError(message, this);
            _activeSaveIoTask = null;
            _saveInProgress = false;
            yield break;
        }

        Task<(bool ok, string msg)> writeTask = Task.Run(() =>
        {
            bool ok = SaveFile.TryWritePreparedBytesOnWorker(
                payloadBytes,
                directoryPath,
                tempPath,
                savePath,
                backupPath,
                readResult.hasSave,
                backupCurrent,
                out string writeMessage);
            return (ok, writeMessage);
        });
        _activeSaveIoTask = writeTask;
        while (!writeTask.IsCompleted)
            yield return null;

        _activeSaveIoTask = null;
        var writeResult = writeTask.Result;
        if (writeResult.ok)
        {
            SaveFile.SetLastActiveSlot(slotToWrite);
            _statusHideTime = Time.unscaledTime + 0.75f;
        }
        else
        {
            if (saveStatusText != null)
            {
                saveStatusText.color = new Color(1f, 0.45f, 0.35f);
                saveStatusText.text = writeResult.msg;
            }
            Debug.LogError(writeResult.msg, this);
        }

        _saveInProgress = false;
    }

    /// <summary>返回标题画面或退出程序时调用：同步采集当前状态并写入当前激活的存档槽位。</summary>
    private bool SaveNow(out string message)
    {
        _saveRequested = false;
        CaptureCurrentData();
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;
        return SaveFile.TrySaveSlot(ActiveSlotIndex, CurrentData, out message);
    }

    /// <summary>统一采集玩家状态、摘要元数据、背包库存装备与场景拾取、宝箱、丢弃物记录到CurrentData。</summary>
    private void CaptureCurrentData()
    {
        PlayerSave.Capture(_player, CurrentData);
        CurrentData.maxHp = _player.stateManager.MaxHP;
        CurrentData.baseAttack = _player.stateManager.ATK;
        CurrentData.equipLoadMax = _inventory.equipLoadMax;
        CurrentData.lastSavedTimeText = DateTime.Now.ToString("yyyy-MM-dd HH:mm");

        InventorySave.Capture(_inventory, CurrentData);
        _inventory.PickupSave.Capture(CurrentData);
        _inventory.ChestSave.Capture(CurrentData);
        _inventory.DropSave.Capture(CurrentData);
    }

    /// <summary>正常关闭游戏或停止编辑器Play模式时：等待后台写盘完成后，对当前激活的存档槽位执行同步兜底保存。</summary>
    private void OnApplicationQuit()
    {
        if (_activeSaveIoTask != null && !_activeSaveIoTask.IsCompleted)
        {
            try { _activeSaveIoTask.Wait(3000); }
            catch { /* 后台任务异常已在保存协程中记录，此处继续执行下方同步兜底保存。 */ }
        }

        if (_reloadData != null)
        {
            if (!SaveFile.TrySaveSlot(ActiveSlotIndex, _reloadData, out string reloadMessage))
                Debug.LogError(reloadMessage, this);
            return;
        }

        if (!CanSave || _startingNewGameTransition) return;
        if (!SaveNow(out string message))
        {
            if (saveStatusText != null) saveStatusText.text = message;
            Debug.LogError(message, this);
        }
    }

    /// <summary>切换关卡玩家或销毁唯一协调实例前取消旧玩家背包的事件监听。</summary>
    private void UnsubscribeInventory()
    {
        if (_inventory == null) return;
        _inventory.OnInventoryChanged -= RequestSave;
        _inventory.OnActiveHandChanged -= RequestSave;
        _inventory.OnQuickbarChanged -= HandleBindingChanged;
    }

    /// <summary>销毁真正的协调实例时注销场景监听并恢复正常时间缩放。</summary>
    private void OnDestroy()
    {
        if (Instance != this) return;
        UnsubscribeInventory();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Instance = null;
    }
}
