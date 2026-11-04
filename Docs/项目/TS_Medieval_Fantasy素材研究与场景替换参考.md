# TS_Medieval_Fantasy 素材研究与场景替换参考

研究日期：2026-10-27。模板：[NatureManufacture素材研究与场景替换参考](NatureManufacture素材研究与场景替换参考.md)。沿用其 11 节和 5 个附录，不复制模板中的旧场景结论。

**证据约定**：“实测”为项目文件/Unity 配置；“观察”为实际渲染图册/演示视点；“建议”为选材判断；“待验证”为未完成的运行或硬件测试。尺寸顺序统一 X宽 × Y高 × Z深，单位为 Unity 米，保持导入根变换；范围包含记录到的网格，不能直接当通行净空。


## 1. 选材结论与阅读入口

适合学院室内、书库、炼金陈设和模块化尖拱大厅。教堂候选已经找到且实际使用；它是可继续拼装的 2.5D 大厅组合，不能把原 Prefab 当作外墙、屋顶和碰撞都齐全的封闭大教堂。

| 评估项 | 结论 |
| --- | --- |
| 优点 | 室内家具和书本、药瓶、桶、灯具变体丰富；石墙、门框、拱券、圆弧模块可以复用，组合尺寸可实测；支持保持源 UV 的私有 URP 材质转换。 |
| 限制 | 全包未检出 LODGroup；多数 Prefab 没有碰撞体。大量 Standard/Mobile 材质需要与当前 URP 适配。房间常为展示/侧视裁切结构，关闭某一视角之外的墙面不适合自由三维探索。 |
| 与项目匹配度（建议） | 学院室内与高塔生活陈设：高；教堂大厅：中高（需要补外壳）；真实墓区植被和墓碑：低，继续用 NatureManufacture 更一致。 |

- [01_预制体逐项图鉴.md](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/01_%E9%A2%84%E5%88%B6%E4%BD%93%E9%80%90%E9%A1%B9%E5%9B%BE%E9%89%B4.md)
- [02_材质与贴图依赖.md](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/02_%E6%9D%90%E8%B4%A8%E4%B8%8E%E8%B4%B4%E5%9B%BE%E4%BE%9D%E8%B5%96.md)
- [03_模型与辅助资源.md](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/03_%E6%A8%A1%E5%9E%8B%E4%B8%8E%E8%BE%85%E5%8A%A9%E8%B5%84%E6%BA%90.md)
- [04_完整目录与覆盖核对.md](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/04_%E5%AE%8C%E6%95%B4%E7%9B%AE%E5%BD%95%E4%B8%8E%E8%A6%86%E7%9B%96%E6%A0%B8%E5%AF%B9.md)
- [05_场景使用与参考位置.md](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/05_%E5%9C%BA%E6%99%AF%E4%BD%BF%E7%94%A8%E4%B8%8E%E5%8F%82%E8%80%83%E4%BD%8D%E7%BD%AE.md)


## 2. 完整范围与目录组织

研究根目录：`Assets/ThirdParty/TS_Medieval_Fantasy`。共 2600 个文件，其中内容文件 1274，`.meta` 1326。Prefab、FBX、材质不是可相加的独立摆件数：Prefab 可能嵌套重复模型；FBX 包含辅助/动画源。

| 类型/扩展名 | 实际数量 |
| --- | --- |
| .anim | 1 |
| .asset | 2 |
| .controller | 2 |
| .cs | 9 |
| .exr | 17 |
| .fbx | 528 |
| .lighting | 1 |
| .mat | 74 |
| .pdf | 1 |
| .physicmaterial | 2 |
| .png | 14 |
| .prefab | 547 |
| .psd | 65 |
| .txt | 1 |
| .unity | 10 |

| Prefab 目录 | 数量 |
| --- | --- |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Character_Camera | 1 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Collider | 1 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Lights | 22 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Lights/Light_Ray | 10 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Background | 2 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Basic | 72 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Doors | 4 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Floors | 58 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Furniture | 25 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Nature | 20 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Objects | 71 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Ornamentation | 44 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Piles | 14 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Pillars | 36 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Plant | 25 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Platforms | 18 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Roofs | 8 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Room Ready to use | 24 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Stairs_Background | 6 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Stairs_With_Colliders | 2 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Statue | 2 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Stones A | 17 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Stones_B | 11 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Walls | 50 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Particles | 2 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Scripts_Trigger | 2 |

