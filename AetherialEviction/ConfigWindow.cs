using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AetherialEviction;

internal sealed class ConfigWindow : Window, IDisposable
{
    private readonly Plugin _plugin;
    private readonly Configuration _configuration;
    private bool _selectAutoLoginTab;
    private UiTheme _theme;

    public ConfigWindow(Plugin plugin, Configuration configuration)
        : base("Aetherial Eviction")
    {
        _plugin = plugin;
        _configuration = configuration;
        _theme = UiTheme.Get(configuration.Theme);
        Size = new Vector2(520, 360);
        SizeCondition = ImGuiCond.FirstUseEver;
        Flags = ImGuiWindowFlags.NoCollapse;
    }

    public void Dispose()
    {
    }

    public override void PreDraw()
    {
        _theme = UiTheme.Get(_configuration.Theme);
        _theme.Push();
    }

    public override void PostDraw()
    {
        _theme.Pop();
    }

    public override void Draw()
    {
        DrawThemeRow();

        if (!ImGui.BeginTabBar("##AetherialEvictionTabs"))
            return;

        if (ImGui.BeginTabItem("Memory"))
        {
            DrawMemoryTab();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Background Render"))
        {
            DrawBackgroundRenderTab();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Window Position"))
        {
            DrawWindowPositionTab();
            ImGui.EndTabItem();
        }

        if (ImGui.BeginTabItem("Character Folders"))
        {
            DrawCharacterFoldersTab();
            ImGui.EndTabItem();
        }

        var autoLoginTabFlags = _selectAutoLoginTab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
        if (ImGui.BeginTabItem("AutoLogin", autoLoginTabFlags))
        {
            _selectAutoLoginTab = false;
            DrawAutoLoginTab();
            ImGui.EndTabItem();
        }

        ImGui.EndTabBar();
    }

    private void DrawThemeRow()
    {
        var labels = UiTheme.All.Select(t => t.Label).ToArray();
        var index = Array.FindIndex(UiTheme.All, t => t.Id == _theme.Id);
        if (index < 0)
            index = 0;

        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Theme");
        ImGui.SameLine();
        if (UiKit.Segmented("theme", labels, ref index, "Window colours. Dalamud keeps the default Dalamud look."))
        {
            _configuration.Theme = UiTheme.All[index].Id;
            _configuration.Save();
        }
    }

    private void DrawMemoryTab()
    {
        UiKit.BeginCard(FontAwesomeIcon.Memory, "Working set trimming",
            _configuration.Enabled ? "on" : "off", _configuration.Enabled ? _theme.Accent : _theme.Dim,
            "Whether automatic trimming is enabled.");

        var enabled = _configuration.Enabled;
        if (UiKit.Toggle("trim", "Enable automatic trimming", ref enabled,
                "Trim this client's working set when it grows past the threshold."))
        {
            _configuration.Enabled = enabled;
            _configuration.Save();
        }

        var safety = _configuration.SafetyProtection;
        if (UiKit.Toggle("safety", "Safety protection", ref safety,
                "Skips foreground, combat, loading, and active game/UI events."))
        {
            _configuration.SafetyProtection = safety;
            _configuration.Save();
        }

        UiKit.Wrapped("Skips foreground, combat, loading, and active game/UI events.", _theme.Dim);
        if (!safety)
            UiKit.Wrapped("Warning: trimming is allowed while this client is active.", _theme.Gold);

        ImGui.Spacing();
        var threshold = _configuration.ThresholdGb;
        if (UiKit.InputFloat("threshold", "Threshold (GB)", ref threshold, 0.1f, 0.5f, "%.2f",
                "Trim when the working set exceeds this many GB (0.25 to 64)."))
        {
            _configuration.ThresholdGb = Math.Clamp(threshold, 0.25f, 64.0f);
            _configuration.Save();
        }

        var cooldown = (int)Math.Clamp(MathF.Round(_configuration.CooldownSeconds), 1f, 3600f);
        if (UiKit.NumberField("cooldown", "Cooldown (seconds)", ref cooldown, 1, 3600,
                "Minimum time between trims (1 to 3,600 seconds)."))
        {
            _configuration.CooldownSeconds = cooldown;
            _configuration.Save();
        }

        UiKit.EndCard();

        UiKit.BeginCard(FontAwesomeIcon.ChartLine, "Status");
        ImGui.TextUnformatted($"Current working set: {_plugin.CurrentWorkingSetGb:0.00} GB");
        UiKit.Wrapped(_plugin.Status);
        if (_plugin.LastTrimUtc != DateTime.MinValue)
        {
            UiKit.EllipsizedText(
                $"Last trim: {_plugin.LastTrimUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss} " +
                $"({_plugin.LastTrimBeforeGb:0.00} -> {_plugin.LastTrimAfterGb:0.00} GB)");
        }
        else
        {
            ImGui.TextUnformatted("Last trim: none");
        }

        UiKit.EndCard();
    }

    private void DrawBackgroundRenderTab()
    {
        var gate = _plugin.BackgroundRenderGateService;

        UiKit.BeginCard(FontAwesomeIcon.Eye, "Background no-render",
            _configuration.BackgroundNoRenderEnabled ? "on" : "off",
            _configuration.BackgroundNoRenderEnabled ? _theme.Accent : _theme.Dim,
            "Whether background no-render is enabled.");

        var enabled = _configuration.BackgroundNoRenderEnabled;
        if (UiKit.Toggle("norender", "Background no-render", ref enabled,
                "Stop rendering while this FFXIV client is inactive or minimized."))
        {
            _configuration.BackgroundNoRenderEnabled = enabled;
            _configuration.Save();
            _plugin.ApplyConfiguration();
        }

        var minimizedOnly = _configuration.BackgroundNoRenderOnlyWhenMinimized;
        if (UiKit.Toggle("minonly", "Only while minimized", ref minimizedOnly,
                "Only stop rendering when the client is minimized, not merely inactive."))
        {
            _configuration.BackgroundNoRenderOnlyWhenMinimized = minimizedOnly;
            _configuration.Save();
            _plugin.ApplyConfiguration();
        }

        var pauseDuringCombat = _configuration.BackgroundNoRenderPauseDuringCombat;
        if (UiKit.Toggle("combat", "Pause no-render during combat", ref pauseDuringCombat,
                "Normal rendering is restored during combat so BossMod can handle AoE dodges."))
        {
            _configuration.BackgroundNoRenderPauseDuringCombat = pauseDuringCombat;
            _configuration.Save();
            _plugin.ApplyConfiguration();
        }

        UiKit.Wrapped("Normal rendering is restored during combat so BossMod can handle AoE dodges.", _theme.Dim);
        UiKit.Wrapped("No-render is active only when this FFXIV client is inactive or minimized.", _theme.Dim);
        UiKit.Wrapped("A safety frame is rendered periodically so the client can continue updating.", _theme.Dim);
        ImGui.Spacing();

        var safetyInterval = _configuration.BackgroundSafetyFrameIntervalSeconds;
        if (UiKit.SliderInt("safety", "Safety frame interval (seconds)", ref safetyInterval, 1, 60,
                "How often a frame is rendered while no-render is active."))
        {
            _configuration.BackgroundSafetyFrameIntervalSeconds = safetyInterval;
            _configuration.Save();
            _plugin.ApplyConfiguration();
        }

        var completionBypass = _configuration.BackgroundDutyCompletionBypassSeconds;
        if (UiKit.SliderInt("bypass", "Duty completion render bypass (seconds)", ref completionBypass, 1, 120,
                "How long normal rendering is restored after a duty completes."))
        {
            _configuration.BackgroundDutyCompletionBypassSeconds = completionBypass;
            _configuration.Save();
        }

        UiKit.EndCard();

        UiKit.BeginCard(FontAwesomeIcon.ChartLine, "Status");
        UiKit.StatusRow("Render request", gate.RenderRequestActive, "Something is asking for normal rendering right now.");
        UiKit.StatusRow("Combat bypass", gate.CombatRenderBypassActive, "Rendering is restored because you are in combat.");
        UiKit.StatusRow("Duty completion bypass", gate.DutyCompletionBypassActive, "Rendering is restored after a duty completed.");
        UiKit.Wrapped(gate.Status);
        UiKit.EndCard();
    }

    private void DrawWindowPositionTab()
    {
        UiKit.BeginCard(FontAwesomeIcon.WindowMaximize, "Game window");
        if (_plugin.WindowPlacementService.TryReadCurrent(out var current))
        {
            ImGui.TextUnformatted($"Current position: {current.X}, {current.Y}");
            ImGui.TextUnformatted($"Current size: {current.Width} x {current.Height}");
            UiKit.EllipsizedText($"Current monitor: {current.MonitorDeviceName}");
            ImGui.Spacing();

            var x = current.X;
            var y = current.Y;
            ImGui.SetNextItemWidth(Math.Min(UiKit.ControlWidth, 160f * ImGuiHelpers.GlobalScale));
            if (ImGui.InputInt("X", ref x) && x != current.X)
                _plugin.MoveGameWindow(x, current.Y);
            UiKit.Tip("Move the game window to this horizontal screen position.");
            ImGui.SetNextItemWidth(Math.Min(UiKit.ControlWidth, 160f * ImGuiHelpers.GlobalScale));
            if (ImGui.InputInt("Y", ref y) && y != current.Y)
                _plugin.MoveGameWindow(current.X, y);
            UiKit.Tip("Move the game window to this vertical screen position.");
        }
        else
        {
            UiKit.Wrapped(_plugin.WindowPlacementService.Status, _theme.Dim);
        }

        UiKit.EndCard();

        UiKit.BeginCard(FontAwesomeIcon.Save, "Saved placement");
        var saved = _configuration.WindowPlacement;
        if (saved == null)
        {
            UiKit.Wrapped("No saved window placement.", _theme.Dim);
        }
        else
        {
            ImGui.TextUnformatted($"Saved position: {saved.X}, {saved.Y}");
            ImGui.TextUnformatted($"Saved size: {saved.Width} x {saved.Height}");
            UiKit.EllipsizedText($"Saved monitor: {saved.MonitorDeviceName ?? "unknown"}");
            ImGui.TextUnformatted($"Saved UTC: {saved.SavedUtc:u}");
        }

        ImGui.Spacing();
        if (UiKit.Button("Save Current Window", "Remember this window's position, size and monitor."))
            _plugin.SaveCurrentWindowPlacement();
        ImGui.SameLine();
        if (UiKit.Button("Load Position", "Move the window to the saved position."))
            _plugin.LoadSavedWindow(includeSize: false);
        ImGui.SameLine();
        if (UiKit.Button("Load Position + Size", "Move and resize the window to the saved placement."))
            _plugin.LoadSavedWindow(includeSize: true);

        ImGui.Spacing();
        var positionAutoLoad = _configuration.WindowPlacementAutoLoadEnabled;
        if (UiKit.Toggle("autopos", "Load saved position on client load", ref positionAutoLoad,
                "Move the window to the saved position every time the client starts."))
        {
            _configuration.WindowPlacementAutoLoadEnabled = positionAutoLoad;
            _configuration.Save();
        }

        var sizeAutoLoad = _configuration.WindowSizeAutoLoadEnabled;
        if (UiKit.Toggle("autosize", "Load saved size on client load", ref sizeAutoLoad,
                "Resize the window to the saved size every time the client starts."))
        {
            _configuration.WindowSizeAutoLoadEnabled = sizeAutoLoad;
            _configuration.Save();
        }

        ImGui.Spacing();
        UiKit.Gate(saved != null, "No saved placement to reset.");
        if (UiKit.DangerButton("Reset Saved Placement", "Forget the saved window placement."))
            _plugin.ResetWindowPlacement();
        UiKit.EndGate();

        UiKit.Wrapped(_plugin.WindowPlacementService.Status, _theme.Dim);
        UiKit.EndCard();
    }

    private void DrawCharacterFoldersTab()
    {
        UiKit.BeginCard(FontAwesomeIcon.FolderOpen, "Character folder markers",
            _configuration.CharacterFolderMarkersEnabled ? "on" : "off",
            _configuration.CharacterFolderMarkersEnabled ? _theme.Accent : _theme.Dim,
            "Whether marker files are created.");

        var enabled = _configuration.CharacterFolderMarkersEnabled;
        if (UiKit.Toggle("markers", "Create character folder markers", ref enabled,
                "Create the marker file when the character list loads or a character logs in."))
        {
            _configuration.CharacterFolderMarkersEnabled = enabled;
            _configuration.Save();
        }

        UiKit.Wrapped("Creates an empty _Name@HomeWorld file inside each matching character config folder when the character list loads or a character logs in.");
        UiKit.Wrapped("Existing files are left untouched. No periodic scans.", _theme.Dim);
        ImGui.Spacing();

        if (UiKit.Button("Scan currently loaded character list", "Create missing markers for the characters currently listed."))
            _plugin.CharacterFolderService.ScanCurrentSelection();

        UiKit.Wrapped(_plugin.CharacterFolderService.Status, _theme.Dim);
        UiKit.EndCard();
    }

    private void DrawAutoLoginTab()
    {
        var autoLogin = _plugin.AutoLoginService;
        var enabled = _configuration.AutoLoginEnabled;

        UiKit.BeginCard(FontAwesomeIcon.PlugCircleBolt, "AutoLogin",
            autoLogin.IsRunning ? "running" : enabled ? "on" : "off",
            autoLogin.IsRunning ? _theme.Gold : enabled ? _theme.Accent : _theme.Dim,
            "Current AutoLogin state.");

        if (UiKit.Toggle("autologin", "Enable AutoLogin", ref enabled,
                "Reconnect to the last character after a recognized disconnect."))
        {
            _configuration.AutoLoginEnabled = enabled;
            _configuration.Save();
            autoLogin.OnEnabledChanged();
        }

        var loginOnStartup = _configuration.AutoLoginOnStartup;
        UiKit.Gate(enabled, "Turn on AutoLogin first.");
        if (UiKit.Toggle("startup", "Log in automatically at game startup", ref loginOnStartup,
                "Log in with the last saved character once per game launch."))
        {
            _configuration.AutoLoginOnStartup = loginOnStartup;
            _configuration.Save();
        }

        UiKit.EndGate();

        UiKit.Wrapped("Reconnects after a recognized disconnect. Startup login uses the last saved character once per game launch. Use Reconnect now for a manual test.", _theme.Dim);
        UiKit.Wrapped(autoLogin.SavedTarget);
        ImGui.Spacing();

        var canReconnect = enabled && autoLogin.CanReconnect;
        var reconnectNote = !enabled ? "Turn on AutoLogin first."
            : "Needs a saved character and a lost or idle connection.";
        UiKit.Gate(canReconnect, reconnectNote);
        if (UiKit.Button("Reconnect now", "Start a reconnect to the saved character right away."))
            autoLogin.RequestReconnect();
        UiKit.EndGate();

        ImGui.SameLine();
        UiKit.Gate(autoLogin.IsRunning, "Nothing is running.");
        if (UiKit.Button("Cancel", "Stop the reconnect that is in progress."))
            autoLogin.RequestCancel();
        UiKit.EndGate();

        UiKit.EndCard();

        UiKit.BeginCard(FontAwesomeIcon.ChartLine, "Status");
        UiKit.Wrapped(autoLogin.Status);
        UiKit.EndCard();
    }

    internal void SelectAutoLoginTab()
    {
        _selectAutoLoginTab = true;
    }
}
