# SAVE-2：JSON文件读写与备份

## 先看本批新增方法的调用关系

源码：[SaveFile.cs](../../../Assets/Scripts/Save/SaveFile.cs)。本批新增四个普通方法；SaveFile是静态普通类，不挂在物体上，没有Update或其他Unity回调。

```text
后续保存协调脚本【尚未接入】
→ SaveFile.TrySave(data, out message)
  → ValidateData：检查传入数据的基本格式
  → TryRead：检查已有正式档能否留作备份
    → ValidateData
  → JsonUtility.ToJson：转换为JSON
  → 写save.json.tmp，Flush(true)，关闭文件
  → 正式档存在：File.Replace，格式正常的旧档留作save.json.bak
    正式档不存在：File.Move，临时文件成为正式档

后续继续游戏入口【尚未接入】
→ SaveFile.TryLoad(out data, out message)
  → TryRead正式档 → JsonUtility.FromJsonOverwrite → ValidateData
  → 正式档读取失败：TryRead备份 → ValidateData
  → 返回数据与读取结果；没有立即修改库存、装备或场景
```

当前没有正式游戏调用方。启动或退出Play不会自动执行这两个公开方法；自动保存接入在SAVE-5，本批只完成可以被调用的文件读写入口。

## 1. TrySave → ValidateData：保存前检查文件需要的记录

调用方传入已经采集完整的SaveData。TrySave先调用ValidateData检查版本1、主要记录存在、主栏五格与随身包六格。

这里检查文件结构，不负责查询ItemCatalog或检查装备部位、库存堆叠规则。真实背包采集与恢复还没接入；物品编号、数量及资源是否可恢复由后续对应入口检查。

检查失败直接返回false，message说明原因，不开始写文件。检查通过也不会修改传入的SaveData。

## 2. TrySave → TryRead：决定是否替换旧备份

正式档存在时，TrySave先调用TryRead读取它，只判断旧文件格式是否正常，不恢复到游戏。

- 正式档格式正常：替换时把旧正式档写成备份，留下上一份进度。
- 正式档损坏：替换正式档时不覆盖已有备份，防止把坏文件复制到备份上。
- 正式档版本不支持：TryRead抛出NotSupportedException，TrySave捕获后返回失败，不覆盖该文件。

这样，TryLoad从备份成功恢复后，下一次保存也不会把损坏的正式档盖到健康备份上。

## 3. TrySave：写完临时文件，再替换正式档

JsonUtility.ToJson把SaveData转成JSON，UTF8编码转换成字节。文件放在Application.persistentDataPath，TrySave会先确保这个目录存在。

FileStream只写save.json.tmp，不一开始就覆盖save.json。Flush(true)请求把缓冲数据写入磁盘；using结束时关闭文件，之后才调用File.Replace或File.Move。

| 文件 | 用途 |
| --- | --- |
| save.json | 正式存档 |
| save.json.bak | 上一份格式正常的正式档；第一次保存还没有备份 |
| save.json.tmp | 尚未提交的临时文件，不作为读档来源 |

写入或替换失败时返回false和message，不改用删除正式档后复制的方式重试。临时文件可能留下，下次保存覆盖它；TryLoad不读取它。这里改善写入中断时的恢复能力，不承诺所有硬件故障下都不丢数据。

## 4. TryLoad → TryRead：正式档失败后尝试备份

两个文件都不存在时返回false，data为null，message为“没有存档文件”。后续启动入口根据这个结果安排新游戏，本批不自动创建新游戏或空存档。

正式档读取成功时返回true和SaveData，message为空。正式档缺失、无法读取、JSON错误或主要字段缺失时，TryLoad尝试备份。

备份读取成功也返回true，但message明确说明使用了较早备份，包含正式档失败原因。调用方需要显示这条说明，不能把true理解为“一定读到了最新正式档”。两个文件都失败时返回false和两个失败原因，data保持null。

遇到非0且非1的版本时，TryRead抛出的NotSupportedException由TryLoad捕获并停止读取，不继续退回旧备份。避免旧程序把另一个版本的进度当作坏文件，再用旧备份覆盖它。

## 5. TryRead → ValidateData：避免缺字段的文件被当成空背包

TryRead先创建SaveData，再把版本设为0、必要记录设为null。FromJsonOverwrite只写入JSON里出现的字段，未出现的字段保持这些标记。

因此只有`{"version":1}`的文件仍会留下空记录，ValidateData拒绝它；缺少版本时version仍为0，也会被拒绝。不能直接保留SaveData默认创建的空列表，否则缺字段的文件可能被误认为完整的空背包。

读取或解析失败返回false，且data为null；只有格式检查成功才把loaded交给data。TryLoad只返回普通数据，真正改变人物和库存的恢复方法在SAVE-3之后接入。

## 阅读顺序与当前限制

先读TrySave与ValidateData，再读TryRead，最后读TryLoad。重点看每个方法返回bool表示什么，以及out参数带回的数据或说明。

这批同步执行，调用方必须顺序调用，不同时执行多个写入。当前没有异步任务、自动保存队列、菜单按钮、调试组件或场景改动；实时自动保存的频率和性能在SAVE-5接入时处理。

## 本批验证范围

独立Unity引用编译通过；静态核对文件路径、临时写入与关闭顺序、替换与备份分支、错误返回、版本拒绝及新增方法的调用关系。没有新增或运行功能测试，没有进入Unity Play，没有创建或改写实际存档文件。

本批不需要用户配置Hierarchy或测试按键。文件读写的实际运行、损坏档备份恢复与目标平台的替换行为仍待验证；SAVE-3再接真实背包数据。
