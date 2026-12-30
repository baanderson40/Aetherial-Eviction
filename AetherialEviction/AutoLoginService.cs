using System.Text.RegularExpressions;
using ECommons;
using ECommons.UIHelpers.AddonMasterImplementations;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Component.GUI;
using Lumina.Excel.Sheets;

namespace AetherialEviction;

internal sealed unsafe class AutoLoginService(Configuration configuration, bool bootLoad, Func<bool> showAutoLoginWindow, System.Action closeAutoLoginWindow)
{
    private const int LobbyTimeoutMs = 45_000;
    private const int LoginTimeoutMs = 300_000;
    private const int ActionIntervalMs = 750;

    private static readonly string[] LoginPromptPhrases =
        ["log in", "logging in", "last logged out", "でログインします", "環境で最後にログ", "einloggen", "eingeloggt", "se connecter", "connecter avec", "dernière connexion"];

    private enum Step { Lobby, ReturningToTitle, DataCenterMenu, CharacterList, WorldMenu, WorldListLoading, Confirmation, Login, LoginQueue, RetryWait }
    private enum Request { None, Reconnect, Cancel }

    private sealed class Attempt(AutoLoginCharacter character, World world, WorldDCGroupType dataCenter, int? disconnectCode)
    {
        public AutoLoginCharacter Character { get; } = character;
        public World World { get; } = world;
        public uint DataCenterId { get; } = dataCenter.RowId;
        public string DataCenterName { get; } = dataCenter.Name.ExtractText();
        public int? DisconnectCode { get; } = disconnectCode;
        public Step Step { get; set; }
        public long Deadline { get; set; } = Environment.TickCount64 + LobbyTimeoutMs;
        public long RetryAt { get; set; }
        public long RetryCount { get; set; }
        public long NextAction { get; set; }
        public bool SelectedDataCenter { get; set; }
        public bool SelectedWorld { get; set; }
        public bool LoginObserved { get; set; }
        public bool WaitingForServiceAccount { get; set; }
    }

    private Attempt? _attempt;
    private int _request;
    private int? _pendingDisconnect;
    private bool _closeWindowOnSuccess;
    private bool _startupPending = bootLoad && configuration.AutoLoginEnabled && configuration.AutoLoginOnStartup &&
                                   configuration.LastAutoLoginCharacter is { ContentId: > 0 };
    private bool _sessionCaptured;
    private bool _capturePending = true;
    private long _captureDeadline = Environment.TickCount64 + 15_000;

    internal bool IsRunning => _attempt != null;
    internal bool CanReconnect => !IsRunning && !Plugin.ClientState.IsLoggedIn && configuration.LastAutoLoginCharacter != null;
    internal string Status { get; private set; } = "Waiting for a login or reconnect request.";

    internal string SavedTarget
    {
        get
        {
            if (configuration.LastAutoLoginCharacter is not { } character)
                return "Last character: none";

            var home = TryResolveWorld(character.HomeWorldId, out var homeWorld, out _)
                ? homeWorld.Name.ExtractText() : $"world #{character.HomeWorldId}";
            var target = TryResolveWorld(character.CurrentWorldId, out var world, out var dc)
                ? $"{world.Name.ExtractText()} ({dc.Name.ExtractText()})"
                : $"world #{character.CurrentWorldId} (data center unresolved)";
            return $"Last character: {character.Name}@{home}\nReconnect target: {target}";
        }
    }

    internal void RequestReconnect() => Interlocked.Exchange(ref _request, (int)Request.Reconnect);
    internal void RequestCancel() => Interlocked.Exchange(ref _request, (int)Request.Cancel);

    internal void OnEnabledChanged()
    {
        if (configuration.AutoLoginEnabled)
            ScheduleCapture();
        else
            RequestCancel();
    }

    internal void OnLogin()
    {
        _startupPending = false;
        if (_attempt is { } attempt)
        {
            attempt.LoginObserved = true;
            MoveTo(attempt, Step.Login, "Login reported; verifying the loaded character.");
        }

        ScheduleCapture();
    }

    internal void OnTerritoryChanged(uint _) => ScheduleCapture();

