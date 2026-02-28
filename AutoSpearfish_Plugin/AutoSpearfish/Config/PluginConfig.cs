using Dalamud.Configuration;
using System.Numerics;

namespace AutoSpearfish.Config;

// ── 叉魚職業類型 ───────────────────────────────────────────────────────
public enum SpearfishJob
{
    捕魚人 = 0,
}

// ── 叉魚採集點資料 ────────────────────────────────────────────────────
[Serializable]
public class SpearfishNode
{
    /// <summary>自訂顯示名稱（可自由填寫，例如「天穹街蒼白礁 - 深海鰻」）</summary>
    public string  DisplayName   { get; set; } = "新採集點";

    /// <summary>目標地圖的 TerritoryType RowId（由 Lumina 查詢）</summary>
    public uint    TerritoryId   { get; set; } = 0;

    /// <summary>地圖顯示名稱（顯示用）</summary>
    public string  TerritoryName { get; set; } = "";

    /// <summary>採集點世界座標（X, Y, Z）</summary>
    public Vector3 Position      { get; set; } = Vector3.Zero;

    /// <summary>地圖座標（顯示用，例如 (X: 12.3, Y: 8.5)）</summary>
    public float   MapX          { get; set; } = 0f;
    public float   MapY          { get; set; } = 0f;

    /// <summary>目標魚種 ID（可留空代表不過濾）</summary>
    public uint    TargetFishId  { get; set; } = 0;

    /// <summary>目標魚種名稱（顯示用）</summary>
    public string  TargetFishName { get; set; } = "";

    /// <summary>是否為感應型限時採集點</summary>
    public bool    IsTimedNode   { get; set; } = false;

    /// <summary>艾奧澤亞時間（0~23），限時點出現時段</summary>
    public List<int> EorzeaHours { get; set; } = new();

    /// <summary>是否啟用此採集點</summary>
    public bool    Enabled       { get; set; } = true;

    /// <summary>採集後原地等待下一個窗口（限時點使用）</summary>
    public bool    WaitForNextWindow { get; set; } = false;

    /// <summary>需先前往傳送水晶（Aetheryte）名稱，留空則由 Lifestream 自動選擇</summary>
    public string  PreferredAetheryte { get; set; } = "";

    public override string ToString() =>
        $"{DisplayName} [{TerritoryName} ({MapX:F1}, {MapY:F1})]";
}

// ── 插件主設定 ─────────────────────────────────────────────────────────
[Serializable]
public class PluginConfig : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // ── 功能開關 ────────────────────────────────────────────────────
    /// <summary>插件主開關</summary>
    public bool Enabled { get; set; } = false;

    /// <summary>是否自動移動（關閉則只顯示採集點列表）</summary>
    public bool AutoMove { get; set; } = true;

    /// <summary>是否啟用跨地圖傳送（需安裝 Lifestream）</summary>
    public bool UseLifestreamWarp { get; set; } = true;

    /// <summary>是否在背包快滿時自動停止</summary>
    public bool StopWhenInventoryFull { get; set; } = true;

    /// <summary>剩餘幾個空格時停止（預設 5）</summary>
    public int StopInventoryThreshold { get; set; } = 5;

    /// <summary>是否在 Chat 顯示狀態訊息</summary>
    public bool ShowChatMessages { get; set; } = true;

    // ── 導航設定 ────────────────────────────────────────────────────
    /// <summary>到達判定距離（公尺）</summary>
    public float ArrivalDistance { get; set; } = 3.0f;

    /// <summary>傳送後等待時間（毫秒）</summary>
    public int TeleportDelay { get; set; } = 3000;

    /// <summary>到達後等待叉魚動作的延遲（毫秒）</summary>
    public int ActionDelay { get; set; } = 500;

    /// <summary>到達目的地後是否自動開始叉魚（互動採集點）</summary>
    public bool AutoInteract { get; set; } = true;

    // ── 採集點清單 ──────────────────────────────────────────────────
    public List<SpearfishNode> Nodes { get; set; } = new();

    /// <summary>目前選取的採集點索引（-1 = 無）</summary>
    public int SelectedNodeIndex { get; set; } = -1;

    /// <summary>輪流模式：採完一個後自動移至下一個</summary>
    public bool RotationMode { get; set; } = false;

    // ── 初始化（載入後執行）─────────────────────────────────────────
    public void Initialize()
    {
        // 確保清單不為 null（反序列化保護）
        Nodes ??= new List<SpearfishNode>();
    }

    // ── 儲存 ────────────────────────────────────────────────────────
    public void Save() =>
        Plugin.PluginInterface.SavePluginConfig(this);
}
