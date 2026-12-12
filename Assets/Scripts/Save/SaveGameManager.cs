using System.Collections;
using System.IO;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>协调继续游戏、检查点休息和死亡复活；在物品操作完成、定期更新位置及正常退出时保存玩家与场景进度。</summary>
public class SaveGameManager : MonoBehaviour
{
    /// <summary>跨场景保留的存档协调组件；重新加载场景时删除场景中新出现的同类对象。</summary>
    public static SaveGameManager Instance { get; private set; }
    /// <summary>恢复存档编号时使用的物品目录；场景中配置现有ItemCatalog资产。</summary>
    public ItemCatalog catalog;
    /// <summary>本组件下的继续游戏界面；整个对象随协调组件跨场景保留。</summary>
    public GameObject menu;
    /// <summary>显示读取进度、失败原因或使用备份提示的文字。</summary>
    public TMP_Text messageText;
    /// <summary>开始读取、失败后重试或确认备份提示的按钮。</summary>
    public Button continueButton;
    /// <summary>继续按钮中的文字，随读取结果显示继续、重试或确认。</summary>
    public TMP_Text continueButtonText;
    /// <summary>游戏期间显示正在保存或保存失败原因的文字；和继续菜单分别显示，不拦截鼠标操作。</summary>
    public TMP_Text saveStatusText;
    /// <summary>没有物品操作时更新位置存档的实际秒数，默认30秒；打开背包暂停期间不定期写入，物品操作仍触发保存。</summary>
    [Min(1f)]
    public float positionSaveInterval = 30f;
    /// <summary>新游戏的初始记录或已成功恢复的存档；自动保存更新玩家与物品，拉杆完成和检查点休息直接更新对应记录。</summary>
    public SaveData CurrentData { get; private set; }
    /// <summary>进入游戏、初始装备登记成功且玩家仍有生命值时才允许采集并保存；死亡等待、菜单和恢复期间不采集临时场景状态。</summary>
    public bool CanSave => _hasEnteredGame && _inventory.EquipmentInitialized && _player.stateManager.HP > 0;
    /// <summary>已经完成新游戏启动或继续游戏恢复，并关闭继续菜单；用于阻止初始化、读档与失败期间自动写入。</summary>
    private bool _hasEnteredGame;
    /// <summary>当前场景的玩家；每次场景加载完成后重新取得，不能继续使用旧场景的玩家。</summary>
    private ActorManager _player;
    /// <summary>当前场景原始玩家出生位置与朝向；sceneLoaded在恢复退出位置前记录，没有休息过检查点时用这里复活。</summary>
    private CheckpointSaveData _sceneSpawnPoint;
    /// <summary>休息或死亡前采集的完整进度，死亡时玩家位置已改成复活位置；加载失败重试和中途退出仍使用它，不采集半恢复的场景。</summary>
    // _reloadData为null：没有任何一份需要恢复的数据对象。
    // _reloadData为new SaveData()：有一个数据对象，只是里面还没有实际进度；此时 != null 仍然成立。
    // Unity重编译脚本时也会暂存、还原私有字段，默认的普通类序列化无法保留这两种情况的区别。
    // SerializeReference让Unity记住字段是“没有对象”还是“引用了一份数据对象”，使原来的null恢复后仍是null。
    // 这样退出时就不会因为默认生成了空对象，误以为这里有一份需要保存的重载进度。
    // HideInInspector只负责不在Inspector中显示这个字段；这两个特性不改变SaveFile写入JSON的流程。
    [SerializeReference, HideInInspector]
    private SaveData _reloadData;
    /// <summary>当前玩家背包；登记库存与绑定变化监听，并在场景更换或销毁协调组件时取消监听。</summary>
    private InventoryManager _inventory;
    /// <summary>本次游玩的背包获得记录，休息或复活时交给新玩家背包，退出游戏时随本组件释放。</summary>
    private readonly InventoryAcquisitionHistory _acquisitionHistory = new();
    /// <summary>物品操作已经请求保存；事件中只设为true，不立即采集或写文件，同一批多次通知共用一次保存。</summary>
    private bool _saveRequested;
    /// <summary>已经启动显示提示和等待下一帧的保存协程时为true，防止LateUpdate重复启动保存。</summary>
    private bool _saveInProgress;
    /// <summary>当前正在后台线程执行的磁盘读写任务；退出游戏时先等待它落盘再做同步兜底保存，避免并发写同一文件。</summary>
    private Task _activeSaveIoTask;
    /// <summary>下一次定期保存的实际时间；每次保存尝试后重新按positionSaveInterval计算，失败不每帧重试。</summary>
    private float _nextPositionSaveTime;
    /// <summary>成功后结束正在保存提示的实际时间；0表示没有定时隐藏，失败原因保持到下次保存尝试。</summary>
    private float _statusHideTime;
    /// <summary>存档已恢复但仍等待玩家确认备份提示时为true，再次点击按钮只进入游戏。</summary>
    private bool _waitingForConfirmation;
    /// <summary>启动界面显示前的时间缩放，进入游戏或销毁协调组件时恢复。</summary>
    private float _timeScaleBeforeMenu;
    /// <summary>当前玩家原来的普通输入开关；菜单期间关闭普通输入，进入游戏时恢复，角色组件继续完成装备初始化。</summary>
    private bool _inputEnabledBeforeMenu;
    /// <summary>启动界面显示前的鼠标锁定方式，进入游戏时恢复。</summary>
    private CursorLockMode _cursorLockBeforeMenu;
    /// <summary>启动界面显示前的鼠标可见状态，进入游戏时恢复。</summary>
    private bool _cursorVisibleBeforeMenu;

