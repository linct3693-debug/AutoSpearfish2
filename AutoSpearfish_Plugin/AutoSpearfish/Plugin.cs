using AutoSpearfish.Config;
using AutoSpearfish.IPC;
using AutoSpearfish.Modules;
using AutoSpearfish.UI;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using ECommons;
using ECommons.DalamudServices;

namespace AutoSpearfish;

/// <summary>
/// AutoSpearfish 插件主類別
/// 以 IDalamudPlugin 實作，支援 Dalamud API Level 12
/// </summary>
public class Plugin : IDalamudPlugin
{
    public static string Name => "AutoSpearfish";
    private const string MainCommand = "/aspearfish";
    private const string AltCommand  = "/asf";

    // ── Dalamud 服務（由 DI 注入） ──────────────────────────────────────
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager         Commands        { get; private set; } = null!;
    [PluginService] internal static IClientState            ClientState     { get; private set; } = null!;
    [PluginService] internal static IFramework              Framework       { get; private set; } = null!;
    [PluginService] internal static IObjectTable            Objects         { get; private set; } = null!;
    [PluginService] internal static IChatGui                Chat            { get; private set; } = null!;
    [PluginService] internal static IGameGui                GameGui         { get; private set; } = null!;
    [PluginService] internal static IDataManager            DataManager     { get; private set; } = null!;
    [PluginService] internal static IPluginLog              Log             { get; private set; } = null!;
    [PluginService] internal static ICondition              Condition       { get; private set; } = null!;
    [PluginService] internal static ITargetManager          TargetManager   { get; private set; } = null!;
    [PluginService] internal static INotificationManager    Notifications   { get; private set; } = null!;

    // ── 自訂模組 ───────────────────────────────────────────────────────
    internal static PluginConfig       Config      { get; private set; } = null!;
    internal static NavigationManager  NavMgr      { get; private set; } = null!;
    internal static SpearfishManager   SpearMgr    { get; private set; } = null!;
    internal static VnavmeshIPC        Navmesh     { get; private set; } = null!;
    internal static LifestreamIPC      Lifestream  { get; private set; } = null!;
    internal static MainWindow         Window      { get; private set; } = null!;

    public Plugin(IDalamudPluginInterface pi)
    {
        // ECommons 初始化（提供 Svc、EzIPC 等工具）
        ECommonsMain.Init(pi, this);

        // 讀取或建立設定
        Config     = PluginInterface.GetPluginConfig() as PluginConfig ?? new PluginConfig();
        Config.Initialize();

        // IPC 初始化
        Navmesh    = new VnavmeshIPC();
        Lifestream = new LifestreamIPC();

        // 模組初始化
        NavMgr   = new NavigationManager();
        SpearMgr = new SpearfishManager();

        // UI 初始化
        Window = new MainWindow();
        PluginInterface.UiBuilder.Draw         += Window.Draw;
        PluginInterface.UiBuilder.OpenMainUi   += OpenMainUi;
        PluginInterface.UiBuilder.OpenConfigUi += OpenMainUi;

        // 指令
        Commands.AddHandler(MainCommand, new CommandInfo(OnCommand)
        {
            HelpMessage = "開啟 AutoSpearfish 主視窗 | /asf on/off 開關"
        });
        Commands.AddHandler(AltCommand, new CommandInfo(OnCommand)
        {
            HelpMessage = "AutoSpearfish 快捷指令"
        });

        // Framework Update（每幀執行採集狀態機）
        Framework.Update += OnFrameworkUpdate;

        Log.Information("[AutoSpearfish] 插件已載入");
    }

    // ── 指令處理 ──────────────────────────────────────────────────────
    private void OnCommand(string cmd, string args)
    {
        var arg = args.Trim().ToLowerInvariant();
        switch (arg)
        {
            case "on":
                Config.Enabled = true;
                Config.Save();
                Chat.Print("[AutoSpearfish] 已啟用");
                break;
            case "off":
                Config.Enabled = false;
                Config.Save();
                SpearMgr.Stop();
                Chat.Print("[AutoSpearfish] 已停用");
                break;
            case "stop":
                SpearMgr.Stop();
                Chat.Print("[AutoSpearfish] 已停止移動");
                break;
            default:
                Window.Toggle();
                break;
        }
    }

    private void OpenMainUi() => Window.IsOpen = true;

    // ── 每幀更新 ──────────────────────────────────────────────────────
    private void OnFrameworkUpdate(IFramework _)
    {
        try
        {
            if (Config.Enabled)
                SpearMgr.Tick();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[AutoSpearfish] OnFrameworkUpdate 錯誤");
        }
    }

    // ── 釋放資源 ──────────────────────────────────────────────────────
    public void Dispose()
    {
        Framework.Update -= OnFrameworkUpdate;

        Commands.RemoveHandler(MainCommand);
        Commands.RemoveHandler(AltCommand);

        PluginInterface.UiBuilder.Draw         -= Window.Draw;
        PluginInterface.UiBuilder.OpenMainUi   -= OpenMainUi;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenMainUi;

        SpearMgr.Dispose();
        NavMgr.Dispose();

        ECommonsMain.Dispose();

        Log.Information("[AutoSpearfish] 插件已卸載");
    }
}
