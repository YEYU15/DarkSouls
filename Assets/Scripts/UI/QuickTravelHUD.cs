using TMPro;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 在《灰烬墓地》游戏屏幕右上角构建可直接用鼠标点击的“脱离卡死”按钮与“墓地”“石像”“教堂门前”三个快捷传送按钮。
/// </summary>
public sealed class QuickTravelHUD : MonoBehaviour
{
    /// <summary>启用本快捷按钮栏的目标正式关卡场景名称。</summary>
    private const string TargetLevelSceneName = "Cemetery_Of_Ash";

    /// <summary>第一个传送点“墓地”在西石阶下方中央墓园主路入口的世界坐标。</summary>
    private static readonly Vector3 CemeteryPoint = new Vector3(-54.20f, 0.15f, -0.50f);

    /// <summary>第一个传送点“墓地”面向中央哥特废墟与墓园腹地的水平朝向向量。</summary>
    private static readonly Vector3 CemeteryForward = Vector3.right;

    /// <summary>第二个传送点“石像”在S形山道尽头石像圆形场地入口石阶前的世界坐标。</summary>
    private static readonly Vector3 GolemPoint = new Vector3(-5.80f, -1.55f, -68.60f);

    /// <summary>第二个传送点“石像”正对石像守卫双圈圆台中央的水平朝向向量。</summary>
    private static readonly Vector3 GolemForward = new Vector3(-0.424f, 0f, -0.906f);

    /// <summary>第三个传送点“教堂门前”在山巅北方主教堂正门十一级宽石阶前庭的世界坐标。</summary>
    private static readonly Vector3 CathedralFrontPoint = new Vector3(2.80f, 1.55f, 106.90f);

    /// <summary>第三个传送点“教堂门前”正对北方主教堂大门中轴的水平朝向向量。</summary>
    private static readonly Vector3 CathedralFrontForward = new Vector3(-0.80f, 0f, 0.60f);

    /// <summary>检测传送落点上方角色胶囊空间是否被石块或墓碑占据时复用的碰撞体数组。</summary>
    private static readonly Collider[] ClearanceBuffer = new Collider[12];

    /// <summary>关联的主界面快捷栏HUD，用于获取画布根节点、中文字体以及判断背包菜单是否打开。</summary>
    private QuickbarHUD _ownerHud;

    /// <summary>屏幕右上角快捷按钮条的UI容器根节点。</summary>
    private GameObject _barRoot;

    /// <summary>缓存场景中的玩家控制器引用，点击脱离卡死或传送时驱动位移与状态恢复。</summary>
    private PlayerController _cachedPlayer;

    /// <summary>在指定快捷栏HUD所属画布上按需挂载并初始化屏幕右上角的脱离卡死与三处传送按钮栏。</summary>
    public static void EnsureCreated(QuickbarHUD ownerHud)
    {
        if (ownerHud == null || ownerHud.gameObject.scene.name != TargetLevelSceneName)
            return;

        QuickTravelHUD existing = ownerHud.GetComponent<QuickTravelHUD>();
        if (existing == null)
            existing = ownerHud.gameObject.AddComponent<QuickTravelHUD>();
        existing.Initialize(ownerHud);
    }