    internal void OnLogout(int _, int code)
    {
        var hadSession = _sessionCaptured;
        _sessionCaptured = false;
        _capturePending = false;

        if (!configuration.AutoLoginEnabled)
            return;

        if (_attempt != null)
        {
            Stop($"Logged out during reconnect (code {code}).");
            return;
        }

        if (hadSession && IsDisconnect(code))
            _pendingDisconnect = code;
    }

    internal void Cancel()
    {
        _startupPending = false;
        _pendingDisconnect = null;
        if (IsRunning)
            Stop("Reconnect cancelled.");
    }

    internal void Update()
    {
        var request = (Request)Interlocked.Exchange(ref _request, (int)Request.None);
        if (!configuration.AutoLoginEnabled || request == Request.Cancel)
        {
            Cancel();
            if (!configuration.AutoLoginEnabled)
                _sessionCaptured = false;
            return;
        }

        try
        {
            if (_pendingDisconnect is { } code)
            {
                _pendingDisconnect = null;
                if (!IsRunning)
                    Start(code);
            }
            else if (request == Request.Reconnect && CanReconnect)
                Start(null);
            else if (_startupPending)
                TryStartAtTitle();

            var now = Environment.TickCount64;
            if (_attempt is { } attempt)
            {
                if (attempt.Step == Step.RetryWait)
                {
                    if (now >= attempt.RetryAt && VisibleAddon("Dialogue") == null)
                        ResumeRetry(attempt);
                }
                else if (attempt.Step != Step.LoginQueue && now >= attempt.Deadline)
                    Stop($"Reconnect timed out: {Status}");
                else if (attempt.LoginObserved)
                    VerifyLogin(attempt);
                else if (now >= attempt.NextAction && !Plugin.ClientState.IsLoggedIn)
                {
                    attempt.NextAction = now + ActionIntervalMs;
                    Advance(attempt);
                }
            }

            if (_capturePending && _attempt == null)
            {
                if (now >= _captureDeadline)
                    _capturePending = false;
                else if (Plugin.ClientState.IsLoggedIn)
                    CaptureCharacter();
            }
        }
        catch (Exception ex)
        {
            _capturePending = false;
            _attempt = null;
            Status = "AutoLogin failed; see the plugin log.";
            Plugin.Log.Error(ex, "[Aetherial Eviction/AutoLogin] AutoLogin update failed.");
        }
    }

    private void TryStartAtTitle()
    {
        if (!configuration.AutoLoginOnStartup || Plugin.ClientState.IsLoggedIn)
        {
            _startupPending = false;
            return;
        }

        var title = VisibleAddon("_TitleMenu");
        if (title == null || !GenericHelpers.IsAddonReady(title) || VisibleAddon("TitleConnect") != null ||
            VisibleAddon("_CharaSelectListMenu") != null)
            return;

        var menu = new AddonMaster._TitleMenu(title);
        if (menu.DataCenterButton == null || !menu.DataCenterButton->IsEnabled)
            return;

        Start(null, startup: true);
    }

    private void ScheduleCapture()
    {
        _capturePending = true;
        _captureDeadline = Environment.TickCount64 + 15_000;
    }