可直接选用的是经过碰撞、尺度和管线检查的 Prefab；模型/材质/贴图是配套依赖；Scenes、Tuto、相机/光源/触发器为演示或辅助资源，不能全部当环境摆件。逐项分类见附录 01。


## 3. 建筑系统：具体可以替换什么

逐页观察可见暗灰石墙、尖拱列柱、普通木梁、弧形收边、桶形拱顶、带孔门窗墙段，以及开顶/单侧敞开的成组房间。原 Church 是长方形列柱厅，入口带宽门廊，原始范围 16.106 × 12.185 × 30.950 米；不是尖顶钟楼式完整外观。本轮以 1.6 倍等比放大大厅，另补同包拱顶和外墙，用 Dark Fantasy 的双尖塔及玫瑰窗强化宗教识别。

| 实际候选 | 尺寸 X×Y×Z / 米 | 碰撞体数 | 源路径 |
| --- | --- | --- | --- |
| F_Door_Grp_02 | 1.398 × 3.014 × 0.341 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Doors/F_Door_Grp_02.prefab |
| L_Shelf_Bend_Book_Grp | 2.161 × 2.597 × 0.787 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Furniture/L_Shelf_Bend_Book_Grp.prefab |
| D_Gateway_04_Grp | 2.687 × 5.861 × 0.609 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Pillars/D_Gateway_04_Grp.prefab |
| D_Gateway_05_Grp | 7.027 × 5.014 × 4.671 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Pillars/D_Gateway_05_Grp.prefab |
| E_Roof_Grp | 7.620 × 5.702 × 19.369 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Roofs/E_Roof_Grp.prefab |
| Church | 16.106 × 12.185 × 30.950 | 0 | Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Prefabs/Modules/Room Ready to use/Church.prefab |



## 4. 墓葬与陈设：区分形态和组合

实际预览包含有书/无书书架、弯曲书架、长凳、不同腿架桌子、柜子、书本开合与堆叠、杯罐、药瓶、木桶、锁链、囚笼、鹿头及头骨。它们适合教堂后室、书库与法师高塔；没有发现可替代 Nature 原墓碑系列的大型墓葬套件。灯具缩略图只展示静态网格，火焰、光晕、脚本必须另做运行验证。

同系列每个资源均在附录 01 独立列项；“共享源网格”组只证明源网格引用一致，不代表根比例、材质、排列和碰撞相同，组内差异有对照表。


## 5. 自然地表、植被与岩石

实际预览为单片彩色叶子、蓝/粉蘑菇、彩花、藤条、圆滑块石及岩洞组合。叶片明显是薄卡片，色相更鲜艳；可以用于魔法花园，但不建议直接替换墓园写实草丛。石材地板包含陶砖、棋盘、石板与木地板，不能因同属 Floors 就用木地板替换墓区台阶。


## 6. 技术条件、依赖与实际限制

实测源材质有 47 个 Standard、18 个 Mobile/Diffuse，另有旧粒子、Unlit、UI Shader；shader.isSupported=true 只是当前环境支持标志，不证明 URP 最终效果正确。研究预览仅临时转换 Standard 的颜色、底图、金属/光滑度与裁切状态；不是批量改动源材质。教堂工作副本单独克隆 URP 材质并保留原模型 UV。Grp_* 为共享图集，不能把整张图集按世界坐标铺到新墙上。README 明确其 2.5D 定位和烘焙光照要求；其性能描述是供应商说明，本轮未测 FPS。9 个 C# 文件包含视角/雾/帧率与编辑器合并等辅助内容，不应把 Demo 的相机、全局雾和控制系统直接带进正式关卡。

| 检查项 | 实测结果 |
| --- | --- |
| Prefab 总数 | 547 |
| 带 LODGroup 的 Prefab | 0 |
| 无任何 Collider 的 Prefab | 507 |
| Prefab 缺失脚本总数 | 0 |
| Prefab 空材质槽总数 | 0 |
| TerrainLayer | 0 |
| 局部 .shader 文件 | 0 |
| 局部 .shadergraph 文件 | 0 |

| 实际 Shader | 材质数 |
| --- | --- |
| Unlit/Color | 2 |
| Unlit/Transparent Cutout | 1 |
| Legacy Shaders/Particles/Additive (Soft) | 2 |
| Unlit/Transparent | 1 |
| Legacy Shaders/Particles/Additive | 1 |
| Standard | 47 |
| Mobile/Diffuse | 18 |
| UI/Default | 1 |
| Unlit/Texture | 1 |

