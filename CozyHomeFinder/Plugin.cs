using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace CozyHomeFinder;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] public static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] public static ICommandManager Commands { get; private set; } = null!;
    [PluginService] public static IClientState ClientState { get; private set; } = null!;
    [PluginService] public static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] public static IFramework Framework { get; private set; } = null!;
    [PluginService] public static IDataManager Data { get; private set; } = null!;
    [PluginService] public static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] public static IChatGui Chat { get; private set; } = null!;
    [PluginService] public static IPluginLog Log { get; private set; } = null!;
    [PluginService] public static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] public static IObjectTable Objects { get; private set; } = null!;
    [PluginService] public static ICondition Condition { get; private set; } = null!;

    private const string Command = "/homefinder";
    private const string ShortCommand = "/chf";

    public Configuration Config { get; }
    public PaissaClient Paissa { get; } = new();
    public WindowSystem Windows { get; } = new("CozyHomeFinder");
    public GroupTravel Group { get; }
    public Bids Bids { get; }
    public LotteryClock Lottery { get; }
    public Reminders Reminders { get; }
    private readonly MainWindow mainWindow;
    private readonly SettingsWindow settingsWindow;
    private uint trackedWorld = uint.MaxValue;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Theme.LoadFonts();
        Theme.Apply(Palette.Find(Config.ThemeName));
        Effects.Enabled = Config.ThemeEffects;
        Effects.ReduceMotion = Config.ReduceMotion;
        Effects.SmoothGlows = Config.SmoothGlows;
        Group = new GroupTravel(this);
        Lottery = new LotteryClock(this);
        Bids = new Bids(this);
        Reminders = new Reminders(this);
        mainWindow = new MainWindow(this);
        settingsWindow = new SettingsWindow(this);
        Windows.AddWindow(mainWindow);
        Windows.AddWindow(settingsWindow);

        var help = new CommandInfo(OnCommand) { HelpMessage = "Open CozyHomeFinder. \"/homefinder settings\" opens its settings." };
        Commands.AddHandler(Command, help);
        Commands.AddHandler(ShortCommand, new CommandInfo(OnCommand) { HelpMessage = "Same as /homefinder." });

        PluginInterface.UiBuilder.Draw += Windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        Framework.Update += OnUpdate;
    }

    public void OpenMain() => mainWindow.IsOpen = true;
    public void OpenSettings() => settingsWindow.IsOpen = true;

    private void OnCommand(string command, string args)
    {
        if (args.Trim().Equals("settings", StringComparison.OrdinalIgnoreCase)) settingsWindow.Toggle();
        else mainWindow.Toggle();
    }

    /// <summary>Follows the logged-in character's home world, the only world it can bid on.</summary>
    private void OnUpdate(IFramework framework)
    {
        uint world = 0;
        var name = "";
        if (ClientState.IsLoggedIn && PlayerState.IsLoaded && PlayerState.HomeWorld.IsValid)
        {
            world = PlayerState.HomeWorld.RowId;
            name = PlayerState.HomeWorld.Value.Name.ExtractText();
        }
        // Only stay connected to PaissaDB while the window is open; reopening fetches a fresh list.
        if (!mainWindow.IsOpen) world = 0;
        if (world == trackedWorld) return;
        trackedWorld = world;
        Paissa.SetWorld((int)world, name);
    }

    /// <summary>The Lifestream command that takes you alone to a plot.</summary>
    public string LifestreamLine(OpenPlot plot) => Fill("/li {world} {district} {ward} {plot}", plot);

    /// <summary>What Go will do for a plot, for tooltips.</summary>
    public string DescribeGo(OpenPlot plot) => Config.GroupTravel
        ? $"Takes you there with Lifestream and posts it in {ChannelName(Config.GroupChannel)} for group travel"
        : $"Takes you there with Lifestream ({LifestreamLine(plot)})";

    public static string ChannelName(string command) =>
        GroupTravel.Channels.FirstOrDefault(c => c.Command == command).Name ?? command;

    public string Fill(string template, OpenPlot plot)
    {
        var district = HousingData.Get(plot.DistrictId);
        return template
            .Replace("{world}", plot.WorldName ?? Paissa.WorldName)
            .Replace("{district}", district?.LifestreamName ?? "")
            .Replace("{ward}", (plot.WardNumber + 1).ToString())
            .Replace("{plot}", (plot.PlotNumber + 1).ToString())
            .Replace("{size}", HousingData.SizeName(plot.Size));
    }

    public void SendGo(OpenPlot plot)
    {
        // Lifestream's own command, run directly: it never reaches chat.
        var command = LifestreamLine(plot);
        var share = Config.GroupTravel ? Group.ShareLine(plot) : null;
        Framework.RunOnFrameworkThread(() =>
        {
            if (!Commands.ProcessCommand(command))
            {
                Chat.PrintError("[CozyHomeFinder] Couldn't travel: Lifestream isn't installed or isn't loaded.");
                return;
            }
            if (share == null) return;
            Group.NoteOwnPost(share);
            var error = ChatSender.Send(share);
            if (error != null) Chat.PrintError($"[CozyHomeFinder] Couldn't post the plot for group travel: {error}");
        });
    }

    public void Dispose()
    {
        Framework.Update -= OnUpdate;
        PluginInterface.UiBuilder.Draw -= Windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        Commands.RemoveHandler(Command);
        Commands.RemoveHandler(ShortCommand);
        Windows.RemoveAllWindows();
        mainWindow.Dispose();
        Group.Dispose();
        Reminders.Dispose();
        Bids.Dispose();
        Paissa.Dispose();
        Theme.DisposeFonts();
    }
}
