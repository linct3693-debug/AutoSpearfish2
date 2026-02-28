using AutoSpearfish.Config;
using System.Numerics;

namespace AutoSpearfish.Modules;

/// <summary>
/// 導航管理器
/// 負責判斷是否需要傳送、執行 vnavmesh 移動、
/// 以及到達判定
/// </summary>
public class NavigationManager : IDisposable
{
    private CancellationTokenSource? _cts;
    private bool _teleportPending = false;
    private uint _teleportTargetTerritory = 0;

    // ── 公開狀態 ──────────────────────────────────────────────────────
    public bool IsMoving      => Plugin.Navmesh.IsBusy || _teleportPending;
    public bool IsTeleporting => _teleportPending;

    // ── 主要移動入口 ──────────────────────────────────────────────────

    /// <summary>
    /// 非同步：移動到指定採集點
    /// 自動判斷是否需要跨地圖傳送
    /// </summary>
    public async Task MoveToNodeAsync(SpearfishNode node, CancellationToken ct)
    {
        var currentTerritory = Plugin.ClientState.TerritoryType;

        // ── Step 1：若不在同一地圖，先傳送 ──────────────────────────
        if (currentTerritory != node.TerritoryId)
        {
            if (!Plugin.Config.UseLifestreamWarp)
            {
                PrintChat($"[AutoSpearfish] 目標位於不同地圖（{node.TerritoryName}），傳送功能已停用");
                return;
            }
            if (!Plugin.Lifestream.IsAvailable)
            {
                PrintChat("[AutoSpearfish] 需要 Lifestream 插件以執行跨地圖傳送");
                return;
            }

            PrintChat($"[AutoSpearfish] 正在傳送至 {node.TerritoryName}…");
            await TeleportToTerritoryAsync(node, ct);

            if (ct.IsCancellationRequested) return;
        }

        // ── Step 2：確認在正確地圖後，用 vnavmesh 移動 ───────────────
        if (!Plugin.Navmesh.IsAvailable)
        {
            PrintChat("[AutoSpearfish] 需要 vnavmesh 插件以執行自動移動");
            return;
        }

        PrintChat($"[AutoSpearfish] 正在移動至 {node.DisplayName}…");
        await NavmeshMoveToAsync(node.Position, ct);
    }

    // ── 傳送邏輯 ──────────────────────────────────────────────────────

    private async Task TeleportToTerritoryAsync(SpearfishNode node, CancellationToken ct)
    {
        _teleportPending = true;
        _teleportTargetTerritory = node.TerritoryId;

        // 取得最近的以太之光 RowId
        var aetheryteId = GetNearestAetheryte(node);
        if (aetheryteId == 0)
        {
            Plugin.Log.Warning($"[NavMgr] 找不到 TerritoryId={node.TerritoryId} 的以太之光");
            _teleportPending = false;
            return;
        }

        Plugin.Lifestream.Teleport(aetheryteId);

        // 等待地圖切換完成
        var timeout = TimeSpan.FromSeconds(30);
        var start   = DateTime.UtcNow;

        while (!ct.IsCancellationRequested)
        {
            if (Plugin.ClientState.TerritoryType == node.TerritoryId)
                break;

            if (DateTime.UtcNow - start > timeout)
            {
                Plugin.Log.Warning("[NavMgr] 等待傳送超時");
                break;
            }

            await Task.Delay(500, ct);
        }

        _teleportPending = false;
        _teleportTargetTerritory = 0;

        // 傳送後額外等待（等場景載入）
        if (!ct.IsCancellationRequested)
            await Task.Delay(Plugin.Config.TeleportDelay, ct);
    }

    // ── 移動邏輯 ──────────────────────────────────────────────────────

    private async Task NavmeshMoveToAsync(Vector3 destination, CancellationToken ct)
    {
        Plugin.Navmesh.PathfindAndMoveTo(destination, fly: false);

        // 等待到達（每 200ms 檢查一次距離）
        while (!ct.IsCancellationRequested)
        {
            if (IsArrivedAt(destination))
            {
                Plugin.Navmesh.Stop();
                break;
            }

            // vnavmesh 自行停止（可能卡路或到達）
            if (!Plugin.Navmesh.IsBusy)
                break;

            await Task.Delay(200, ct);
        }
    }

    // ── 到達判定 ──────────────────────────────────────────────────────

    public bool IsArrivedAt(Vector3 destination)
    {
        var player = Plugin.ClientState.LocalPlayer;
        if (player == null) return false;

        var dist = Vector3.Distance(player.Position, destination);
        return dist <= Plugin.Config.ArrivalDistance;
    }

    // ── 停止移動 ──────────────────────────────────────────────────────

    public void Stop()
    {
        _cts?.Cancel();
        Plugin.Navmesh.Stop();
        _teleportPending = false;
    }

    // ── 取得以太之光 ID ───────────────────────────────────────────────

    private static uint GetNearestAetheryte(SpearfishNode node)
    {
        // 從 Lumina Aetheryte Sheet 查詢對應 TerritoryType 的第一個以太之光
        try
        {
            var sheet = Plugin.DataManager.GetExcelSheet<Lumina.Excel.GeneratedSheets.Aetheryte>();
            if (sheet == null) return 0;

            foreach (var row in sheet)
            {
                if (row.Territory.Row == node.TerritoryId && row.IsAetheryte)
                    return row.RowId;
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[NavMgr] GetNearestAetheryte 錯誤");
        }
        return 0;
    }

    // ── 工具 ──────────────────────────────────────────────────────────

    private static void PrintChat(string msg)
    {
        if (Plugin.Config.ShowChatMessages)
            Plugin.Chat.Print(msg);
        Plugin.Log.Information(msg);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}
