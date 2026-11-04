# SAVE-5b：继续游戏入口

## 先看本批新增方法的调用关系

本批新增[SaveGameManager.cs](../../../Assets/Scripts/Save/SaveGameManager.cs)。下面只展开本批的方法，之前的恢复方法保留名称，不重复讲旧代码。

### 第一次启动

```text
Unity调用Awake
→ 登记唯一实例，DontDestroyOnLoad保留协调对象和界面
→ 暂停时间，显示鼠标和继续界面
→ 登记sceneLoaded回调OnSceneLoaded
→ 登记按钮onClick回调ContinueGame

Unity完成场景的Awake后执行sceneLoaded事件
→ OnSceneLoaded
  → 取得当前场景玩家，关闭普通输入，清除旧操作

Unity调用协程Start
→ yield return null，等这一场景的Start全部完成
→ 没有正式档也没有备份：创建CurrentData → EnterGame → RequestSave
→ 存在任一存档文件：显示继续按钮，等待玩家操作
```

### 点击继续、恢复与确认

```text
按钮onClick执行ContinueGame
→ StartCoroutine(LoadGame(_reloadData))
  → 普通继续时_reloadData为空，原SaveFile.TryLoad读取文件
  → 检查存档场景能否加载
  → SceneManager.LoadSceneAsync重载目标场景
    → sceneLoaded事件执行OnSceneLoaded，换成新玩家并关闭普通输入
  → 再等一帧，让新场景的Start完成
  → 原InventorySave.TryRestore
  → 原PlayerSave.Restore
  → 原PickupSave.Restore、ChestSave.Restore、RestoreActivatedLevers、DropSave.TryRestore
  → 全部成功后保留CurrentData
  → 正式档恢复成功：EnterGame
  → 使用备份：显示提示，等待玩家再次点击
    → ContinueGame → EnterGame，不重复读取或恢复

读取、场景检查、装备初始化或恢复失败
→ ShowLoadFailure
  → 显示具体原因，保持暂停，按钮改为“重试恢复”
→ 再次点击ContinueGame：普通继续重新读文件；休息或死亡失败则复用_reloadData，均重载全新场景
```

Awake、Start、OnDestroy是Unity生命周期回调。OnSceneLoaded是登记给Unity场景事件的回调，不是每帧执行。ContinueGame、ShowLoadFailure与EnterGame是普通方法；LoadGame是由StartCoroutine启动的协程。

## 1. Awake → OnSceneLoaded：菜单暂停与玩家初始化

调用关系：Unity调用Awake → 登记场景事件；Unity执行sceneLoaded事件 → OnSceneLoaded。

阅读[SaveGameManager.Awake与OnSceneLoaded](../../../Assets/Scripts/Save/SaveGameManager.cs)。Awake先登记Instance，并用DontDestroyOnLoad保留独立根物体。协调对象和继续界面一起保留，重载场景后仍能执行同一条恢复协程。

重新加载SampleScene时，场景里也会创建SaveGameManager。新对象在Awake发现已有Instance，就删除自己，保留原协调对象。GameManager不跟随它保留，仍由新场景重新建立玩家和初始装备。

```csharp
SceneManager.sceneLoaded += OnSceneLoaded;
continueButton.onClick.AddListener(ContinueGame);
```

两行只登记回调，不会立即调用方法。场景加载完成时Unity执行OnSceneLoaded；鼠标点击按钮或手柄提交按钮时，按钮执行ContinueGame。

OnSceneLoaded发生在场景Awake之后、Start之前。这时ActorManager已经把角色、输入和背包关联好，可以通过新GameManager找到新玩家。方法保存玩家原来的inputEnabled，关闭普通输入，再复用ResetGameplayForInventory清除动作、方向与快照。

这里保持角色组件启用：现有初始装备登记要求角色控制器处于启用状态。如果禁用控制器，GameManager.Start中的装备初始化就会失败。世界通过timeScale=0暂停，菜单期间普通操作通过inputEnabled=false关闭；按钮仍由EventSystem接收鼠标和手柄输入。

## 2. Start → EnterGame：没有存档时沿用原启动流程

调用关系：Unity启动协程Start → 等一帧 → 检查文件；没有文件 → EnterGame。

阅读[SaveGameManager.Start](../../../Assets/Scripts/Save/SaveGameManager.cs)。yield return null等待下一帧，让StateManager.Start和GameManager.Start执行完；它不依赖游戏时间，所以timeScale=0时也能继续。

没有正式档也没有备份时，CurrentData使用新的SaveData，EnterGame隐藏菜单并恢复操作。随后RequestSave请求原自动保存，不把“没有存档”显示成损坏错误。

存在正式档或备份时，Start显示继续按钮，并通过Select让EventSystem把焦点交给它；鼠标可以点击，手柄可以提交。文件是否可读仍由点击后的SaveFile.TryLoad判断，不能只凭文件存在就宣称恢复成功。

