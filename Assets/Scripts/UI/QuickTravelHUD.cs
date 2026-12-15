using UnityEngine;
using UnityEngine.AI;

/// <summary>提供局内主菜单“脱离卡死”使用的导航地面净空搜索与地形空腔抬升逻辑；已按正式设计移除原屏幕右上角悬浮传送按钮条。</summary>
public sealed class QuickTravelHUD : MonoBehaviour
{
    /// <summary>检测落点上方角色胶囊空间是否被石块或墓碑占据时复用的碰撞体缓冲区。</summary>
    private static readonly Collider[] ClearanceBuffer = new Collider[12];

    /// <summary>供局内一级主菜单MainMenuUI的“脱离卡死”按钮调用：在玩家附近搜索净空地面并恢复站地行动，无净空面时退回最近已点燃篝火或出生点。</summary>
    public static void UnstuckCurrentPlayer()
    {
        PlayerController player = ResolvePlayer();
        if (player == null || player.IsDead || player.IsExecuting) return;

        Vector3 currentPos = player.transform.position;
        Vector3 currentFwd = player.PlayerModel != null
            ? Vector3.ProjectOnPlane(player.PlayerModel.transform.forward, Vector3.up)
            : Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        if (currentFwd.sqrMagnitude < 0.001f)
            currentFwd = Vector3.forward;

        if (TryFindNearestClearGround(currentPos, player, out Vector3 safePos))
        {
            player.ForceTeleportAndRecoverGround(safePos, Quaternion.LookRotation(currentFwd.normalized, Vector3.up));
            return;
        }

        // 周围20米内无合法净空导航面时，优先退回最近已点燃篝火，若尚未点燃任何篝火则退回地下墓室初始出生坐标。
        Vector3 fallbackPos = new Vector3(-99.80f, -8.93f, -0.50f);
        Vector3 fallbackFwd = Vector3.right;
        float bestDistSq = float.PositiveInfinity;

        for (int i = 0; i < BonfireCatalog.Entries.Length; i++)
        {
            BonfireCatalog.BonfireEntry entry = BonfireCatalog.Entries[i];
            if (SaveGameManager.Instance != null && !SaveGameManager.Instance.IsBonfireLit(entry.Id))
                continue;

            float distSq = (currentPos - entry.PlayerSpawnPosition).sqrMagnitude;
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                fallbackPos = entry.PlayerSpawnPosition;
                fallbackFwd = entry.PlayerSpawnForward;
            }
        }

        Vector3 resolvedFallback = ResolveGroundedClearPosition(fallbackPos, player);
        Vector3 planarFwd = Vector3.ProjectOnPlane(fallbackFwd, Vector3.up);
        Quaternion targetRot = planarFwd.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(planarFwd.normalized, Vector3.up)
            : Quaternion.identity;
        player.ForceTeleportAndRecoverGround(resolvedFallback, targetRot);
    }

    /// <summary>查找当前场景中处于激活状态的玩家控制器实例。</summary>
    private static PlayerController ResolvePlayer()
    {
        PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsInactive.Exclude);
        for (int i = 0; i < players.Length; i++)
        {
            if (players[i] != null && players[i].CompareTag("Player"))
                return players[i];
        }
        return null;
    }

    /// <summary>在玩家当前卡死位置附近依次按近、中、远半径采样导航网格与净空地面；若误入单面地形下方空腔则先抬回地表。</summary>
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

            Ray downRay = new Ray(new Vector3(worldPos.x, sampleY + 1.0f, worldPos.z), Vector3.down);
            if (!tc.Raycast(downRay, out RaycastHit terHit, 2.5f))
                continue;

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

    /// <summary>对预设回退坐标执行地面贴合与胶囊净空校验，若靠近障碍则微调至紧邻空地。</summary>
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

    /// <summary>向下发射Ground与Obstacle层射线获取真实落脚地面高度，并验证角色胶囊不与静态障碍穿插。</summary>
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

    /// <summary>向下吸附至地表上方3厘米作为最终兜底高度。</summary>
    private static Vector3 SnapToGroundY(Vector3 worldPoint)
    {
        worldPoint = LiftAboveTerrainVoidIfTrapped(worldPoint);
        int surfaceMask = LayerMask.GetMask("Ground", "Obstacle");
        if (Physics.Raycast(worldPoint + Vector3.up * 2.5f, Vector3.down, out RaycastHit hit, 8.0f, surfaceMask, QueryTriggerInteraction.Ignore))
            return new Vector3(worldPoint.x, hit.point.y + 0.03f, worldPoint.z);
        return worldPoint + Vector3.up * 0.05f;
    }
}
