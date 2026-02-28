using AutoSpearfish.Config;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;

namespace AutoSpearfish.Modules;

/// <summary>
/// 叉魚管理器（主狀態機）
/// 每幀由 Plugin.OnFrameworkUpdate 呼叫 Tick()
/// </summary>
public class SpearfishManager : IDisposable
{
    // ── 狀態機 ────────────────────────────────────────────────────────
    public enum State
    {
        Idle,           // 待機
        CheckingTarget, // 驗證目標採集點
        Navigating,     // 移動中
        WaitingForLoad, // 等待地圖載入
        Arrived,        // 到達採集點附近
        Interacting,    // 與採集點互動（叉魚）
        Spearfishing,   // 叉魚小遊戲進行中
        WaitingWindow,  // 等待限時窗口
        Done,           // 完成（輪流模式跳至下一個）
        Error,          // 錯誤
        Stopped,        // 手動停止
    }

    public State CurrentState { get; private set; } = State.Idle;
    public string StatusMessage { get; private set; } = "待機中";
    public SpearfishNode? ActiveNode => _activeNode;

    private SpearfishNode? _activeNode;
    private CancellationTokenSource? _cts;
    private Task? _navTask;
    private int _rotationIndex = 0;
    private DateTime _lastTickTime = DateTime.MinValue;

    // ── Tick（每幀） ─────────────────────────────────────────────────

    public void Tick()
    {
        // 限制更新頻率（每 500ms 執行一次邏輯，減少 CPU 負擔）
        if ((DateTime.UtcNow - _lastTickTime).TotalMilliseconds < 500) return;
        _lastTickTime = DateTime.UtcNow;

        // 非登入狀態不執行
        if (Plugin.ClientState.LocalPlayer == null) return;

        switch (CurrentState)
        {
            case State.Idle:
                TryStartNavigation();
                break;

            case State.Navigating:
                CheckNavigationProgress();
                break;

            case State.Arrived:
                HandleArrival();
                break;

            case State.Interacting:
                CheckInteractionResult();
                break;

            case State.Spearfishing:
                CheckSpearfishingResult();
                break;

            case State.WaitingWindow:
                CheckTimedWindow();
                break;

            case State.Done:
                HandleDone();
                break;

            case State.Error:
            case State.Stopped:
                // 等待手動重啟
                break;
        }
    }

    // ── 啟動導航 ─────────────────────────────────────────────────────

