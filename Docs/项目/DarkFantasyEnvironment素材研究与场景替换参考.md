# DarkFantasyEnvironment 素材研究与场景替换参考

研究日期：2026-10-27。模板：[NatureManufacture素材研究与场景替换参考](NatureManufacture素材研究与场景替换参考.md)。沿用其 11 节和 5 个附录，不复制模板中的旧场景结论。

**证据约定**：“实测”为项目文件/Unity 配置；“观察”为实际渲染图册/演示视点；“建议”为选材判断；“待验证”为未完成的运行或硬件测试。尺寸顺序统一 X宽 × Y高 × Z深，单位为 Unity 米，保持导入根变换；范围包含记录到的网格，不能直接当通行净空。


## 1. 选材结论与阅读入口

当前城区最匹配的哥特石造建筑库：尖拱窗墙、雕花栏杆、尖塔、桥梁、石阶与墓葬陈设可以延续 AcademyWard_Art 的视觉语言。本轮双尖塔、玫瑰窗和台阶石板已实际使用。

| 评估项 | 结论 |
| --- | --- |
| 优点 | 当前资源材质已是 URP 为主；哥特轮廓、风化石材与现有城建直接呼应；模块、整楼、墓碑和雕像可搭配。 |
| 限制 | 194 个 Prefab 只有 6 个带 LODGroup，远景复制大型尖塔/建筑需实测性能；材质细节层、图集、金属度差异较大，灰白预览光照不等于墓园最终光照；大量建筑并无完整室内通路。 |
| 与项目匹配度（建议） | 上城区/高塔/教堂外观：高；墓园石质焦点：高；现代下水管道：低。 |

- [01_预制体逐项图鉴.md](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/01_%E9%A2%84%E5%88%B6%E4%BD%93%E9%80%90%E9%A1%B9%E5%9B%BE%E9%89%B4.md)
- [02_材质与贴图依赖.md](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/02_%E6%9D%90%E8%B4%A8%E4%B8%8E%E8%B4%B4%E5%9B%BE%E4%BE%9D%E8%B5%96.md)
- [03_模型与辅助资源.md](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/03_%E6%A8%A1%E5%9E%8B%E4%B8%8E%E8%BE%85%E5%8A%A9%E8%B5%84%E6%BA%90.md)
- [04_完整目录与覆盖核对.md](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/04_%E5%AE%8C%E6%95%B4%E7%9B%AE%E5%BD%95%E4%B8%8E%E8%A6%86%E7%9B%96%E6%A0%B8%E5%AF%B9.md)
- [05_场景使用与参考位置.md](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/05_%E5%9C%BA%E6%99%AF%E4%BD%BF%E7%94%A8%E4%B8%8E%E5%8F%82%E8%80%83%E4%BD%8D%E7%BD%AE.md)


## 2. 完整范围与目录组织

研究根目录：`Assets/ThirdParty/Dark Fantasy Environment`。共 1190 个文件，其中内容文件 588，`.meta` 602。Prefab、FBX、材质不是可相加的独立摆件数：Prefab 可能嵌套重复模型；FBX 包含辅助/动画源。

| 类型/扩展名 | 实际数量 |
| --- | --- |
| .asset | 4 |
| .fbx | 180 |
| .mat | 74 |
| .png | 125 |
| .prefab | 194 |
| .terrainlayer | 5 |
| .tif | 1 |
| .unity | 5 |

| Prefab 目录 | 数量 |
| --- | --- |
| Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces | 102 |
| Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Nature | 13 |
| Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Particle Effects | 8 |
| Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Props | 64 |
| Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Weapons | 7 |

可直接选用的是经过碰撞、尺度和管线检查的 Prefab；模型/材质/贴图是配套依赖；Scenes、Tuto、相机/光源/触发器为演示或辅助资源，不能全部当环境摆件。逐项分类见附录 01。


## 3. 建筑系统：具体可以替换什么

实际缩略图为冷灰风化砖石、尖拱双联/三联窗、玫瑰窗墙、细长雕花柱、栏杆、桥墩桥拱、石台和多种尖塔。SM_building_01..05 是可识别的成组哥特建筑；预览包含开顶和细长外壳，不能默认内部可走。SM_spire_cathedral_large_01 原始高 30.911 米，外观为高细分层尖顶立面，适合教堂钟塔；SM_wall_cathedral_window_round 是薄片玫瑰窗墙，不是独立教堂。

