# TB_ForgottenSewers 素材研究与场景替换参考

研究日期：2026-10-27。模板：[NatureManufacture素材研究与场景替换参考](NatureManufacture素材研究与场景替换参考.md)。沿用其 11 节和 5 个附录，不复制模板中的旧场景结论。

**证据约定**：“实测”为项目文件/Unity 配置；“观察”为实际渲染图册/演示视点；“建议”为选材判断；“待验证”为未完成的运行或硬件测试。尺寸顺序统一 X宽 × Y高 × Z深，单位为 Unity 米，保持导入根变换；范围包含记录到的网格，不能直接当通行净空。


## 1. 选材结论与阅读入口

适合下城区下水道、地下墓穴连接段与排水口；完整 FP 模块和分块墙拱能维持地下通路结构。它没有合适的地上教堂外观候选，不用于替代教堂主体。

| 评估项 | 结论 |
| --- | --- |
| 优点 | 拱顶隧道、破损墙端、管线、阀门、格栅、井口、碎砖和成组房间完整；FP/TD 版本用途可分开审查。 |
| 限制 | 源材质以 Standard 和包内水体 ShaderGraph 为主，当前 URP 适配要单独验证；预览中临时转换后的砖石偏红、管道锈红，与地上灰石要控制使用边界。全包无 LODGroup，长隧道组合尺寸很大；完整模块可能包含重复墙段与碰撞。 |
| 与项目匹配度（建议） | 下城区地下区域：高；墓园地下支线：中高；教堂外立面与地上城区：低。 |

- [01_预制体逐项图鉴.md](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/01_%E9%A2%84%E5%88%B6%E4%BD%93%E9%80%90%E9%A1%B9%E5%9B%BE%E9%89%B4.md)
- [02_材质与贴图依赖.md](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/02_%E6%9D%90%E8%B4%A8%E4%B8%8E%E8%B4%B4%E5%9B%BE%E4%BE%9D%E8%B5%96.md)
- [03_模型与辅助资源.md](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/03_%E6%A8%A1%E5%9E%8B%E4%B8%8E%E8%BE%85%E5%8A%A9%E8%B5%84%E6%BA%90.md)
- [04_完整目录与覆盖核对.md](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/04_%E5%AE%8C%E6%95%B4%E7%9B%AE%E5%BD%95%E4%B8%8E%E8%A6%86%E7%9B%96%E6%A0%B8%E5%AF%B9.md)
- [05_场景使用与参考位置.md](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/05_%E5%9C%BA%E6%99%AF%E4%BD%BF%E7%94%A8%E4%B8%8E%E5%8F%82%E8%80%83%E4%BD%8D%E7%BD%AE.md)


## 2. 完整范围与目录组织

研究根目录：`Assets/ThirdParty/TB_ForgottenSewers`。共 670 个文件，其中内容文件 325，`.meta` 345。Prefab、FBX、材质不是可相加的独立摆件数：Prefab 可能嵌套重复模型；FBX 包含辅助/动画源。

| 类型/扩展名 | 实际数量 |
| --- | --- |
| .asset | 3 |
| .cs | 1 |
| .exr | 2 |
| .fbx | 102 |
| .mat | 17 |
| .png | 44 |
| .prefab | 146 |
| .shadergraph | 4 |
| .txt | 1 |
| .unity | 3 |
| .unitypackage | 2 |

| Prefab 目录 | 数量 |
| --- | --- |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Decals | 10 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Modules | 12 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Props | 26 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Props/Pipes | 32 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures_FirstPerson | 9 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures_TopDown | 32 |
| Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures__Generic | 25 |

可直接选用的是经过碰撞、尺度和管线检查的 Prefab；模型/材质/贴图是配套依赖；Scenes、Tuto、相机/光源/触发器为演示或辅助资源，不能全部当环境摆件。逐项分类见附录 01。


## 3. 建筑系统：具体可以替换什么

实际预览是厚砌砖石的拱形隧道、环形/方形水池、支撑柱、直角/弧形墙端、井孔盖及成组通道。TD 结构大多保留较低或切开的墙端供俯视观察；FP 结构保留顶盖/完整隧道，用于角色视角更稳妥。Module_01_FP 实测 40 × 19 × 34.704 米；不是 4 米小积木。环形井口、独立拱门和斜墙需按真实开口净空接合。