    /// <summary>Unity创建组件时登记唯一实例，保留本对象并暂停世界；场景加载事件负责在玩家Start之前关闭普通输入。</summary>
    private void Awake()
    {
        // 重载场景时，原SaveGameManager仍然存在，新场景又会创建一份。
        // 新对象删除自己，原对象继续执行尚未结束的LoadGame协程。
        if (Instance != null)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        // 同时保留本根物体和它下面的继续界面；加载新场景时不会销毁这两个对象。
        DontDestroyOnLoad(gameObject);
        // 先记住显示菜单之前的状态，EnterGame再恢复这些原值。
        _timeScaleBeforeMenu = Time.timeScale;
        _cursorLockBeforeMenu = Cursor.lockState;
        _cursorVisibleBeforeMenu = Cursor.visible;
        // 暂停世界，并让玩家可以用鼠标点击菜单；UGUI按钮在timeScale为0时仍然可以接收点击。
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        menu.SetActive(true);
        // Start尚未确认是否存在存档，先禁止点击继续按钮。
        continueButton.interactable = false;
        messageText.text = "正在准备游戏……";
        saveStatusText.text = string.Empty;
        // +=只登记回调；场景完成加载时，Unity才会执行OnSceneLoaded。
        SceneManager.sceneLoaded += OnSceneLoaded;
        // 这里只告诉按钮“点击后调用ContinueGame”，不是现在就执行ContinueGame。
        continueButton.onClick.AddListener(ContinueGame);
    }

