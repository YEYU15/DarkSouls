# 背包UI素材生成记录

日期：2026-10-21。采用内置imagegen，未使用API或CLI回退。原始提示词完整保留在下方。

正式资产：
- [InventoryIcons.png](../../../Assets/Art/Textures/Inventory/InventoryIcons.png)：1448×1086，RGBA真实透明，4×3排列，每格362×362，共12种图案，使用Unity Multiple Sprite元数据划分，未裁改原始像素。
- [PanelLeather.png](../../../Assets/Art/Textures/Inventory/PanelLeather.png)：1254×1254，不透明皮革背景。界面通过Image颜色控制背景亮度。

切片修正：长剑剑尖的有效像素延伸到x=373，超过初始362像素网格；盾牌有效像素从x=448开始。现将两者分界移到透明空隙的x=386：LongSword切片为x=0、宽386，Shield切片为x=386、宽338，高度和纵向位置不变。只修改Sprite切片元数据，原图、Sprite名称与引用编号保持原样；保留完整剑尖，避免它进入盾牌左上角。像素范围核对通过，Unity显示待用户确认。

两张原图先保存在本聊天的generated_images目录，再复制到项目Assets/Art/Textures/Inventory；暂停草稿另保存在.workbuddy/drafts/inventory-ui。本批没有编辑或删除用户已有图片。

# 素材提示词

使用内置imagegen生成；透明图集保留生成的alpha。已接入Unity资产，实际导入与显示仍待用户确认。

## InventoryIcons.png

Create ONE production game UI sprite atlas on a TRUE TRANSPARENT background for a restrained dark medieval action RPG inventory. Exactly 12 separate fully visible isolated painted objects arranged on a mathematically regular 4 columns by 3 rows grid, equal-sized cells, no touching between cells, each object centered with generous 15% transparent padding inside its own cell. Read order left to right, top to bottom: row 1: a worn straight steel longsword diagonally rising to the right; an iron-rimmed battered wooden kite shield; a small amber healing flask with a dark bronze neck and restrained warm internal glow; a large antique iron dungeon key. Row 2: a rough grey blue mineral upgrade stone with subtle crystalline highlights; a closed dark steel knight helmet; a battered steel breastplate; a single steel gauntlet. Row 3: a pair of steel greaves/boots; an old bronze round rune talisman; a tiny closed bronze padlock; a worn brown leather pouch. Style: highly legible realistic hand-painted inventory icons, tactile steel, dark leather, old bronze, subtle warm rim light from upper left, subdued colors, crisp silhouette, premium dark fantasy game art. Objects fill similar visual area without cutting off sword/key tips. ONLY the 12 isolated objects, no words, no text, no numbers, no frames, no cell borders, no labels, no background, no UI screenshot, no drop shadows outside silhouettes. Maintain a perfectly aligned 4x3 grid suitable for Unity sprite slicing. Landscape aspect ratio 4:3.

## PanelLeather.png

A production game UI background texture, seamless square, dark charcoal worn leather with extremely subtle fine pores and slight desaturated ash grain, nearly black warm grey #151413, even soft illumination, flat orthographic material scan, very low contrast, restrained dark medieval inventory panel material, no seams, no border, no ornament, no objects, no text, no highlights, no vignette. Should remain almost invisible behind readable white UI text. Opaque background.