| 实际候选 | 尺寸 X×Y×Z / 米 | 碰撞体数 | 源路径 |
| --- | --- | --- | --- |
| SM_building_01 | 23.100 × 29.802 × 23.320 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces/SM_building_01.prefab |
| SM_building_03 | 7.925 × 24.287 × 27.403 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces/SM_building_03.prefab |
| SM_spire_cathedral_large_01 | 8.877 × 30.911 × 8.384 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces/SM_spire_cathedral_large_01.prefab |
| SM_staircase_01 | 10.743 × 5.989 × 10.408 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces/SM_staircase_01.prefab |
| SM_wall_cathedral_window_round | 10.018 × 10.040 × 0.800 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Modular Pieces/SM_wall_cathedral_window_round.prefab |
| SM_gravestone_01 | 0.782 × 2.761 × 0.698 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Props/SM_gravestone_01.prefab |
| SM_gravestone_05 | 0.460 × 1.076 × 0.342 | 1 | Assets/ThirdParty/Dark Fantasy Environment/Prefabs/Props/SM_gravestone_05.prefab |



## 4. 墓葬与陈设：区分形态和组合

实看包含长碑、圆顶碑、短石墩、十字架、成组墓位；蜡烛堆、烛台、铁箱/木箱、木桶、绞架、骨骼、跪坐/立姿人物雕像、滴水兽、金属和陶质花瓶。墓碑原始高度从约 1.0 到 2.8 米不等，不能未经缩放整包随机投放。本轮墓位继续以 Nature 原变体为主体，避免不同包雕刻比例突变。

同系列每个资源均在附录 01 独立列项；“共享源网格”组只证明源网格引用一致，不代表根比例、材质、排列和碰撞相同，组内差异有对照表。


## 5. 自然地表、植被与岩石

实际预览有细枯树、大型裸枝树、稀疏枯草、高草、断崖和背景山脊，整体偏冷暗、荒败。山脊约 60.8 米宽，不应当作普通近景碎石；当前用户要求外围留白，因此此次不重新填回山体。5 个 TerrainLayer 可作为后续地表候选，逐项路径见附录。


## 6. 技术条件、依赖与实际限制

74 个材质实测为 URP/Lit 64、URP/Particles/Unlit 4、Skybox/Panoramic 5、URP/Terrain/Lit 1。当前读取状态兼容本项目 URP17.4，其他管线未验证。某些材质主要依靠 _DetailAlbedoMap、顶点/材质色，不能只复制 _BaseMap 就宣称完成迁移。6 个 Prefab 的 LOD 转换阈值逐项记录；没有 LOD 的高细节对象不自动具有性能保障。M_tile_Stone 是本轮实际选中的平铺石板，踏面与立面采用相同 4 米 UV 周期，侧面另用 Nature 粗砌石。未对整包风动、动态粒子和目标设备 GPU 做运行基准。

| 检查项 | 实测结果 |
| --- | --- |
| Prefab 总数 | 194 |
| 带 LODGroup 的 Prefab | 6 |
| 无任何 Collider 的 Prefab | 11 |
| Prefab 缺失脚本总数 | 0 |
| Prefab 空材质槽总数 | 0 |
| TerrainLayer | 5 |
| 局部 .shader 文件 | 0 |
| 局部 .shadergraph 文件 | 0 |

| 实际 Shader | 材质数 |
| --- | --- |
| Universal Render Pipeline/Lit | 64 |
| Universal Render Pipeline/Particles/Unlit | 4 |
| Skybox/Panoramic | 5 |
| Universal Render Pipeline/Terrain/Lit | 1 |

统计是配置审计，不等于全包 Play 通过。粒子、动画、风、透明、水和硬件帧率必须在使用位置验证。脚本和依赖完整清单见附录 03/04。


## 7. 两个演示场景怎样使用

