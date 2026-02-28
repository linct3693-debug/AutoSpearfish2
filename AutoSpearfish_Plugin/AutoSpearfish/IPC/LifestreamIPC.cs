using ECommons.EzIpcManager;

namespace AutoSpearfish.IPC;

/// <summary>
/// Lifestream 插件 IPC 封裝
/// 提供跨地圖傳送（以太之光）功能
/// 需要玩家已安裝 Lifestream 插件
/// </summary>
public class LifestreamIPC : IDisposable
{
    [EzIPC("Lifestream.Teleport")]
    private readonly Func<uint, byte, bool>? _teleport;

    [EzIPC("Lifestream.IsBusy")]
    private readonly Func<bool>? _isBusy;

    [EzIPC("Lifestream.TeleportToAetheryte")]
    private readonly Func<uint, bool>? _teleportToAetheryte;

    public LifestreamIPC()
    {
        EzIPC.Init(this, "Lifestream");
    }

    /// <summary>Lifestream 是否可用</summary>
    public bool IsAvailable => _teleport != null;

    /// <summary>Lifestream 是否正在處理傳送</summary>
    public bool IsBusy => SafeInvoke(_isBusy, false);

    /// <summary>
    /// 傳送至指定以太之光
    /// </summary>
    /// <param name="aetheryteId">以太之光 RowId</param>
    /// <param name="subIndex">子節點索引（通常為 0）</param>
    public bool Teleport(uint aetheryteId, byte subIndex = 0)
    {
        if (_teleport == null)
        {
            Plugin.Log.Warning("[LifestreamIPC] Lifestream 未安裝或 IPC 未就緒");
            return false;
        }
        return _teleport.Invoke(aetheryteId, subIndex);
    }

    private static T SafeInvoke<T>(Func<T>? func, T defaultValue)
    {
        try { return func != null ? func.Invoke() : defaultValue; }
        catch { return defaultValue; }
    }

    public void Dispose() { }
}