    /// <summary>绑定所属HUD并在首次调用时创建右上角四个直接点击按钮。</summary>
    private void Initialize(QuickbarHUD ownerHud)
    {
        _ownerHud = ownerHud;
        if (_barRoot != null) return;

        Canvas rootCanvas = ownerHud.GetComponentInParent<Canvas>();
        Transform parent = rootCanvas != null ? rootCanvas.transform : ownerHud.transform;
        TMP_FontAsset font = ResolveChineseFont(ownerHud);

        _barRoot = new GameObject("QuickTravelBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        _barRoot.transform.SetParent(parent, false);

        RectTransform barRect = (RectTransform)_barRoot.transform;
        barRect.anchorMin = new Vector2(1f, 1f);
        barRect.anchorMax = new Vector2(1f, 1f);
        barRect.pivot = new Vector2(1f, 1f);
        barRect.anchoredPosition = new Vector2(-20f, -18f);
        barRect.sizeDelta = new Vector2(404f, 34f);

        HorizontalLayoutGroup layout = _barRoot.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleRight;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        CreateDirectButton(_barRoot.transform, font, "脱离卡死", 96f, isUnstuckButton: true, OnUnstuckClicked);
        CreateDirectButton(_barRoot.transform, font, "墓地", 84f, isUnstuckButton: false, () => TeleportPlayerTo(CemeteryPoint, CemeteryForward));
        CreateDirectButton(_barRoot.transform, font, "石像", 84f, isUnstuckButton: false, () => TeleportPlayerTo(GolemPoint, GolemForward));
        CreateDirectButton(_barRoot.transform, font, "教堂门前", 104f, isUnstuckButton: false, () => TeleportPlayerTo(CathedralFrontPoint, CathedralFrontForward));
    }

    /// <summary>每帧根据背包菜单开合状态切换右上角快捷按钮条的显示，避免遮挡打开的背包界面。</summary>
    private void LateUpdate()
    {
        if (_barRoot == null) return;
        bool menuOpen = _ownerHud != null && _ownerHud.inventory != null && _ownerHud.inventory.IsOpen;
        if (_barRoot.activeSelf == menuOpen)
            _barRoot.SetActive(!menuOpen);
    }

    /// <summary>组件销毁时一并清理动态创建的右上角按钮栏节点。</summary>
    private void OnDestroy()
    {
        if (_barRoot != null)
            Destroy(_barRoot);
    }

    /// <summary>从现有HUD文本组件中挑选支持中文字符的TMP字体资源。</summary>
    private static TMP_FontAsset ResolveChineseFont(QuickbarHUD ownerHud)
    {
        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
        if (ownerHud == null) return fallback;

        TMP_Text[] texts = ownerHud.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            TMP_FontAsset candidate = texts[i] != null ? texts[i].font : null;
            if (candidate == null) continue;
            fallback = candidate;
            if (candidate.HasCharacters("脱离卡死墓地石像教堂门前"))
                return candidate;
        }
        return fallback;
    }