保留模板第七节标题，本包实际有 5 个演示，全部读取。重点对照 SNOWVEIL CATHEDRAL 的“石阶正向爬升—教堂大立面—侧方竖向塔”构图：实际相机截图可看清长台阶、玫瑰窗、尖塔与下方平台关系。GRAVEWATCH HOLLOW 的初始相机位于荒地入口，只能看到枯草、坡坎和远端建筑轮廓，不能将此一视点等同完整墓区。SHOWCASE 用于尺寸和模块对照；ANCIENT DUNGEON/INFERNAL VALLEY 作为不同环境配置参考，未把其照明/后处理覆盖当前场景。

| 原场景路径 | 对象/Renderer | 灯/相机 | 缺失脚本对象 |
| --- | --- | --- | --- |
| Assets/ThirdParty/Dark Fantasy Environment/Scenes/ANCIENT DUNGEON.unity | 899 / 870 | 27 / 1 | 0 |
| Assets/ThirdParty/Dark Fantasy Environment/Scenes/GRAVEWATCH HOLLOW.unity | 1598 / 1569 | 26 / 1 | 0 |
| Assets/ThirdParty/Dark Fantasy Environment/Scenes/INFERNAL VALLEY.unity | 874 / 854 | 17 / 1 | 0 |
| Assets/ThirdParty/Dark Fantasy Environment/Scenes/SHOWCASE.unity | 154 / 151 | 1 / 1 | 0 |
| Assets/ThirdParty/Dark Fantasy Environment/Scenes/SNOWVEIL CATHEDRAL.unity | 1489 / 1442 | 44 / 1 | 0 |

[演示相机截帧：GRAVEWATCH HOLLOW](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E9%A2%84%E8%A7%88/GRAVEWATCH%20HOLLOW.png)

[演示相机截帧：SNOWVEIL CATHEDRAL](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E9%A2%84%E8%A7%88/SNOWVEIL%20CATHEDRAL.png)



## 8. 现有场景观察与替换映射

当前实测场景：`Assets/Scenes/Levels/AcademyWard_Art_PerimeterCleared.unity`。记录到 4626 个包内 Prefab/导入模型实例根，其中资源后缀 `.prefab` 的 4626 个；含嵌套与停用节点，**不是独立场景摆件数**。这是本轮教堂更换后的观察，不能用于声称所有素材此前都已使用。

| 现有内容 | 推荐素材/做法 | 状态/优先级 | 理由与影响 |
| --- | --- | --- | --- |
| 上城区既有建筑与连桥 | 保留现有 SM_building / SM_bridge 等组合 | 保留 | 本轮只改教堂墓区，不动高塔及三塔连接 |
| 新教堂主立面 | SM_spire_cathedral_large_01 + SM_wall_cathedral_window_round | 已实施 | 尖塔按宗教建筑整体比例使用；窗口只是构件 |
| 登城台阶贴图 | M_tile_Stone | 已实施 | 独立材质三槽分配，固定平铺密度，保留通行碰撞 |
| 墓园焦点和小物 | SM_gravestone*、SM_statue*、SM_candle_set* | 后续可选 | 先做尺寸校验，保持 Nature 原主材一致 |
| 外围山体 | SM_mountainrange / SM_cliff* | 本轮保留空白 | 不恢复已清理的背景填充 |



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

本轮全部 194 个 Prefab 已读取配置并生成对应预览文件，逐页检查图册；所有 74 个材质、180 个 FBX、126 个纹理和 5 个场景均有原始配置记录。

- [图册_01.jpg](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_01.jpg)
- [图册_02.jpg](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_02.jpg)

原始证据：[Unity资源实测.json](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/Unity%E8%B5%84%E6%BA%90%E5%AE%9E%E6%B5%8B.json)、[预制体索引.json](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E9%A2%84%E5%88%B6%E4%BD%93%E7%B4%A2%E5%BC%95.json)、[文件总清单.json](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%96%87%E4%BB%B6%E6%80%BB%E6%B8%85%E5%8D%95.json)、[演示场景实测.json](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)、[当前场景实测.json](DarkFantasyEnvironment%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%BD%93%E5%89%8D%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)。图册文件以 GUID 对应资源，不按易重复的短名称索引；完整路径保留在各条目。原始资源和原演示均未保存修改。
