using AutoSpearfish.Config;
using AutoSpearfish.Modules;
using Dalamud.Interface.Windowing;
using ImGuiNET;
using System.Numerics;

namespace AutoSpearfish.UI;

/// <summary>
/// AutoSpearfish 主設定視窗（ImGui）
/// </summary>
public class MainWindow : Window
{
    private string _newNodeName    = "";
    private string _newNodeTerrStr = "";
    private string _newNodeXStr    = "";
    private string _newNodeYStr    = "";
    private string _newNodeZStr    = "";
    private string _newMapXStr     = "";
    private string _newMapYStr     = "";
    private bool   _newNodeIsTimed = false;
    private string _newTimedHours  = "";
    private int    _editingIndex   = -1;

    // 顏色常數
    private static readonly Vector4 ColGreen  = new(0.2f, 0.9f, 0.4f, 1f);
    private static readonly Vector4 ColRed    = new(0.9f, 0.3f, 0.3f, 1f);
    private static readonly Vector4 ColYellow = new(0.95f, 0.85f, 0.1f, 1f);
    private static readonly Vector4 ColGray   = new(0.6f, 0.6f, 0.6f, 1f);
    private static readonly Vector4 ColBlue   = new(0.4f, 0.7f, 1.0f, 1f);

    public MainWindow() : base(
        "AutoSpearfish##main",
        ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse)
    {
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(540, 480),
            MaximumSize = new Vector2(900, 900),
        };
        Size = new Vector2(640, 560);
    }

    public override void Draw()
    {
        DrawHeader();
        ImGui.Separator();

        if (ImGui.BeginTabBar("##tabs"))
        {
            if (ImGui.BeginTabItem("📍 採集點")) { DrawNodesTab();    ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("⚙️ 設定"))   { DrawSettingsTab(); ImGui.EndTabItem(); }
            if (ImGui.BeginTabItem("ℹ️ 說明"))   { DrawHelpTab();     ImGui.EndTabItem(); }
            ImGui.EndTabBar();
        }
    }

    // ── 頂部狀態列 ────────────────────────────────────────────────────

    private void DrawHeader()
    {
        var enabled = Plugin.Config.Enabled;
        var color   = enabled ? ColGreen : ColGray;

        ImGui.PushStyleColor(ImGuiCol.CheckMark, color);
        if (ImGui.Checkbox("##enabled", ref enabled))
        {
            Plugin.Config.Enabled = enabled;
            Plugin.Config.Save();
            if (!enabled) Plugin.SpearMgr.Stop();
        }
        ImGui.PopStyleColor();

        ImGui.SameLine();
        ImGui.TextColored(enabled ? ColGreen : ColGray, enabled ? "■ 運行中" : "□ 停用");

        ImGui.SameLine(0, 20);

        // 狀態顯示
        var state   = Plugin.SpearMgr.CurrentState;
        var stateColor = state switch
        {
            SpearfishManager.State.Navigating    => ColBlue,
            SpearfishManager.State.Spearfishing  => ColGreen,
            SpearfishManager.State.Error         => ColRed,
            SpearfishManager.State.Stopped       => ColRed,
            _                                    => ColGray,
        };

        ImGui.TextColored(stateColor, $"狀態：{TranslateState(state)}");
        ImGui.SameLine(0, 8);
        ImGui.TextColored(ColGray, $"（{Plugin.SpearMgr.StatusMessage}）");

        // 停止按鈕
        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 60);
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.7f, 0.2f, 0.2f, 0.8f));
        if (ImGui.Button("■ 停止", new Vector2(60, 0)))
        {
            Plugin.Config.Enabled = false;
            Plugin.SpearMgr.Stop();
            Plugin.Config.Save();
        }
        ImGui.PopStyleColor();
    }

    // ── 採集點 Tab ────────────────────────────────────────────────────

    private void DrawNodesTab()
    {
        ImGui.Spacing();

        // 工具列
        DrawNodesToolbar();
        ImGui.Spacing();

        // 採集點列表
        var nodes = Plugin.Config.Nodes;
        if (nodes.Count == 0)
        {
            ImGui.TextColored(ColGray, "尚無採集點。請使用下方「新增採集點」按鈕。");
        }
        else
        {
            ImGui.BeginChild("##nodelist", new Vector2(0, ImGui.GetContentRegionAvail().Y - 180), true);
            for (int i = 0; i < nodes.Count; i++)
                DrawNodeRow(nodes[i], i);
            ImGui.EndChild();
        }

        ImGui.Spacing();
        ImGui.Separator();
        ImGui.Spacing();

        // 新增採集點表單
        DrawAddNodeForm();
    }

    private void DrawNodesToolbar()
    {
        // 輪流模式開關
        var rotation = Plugin.Config.RotationMode;
        if (ImGui.Checkbox("輪流模式", ref rotation))
        {
            Plugin.Config.RotationMode = rotation;
            Plugin.Config.Save();
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("依序循環採集所有啟用的採集點");

        ImGui.SameLine(0, 20);

        // 快速全選/全清
        if (ImGui.SmallButton("全部啟用"))
        {
            Plugin.Config.Nodes.ForEach(n => n.Enabled = true);
            Plugin.Config.Save();
        }
        ImGui.SameLine();
        if (ImGui.SmallButton("全部停用"))
        {
            Plugin.Config.Nodes.ForEach(n => n.Enabled = false);
            Plugin.Config.Save();
        }
        ImGui.SameLine();

        // 複製目前位置
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.1f, 0.5f, 0.8f, 0.8f));
        if (ImGui.SmallButton("📌 貼上目前位置"))
        {
            var player = Plugin.ClientState.LocalPlayer;
            if (player != null)
            {
                var pos = player.Position;
                _newNodeXStr = pos.X.ToString("F2");
                _newNodeYStr = pos.Y.ToString("F2");
                _newNodeZStr = pos.Z.ToString("F2");
                _newNodeTerrStr = Plugin.ClientState.TerritoryType.ToString();
                ImGui.OpenPopup("##pastepos");
            }
        }
        ImGui.PopStyleColor();

        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("將目前角色位置及地圖填入新增表單");
    }

    private void DrawNodeRow(SpearfishNode node, int index)
    {
        ImGui.PushID($"node_{index}");

        // 啟用勾選框
        var enabled = node.Enabled;
        if (ImGui.Checkbox("##en", ref enabled))
        {
            node.Enabled = enabled;
            Plugin.Config.Save();
        }
        ImGui.SameLine();

        // 選取此節點
        bool isSelected = Plugin.Config.SelectedNodeIndex == index;
        if (ImGui.Selectable(
            $"{(node.IsTimedNode ? "⏱ " : "📍 ")}{node.DisplayName}##sel",
            ref isSelected,
            ImGuiSelectableFlags.None,
            new Vector2(0, 0)))
        {
            Plugin.Config.SelectedNodeIndex = index;
            Plugin.Config.Save();
        }

        ImGui.SameLine(0, 10);
        ImGui.TextColored(ColGray, $"{node.TerritoryName}  ({node.MapX:F1}, {node.MapY:F1})");

        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 105);

        // 前往按鈕
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.1f, 0.5f, 0.1f, 0.7f));
        if (ImGui.SmallButton("▶ 前往"))
        {
            Plugin.Config.SelectedNodeIndex = index;
            Plugin.Config.Enabled = true;
            Plugin.Config.Save();
        }
        ImGui.PopStyleColor();

        ImGui.SameLine();

        // 刪除按鈕
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.6f, 0.1f, 0.1f, 0.7f));
        if (ImGui.SmallButton("✕"))
        {
            Plugin.Config.Nodes.RemoveAt(index);
            if (Plugin.Config.SelectedNodeIndex >= Plugin.Config.Nodes.Count)
                Plugin.Config.SelectedNodeIndex = Plugin.Config.Nodes.Count - 1;
            Plugin.Config.Save();
        }
        ImGui.PopStyleColor();

        ImGui.PopID();
    }

    private void DrawAddNodeForm()
    {
        ImGui.TextColored(ColYellow, "＋ 新增採集點");
        ImGui.Spacing();

        float halfW = (ImGui.GetContentRegionAvail().X - 20) / 2;

        ImGui.SetNextItemWidth(halfW);
        ImGui.InputText("顯示名稱##nn", ref _newNodeName, 64);

        ImGui.SameLine(0, 10);

        ImGui.SetNextItemWidth(halfW);
        ImGui.InputText("TerritoryType ID##nt", ref _newNodeTerrStr, 16);

        ImGui.SetNextItemWidth(80); ImGui.InputText("X##nx", ref _newNodeXStr, 12);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(80); ImGui.InputText("Y##ny", ref _newNodeYStr, 12);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(80); ImGui.InputText("Z##nz", ref _newNodeZStr, 12);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70); ImGui.InputText("地圖X##mx", ref _newMapXStr, 8);
        ImGui.SameLine();
        ImGui.SetNextItemWidth(70); ImGui.InputText("地圖Y##my", ref _newMapYStr, 8);

        ImGui.Checkbox("限時採集點##nt2", ref _newNodeIsTimed);
        if (_newNodeIsTimed)
        {
            ImGui.SameLine(0, 10);
            ImGui.SetNextItemWidth(150);
            ImGui.InputText("出現時段（逗號分隔，0-23）##nh", ref _newTimedHours, 64);
        }

        ImGui.Spacing();
        ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0.1f, 0.55f, 0.1f, 0.9f));
        bool canAdd = !string.IsNullOrWhiteSpace(_newNodeName)
                   && uint.TryParse(_newNodeTerrStr, out _)
                   && float.TryParse(_newNodeXStr, out _)
                   && float.TryParse(_newNodeYStr, out _)
                   && float.TryParse(_newNodeZStr, out _);

        if (!canAdd) ImGui.BeginDisabled();
        if (ImGui.Button("  新增採集點  ") && canAdd)
        {
            var hoursRaw = _newTimedHours.Split(',')
                .Select(s => s.Trim())
                .Where(s => int.TryParse(s, out _))
                .Select(int.Parse)
                .ToList();

            Plugin.Config.Nodes.Add(new SpearfishNode
            {
                DisplayName   = _newNodeName,
                TerritoryId   = uint.Parse(_newNodeTerrStr),
                TerritoryName = _newNodeTerrStr, // 可改為查 Lumina
                Position      = new Vector3(
                    float.Parse(_newNodeXStr),
                    float.Parse(_newNodeYStr),
                    float.Parse(_newNodeZStr)),
                MapX          = float.TryParse(_newMapXStr, out var mx) ? mx : 0f,
                MapY          = float.TryParse(_newMapYStr, out var my) ? my : 0f,
                IsTimedNode   = _newNodeIsTimed,
                EorzeaHours   = hoursRaw,
                Enabled       = true,
            });
            Plugin.Config.Save();

            // 清空表單
            _newNodeName = _newNodeTerrStr = _newNodeXStr =
            _newNodeYStr = _newNodeZStr = _newMapXStr =
            _newMapYStr  = _newTimedHours = "";
            _newNodeIsTimed = false;
        }
        if (!canAdd) ImGui.EndDisabled();
        ImGui.PopStyleColor();

        if (!canAdd)
        {
            ImGui.SameLine(0, 8);
            ImGui.TextColored(ColGray, "（請填入必填欄位：名稱、Territory ID、XYZ 座標）");
        }
    }

    // ── 設定 Tab ──────────────────────────────────────────────────────

    private void DrawSettingsTab()
    {
        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "導航設定");
        ImGui.Separator();
        ImGui.Spacing();

        var autoMove = Plugin.Config.AutoMove;
        if (ImGui.Checkbox("自動移動", ref autoMove))
        { Plugin.Config.AutoMove = autoMove; Plugin.Config.Save(); }
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("關閉後僅顯示採集點資訊，不自動移動");

        var useWarp = Plugin.Config.UseLifestreamWarp;
        if (ImGui.Checkbox("跨地圖傳送（需安裝 Lifestream）", ref useWarp))
        { Plugin.Config.UseLifestreamWarp = useWarp; Plugin.Config.Save(); }

        ImGui.SetNextItemWidth(150);
        var arrivalDist = Plugin.Config.ArrivalDistance;
        if (ImGui.SliderFloat("到達判定距離（公尺）", ref arrivalDist, 1f, 10f, "%.1f m"))
        { Plugin.Config.ArrivalDistance = arrivalDist; Plugin.Config.Save(); }

        var teleDelay = Plugin.Config.TeleportDelay;
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderInt("傳送後等待（毫秒）", ref teleDelay, 1000, 8000))
        { Plugin.Config.TeleportDelay = teleDelay; Plugin.Config.Save(); }

        var actionDelay = Plugin.Config.ActionDelay;
        ImGui.SetNextItemWidth(150);
        if (ImGui.SliderInt("到達後動作延遲（毫秒）", ref actionDelay, 100, 3000))
        { Plugin.Config.ActionDelay = actionDelay; Plugin.Config.Save(); }

        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "採集設定");
        ImGui.Separator();
        ImGui.Spacing();

        var autoInteract = Plugin.Config.AutoInteract;
        if (ImGui.Checkbox("自動互動採集點", ref autoInteract))
        { Plugin.Config.AutoInteract = autoInteract; Plugin.Config.Save(); }

        var stopFull = Plugin.Config.StopWhenInventoryFull;
        if (ImGui.Checkbox("背包快滿時自動停止", ref stopFull))
        { Plugin.Config.StopWhenInventoryFull = stopFull; Plugin.Config.Save(); }

        if (stopFull)
        {
            ImGui.SetNextItemWidth(150);
            var threshold = Plugin.Config.StopInventoryThreshold;
            if (ImGui.SliderInt("剩餘空格數停止##th", ref threshold, 1, 20))
            { Plugin.Config.StopInventoryThreshold = threshold; Plugin.Config.Save(); }
        }

        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "其他");
        ImGui.Separator();
        ImGui.Spacing();

        var showChat = Plugin.Config.ShowChatMessages;
        if (ImGui.Checkbox("在聊天框顯示狀態訊息", ref showChat))
        { Plugin.Config.ShowChatMessages = showChat; Plugin.Config.Save(); }

        ImGui.Spacing();

        // 可用性狀態
        DrawPluginStatus();
    }

    private void DrawPluginStatus()
    {
        ImGui.TextColored(ColYellow, "插件可用性");
        ImGui.Separator();
        ImGui.Spacing();

        DrawStatusBadge("vnavmesh", Plugin.Navmesh.IsAvailable);
        ImGui.SameLine(0, 20);
        DrawStatusBadge("Lifestream", Plugin.Lifestream.IsAvailable);
        ImGui.SameLine(0, 20);
        DrawStatusBadge("Navmesh 就緒", Plugin.Navmesh.IsReady);
    }

    private static void DrawStatusBadge(string label, bool ok)
    {
        ImGui.TextColored(ok ? ColGreen : ColRed, ok ? $"✔ {label}" : $"✘ {label}");
    }

    // ── 說明 Tab ──────────────────────────────────────────────────────

    private void DrawHelpTab()
    {
        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "快速開始");
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextWrapped("1. 安裝前置插件：vnavmesh（同地圖移動）+ Lifestream（跨地圖傳送）");
        ImGui.Spacing();
        ImGui.TextWrapped("2. 在「採集點」Tab 新增叉魚採集點。");
        ImGui.Spacing();
        ImGui.TextWrapped("   📌 在遊戲中站在採集點旁，點選「貼上目前位置」可快速填入座標。");
        ImGui.Spacing();
        ImGui.TextWrapped("3. 在採集點清單中選取目標，點選「▶ 前往」或開啟主開關。");
        ImGui.Spacing();
        ImGui.TextWrapped("4. 插件會自動傳送地圖並移動到採集點，到達後自動互動開始叉魚。");

        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "指令");
        ImGui.Separator();
        ImGui.Spacing();

        ImGui.TextColored(ColBlue, "/aspearfish");
        ImGui.SameLine(); ImGui.Text("或");
        ImGui.SameLine(); ImGui.TextColored(ColBlue, "/asf");
        ImGui.SameLine(); ImGui.TextColored(ColGray, "  開啟主視窗");

        ImGui.TextColored(ColBlue, "/asf on"); ImGui.SameLine(); ImGui.TextColored(ColGray, "  啟用插件");
        ImGui.TextColored(ColBlue, "/asf off"); ImGui.SameLine(); ImGui.TextColored(ColGray, " 停用插件");
        ImGui.TextColored(ColBlue, "/asf stop"); ImGui.SameLine(); ImGui.TextColored(ColGray, "停止目前移動");

        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "如何取得 TerritoryType ID？");
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.TextWrapped("方法一：使用 Dalamud 的 /xldata 指令 → About → Territory Type");
        ImGui.TextWrapped("方法二：使用 Garland Tools / FFXIV Datamining Wiki 查詢地圖名稱");

        ImGui.Spacing();
        ImGui.TextColored(ColYellow, "版本資訊");
        ImGui.Separator();
        ImGui.Spacing();
        ImGui.Text("AutoSpearfish v1.0.0 · Dalamud API Level 12 · .NET 9");
        ImGui.TextColored(ColGray, "以 AutoHook 為設計範本");
    }

    // ── 工具 ──────────────────────────────────────────────────────────

    private static string TranslateState(SpearfishManager.State state) => state switch
    {
        SpearfishManager.State.Idle           => "待機",
        SpearfishManager.State.CheckingTarget => "檢查目標",
        SpearfishManager.State.Navigating     => "移動中",
        SpearfishManager.State.WaitingForLoad => "等待載入",
        SpearfishManager.State.Arrived        => "已到達",
        SpearfishManager.State.Interacting    => "互動中",
        SpearfishManager.State.Spearfishing   => "叉魚中",
        SpearfishManager.State.WaitingWindow  => "等待窗口",
        SpearfishManager.State.Done           => "完成",
        SpearfishManager.State.Error          => "錯誤",
        SpearfishManager.State.Stopped        => "已停止",
        _                                     => state.ToString(),
    };
}