    private void CaptureCharacter()
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || player.ContentId == 0 || string.IsNullOrWhiteSpace(player.CharacterName) ||
            !TryResolveWorld(player.HomeWorld.RowId, out _, out _) ||
            !TryResolveWorld(player.CurrentWorld.RowId, out _, out _))
            return;

        _capturePending = false;
        _sessionCaptured = true;
        var snapshot = new AutoLoginCharacter(player.ContentId, player.CharacterName, player.HomeWorld.RowId, player.CurrentWorld.RowId);
        if (snapshot == configuration.LastAutoLoginCharacter)
            return;

        configuration.LastAutoLoginCharacter = snapshot;
        configuration.Save();
    }

    private void Start(int? code, bool startup = false)
    {
        _startupPending = false;
        if (configuration.LastAutoLoginCharacter is not { ContentId: > 0 } character)
        {
            Stop("No saved character. Log in with AutoLogin enabled first.");
            return;
        }

        if (!TryResolveWorld(character.CurrentWorldId, out var world, out var dc))
        {
            Stop($"Cannot resolve a data center for saved world #{character.CurrentWorldId}.");
            return;
        }

        _attempt = new Attempt(character, world, dc, code);
        _closeWindowOnSuccess |= showAutoLoginWindow();
        var trigger = startup ? "Startup login" : code is { } error ? $"Disconnect {error}" : "Manual reconnect";
        Report($"{trigger}: {world.Name.ExtractText()} → {dc.Name.ExtractText()} (DC #{dc.RowId}). Waiting for the lobby.");
    }

    private void Advance(Attempt attempt)
    {
        var dialog = VisibleAddon("Dialogue");
        var selectOk = VisibleAddon("SelectOk");
        if (attempt.Step is Step.Confirmation or Step.Login or Step.LoginQueue)
        {
            var queuePrompt = selectOk != null ? selectOk : dialog;
            if (queuePrompt != null && !GenericHelpers.IsAddonReady(queuePrompt))
                return;

            if (IsLoginQueue(selectOk, dialog))
            {
                if (attempt.Step != Step.LoginQueue)
                    MoveTo(attempt, Step.LoginQueue, "Waiting in the server login queue.");
                return;
            }

            if (attempt.Step == Step.LoginQueue && selectOk == null && dialog == null)
            {
                MoveTo(attempt, Step.Login, "Login queue closed; waiting for the game.", LoginTimeoutMs);
            }
        }

        if (dialog != null)
        {
            HandleDialogue(attempt, dialog);
            return;
        }

        if (VisibleAddon("_TitleError") != null || VisibleAddon("TitleError") != null ||
            VisibleAddon("TitleServerError") != null || VisibleAddon("TitleNetworkError") != null ||
            selectOk != null)
        {
            Stop("Lobby error or unrecognized dialog. Resolve it manually, then try Reconnect now.");
            return;
        }

        if (VisibleAddon("SelectString") != null || VisibleAddon("SelectStringTitle") != null)
        {
            if (!attempt.WaitingForServiceAccount)
            {
                attempt.WaitingForServiceAccount = true;
                attempt.Deadline = Environment.TickCount64 + LoginTimeoutMs;
                Report("Waiting for you to select a service account.");
            }
            return;
        }

        if (attempt.WaitingForServiceAccount)
        {
            attempt.WaitingForServiceAccount = false;
            attempt.Deadline = Environment.TickCount64 + LobbyTimeoutMs;
            Report("Service-account prompt closed; waiting for the lobby.");
        }

        var confirmation = VisibleAddon("SelectYesno");
        if (confirmation != null)
        {
            if (attempt.Step != Step.Confirmation && attempt.Step != Step.Login)
                Stop("Unexpected confirmation. Left it open for you.");
            else if (attempt.Step == Step.Confirmation)
                ConfirmLogin(attempt, confirmation);
            return;
        }

        switch (attempt.Step)
        {
            case Step.Lobby:
            case Step.ReturningToTitle:
            case Step.DataCenterMenu:
                NavigateFromTitle(attempt);
                break;
            case Step.CharacterList:
            case Step.WorldListLoading:
                SelectCharacter(attempt);
                break;
            case Step.WorldMenu:
                SelectWorld(attempt);
                break;
        }
    }

    private static bool IsLoginQueue(AtkUnitBase* selectOk, AtkUnitBase* dialogue)
    {
        if (selectOk == null && dialogue == null)
            return false;

        const string englishQueuePrefix = "The server is currently congested.";
        var localizedPrefix = Plugin.DataManager.GetExcelSheet<Error>().TryGetRow(13206, out var row)
            ? row.Unknown0.ExtractText().Split('\n', 2)[0].Trim()
            : string.Empty;

        bool MatchesQueue(string text) =>
            text.TrimStart().StartsWith(englishQueuePrefix, StringComparison.OrdinalIgnoreCase) ||
            (localizedPrefix.Length != 0 && text.TrimStart().StartsWith(localizedPrefix, StringComparison.Ordinal));

        if (selectOk != null)
        {
            var prompt = ((AddonSelectOk*)selectOk)->PromptText;
            if (prompt != null && MatchesQueue(prompt->NodeText.ToString()))
                return true;
        }

        if (dialogue == null)
            return false;

        for (var i = 0; i < dialogue->UldManager.NodeListCount; i++)
        {
            var node = dialogue->UldManager.NodeList[i];
            if (node != null && node->Type == NodeType.Text && node->IsVisible() &&
                MatchesQueue(((AtkTextNode*)node)->NodeText.ToString()))
                return true;
        }

        return false;
    }

    private void NavigateFromTitle(Attempt attempt)
    {
        var dcMenu = VisibleAddon("TitleDCWorldMap");
        if (dcMenu != null)
        {
            if (!GenericHelpers.IsAddonReady(dcMenu))
                return;

            if (!new AddonMaster.TitleDCWorldMap(dcMenu).Select((int)attempt.DataCenterId))
            {
                Stop($"Data center {attempt.DataCenterName} is unavailable in the lobby selector.");
                return;
            }

            attempt.SelectedDataCenter = true;
            MoveTo(attempt, Step.CharacterList, $"Selected {attempt.DataCenterName}; waiting for its character list.");
            return;
        }

        if (attempt.Step != Step.ReturningToTitle && VisibleAddon("_CharaSelectListMenu") != null)
        {
            MoveTo(attempt, Step.CharacterList, "Checking the loaded character list.");
            return;
        }

        var title = VisibleAddon("_TitleMenu");
        if (attempt.Step == Step.DataCenterMenu || title == null || VisibleAddon("TitleConnect") != null ||
            !GenericHelpers.IsAddonReady(title))
            return;

        var menu = new AddonMaster._TitleMenu(title);
        if (menu.DataCenterButton == null || !menu.DataCenterButton->IsEnabled)
            return;

        menu.DataCenter();
        MoveTo(attempt, Step.DataCenterMenu, "Waiting for the data-center menu.");
    }

    private void SelectCharacter(Attempt attempt)
    {
        if (VisibleAddon("_CharaSelectWorldServer") != null)
            return;

        var addon = VisibleAddon("_CharaSelectListMenu");
        var lobby = AgentLobby.Instance();
        if (addon == null || lobby == null || !GenericHelpers.IsAddonReady(addon) || lobby->TemporaryLocked)
            return;

        if (lobby->DataCenter != attempt.DataCenterId)
        {
            if (!attempt.SelectedDataCenter)
            {
                var returnMenu = VisibleAddon("_CharaSelectReturn");
                if (returnMenu != null && GenericHelpers.IsAddonReady(returnMenu))
                {
                    ECommons.Automation.Callback.Fire(returnMenu, true, 19);
                    MoveTo(attempt, Step.ReturningToTitle, $"Returning to title to select {attempt.DataCenterName}.");
                }
                else
                    Stop($"Character selection is on a different data center. Return to title and reconnect to {attempt.DataCenterName}.");
            }
            return;
        }

        ref var worlds = ref lobby->LobbyData.LobbyUIClient.CurrentDataCenterWorlds;
        if (worlds.Count == 0)
            return;

        var targetWorldLoaded = false;
        foreach (var world in worlds.AsSpan())
        {
            if (world.Id == attempt.World.RowId)
            {
                targetWorldLoaded = true;
                break;
            }
        }
        if (!targetWorldLoaded)
        {
            Stop($"Saved world {attempt.World.Name.ExtractText()} is missing from the loaded data center.");
            return;
        }

        var menu = new AddonMaster._CharaSelectListMenu(addon);
        if (lobby->LobbyData.CharaSelectEntries.Count == 0 && lobby->WorldId == 0)
            return;

        var character = menu.Characters.FirstOrDefault(entry => entry.Entry != null &&
            entry.Entry->ContentId == attempt.Character.ContentId);
        if (character != null)
        {
            if (!character.CanLoginNormally || character.HomeWorld != attempt.Character.HomeWorldId ||
                !TryResolveWorld(character.CurrentWorld, out _, out var dc) || dc.RowId != attempt.DataCenterId)
            {
                Stop("Saved character is unavailable on the expected data center.");
                return;
            }

            character.Login();
            MoveTo(attempt, Step.Confirmation, $"Selected {attempt.Character.Name}; waiting for login confirmation.");
            return;
        }

        if (attempt.SelectedWorld || lobby->WorldId == attempt.World.RowId)
        {
            if (attempt.Step != Step.WorldListLoading)
                MoveTo(attempt, Step.WorldListLoading, $"Waiting for saved character {attempt.Character.Name} in the loaded list.");
            return;
        }

        if (menu.WorldButton == null || !menu.WorldButton->IsEnabled)
            return;

        menu.World();
        MoveTo(attempt, Step.WorldMenu, $"Looking for {attempt.World.Name.ExtractText()} in the world menu.");
    }

    private void SelectWorld(Attempt attempt)
    {
        var addon = VisibleAddon("_CharaSelectWorldServer");
        if (addon == null || !GenericHelpers.IsAddonReady(addon))
            return;

        var worldName = attempt.World.Name.ExtractText();
        var worlds = new AddonMaster._CharaSelectWorldServer(addon).Worlds;
        if (worlds.Length == 0)
            return;

        var world = worlds.FirstOrDefault(entry => string.Equals(entry.Name, worldName, StringComparison.Ordinal));
        if (world == null)
        {
            Stop($"Saved world {worldName} is unavailable in the selected data center.");
            return;
        }

        world.Select();
        attempt.SelectedWorld = true;
        MoveTo(attempt, Step.WorldListLoading, $"Waiting for {attempt.Character.Name} on the {worldName} character list.");
    }

    private void ConfirmLogin(Attempt attempt, AtkUnitBase* addon)
    {
        if (!GenericHelpers.IsAddonReady(addon))
            return;

        var yesNo = (AddonSelectYesno*)addon;
        if (yesNo->PromptText == null || yesNo->YesButton == null || !yesNo->YesButton->IsEnabled)
            return;

        var prompt = new AddonMaster.SelectYesno(addon) { RespectDisabledButtons = true };
        var text = prompt.Text;
        if (string.IsNullOrWhiteSpace(text))
            return;

        var lobby = AgentLobby.Instance();
        var matchesCharacter = text.Contains(attempt.Character.Name, StringComparison.Ordinal) ||
                               (lobby != null && lobby->SelectedCharacterContentId == attempt.Character.ContentId);
        if (!matchesCharacter || !LoginPromptPhrases.Any(phrase => text.Contains(phrase, StringComparison.OrdinalIgnoreCase)))
        {
            Stop("Could not verify the login confirmation. Left it open for you.");
            return;
        }

        prompt.Yes();
        MoveTo(attempt, Step.Login, "Confirmed login; waiting for the game.", LoginTimeoutMs);
    }

    private void VerifyLogin(Attempt attempt)
    {
        var player = Plugin.PlayerState;
        if (!player.IsLoaded || player.ContentId == 0 || player.CurrentWorld.RowId == 0)
            return;

        var correctTarget = player.ContentId == attempt.Character.ContentId &&
                            TryResolveWorld(player.CurrentWorld.RowId, out _, out var dc) &&
                            dc.RowId == attempt.DataCenterId;
        Stop(correctTarget
                ? $"Reconnected to {attempt.Character.Name} on {attempt.DataCenterName}."
                : "Login completed, but the character or data center did not match the saved target.",
            closeWindow: correctTarget);
    }

    private void HandleDialogue(Attempt attempt, AtkUnitBase* addon)
    {
        if (!GenericHelpers.IsAddonReady(addon))
            return;

        if (!TryGetDisconnectCode(addon, out var code, out var text))
        {
            Stop("Could not verify a recoverable disconnect dialog. Left it open for you.");
            return;
        }

        var dialog = new AddonMaster.Dialogue(addon);
        if (dialog.OkButton == null || !dialog.OkButton->IsEnabled)
            return;

        dialog.Ok();
        ScheduleRetry(attempt, code, text);
    }

    private static bool TryGetDisconnectCode(AtkUnitBase* addon, out int code, out string matchedText)
    {
        code = 0;
        matchedText = string.Empty;
        for (var i = 0; i < addon->UldManager.NodeListCount; i++)
        {
            var node = addon->UldManager.NodeList[i];
            if (node == null || node->Type != NodeType.Text || !node->IsVisible())
                continue;

            var text = ((AtkTextNode*)node)->NodeText.ToString();
            var match = Regex.Match(text, @"(?<![0-9])(90001|90002|90006|90007)(?![0-9])");
            if (match.Success && int.TryParse(match.Groups[1].Value, out code))
            {
                matchedText = text.Trim();
                return true;
            }
        }

        return false;
    }

    private void ScheduleRetry(Attempt attempt, int code, string dialogText)
    {
        long[] backoffSeconds = [5, 10, 20, 40, 60];
        attempt.RetryCount++;
        var delaySeconds = backoffSeconds[(int)Math.Min(attempt.RetryCount - 1, backoffSeconds.Length - 1)];
        attempt.RetryAt = Environment.TickCount64 + delaySeconds * 1000;
        attempt.Step = Step.RetryWait;
        attempt.Deadline = long.MaxValue;
        attempt.SelectedDataCenter = false;
        attempt.SelectedWorld = false;
        attempt.WaitingForServiceAccount = false;
        Report($"Recognized lobby server error {code}: {dialogText}. Retry {attempt.RetryCount} in {delaySeconds}s.");
    }

    private void ResumeRetry(Attempt attempt)
    {
        var now = Environment.TickCount64;
        attempt.SelectedDataCenter = false;
        attempt.SelectedWorld = false;
        var lobby = AgentLobby.Instance();

        if (VisibleAddon("TitleDCWorldMap") != null)
        {
            attempt.Step = Step.DataCenterMenu;
        }
        else if (VisibleAddon("_CharaSelectListMenu") != null && lobby != null &&
                 lobby->DataCenter == attempt.DataCenterId)
        {
            attempt.Step = Step.CharacterList;
            attempt.SelectedDataCenter = true;
            attempt.SelectedWorld = lobby->WorldId == attempt.World.RowId;
        }
        else
        {
            attempt.Step = Step.Lobby;
        }

        attempt.Deadline = now + LobbyTimeoutMs;
        attempt.NextAction = 0;
        attempt.RetryAt = 0;
        Report($"Retry {attempt.RetryCount}: resuming from {attempt.Step} for {attempt.DataCenterName}.");
    }

    private static bool IsDisconnect(int code) => code is 90001 or 90002 or 90006 or 90007;

    private static AtkUnitBase* VisibleAddon(string name)
    {
        var addon = (AtkUnitBase*)Plugin.GameGui.GetAddonByName(name, 1).Address;
        return addon != null && addon->IsVisible ? addon : null;
    }

    private static bool TryResolveWorld(uint worldId, out World world, out WorldDCGroupType dc)
    {
        world = default;
        dc = default;
        // The travel grouping in World.DataCenter can differ from the physical lobby data center.
        return worldId != 0 && Plugin.DataManager.GetExcelSheet<World>().TryGetRow(worldId, out world) &&
               world.Unknown0 != 0 && Plugin.DataManager.GetExcelSheet<WorldDCGroupType>().TryGetRow(world.Unknown0, out dc) &&
               dc.Region.RowId != 0 && !string.IsNullOrWhiteSpace(dc.Name.ExtractText());
    }

    private void MoveTo(Attempt attempt, Step step, string status, int timeout = LobbyTimeoutMs)
    {
        attempt.Step = step;
        attempt.Deadline = Environment.TickCount64 + timeout;
        Report(status);
    }

    private void Stop(string status, bool closeWindow = false)
    {
        _attempt = null;
        Report(status);
        if (closeWindow && _closeWindowOnSuccess)
        {
            _closeWindowOnSuccess = false;
            closeAutoLoginWindow();
        }
    }

    private void Report(string status)
    {
        Status = status;
        Plugin.Log.Information("[Aetherial Eviction/AutoLogin] {Status}", status);
    }
}
