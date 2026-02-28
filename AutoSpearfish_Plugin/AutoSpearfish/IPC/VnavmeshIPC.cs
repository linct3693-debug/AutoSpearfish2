using ECommons.EzIpcManager;
using System.Numerics;

namespace AutoSpearfish.IPC;

/// <summary>
/// vnavmesh 插件 IPC 封裝
/// 提供同地圖 navmesh 路徑尋路與移動功能
/// 需要玩家已安裝 vnavmesh 插件
/// </summary>
public class VnavmeshIPC : IDisposable
{
    // ── IPC 方法（EzIPC 自動綁定） ────────────────────────────────────
    [EzIPC("Nav.IsReady")]
    private readonly Func<bool>? _isReady;

    [EzIPC("Nav.BuildProgress")]
    private readonly Func<float>? _buildProgress;

    [EzIPC("Nav.Reload")]
    private readonly Action? _reload;

    [EzIPC("Nav.Rebuild")]
    private readonly Action? _rebuild;

    [EzIPC("Nav.IsRunning")]
    private readonly Func<bool>? _isRunning;

    [EzIPC("Nav.Stop")]
    private readonly Action? _stop;

    [EzIPC("Nav.PathfindAndMoveTo")]
    private readonly Action<Vector3, bool>? _pathfindAndMoveTo;

    [EzIPC("Nav.PathfindInProgress")]
    private readonly Func<bool>? _pathfindInProgress;

    // ── 建構 ─────────────────────────────────────────────────────────
    public VnavmeshIPC()
    {
        EzIPC.Init(this, "vnavmesh");
    }

    // ── 公開 API ──────────────────────────────────────────────────────

    /// <summary>vnavmesh 是否就緒（navmesh 已建立）</summary>
    public bool IsReady => SafeInvoke(_isReady, false);

    /// <summary>是否正在移動中</summary>
    public bool IsRunning => SafeInvoke(_isRunning, false);

    /// <summary>是否正在計算路徑</summary>
    public bool IsPathfinding => SafeInvoke(_pathfindInProgress, false);

    /// <summary>是否忙碌（移動中或計算路徑中）</summary>
    public bool IsBusy => IsRunning || IsPathfinding;

    /// <summary>
    /// 移動到指定世界座標
    /// </summary>
    /// <param name="destination">目標 Vector3 世界座標</param>
    /// <param name="fly">是否飛行（false = 地面行走）</param>
    public bool PathfindAndMoveTo(Vector3 destination, bool fly = false)
    {
        if (_pathfindAndMoveTo == null)
        {
            Plugin.Log.Warning("[VnavmeshIPC] vnavmesh 未安裝或 IPC 未就緒");
            return false;
        }
        if (!IsReady)
        {
            Plugin.Log.Warning("[VnavmeshIPC] Navmesh 尚未就緒");
            return false;
        }

        _pathfindAndMoveTo.Invoke(destination, fly);
        return true;
    }

    /// <summary>停止所有導航移動</summary>
    public void Stop() => _stop?.Invoke();

    /// <summary>重新載入當前地圖 navmesh</summary>
    public void Reload() => _reload?.Invoke();

    // ── 可用性檢查 ────────────────────────────────────────────────────
    public bool IsAvailable => _pathfindAndMoveTo != null && _isRunning != null;

    // ── 工具方法 ──────────────────────────────────────────────────────
    private static T SafeInvoke<T>(Func<T>? func, T defaultValue)
    {
        try { return func != null ? func.Invoke() : defaultValue; }
        catch { return defaultValue; }
    }

    public void Dispose() { }
}