| 实际候选 | 尺寸 X×Y×Z / 米 | 碰撞体数 | 源路径 |
| --- | --- | --- | --- |
| Module_01_FP | 40.000 × 19.000 × 34.704 | 71 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Modules/Module_01_FP.prefab |
| Module_01_TD | 42.867 × 7.783 × 40.000 | 178 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Modules/Module_01_TD.prefab |
| Ring | 7.090 × 0.716 × 7.035 | 1 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Props/Ring.prefab |
| Arch | 6.106 × 5.300 × 1.579 | 1 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures__Generic/Arch.prefab |
| Stairs_Large | 4.187 × 1.146 × 2.551 | 3 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures__Generic/Stairs_Large.prefab |
| Tunnel_A.000 | 6.000 × 5.334 × 4.000 | 1 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures_FirstPerson/Tunnel_A.000.prefab |
| Tunnel_B.000 | 12.000 × 9.715 × 4.000 | 1 | Assets/ThirdParty/TB_ForgottenSewers/Prefabs/Structures_FirstPerson/Tunnel_B.000.prefab |



## 4. 墓葬与陈设：区分形态和组合

实际预览有弯折、T 形、双通、阀门、封口和各口径管线，金属格栅及弯折格栅、断顶/断柱、石堆、碎砖组合，带苔藓与污渍的薄片装饰。管口的真实洞口与可走通路是两回事，不能见孔就当玩家入口。未见完整宗教建筑、墓碑或礼拜堂套件。

同系列每个资源均在附录 01 独立列项；“共享源网格”组只证明源网格引用一致，不代表根比例、材质、排列和碰撞相同，组内差异有对照表。


## 5. 自然地表、植被与岩石

不是自然环境包。实看苔藓、真菌、有机污迹多是薄片/贴花载体，碎砖是结构残片；适合地下潮湿转角。Water/Waterfall 是水面和瀑布载体，静态图册不验证流动、深度、折射和接缝。预览中的红砖/锈铁色为当前临时转换和中性光下的观察，最终应在地下照明中复核。


## 6. 技术条件、依赖与实际限制

17 个源材质：Standard 10、Triplebrick/Water 3、TriplanarBlendWater 2、TriplanarBlend 1、Waterfall 1。目录包含 4 个 .shadergraph（虽然没有 .shader 文件），以及两个管线转换 .unitypackage。README 写 Built-in/ShaderGraph、Linear/Deferred 和导入 URP/HDRP 包；这是原包指导，不能直接把当前项目改成其旧管线设置。本轮没有导入这些包、没有改项目管线。动态水、瀑布、混合 Shader 在当前 URP 的完整表现待验证。无 LODGroup，复杂模块的三角形和材质槽详见逐项表；碰撞体存在也不代表转角没有重复或阻塞。

| 检查项 | 实测结果 |
| --- | --- |
| Prefab 总数 | 146 |
| 带 LODGroup 的 Prefab | 0 |
| 无任何 Collider 的 Prefab | 13 |
| Prefab 缺失脚本总数 | 0 |
| Prefab 空材质槽总数 | 0 |
| TerrainLayer | 0 |
| 局部 .shader 文件 | 0 |
| 局部 .shadergraph 文件 | 4 |

| 实际 Shader | 材质数 |
| --- | --- |
| Standard | 10 |
| Triplebrick/TriplanarBlendWater | 2 |
| Triplebrick/TriplanarBlend | 1 |
| Triplebrick/Water | 3 |
| Triplebrick/Waterfall | 1 |

统计是配置审计，不等于全包 Play 通过。粒子、动画、风、透明、水和硬件帧率必须在使用位置验证。脚本和依赖完整清单见附录 03/04。


## 7. 两个演示场景怎样使用

保留模板第七节标题，本包实际 3 个场景，全部读取。Demo_FP 原相机实际显示圆拱隧道口、湿石墙和台阶，可作为“入口—内凹隧道—转折”的尺度参考；当前截帧只覆盖入口，不能当整条路线已测试。ModulePrefabs 展示成组模块；Prefabs 展示独立模块。TD 版本可用于设计鸟瞰，但最终自由视角路段优先对照 FP 版本并实走。