    /// <summary>场景的所有Awake完成后、Start执行前，Unity通过sceneLoaded事件调用；取得新玩家并关闭普通输入，防止菜单按键触发背包或战斗。</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // 切换到新玩家之前，取消旧背包监听，并禁止采集尚未初始化或恢复完成的新场景。
        UnsubscribeInventory();
        _hasEnteredGame = false;
        _saveRequested = false;
        // 新场景的GameManager引用新玩家的WeaponManager，后者的actorManager就是新玩家。
        // 每次加载都重新取这个引用，避免后面的恢复方法操作已经销毁的旧玩家。
        _player = GameManager.Instance.weaponManager.actorManager;
        _inventory = _player.inventoryManager;
        _inventory.AcquisitionHistory = _acquisitionHistory;
        // 此时还没有恢复退出位置，记录的是场景里配置的初始出生位置。
        _sceneSpawnPoint = new CheckpointSaveData
        {
            scenePath = _player.gameObject.scene.path,
            position = _player.transform.position,
            rotation = _player.actorController.PlayerModel.transform.rotation
        };
        // 库存与绑定变化只请求稍后保存；这里登记回调，不会立即写文件。
        _inventory.OnInventoryChanged += RequestSave;
        _inventory.OnActiveHandChanged += RequestSave;
        _inventory.OnQuickbarChanged += HandleBindingChanged;
        _inputEnabledBeforeMenu = _player.actorController.PI.inputEnabled;
        // 只关闭普通输入，保持角色控制器启用，让GameManager.Start能够登记初始装备。
        _player.actorController.PI.inputEnabled = false;
        // 这个已有方法会清除角色缓存位移和输入请求，防止菜单按键被当作玩家操作。
        _player.actorController.ResetGameplayForInventory();
    }

    /// <summary>Unity在首次启动时执行；等待这一场景的Start完成，没有存档就进入原有新游戏，有存档则显示继续按钮。</summary>
    private IEnumerator Start()
    {
        // Unity自动启动这个Start协程；执行到yield return null时，本方法先等待，下一帧再从下面继续，不会从头执行。
        // 一帧没有固定时长，脚本、物理、动画、绘制和帧率限制都会影响它的耗时。
        // 当前StateManager.Start和GameManager.Start都是同步方法，Unity会执行完它们才进入下一帧。
        // 如果它们执行得慢，当前帧就会变长；Unity不会到了16.7毫秒就中断方法，因此下一帧可以接着使用初始化结果。
        // 这个等待不依赖timeScale，暂停时也会继续；以后初始化若改成异步或分多帧执行，就要改成等待明确的完成结果。
        yield return null;
        // 两个文件都不存在才按新游戏启动；即使只有备份，也要显示继续按钮，让TryLoad尝试读取备份。
        if (!File.Exists(SaveFile.SavePath) && !File.Exists(SaveFile.BackupPath))
        {
            // 创建新记录，进入游戏后请求首次保存；当前场景的初始化已经结束。
            CurrentData = new SaveData();
            EnterGame();
            RequestSave();
            // yield break结束整个Start协程，不再执行下方显示继续按钮的代码。
            yield break;
        }
        // 存在正式档或备份时才会执行下面几行；这里只显示提示、允许点击并选中继续按钮，还没有调用ContinueGame。
        // 文件存在只说明有内容可以尝试读取，是否损坏由玩家确认继续后的TryLoad判断。
        messageText.text = "检测到存档，选择继续游戏恢复上次进度。";
        // 允许玩家点击按钮；把interactable设为true不会自动点击按钮。
        continueButton.interactable = true;
        // Select把EventSystem的选中对象设为继续按钮，确定玩家按手柄确认键时操作哪个按钮，本身不会执行按钮功能。
        // 玩家点击按钮或按确认键后，按钮才执行onClick，通过Awake登记的AddListener(ContinueGame)调用ContinueGame。
        continueButton.Select();
    }

    /// <summary>按钮的onClick调用本方法；首次点击读取存档，失败后点击重新读取，备份恢复后点击则确认提示并进入游戏。</summary>
    public void ContinueGame()
    {
        // 备份已经恢复成功时，这次点击只是确认提示，不能再加载场景或生成一次地面物品。
        if (_waitingForConfirmation) EnterGame();
        // 普通继续从文件读取；休息或死亡恢复失败时，_reloadData仍保留本次进度，重试不回退到旧文件。
        else StartCoroutine(LoadGame(_reloadData));
    }

    /// <summary>继续游戏、休息或死亡复活启动本协程；没有传入数据时读取文件，有数据时直接恢复本次进度，再重载场景并恢复玩家与物品。</summary>
    private IEnumerator LoadGame(SaveData data = null)
    {
        // 读取和恢复期间禁止再次点击，避免同一个按钮同时启动多次加载。
        continueButton.interactable = false;
        messageText.text = "正在准备进度……";
        // 没有传入data时，TryLoad通过out data返回文件数据；message接收失败原因或备份提示。
        // TryLoad不会修改玩家；读取失败时显示原因，并结束本次协程。
        // 休息和死亡传入刚采集的进度，不能重新读旧文件而丢掉尚未自动保存的物品操作。
        string message = string.Empty;
        if (data == null && !SaveFile.TryLoad(out data, out message))
        {
            ShowLoadFailure(message);
            yield break;
        }
        // 场景被删除或没有加入构建列表时无法加载；在卸载当前场景之前给出原因。
        if (!Application.CanStreamedLevelBeLoaded(data.player.scenePath))
        {
            ShowLoadFailure("无法加载存档场景：" + data.player.scenePath + "。请检查场景是否存在并已加入构建列表。");
            yield break;
        }
        // 后面的TryRestore也会通过out message写入结果，先单独保存备份提示，避免被空成功说明覆盖。
        string backupMessage = message;
        messageText.text = "正在加载场景……";
        // 本对象和菜单保留；OnSceneLoaded取得新玩家，场景中的重复协调对象会在Awake删除。
        // data.player.scenePath是存档中的场景路径；LoadSceneAsync开始加载该场景，默认替换当前场景，并返回代表这次加载任务的AsyncOperation对象。
        // yield return把这个加载任务交给Unity，让当前LoadGame协程等待；任务完成后，Unity才从下一行继续执行这个协程。
        // 场景加载可能经过多帧；这里等的是加载完成，下面的yield return null才是再等到下一帧。
        yield return SceneManager.LoadSceneAsync(data.player.scenePath);
        // sceneLoaded早于Start；这里再等一帧，让新场景的StateManager设置初始HP、GameManager准备初始装备。
        // 这两个Start目前都是同步方法，执行耗时会延长当前帧，Unity会执行完它们再进入下一帧，之后才继续下面的恢复。
        // 如果以后初始化改成异步或分多帧执行，就不能只等一帧，需要等待初始化真正完成。
        yield return null;
        InventoryManager inventory = _player.inventoryManager;
        // 初始装备登记成功后，背包才有恢复手部模型需要的武器工厂；失败时直接提示配置问题。
        if (!inventory.EquipmentInitialized)
        {
            ShowLoadFailure("玩家初始装备准备失败，请检查GameManager的装备与武器资源配置。");
            yield break;
        }
        messageText.text = "正在恢复进度……";
        // 先恢复真实库存、装备、两栏绑定及手部模型；失败就停在菜单，后面的恢复方法不会执行。
        if (!InventorySave.TryRestore(inventory, data, catalog, out message))
        {
            ShowLoadFailure(message);
            yield break;
        }
        // 背包恢复成功后，再恢复玩家的刚体位置、模型朝向和生命值。
        PlayerSave.Restore(_player, data);
        // 隐藏已经拾取的预放置物品，恢复宝箱打开和拉杆已拉动的状态，并关闭它们的重复交互。
        inventory.PickupSave.Restore(data);
        inventory.ChestSave.Restore(data);
        RestoreActivatedLevers(data);
        // 最后重新生成仍在地面的玩家丢弃物；物品定义找不到时停止，不能跳过后进入游戏。
        if (!inventory.DropSave.TryRestore(inventory, data, catalog, out message))
        {
            ShowLoadFailure(message);
            yield break;
        }
        // 全部恢复成功后才保留这份记录，后续自动保存继续更新它，不丢掉里面已有的检查点数据。
        CurrentData = data;
        // 休息或死亡已经恢复完成，重新保存实际玩家状态；文件失败仍由原保存提示处理。
        if (_reloadData != null)
        {
            EnterGame();
            RequestSave();
            yield break;
        }
        // 没有备份提示说明这次使用正式档，直接恢复玩家操作。
        if (string.IsNullOrEmpty(backupMessage)) EnterGame();
        else
        {
            // 使用备份可能回到较早的进度，先保持暂停，让玩家看完提示并再次点击确认。
            // ContinueGame看到这个标记后只调用EnterGame，不重复执行LoadGame。
            _waitingForConfirmation = true;
            messageText.text = backupMessage;
            continueButtonText.text = "确认并进入游戏";
            continueButton.interactable = true;
            continueButton.Select();
        }
    }

    /// <summary>读取或恢复失败时显示原因并保持暂停；继续游戏重试文件，休息或死亡重试已保留的进度，都会重新加载场景。</summary>
    private void ShowLoadFailure(string message)
    {
        // 这里只显示错误并开放重试按钮，不恢复时间、普通输入，也不允许自动保存。
        // 较早的恢复步骤可能已经执行；重试会重载全新场景，不在这份部分恢复的场景继续追加物品。
        messageText.text = "恢复进度失败：" + message;
        continueButtonText.text = "重试恢复";
        continueButton.interactable = true;
        continueButton.Select();
    }

    /// <summary>没有存档、正常恢复成功或玩家确认备份提示后调用；清除菜单期间的输入，恢复普通输入、时间和鼠标，再允许后续自动保存。</summary>
    private void EnterGame()
    {
        _waitingForConfirmation = false;
        _reloadData = null;
        menu.SetActive(false);
        // 清除菜单按钮的焦点，避免继续保留已经隐藏的按钮作为手柄提交对象。
        EventSystem.current.SetSelectedGameObject(null);
        // 先清除菜单期间的旧输入和位移，再恢复普通输入，防止确认菜单的同一帧执行玩家操作。
        _player.actorController.ResetGameplayForInventory();
        _player.actorController.PI.inputEnabled = _inputEnabledBeforeMenu;
        // 恢复显示菜单前记住的时间和鼠标状态，不把时间缩放固定写成1。
        Time.timeScale = _timeScaleBeforeMenu;
        Cursor.lockState = _cursorLockBeforeMenu;
        Cursor.visible = _cursorVisibleBeforeMenu;
        // 只有新游戏启动或整套恢复完成并进入游戏后，自动保存才可以使用当前状态。
        _hasEnteredGame = true;
        GrantKnightArmor();
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;
    }

    /// <summary>新游戏及未领过护甲的旧存档各发放一次；装备或丢弃后读档不会重新发放。</summary>
    private void GrantKnightArmor()
    {
        if (CurrentData.receivedKnightArmor) return;
        foreach (var item in catalog.items)
        {
            if (item is not EquipmentData armor || armor.armorKit is not ("K21" or "K22" or "K23" or "K24")) continue;
            if (_inventory.GetItemCount(armor) == 0 && _inventory.GetEquipped(armor.compatibleSlots[0]) != armor &&
                _inventory.AddItem(armor, 1) != 1) return;
        }
        CurrentData.receivedKnightArmor = true;
        RequestSave();
    }

    /// <summary>库存变化、绑定变化、新游戏启动、拉杆完成或检查点休息时调用；只登记需要保存，等整个玩法操作返回后再统一采集，不在本方法中写文件。</summary>
    public void RequestSave()
    {
        if (CanSave) _saveRequested = true;
    }

    /// <summary>检查点交互调用；记录固定复活位置、恢复满血，再采集当前进度并重载场景刷新敌人，玩家仍在休息时的位置。</summary>
    public void RestAtCheckpoint(Transform spawnPoint)
    {
        // 继续菜单、读档或玩家已经零血时不能休息；沿用现有保存许可，不把休息当作死亡复活入口。
        if (!CanSave) return;
        // 记录复活点在哪个场景，将来死亡复活时加载这个场景。
        CurrentData.checkpoint.scenePath = spawnPoint.gameObject.scene.path;
        // 记录复活点的世界坐标，将来死亡复活时把玩家放到这里。
        CurrentData.checkpoint.position = spawnPoint.position;
        // 记录复活点的世界朝向，将来死亡复活时让玩家朝这个方向。
        CurrentData.checkpoint.rotation = spawnPoint.rotation;
        _player.stateManager.HP = _player.stateManager.MaxHP;
        _player.stateManager.RestoreFullStamina();
        // 先保留玩家实际站立位置和全部物品进度，再重载场景；休息不会把玩家传送到RespawnPoint。
        CaptureCurrentData();
        StartCoroutine(ReloadCurrentGame(false));
    }

    /// <summary>ActorManager.Die只在玩家死亡时调用；保留物品和场景进度，把玩家记录改成检查点或初始出生位置，再等待并重载场景复活。</summary>
    public void Respawn()
    {
        // _hasEnteredGame为true表示玩家已经进入游戏，可以使用当前玩家的完整进度。
        // 初始化、显示继续菜单或正在重载场景时，这个值为false，本方法直接返回，不启动复活流程。
        if (!_hasEnteredGame) return;

        // 把死亡这一刻的玩家状态、库存、装备、快捷绑定和地面物品记录更新到CurrentData。
        // 这里使用当前实际进度，不读取较早的存档文件，因此刚获得或消耗的物品也会保留。
        // 此时采集到的玩家HP是0，下面会把存档中的HP改为复活后的满血。
        CaptureCurrentData();

        // 检查点场景路径为空，表示玩家还没有在任何检查点休息过。
        // ?:是条件运算符：条件成立时取?后面的_sceneSpawnPoint，否则取:后面的CurrentData.checkpoint。
        // _sceneSpawnPoint是场景原始出生位置；CurrentData.checkpoint是最近休息的检查点。
        CheckpointSaveData point = string.IsNullOrEmpty(CurrentData.checkpoint.scenePath)
            ? _sceneSpawnPoint : CurrentData.checkpoint;

        // 把复活目标写入player记录，后面的加载流程会读取这三个值来恢复玩家。
        // 记录复活时要加载的场景。
        CurrentData.player.scenePath = point.scenePath;
        // 记录复活后玩家根物体的世界位置。
        CurrentData.player.position = point.position;
        // 记录复活后玩家模型面向的方向。
        CurrentData.player.rotation = point.rotation;
        // 把记录中的生命值设为最大生命值，让新场景中的玩家满血复活。
        // 这里修改的是CurrentData里的数据，不是旧场景中玩家的HP；旧玩家仍然零血，继续播放死亡动画。
        CurrentData.player.hp = _player.stateManager.MaxHP;

        // 启动负责重载场景的协程；true传给afterDeath，表示这次是死亡复活，需要先等待3秒。
        // 协程随后重载目标场景、恢复刚才记录的进度，并让敌人在出生位置重新出现。
        StartCoroutine(ReloadCurrentGame(true));
    }

    /// <summary>休息和死亡复活共用；保留完整进度，死亡时等待3秒，再暂停世界并交给已有LoadGame恢复，新场景里的敌人重新出生，恢复成功后自动保存。</summary>
    private IEnumerator ReloadCurrentGame(bool afterDeath)
    {
        _reloadData = CurrentData;
        _hasEnteredGame = false;
        _saveRequested = false;
        _statusHideTime = 0;
        // 后续用这份内存数据恢复，不重新读取旧文件；恢复成功后由原自动保存写入一次。
        // 如果玩家在等待或加载期间退出，OnApplicationQuit会直接保存这份完整记录。
        if (afterDeath) yield return new WaitForSecondsRealtime(3f);
        Time.timeScale = 0;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        menu.SetActive(true);
        // yield return等待整个LoadGame完成；加载失败时保留_reloadData，按钮重试同一份进度。
        yield return LoadGame(_reloadData);
    }

    /// <summary>拉杆Player Script完成后调用；把完整固定编号加入当前存档并请求自动保存，同一编号重复回调时不重复加入。</summary>
    public void RecordActivatedLever(EventCasterManager lever)
    {
        string id = lever.LeverSaveKey;
        if (string.IsNullOrEmpty(id) || CurrentData.activatedLeverIds.Contains(id)) return;
        CurrentData.activatedLeverIds.Add(id);
        // 拉杆没有改变库存，因此在这里主动请求保存，不能依赖库存变化事件。
        RequestSave();
    }

    /// <summary>LoadGame恢复地面进度时调用；关闭已记录拉杆的交互，并直接恢复拉动后的外观，未记录的拉杆保持场景原样。</summary>
    private void RestoreActivatedLevers(SaveData data)
    {
        EventCasterManager[] events = Object.FindObjectsByType<EventCasterManager>(FindObjectsInactive.Include);
        foreach (EventCasterManager lever in events)
        {
            if (lever.EventName != "LeverUp" || !data.activatedLeverIds.Contains(lever.LeverSaveKey)) continue;
            lever.Active = false;
            lever.GetComponentInParent<InteractiveObjectController>().RestoreActivatedLever();
        }
    }

    /// <summary>主栏或随身包绑定事件调用；两个参数只说明哪个绑定发生变化，保存仍采集两栏和其他全部记录。</summary>
    private void HandleBindingChanged(QuickUseBarType barType, int index)
    {
        RequestSave();
    }

    /// <summary>Unity每帧在Update之后调用；结束成功提示，并在收到保存请求或位置保存到期时启动一次保存协程。</summary>
    private void LateUpdate()
    {
        // 保存成功后，SaveAfterFrame会把_statusHideTime设为当前时间加0.75秒。
        // _statusHideTime大于0表示已经安排隐藏提示；当前时间达到这个值时，就清除提示文字。
        // Time.unscaledTime不受Time.timeScale影响，所以打开背包暂停游戏时，提示也能按时消失。
        if (_statusHideTime > 0 && Time.unscaledTime >= _statusHideTime)
        {
            saveStatusText.text = string.Empty;
            // 清除隐藏时间，后续帧不再重复执行这次清理。
            _statusHideTime = 0;
        }
        // 尚未进入游戏、初始装备没有准备好或玩家已经零血时，CanSave为false，本帧不开始保存。
        // 已经启动保存协程时，_saveInProgress为true，本帧也不再启动第二个保存协程。
        if (!CanSave || _saveInProgress) return;
        // 背包暂停期间仍处理物品操作请求；没有操作时，只有世界在运行才定期更新位置。
        // ||表示满足以下任意一种情况就开始保存：
        // 1. _saveRequested为true：物品操作、拉杆完成或检查点休息等流程请求了保存，游戏暂停时也可以执行。
        // 2. Time.timeScale大于0，而且已经到达_nextPositionSaveTime：世界正在运行，定期保存时间已到。
        // StartCoroutine启动SaveAfterFrame；协程先显示提示，等下一帧再采集数据和写文件。
        if (_saveRequested || (Time.timeScale > 0 && Time.unscaledTime >= _nextPositionSaveTime))
            StartCoroutine(SaveAfterFrame());
    }

    /// <summary>LateUpdate启动本协程；先显示提示并在主线程完成快速采集与序列化，再将耗时的磁盘读写放到后台线程执行，避免自动存档卡顿主画面。</summary>
    private IEnumerator SaveAfterFrame()
    {
        _saveInProgress = true;
        _statusHideTime = 0;
        saveStatusText.color = Color.white;
        saveStatusText.text = "正在保存……";
        // 设置text只是修改文字内容，屏幕还没有立即绘制；先等待一帧，让玩家有机会看到“正在保存……”，再采集和写文件。
        // yield return null让本协程暂停到下一帧，再从下一行继续；timeScale为0时也会继续。
        yield return null;
        // 等待期间可能已经开始死亡复活或休息重载，此时不能采集旧场景的临时状态。
        if (!CanSave)
        {
            saveStatusText.text = string.Empty;
            _saveInProgress = false;
            yield break;
        }

        // 在主线程快速采集当前数据并转为 JSON 字节数组（纯内存操作，耗时极短），清除本次保存请求并推进下次定期保存时间。
        _saveRequested = false;
        CaptureCurrentData();
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;

        if (!SaveFile.TryPrepareSavePayload(
                CurrentData,
                out byte[] payloadBytes,
                out string directoryPath,
                out string tempPath,
                out string savePath,
                out string backupPath,
                out string message))
        {
            saveStatusText.color = new Color(1f, 0.45f, 0.35f);
            saveStatusText.text = message;
            Debug.LogError(message, this);
            _saveInProgress = false;
            yield break;
        }

        // 第 1 段后台磁盘 I/O：读取现有正式档文本，避免同步读盘阻塞游戏主线程。
        Task<(bool hasSave, string existingJson)> readTask = Task.Run(() =>
        {
            SaveFile.ReadExistingTextForBackup(savePath, out bool hasSave, out string existingJson);
            return (hasSave, existingJson);
        });
        _activeSaveIoTask = readTask;
        while (!readTask.IsCompleted)
            yield return null;

        // 回到主线程用 JsonUtility 校验旧档是否可作为备份（主线程安全且纯内存操作）。
        var readResult = readTask.Result;
        if (!SaveFile.TryCheckBackupEligibilityOnMainThread(readResult.existingJson, out bool backupCurrent, out message))
        {
            saveStatusText.color = new Color(1f, 0.45f, 0.35f);
            saveStatusText.text = message;
            Debug.LogError(message, this);
            _activeSaveIoTask = null;
            _saveInProgress = false;
            yield break;
        }

        // 第 2 段后台磁盘 I/O：写临时文件、强制刷盘并原子替换正式档与备份，彻底避免 14ms 级主线程掉帧。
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
            // 文件已经写入成功，保留提示0.75秒让玩家看得到，然后由LateUpdate清除。
            _statusHideTime = Time.unscaledTime + 0.75f;
        else
        {
            saveStatusText.color = new Color(1f, 0.45f, 0.35f);
            saveStatusText.text = writeResult.msg;
            Debug.LogError(writeResult.msg, this);
        }

        _saveInProgress = false;
    }

    /// <summary>保存协程或正常退出调用；采集同一时刻的玩家、库存和全部地面记录，再调用文件类；成功返回true，失败由message说明。</summary>
    private bool SaveNow(out string message)
    {
        // 这次采集包括等待期间已经完成的所有修改，已有请求一并清除；本方法同步执行，不在采集与写入之间等待。
        _saveRequested = false;
        CaptureCurrentData();
        // 拉杆编号与检查点已由RecordActivatedLever和RestAtCheckpoint直接更新到CurrentData，保存时保留这些记录。
        // 无论保存成功还是文件失败，都等下一次操作或保存间隔再尝试，避免失败时每帧写文件。
        _nextPositionSaveTime = Time.unscaledTime + positionSaveInterval;
        return SaveFile.TrySave(CurrentData, out message);
    }

    /// <summary>正常保存、休息和死亡时调用；采集玩家、背包及全部物品进度，保留已直接登记的检查点和拉杆，不写文件。</summary>
    private void CaptureCurrentData()
    {
        PlayerSave.Capture(_player, CurrentData);
        InventorySave.Capture(_inventory, CurrentData);
        _inventory.PickupSave.Capture(CurrentData);
        _inventory.ChestSave.Capture(CurrentData);
        _inventory.DropSave.Capture(CurrentData);
    }

    /// <summary>正常退出或停止Play时同步保存；先等待正在进行的后台写盘完成，再按原规则同步兜底写入。</summary>
    private void OnApplicationQuit()
    {
        if (_activeSaveIoTask != null && !_activeSaveIoTask.IsCompleted)
        {
            try { _activeSaveIoTask.Wait(3000); }
            catch { /* 后台任务若发生异常已在协程中记录，退出流程继续执行下方同步兜底保存。 */ }
        }
        if (_reloadData != null)
        {
            // 不再读取旧尸体或半恢复的场景；死亡时这份记录已经指向满血复活位置。
            if (!SaveFile.TrySave(_reloadData, out string reloadMessage)) Debug.LogError(reloadMessage, this);
            return;
        }
        if (!CanSave) return;
        if (!SaveNow(out string message))
        {
            saveStatusText.text = message;
            Debug.LogError(message, this);
        }
    }

    /// <summary>更换场景玩家或销毁真正的协调实例前调用；首次尚无背包或旧背包已随场景销毁时无需取消。</summary>
    private void UnsubscribeInventory()
    {
        if (_inventory == null) return;
        _inventory.OnInventoryChanged -= RequestSave;
        _inventory.OnActiveHandChanged -= RequestSave;
        _inventory.OnQuickbarChanged -= HandleBindingChanged;
    }

    /// <summary>Unity销毁真正的协调实例时取消场景监听并恢复时间与鼠标；场景重载产生的重复对象不执行这些清理。</summary>
    private void OnDestroy()
    {
        // 重载时被删除的新对象不是Instance，不能替原对象取消监听，也不能提前解除暂停。
        if (Instance != this) return;
        UnsubscribeInventory();
        // 真正的协调对象销毁后，场景事件不再调用它，避免继续保留已销毁对象的回调。
        SceneManager.sceneLoaded -= OnSceneLoaded;
        // 停止Play或销毁协调对象时也恢复时间和鼠标，避免菜单留下的暂停状态继续影响运行。
        Time.timeScale = _timeScaleBeforeMenu;
        Cursor.lockState = _cursorLockBeforeMenu;
        Cursor.visible = _cursorVisibleBeforeMenu;
        Instance = null;
    }
}