统计是配置审计，不等于全包 Play 通过。粒子、动画、风、透明、水和硬件帧率必须在使用位置验证。脚本和依赖完整清单见附录 03/04。


## 7. 两个演示场景怎样使用

模板第七节原名为“两个演示场景怎样使用”，本报告保留节名，但本包实际有 10 个场景，全部读取对象和资源依赖。重点看 Showroom 的同类模块展示，以及 DEMO_v2 的模块组合。Showroom 原相机可看到弧墙和书架；DEMO_v2 初始相机截帧被遮挡/雾化严重，不能用那一张图评价全场构图，路线与动态相机仍待手动完整游览。Tuto 系列用于相机距离、雾等教学，不是额外成品关卡。

| 原场景路径 | 对象/Renderer | 灯/相机 | 缺失脚本对象 |
| --- | --- | --- | --- |
| Assets/ThirdParty/TS_Medieval_Fantasy/Assets/Scenes/Starter_Kit.unity | 127 / 48 | 2 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Demo/DEMO_v2.unity | 23287 / 18491 | 147 / 2 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Demo/Showroom.unity | 10909 / 8995 | 45 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_01_Basics.unity | 0 / 0 | 0 / 0 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_01B_Basics.unity | 126 / 48 | 2 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_01C_Basics.unity | 127 / 48 | 2 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_02_Camera_Distance.unity | 144 / 59 | 3 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_02B_Camera_Distance.unity | 146 / 59 | 3 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_03_Fog.unity | 178 / 92 | 3 / 1 | 0 |
| Assets/ThirdParty/TS_Medieval_Fantasy/Tuto/Tuto_03B_Fog.unity | 180 / 92 | 3 / 1 | 0 |

[演示相机截帧：DEMO_v2](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E9%A2%84%E8%A7%88/DEMO_v2.png)

[演示相机截帧：Showroom](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E9%A2%84%E8%A7%88/Showroom.png)



## 8. 现有场景观察与替换映射

当前实测场景：`Assets/Scenes/Levels/AcademyWard_Art_PerimeterCleared.unity`。记录到 366 个包内 Prefab/导入模型实例根，其中资源后缀 `.prefab` 的 366 个；含嵌套与停用节点，**不是独立场景摆件数**。这是本轮教堂更换后的观察，不能用于声称所有素材此前都已使用。

| 现有内容 | 推荐素材/做法 | 状态/优先级 | 理由与影响 |
| --- | --- | --- | --- |
| 旧 Nature 扩大教堂 | Church + E_Roof_Grp + F_Door_Grp_02 | 已实施 | 维持西北地块；补齐两侧与端墙，真实开门洞，补网格碰撞 |
| 学院与书库陈设 | L_Shelf*、K_Book*、L_Table* | 建议后续 | 保留主路与战斗空间；先按 1.8 米角色校正桌面/书架 |
| 魔法师高塔室内 | K_Potion*、K_Cauldron*、N_Candle* | 建议后续 | 药瓶图集和粒子需 URP、光照及动态验证 |
| 墓碑与草丛 | 继续 Nature 原包 | 保留 | TS 彩叶和圆滑岩块不强行混入写实墓区 |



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

本轮全部 547 个 Prefab 已读取配置并生成对应预览文件，逐页检查图册；所有 74 个材质、528 个 FBX、96 个纹理和 10 个场景均有原始配置记录。

- [图册_01.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_01.jpg)
- [图册_02.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_02.jpg)
- [图册_03.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_03.jpg)
- [图册_04.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_04.jpg)
- [图册_05.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_05.jpg)
- [图册_06.jpg](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%9B%BE%E5%86%8C_06.jpg)

原始证据：[Unity资源实测.json](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/Unity%E8%B5%84%E6%BA%90%E5%AE%9E%E6%B5%8B.json)、[预制体索引.json](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E9%A2%84%E5%88%B6%E4%BD%93%E7%B4%A2%E5%BC%95.json)、[文件总清单.json](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%96%87%E4%BB%B6%E6%80%BB%E6%B8%85%E5%8D%95.json)、[演示场景实测.json](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E6%BC%94%E7%A4%BA%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)、[当前场景实测.json](TS_Medieval_Fantasy%E7%B4%A0%E6%9D%90%E7%A0%94%E7%A9%B6/%E5%BD%93%E5%89%8D%E5%9C%BA%E6%99%AF%E5%AE%9E%E6%B5%8B.json)。图册文件以 GUID 对应资源，不按易重复的短名称索引；完整路径保留在各条目。原始资源和原演示均未保存修改。