## 3. ContinueGame → LoadGame：读取和等待新场景

调用关系：按钮执行ContinueGame → StartCoroutine启动LoadGame → 原TryLoad → LoadSceneAsync。

阅读[SaveGameManager.ContinueGame与LoadGame](../../../Assets/Scripts/Save/SaveGameManager.cs)。加载期间把按钮设为不可点击，避免连续点击开启多次加载，不再维护另一份加载开关。

TryLoad沿用上一批文件规则：正式档正常就返回数据；正式档不可读时尝试备份，成功结果的message仍带备份提示；未知版本或两个文件都失败则停止。协调入口把备份提示暂存在backupMessage，避免后面的恢复方法通过out message覆盖它。

Application.CanStreamedLevelBeLoaded检查存档中的场景路径是否可以加载。场景被删除或没有加入构建列表时，在卸载当前场景前显示原因。

LoadSceneAsync默认使用Single模式，重新加载同一个场景也会建立全新的场景物体。原协调对象保持存在，sceneLoaded回调重新取得玩家。协程等加载完成后再等一帧，保证新玩家的Start已经执行，不让恢复的HP被StateManager.Start覆盖。

初始装备登记失败时，EquipmentInitialized仍为false，LoadGame明确显示配置错误，不继续调用依赖武器工厂的背包恢复。这里没有反复等待或增加逐层初始化检查。

## 4. LoadGame → 原恢复方法：按顺序应用记录

调用关系：LoadGame等待初始化完成 → 调用既有恢复方法 → 成功后EnterGame或等待备份确认。

阅读LoadGame的后半段即可，本批没有改写这些方法：

1. InventorySave.TryRestore恢复库存、装备、模型与绑定；失败就停止。
2. PlayerSave.Restore恢复位置、模型朝向和HP。
3. PickupSave.Restore隐藏已经拾取的预放置物品。
4. ChestSave.Restore显示已经打开的宝箱并关闭交互。
5. RestoreActivatedLevers恢复已记录拉杆的外观并关闭交互。
6. DropSave.TryRestore恢复当前场景未拾回的动态掉落；失败就停止。

全部成功后，CurrentData保留读取的同一份SaveData，方便SAVE-5c继续更新它，并保留已有检查点数据。本批没有调用任何Capture或TrySave。

使用正式档时直接EnterGame。使用备份时保持暂停，显示原TryLoad返回的提示，按钮改成“确认并进入游戏”。_waitingForConfirmation让下一次ContinueGame只调用EnterGame，不再生成地面物品。

## 5. 失败 → ShowLoadFailure；完成 → EnterGame

调用关系：LoadGame失败 → ShowLoadFailure；正常启动、恢复成功或备份确认 → EnterGame。

ShowLoadFailure显示具体原因，把按钮改成重试，保留暂停和关闭普通输入的状态。CanSave在启动和恢复期间为false，由EnterGame设置的_hasEnteredGame、装备初始化结果和HP共同决定。自动保存必须检查它，失败过程中不能采集半份恢复结果后覆盖文件。

这里没有整场景回滚。例如地面物品编号缺失时，前面的背包和玩家可能已经恢复，但玩家仍停留在提示界面，不能继续操作，也没有写文件。修正配置后重试会重新加载全新场景，普通继续从文件恢复，休息或死亡重试保留的内存进度；不在同一场景重复追加掉落物。

EnterGame隐藏界面、清除EventSystem选中对象和菜单期间的输入，再恢复原来的普通输入开关、时间缩放与鼠标状态，最后允许后续保存。备份确认和普通成功共用这个方法。

OnDestroy只由真正的协调实例取消sceneLoaded监听，并恢复时间与鼠标；重载产生的重复对象不清理原实例的状态。

## 场景配置与验证范围

[SampleScene](../../../Assets/UnityDefaults/Scenes/SampleScene.unity)新增独立SaveGameManager根物体及其ContinueGameCanvas。Inspector已配置ItemCatalog、提示文字、继续按钮和按钮文字，不需要手动连线。

界面复用现有UGUI、EventSystem和NotoSansSC SDF中文字体；Canvas覆盖游戏画面，文字关闭富文本解释，按钮兼容鼠标点击和已有手柄Submit。SampleScene已经在构建列表中，没有增加标题场景或关卡切换框架。

原批次交付记录及当前运行结果统一见[阶段任务](../开发/存档系统_阶段开发任务.md#当前进度)。原始编译记录不能代替后续Unity运行反馈。

[SAVE-5c](存档系统_SAVE-5c_分节学习.md)已接自动保存，[SAVE-6b](存档系统_SAVE-6b_分节学习.md)已让休息与死亡共用LoadGame。LoadGame本身不写文件，休息和死亡恢复成功后会请求自动保存。正常继续、备份提示及其他专项的当前验证结果统一见阶段任务。