    /// <summary>创建一个暗金边框黑曜石底色的屏幕直点按钮，并关闭键盘导航防止空格跳跃键误触发按钮点击。</summary>
    private static void CreateDirectButton(
        Transform parent,
        TMP_FontAsset font,
        string labelText,
        float width,
        bool isUnstuckButton,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject borderObj = new GameObject($"Btn_{labelText}", typeof(RectTransform), typeof(Image), typeof(Button));
        borderObj.transform.SetParent(parent, false);

        RectTransform borderRect = (RectTransform)borderObj.transform;
        borderRect.sizeDelta = new Vector2(width, 32f);

        Image borderImage = borderObj.GetComponent<Image>();
        borderImage.color = isUnstuckButton
            ? new Color(0.84f, 0.67f, 0.36f, 0.92f)
            : new Color(0.60f, 0.54f, 0.42f, 0.85f);
        borderImage.raycastTarget = true;

        GameObject fillObj = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObj.transform.SetParent(borderObj.transform, false);
        RectTransform fillRect = (RectTransform)fillObj.transform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = new Vector2(1.5f, 1.5f);
        fillRect.offsetMax = new Vector2(-1.5f, -1.5f);

        Image fillImage = fillObj.GetComponent<Image>();
        fillImage.color = isUnstuckButton
            ? new Color(0.18f, 0.12f, 0.08f, 0.90f)
            : new Color(0.08f, 0.08f, 0.09f, 0.88f);
        fillImage.raycastTarget = false;

        GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(fillObj.transform, false);
        RectTransform textRect = (RectTransform)textObj.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = labelText;
        tmp.fontSize = 14.5f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.color = isUnstuckButton
            ? new Color(0.98f, 0.89f, 0.70f, 1f)
            : new Color(0.92f, 0.89f, 0.82f, 0.98f);

        Button btn = borderObj.GetComponent<Button>();
        btn.targetGraphic = borderImage;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.14f, 1.04f, 1f);
        colors.pressedColor = new Color(0.78f, 0.74f, 0.66f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;

        btn.onClick.AddListener(() =>
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            onClick?.Invoke();
        });
    }

    /// <summary>查找并缓存当前场景中的玩家控制器。</summary>
    private PlayerController ResolvePlayer()
    {
        if (_cachedPlayer != null && _cachedPlayer.isActiveAndEnabled)
            return _cachedPlayer;

        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].CompareTag("Player"))
            {
                _cachedPlayer = players[i];
                return _cachedPlayer;
            }
        }
        return null;
    }

    /// <summary>点击“脱离卡死”按钮时，在当前位置附近搜索最近的可站立净空导航地面并立即恢复角色接地行动。</summary>
    private void OnUnstuckClicked()
    {
        PlayerController player = ResolvePlayer();
        if (player == null || player.IsDead || player.IsExecuting) return;

        Vector3 currentPos = player.transform.position;
        Vector3 currentFwd = player.PlayerModel != null
            ? Vector3.ProjectOnPlane(player.PlayerModel.transform.forward, Vector3.up)
            : Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        if (currentFwd.sqrMagnitude < 0.001f)
            currentFwd = Vector3.forward;

        Vector3 safePos;
        if (!TryFindNearestClearGround(currentPos, player, out safePos))
        {
            // 当前坐标周围20米内均无合法净空导航面时，退回距离最近的标准传送点。
            Vector3 bestAnchor = CemeteryPoint;
            Vector3 bestFwd = CemeteryForward;
            float bestDistSq = (currentPos - CemeteryPoint).sqrMagnitude;

            float golemDistSq = (currentPos - GolemPoint).sqrMagnitude;
            if (golemDistSq < bestDistSq)
            {
                bestDistSq = golemDistSq;
                bestAnchor = GolemPoint;
                bestFwd = GolemForward;
            }

            float cathedralDistSq = (currentPos - CathedralFrontPoint).sqrMagnitude;
            if (cathedralDistSq < bestDistSq)
            {
                bestAnchor = CathedralFrontPoint;
                bestFwd = CathedralFrontForward;
            }

            TeleportPlayerTo(bestAnchor, bestFwd);
            return;
        }

        player.ForceTeleportAndRecoverGround(safePos, Quaternion.LookRotation(currentFwd.normalized, Vector3.up));
    }

    /// <summary>将玩家传送至指定传送点附近的净空地面并同步设置面向与镜头方向。</summary>
    private void TeleportPlayerTo(Vector3 targetWorldPoint, Vector3 forwardDirection)
    {
        PlayerController player = ResolvePlayer();
        if (player == null || player.IsDead || player.IsExecuting) return;

        Vector3 safePos = ResolveGroundedClearPosition(targetWorldPoint, player);
        Vector3 planarFwd = Vector3.ProjectOnPlane(forwardDirection, Vector3.up);
        Quaternion targetRot = planarFwd.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(planarFwd.normalized, Vector3.up)
            : Quaternion.identity;

        player.ForceTeleportAndRecoverGround(safePos, targetRot);
    }

    /// <summary>在玩家当前卡死位置附近依次按近、中、远半径采样导航网格与净空地面，若已误入单面地形下方空腔则先抬回地表再采样。</summary>
    private static bool TryFindNearestClearGround(Vector3 origin, PlayerController player, out Vector3 safePos)
    {
        origin = LiftAboveTerrainVoidIfTrapped(origin);
        float[] navRadii = { 2.5f, 6.5f, 16.0f };
        for (int r = 0; r < navRadii.Length; r++)
        {
            if (NavMesh.SamplePosition(origin, out NavMeshHit navHit, navRadii[r], NavMesh.AllAreas))
            {
                if (TrySnapAndCheckCapsuleClearance(navHit.position, player, out safePos))
                    return true;

                // 若采样点正上方恰好贴近墓碑边缘，沿8个水平方向微移寻找净空站位。
                float[] offsets = { 1.1f, 2.2f };
                for (int oi = 0; oi < offsets.Length; oi++)
                {
                    for (int dirIdx = 0; dirIdx < 8; dirIdx++)
                    {
                        float angle = dirIdx * 45f * Mathf.Deg2Rad;
                        Vector3 shifted = navHit.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * offsets[oi];
                        if (NavMesh.SamplePosition(shifted, out NavMeshHit shiftedNav, 1.4f, NavMesh.AllAreas)
                            && TrySnapAndCheckCapsuleClearance(shiftedNav.position, player, out safePos))
                        {
                            return true;
                        }
                    }
                }
            }
        }

        safePos = origin;
        return false;
    }

    /// <summary>判断坐标是否位于无室内拱顶遮蔽的单面Terrain高度图下方空腔，若是则返回实心地形表面高度。</summary>
    private static bool TryGetOverlyingTerrainVoidSurfaceY(Vector3 worldPos, out float terrainSurfaceY)
    {
        terrainSurfaceY = worldPos.y;
        int ceilingMask = LayerMask.GetMask("Ground", "Obstacle");
        Terrain[] terrains = Terrain.activeTerrains;
        for (int i = 0; i < terrains.Length; i++)
        {
            Terrain ter = terrains[i];
            if (ter == null || !ter.isActiveAndEnabled || ter.terrainData == null) continue;
            TerrainCollider tc = ter.GetComponent<TerrainCollider>();
            if (tc == null || !tc.enabled) continue;

            Vector3 tPos = ter.transform.position;
            Vector3 tSize = ter.terrainData.size;
            if (worldPos.x < tPos.x || worldPos.x > tPos.x + tSize.x || worldPos.z < tPos.z || worldPos.z > tPos.z + tSize.z)
                continue;

            float sampleY = ter.SampleHeight(worldPos) + tPos.y;
            if (worldPos.y >= sampleY - 0.20f)
                continue;

            // 确认该处Terrain未开地下墓道门洞（TerrainCollider向下射线可命中），防止影响墓室阶梯口。
            Ray downRay = new Ray(new Vector3(worldPos.x, sampleY + 1.0f, worldPos.z), Vector3.down);
            if (!tc.Raycast(downRay, out RaycastHit terHit, 2.5f))
                continue;

            // 若上方存在地下石棺墓室等实体拱顶天花板则属于合法地下室内空间，不视作地形下方空腔。
            Vector3 upOrigin = worldPos + Vector3.up * 0.45f;
            float upDist = terHit.point.y - upOrigin.y - 0.08f;
            if (upDist > 0.25f && Physics.Raycast(upOrigin, Vector3.up, upDist, ceilingMask, QueryTriggerInteraction.Ignore))
                continue;

            terrainSurfaceY = terHit.point.y;
            return true;
        }
        return false;
    }

    /// <summary>当玩家已落入单面地形下方的封闭基岩空腔时，先将搜索起点抬回地形表面上方。</summary>
    private static Vector3 LiftAboveTerrainVoidIfTrapped(Vector3 worldPos)
    {
        if (TryGetOverlyingTerrainVoidSurfaceY(worldPos, out float surfaceY))
            return new Vector3(worldPos.x, surfaceY + 0.12f, worldPos.z);
        return worldPos;
    }

    /// <summary>对预设传送坐标执行地面贴合与胶囊净空校验，若用户调整过的墓碑恰好靠近该点则自动微调至紧邻空地。</summary>
    private static Vector3 ResolveGroundedClearPosition(Vector3 anchor, PlayerController player)
    {
        if (TrySnapAndCheckCapsuleClearance(anchor, player, out Vector3 directSafe))
            return directSafe;

        float[] radii = { 1.0f, 2.0f, 3.2f };
        for (int ri = 0; ri < radii.Length; ri++)
        {
            for (int dirIdx = 0; dirIdx < 8; dirIdx++)
            {
                float angle = dirIdx * 45f * Mathf.Deg2Rad;
                Vector3 candidate = anchor + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radii[ri];
                if (TrySnapAndCheckCapsuleClearance(candidate, player, out Vector3 shiftedSafe))
                    return shiftedSafe;
            }
        }

        return SnapToGroundY(anchor);
    }

    /// <summary>向下发射Ground与Obstacle层射线获取真实地表落脚高度，拒绝地形下方空腔并验证角色身体胶囊不与静态障碍穿插。</summary>
    private static bool TrySnapAndCheckCapsuleClearance(Vector3 worldXZ, PlayerController player, out Vector3 snappedPos)
    {
        int surfaceMask = LayerMask.GetMask("Ground", "Obstacle");
        Vector3 rayOrigin = worldXZ + Vector3.up * 1.80f;
        if (!Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit groundHit, 5.5f, surfaceMask, QueryTriggerInteraction.Ignore)
            || groundHit.normal.y < 0.55f)
        {
            snappedPos = worldXZ;
            return false;
        }

        snappedPos = new Vector3(worldXZ.x, groundHit.point.y + 0.03f, worldXZ.z);
        if (TryGetOverlyingTerrainVoidSurfaceY(snappedPos, out _))
            return false;

        Vector3 bottom = snappedPos + Vector3.up * 0.48f;
        Vector3 top = snappedPos + Vector3.up * 1.55f;
        int hitCount = player.gameObject.scene.GetPhysicsScene().OverlapCapsule(
            bottom,
            top,
            0.24f,
            ClearanceBuffer,
            LayerMask.GetMask("Default", "Ground", "Obstacle"),
            QueryTriggerInteraction.Ignore);

        Rigidbody playerBody = player.GetComponent<Rigidbody>();
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = ClearanceBuffer[i];
            if (col == null) continue;
            if (playerBody != null && col.attachedRigidbody == playerBody) continue;
            return false;
        }

        return true;
    }

    /// <summary>向下吸附至Ground或Obstacle地表上方3厘米，作为兜底落脚高度。</summary>
    private static Vector3 SnapToGroundY(Vector3 worldPoint)
    {
        worldPoint = LiftAboveTerrainVoidIfTrapped(worldPoint);
        int surfaceMask = LayerMask.GetMask("Ground", "Obstacle");
        if (Physics.Raycast(worldPoint + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8.0f, surfaceMask, QueryTriggerInteraction.Ignore))
            return new Vector3(worldPoint.x, hit.point.y + 0.03f, worldPoint.z);
        return worldPoint + Vector3.up * 0.05f;
    }
}