| 原场景路径 | 对象/Renderer | 灯/相机 | 缺失脚本对象 |
| --- | --- | --- | --- |
| Assets/ThirdParty/TB_ForgottenSewers/Scenes/Demo_FP.unity | 336 / 269 | 2 / 1 | 0 |
| Assets/ThirdParty/TB_ForgottenSewers/Scenes/ModulePrefabs.unity | 1805 / 1646 | 1 / 1 | 0 |
| Assets/ThirdParty/TB_ForgottenSewers/Scenes/Prefabs.unity | 306 / 278 | 1 / 1 | 0 |

[演示相机截帧：Demo_FP](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E9%A2%84%E8%A7%88/Demo_FP.png)



## 8. 现有场景观察与替换映射

当前实测场景：`Assets/Scenes/Levels/AcademyWard_Art_PerimeterCleared.unity`。记录到 838 个包内 Prefab/导入模型实例根，其中资源后缀 `.prefab` 的 838 个；含嵌套与停用节点，**不是独立场景摆件数**。这是本轮教堂更换后的观察，不能用于声称所有素材此前都已使用。

| 现有内容 | 推荐素材/做法 | 状态/优先级 | 理由与影响 |
| --- | --- | --- | --- |
| 下城区已迁移下水道 | 现有 FP 模块与入口 | 保留 | 本轮不再次移动地下结构，避免破坏已安排出口 |
| 后续地下墓穴支线 | Tunnel_A / Tunnel_B、Arch、Ring | 可选 | 白盒先校验净空、地面衔接、碰撞，再补管线 |
| 地下装饰 | Pipe_*、Grid*、Stones*、Decals | 可选 | 控制湿度、锈色和贴花层叠；不覆盖主要通行面 |
| 地上教堂/墓碑 | 不采用本包主体 | 不替换 | 没有实看合适的大型宗教建筑，继续 TS/Dark/Nature 组合 |



## 9. 后续实施顺序与验收点

| 顺序 | 具体操作 | 验收点 |
| --- | --- | --- |
| 1 | 按附录实测范围和用途选一组候选，在工作副本做组合白盒 | 1.8 米角色比例正确，主路与出口可辨认 |
| 2 | 先处理地坪/门洞/台阶几何与实际碰撞，保留原关卡连接 | 逐级接上，无地表双层、门后堵墙或悬空 |
| 3 | 复制材质到项目自有目录，保留图集 UV；新表面使用可平铺材质 | 近看密度一致，远看不花，颜色与当前环境协调 |
| 4 | 参考真实预览分组布置，记录各变体及缩放 | 避免同向重复，主通路不被装饰占用 |
| 5 | Play 实走、拍摄整体/角色高度/接缝近景，评估预算 | 记录控制器设置和未覆盖内容，不把缩略图当运行通过 |



## 10. 待验证问题与明确边界

未完成全包逐件动态运行；粒子、透明/水、动画、角色交互、导航烘焙、光照烘焙、其他管线与目标硬件性能仍待验证。图册为无脚本静态网格预览：排除非 LOD0 网格与作者停用的网格，临时中性灯光；只有骨骼网格、Sprite、粒子或控制用途的资源可能为空底图，表示此方法未覆盖，不是素材损坏。缺少 Collider 的模型必须按用途补碰撞。任何“建议”都不等于源包承诺。


## 11. 研究证据与复查方式

本轮全部 146 个 Prefab 已读取配置并生成对应预览文件，逐页检查图册；所有 17 个材质、102 个 FBX、46 个纹理和 3 个场景均有原始配置记录。

- [图册_01.jpg](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_01.jpg)
- [图册_02.jpg](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_02.jpg)

原始证据：[Unity资源实测.json](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/Unity%E8%B5%84%E6%BA%90%E5%AE%9E%E6%B5%8B.json)、[预制体索引.json](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E9%A2%84%E5%88%B6%E4%BD%93%E7%B4%A2%E5%BC%95.json)、[文件总清单.json](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%96%87%E4%BB%B6%E6%80%BB%E6%B8%85%E5%8D%95.json)、[演示场景实测.json](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)、[当前场景实测.json](TB_ForgottenSewers%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%BD%93%E5%89%8D%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)。图册文件以 GUID 对应资源，不按易重复的短名称索引；完整路径保留在各条目。原始资源和原演示均未保存修改。