    private void TryStartNavigation()
    {
        var node = GetTargetNode();
        if (node == null)
        {
            SetStatus(State.Stopped, "沒有啟用的採集點");
            return;
        }

        // 背包空間檢查
        if (Plugin.Config.StopWhenInventoryFull && IsInventoryNearFull())
        {
            SetStatus(State.Stopped, "背包空間不足，已停止");
            Plugin.Chat.Print("[AutoSpearfish] 背包快滿，自動停止");
            Plugin.Config.Enabled = false;
            return;
        }

        _activeNode = node;
        _cts?.Cancel();
        _cts = new CancellationTokenSource();

        SetStatus(State.Navigating, $"前往 {node.DisplayName}…");

        // 非同步啟動導航任務
        _navTask = Task.Run(async () =>
        {
            try
            {
                await Plugin.NavMgr.MoveToNodeAsync(node, _cts.Token);

                if (!_cts.Token.IsCancellationRequested)
                    SetStatus(State.Arrived, $"已抵達 {node.DisplayName}");
            }
            catch (OperationCanceledException)
            {
                SetStatus(State.Stopped, "導航已取消");
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "[SpearMgr] 導航錯誤");
                SetStatus(State.Error, $"導航錯誤：{ex.Message}");
            }
        }, _cts.Token);
    }

    private void CheckNavigationProgress()
    {
        // 若 Task 已完成，狀態會由 Task 自行切換
        if (_navTask is { IsCompleted: true, IsFaulted: true })
        {
            SetStatus(State.Error, "導航任務異常");
        }
    }

    // ── 到達處理 ─────────────────────────────────────────────────────

    private void HandleArrival()
    {
        if (!Plugin.Config.AutoInteract)
        {
            SetStatus(State.Stopped, $"已到達 {_activeNode?.DisplayName}，請手動開始叉魚");
            return;
        }

        // 尋找附近可互動的叉魚採集點物件
        var node = FindNearbySpearfishNode();
        if (node != null)
        {
            Plugin.TargetManager.Target = node;
            SetStatus(State.Interacting, "正在互動採集點…");

            // 稍後觸發互動（避免太快）
            Task.Delay(Plugin.Config.ActionDelay).ContinueWith(_ =>
            {
                TriggerSpearfishInteraction(node);
            });
        }
        else
        {
            // 找不到採集點，等待
            SetStatus(State.Arrived, "等待採集點出現…");
        }
    }

    private void CheckInteractionResult()
    {
        // 偵測是否進入叉魚小遊戲（條件：OccupiedInCutSceneEvent 或 Fishing）
        if (IsSpearfishing())
        {
            SetStatus(State.Spearfishing, "叉魚中…");
        }
    }

    private void CheckSpearfishingResult()
    {
        // 叉魚結束（條件解除）
        if (!IsSpearfishing())
        {
            Plugin.Log.Information("[SpearMgr] 叉魚完成");

            if (_activeNode?.WaitForNextWindow == true && _activeNode.IsTimedNode)
            {
                SetStatus(State.WaitingWindow, "等待下一個採集窗口…");
            }
            else
            {
                SetStatus(State.Done, "採集完成");
            }
        }
    }

    private void CheckTimedWindow()
    {
        if (_activeNode == null) { SetStatus(State.Done, ""); return; }

        if (IsInEorzeaWindow(_activeNode))
        {
            SetStatus(State.Idle, "窗口已開，重新出發");
        }
    }

    private void HandleDone()
    {
        if (Plugin.Config.RotationMode)
        {
            // 輪流模式：移至下一個啟用採集點
            _rotationIndex = GetNextEnabledNodeIndex(_rotationIndex);
            Plugin.Config.SelectedNodeIndex = _rotationIndex;
        }
        SetStatus(State.Idle, "準備下一次採集");
    }

    // ── 採集點物件搜尋 ────────────────────────────────────────────────

    private static Dalamud.Game.ClientState.Objects.Types.IGameObject? FindNearbySpearfishNode()
    {
        var player = Plugin.ClientState.LocalPlayer;
        if (player == null) return null;

        return Plugin.Objects
            .Where(o => o.ObjectKind == ObjectKind.GatheringPoint
                     && o.IsTargetable
                     && System.Numerics.Vector3.Distance(player.Position, o.Position)
                        <= Plugin.Config.ArrivalDistance + 5f)
            .MinBy(o => System.Numerics.Vector3.Distance(player.Position, o.Position));
    }

    // ── 叉魚互動觸發 ─────────────────────────────────────────────────

    private static void TriggerSpearfishInteraction(
        Dalamud.Game.ClientState.Objects.Types.IGameObject target)
    {
        try
        {
            Plugin.TargetManager.Target = target;
            // 使用 AgentHelper 或送出指令觸發互動
            // 實際實作需根據 Dalamud API 版本選擇方式
            // 方法一：透過 keyboard action（/ac "叉魚"）
            // 方法二：使用 TargetInteract unsafe API
            Plugin.Log.Information($"[SpearMgr] 嘗試互動採集點：{target.Name}");
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[SpearMgr] 觸發互動失敗");
        }
    }

    // ── 狀態判斷工具 ─────────────────────────────────────────────────

    private static bool IsSpearfishing()
    {
        return Plugin.Condition[ConditionFlag.Fishing]
            || Plugin.Condition[ConditionFlag.OccupiedInCutSceneEvent];
    }

    private static bool IsInventoryNearFull()
    {
        // 計算主背包空餘格數（InventoryType 0~3 共 140 格）
        // 實際實作需使用 IInventoryManager（如 ECommons 提供的工具）
        return false; // 預留實作
    }

    private static bool IsInEorzeaWindow(SpearfishNode node)
    {
        if (!node.IsTimedNode || node.EorzeaHours.Count == 0) return true;
        var eorzeaHour = (int)(EorzeaTime.Now.TimeOfDay.TotalHours);
        return node.EorzeaHours.Contains(eorzeaHour % 24);
    }

    // ── 目標節點選取 ─────────────────────────────────────────────────

    private SpearfishNode? GetTargetNode()
    {
        var nodes = Plugin.Config.Nodes.Where(n => n.Enabled).ToList();
        if (nodes.Count == 0) return null;

        if (Plugin.Config.RotationMode)
        {
            if (_rotationIndex >= nodes.Count) _rotationIndex = 0;
            return nodes[_rotationIndex];
        }

        var idx = Plugin.Config.SelectedNodeIndex;
        if (idx < 0 || idx >= Plugin.Config.Nodes.Count) return null;
        var selected = Plugin.Config.Nodes[idx];
        return selected.Enabled ? selected : null;
    }

    private int GetNextEnabledNodeIndex(int current)
    {
        var nodes = Plugin.Config.Nodes;
        for (int i = 1; i <= nodes.Count; i++)
        {
            var next = (current + i) % nodes.Count;
            if (nodes[next].Enabled) return next;
        }
        return current;
    }

    // ── 公開控制 ──────────────────────────────────────────────────────

    public void Stop()
    {
        _cts?.Cancel();
        Plugin.NavMgr.Stop();
        _activeNode = null;
        SetStatus(State.Stopped, "已手動停止");
    }

    public void Reset()
    {
        Stop();
        SetStatus(State.Idle, "已重置");
    }

    // ── 工具 ──────────────────────────────────────────────────────────

    private void SetStatus(State state, string message)
    {
        CurrentState  = state;
        StatusMessage = message;
        if (!string.IsNullOrEmpty(message))
            Plugin.Log.Debug($"[SpearMgr] [{state}] {message}");
    }

    public void Dispose()
    {
        _cts?.Cancel();
        _cts?.Dispose();
    }
}

// ── 艾奧澤亞時間輔助 ─────────────────────────────────────────────────────
public static class EorzeaTime
{
    // 艾奧澤亞時間 = 現實時間 × 20.571...（每 70 分鐘 = 1 艾奧澤亞天）
    private const double EorzeaMultiplier = 20.571428571;

    public static DateTime Now
    {
        get
        {
            var unixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var eorzeaMs = (long)(unixMs * EorzeaMultiplier);
            return DateTimeOffset.FromUnixTimeMilliseconds(eorzeaMs).UtcDateTime;
        }
    }
}
