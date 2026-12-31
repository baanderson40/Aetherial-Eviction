using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;

namespace AetherialEviction;

/// <summary>
/// Window themes. The two Aetherial Eviction palettes replace Dalamud's colours; the Dalamud theme pushes nothing.
/// Same structure as Retainer Repricer and Tradesies: controls are a step lighter than the cards and outlined, gold marks
/// the selected tab and focus. Push in <c>PreDraw</c>, pop in <c>PostDraw</c>.
/// </summary>
internal sealed class UiTheme
{
    internal const string BronzeId = "aether-bronze";
    internal const string IvoryId = "aether-ivory";
    internal const string DalamudId = "dalamud";

    // Icon palette: antique gold #D89030 / #F0C060, bronze #784818 / #483018, crimson #C00020, ruby #C00020 (shown brighter on dark).
    internal static readonly UiTheme Bronze = new(BronzeId, "Ruby & Gold", new Palette(
        Background: 0x1A0C10, Surface: 0x2A1217, Hover: 0x3E1B23, Active: 0x52252F,
        Header: 0x210F13, Border: 0x6A3A42, Line: 0x45242B,
        Text: 0xF2E8D1, Dim: 0xB8AC98, Accent: 0xE0455F, Gold: 0xE0B25A, Bad: 0xE8774A, TabSelected: 0x7A2336,
        Control: 0x3A1A21, ControlHover: 0x4B2430, ControlActive: 0x5E2E3A,
        TableHeader: 0x3F1D25, TitleBg: 0x210F13, TitleActive: 0x4D222C, ScrollGrab: 0x45242B, Knob: 0xF2E8D1));

    // Light variant: ivory surfaces and deeper accents so gold and pill text keep their contrast on cream.
    internal static readonly UiTheme Ivory = new(IvoryId, "Ivory & Ruby", new Palette(
        Background: 0xF5EEE0, Surface: 0xFFFAF0, Hover: 0xEBE0CA, Active: 0xE0D1B2,
        Header: 0xFBF5E6, Border: 0xCDB98F, Line: 0xE5D9C1,
        Text: 0x2B1D14, Dim: 0x7A6A58, Accent: 0xB0173A, Gold: 0xA8741A, Bad: 0xC2410C, TabSelected: 0xF0C4CA,
        Control: 0xF2EADA, ControlHover: 0xEBE0CA, ControlActive: 0xE0D1B2,
        TableHeader: 0xEDE2CB, TitleBg: 0xE8DCC2, TitleActive: 0xDCC9A0, ScrollGrab: 0xCDB98F, Knob: 0xFFFFFF));

    internal static readonly UiTheme Dalamud = new(DalamudId, "Dalamud", null);

    internal static readonly UiTheme[] All = [Bronze, Ivory, Dalamud];

    /// <summary>Theme used by the shared helpers for the window currently being drawn.</summary>
    internal static UiTheme Current { get; private set; } = Bronze;

    internal static UiTheme Get(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Bronze;

    internal string Id { get; }
    internal string Label { get; }

    private readonly Palette? _palette;
    private readonly (ImGuiCol Slot, Vector4 Color)[] _colors;
    private int _pushedVars;
    private UiTheme? _previous;

    private UiTheme(string id, string label, Palette? palette)
    {
        Id = id;
        Label = label;
        _palette = palette;
        _colors = palette is { } p ? BuildColors(p) : [];
    }

    // The Dalamud theme reads its colours from the live ImGui style.
    internal Vector4 Text => _palette is { } p ? Rgb(p.Text) : ImGui.GetStyle().Colors[(int)ImGuiCol.Text];
    internal Vector4 Dim => _palette is { } p ? Rgb(p.Dim) : ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled];
    internal Vector4 Accent => _palette is { } p ? Rgb(p.Accent) : ImGuiColors.TankBlue;
    internal Vector4 Gold => _palette is { } p ? Rgb(p.Gold) : ImGuiColors.DalamudYellow;
    internal Vector4 Bad => _palette is { } p ? Rgb(p.Bad) : ImGuiColors.DalamudRed;
    internal Vector4 Card => _palette is { } p
        ? Rgb(p.Surface)
        : Vector4.Lerp(ImGui.GetStyle().Colors[(int)ImGuiCol.WindowBg], Vector4.One, 0.05f) with { W = 1f };
    internal Vector4 Control => _palette is { } p ? Rgb(p.Control) : ImGui.GetStyle().Colors[(int)ImGuiCol.Button];
    internal Vector4 ControlHover => _palette is { } p ? Rgb(p.ControlHover) : ImGui.GetStyle().Colors[(int)ImGuiCol.ButtonHovered];
    internal Vector4 Edge => _palette is { } p ? Rgb(p.Border) : ImGui.GetStyle().Colors[(int)ImGuiCol.Border];
    internal Vector4 Grid => _palette is { } p ? Rgb(p.Line) : ImGui.GetStyle().Colors[(int)ImGuiCol.Border];
    internal Vector4 Band => _palette is { } p ? Rgb(p.TableHeader) : ImGui.GetStyle().Colors[(int)ImGuiCol.TableHeaderBg];
    // Knob on an "on" switch track: must stand off the accent track in both palettes.
    internal Vector4 Knob => _palette is { } p ? Rgb(p.Knob) : Text;

    internal void Push()
    {
        _previous = Current;
        Current = this;

        var s = ImGuiHelpers.GlobalScale;
        _pushedVars = 0;
        Var(ImGuiStyleVar.WindowRounding, 6f * s);
        Var(ImGuiStyleVar.ChildRounding, 5f * s);
        Var(ImGuiStyleVar.PopupRounding, 4f * s);
        Var(ImGuiStyleVar.FrameRounding, 4f * s);
        Var(ImGuiStyleVar.GrabRounding, 4f * s);
        Var(ImGuiStyleVar.TabRounding, 4f * s);
        Var(ImGuiStyleVar.ScrollbarRounding, 6f * s);
        // The palettes outline every frame so fields and buttons stand off the cards; Dalamud is unchanged.
        if (_palette is not null)
            Var(ImGuiStyleVar.FrameBorderSize, Math.Max(1f, MathF.Round(s)));

        foreach (var (slot, color) in _colors)
            ImGui.PushStyleColor(slot, color);
    }

    internal void Pop()
    {
        if (_colors.Length > 0)
            ImGui.PopStyleColor(_colors.Length);
        if (_pushedVars > 0)
            ImGui.PopStyleVar(_pushedVars);
        _pushedVars = 0;
        Current = _previous ?? Bronze;
        _previous = null;
    }

    internal static Vector4 Blend(Vector4 from, Vector4 to, float t)
        => Vector4.Lerp(from, to, t) with { W = 1f };

    private void Var(ImGuiStyleVar slot, float value)
    {
        ImGui.PushStyleVar(slot, value);
        _pushedVars++;
    }

    private static (ImGuiCol Slot, Vector4 Color)[] BuildColors(Palette p)
    {
        var bg = Rgb(p.Background);
        var surface = Rgb(p.Surface);
        var header = Rgb(p.Header);
        var border = Rgb(p.Border);
        var line = Rgb(p.Line);
        var gold = Rgb(p.Gold);
        var tabSelected = Rgb(p.TabSelected);
        var control = Rgb(p.Control);
        var controlHover = Rgb(p.ControlHover);
        var controlActive = Rgb(p.ControlActive);
        return
        [
            (ImGuiCol.Text, Rgb(p.Text)), (ImGuiCol.TextDisabled, Rgb(p.Dim)),
            (ImGuiCol.WindowBg, bg), (ImGuiCol.ChildBg, Vector4.Zero), (ImGuiCol.PopupBg, header),
            (ImGuiCol.TitleBg, Rgb(p.TitleBg)), (ImGuiCol.TitleBgActive, Rgb(p.TitleActive)), (ImGuiCol.TitleBgCollapsed, Rgb(p.TitleBg)),
            (ImGuiCol.MenuBarBg, header),
            (ImGuiCol.Border, border), (ImGuiCol.BorderShadow, Vector4.Zero),
            (ImGuiCol.FrameBg, control), (ImGuiCol.FrameBgHovered, controlHover), (ImGuiCol.FrameBgActive, controlActive),
            (ImGuiCol.Button, control), (ImGuiCol.ButtonHovered, controlHover), (ImGuiCol.ButtonActive, controlActive),
            (ImGuiCol.Header, control), (ImGuiCol.HeaderHovered, controlHover), (ImGuiCol.HeaderActive, controlActive),
            (ImGuiCol.Tab, control), (ImGuiCol.TabHovered, controlHover), (ImGuiCol.TabActive, tabSelected),
            (ImGuiCol.TabUnfocused, control), (ImGuiCol.TabUnfocusedActive, tabSelected),
            (ImGuiCol.Separator, line), (ImGuiCol.SeparatorHovered, border), (ImGuiCol.SeparatorActive, gold),
            (ImGuiCol.TableHeaderBg, Rgb(p.TableHeader)), (ImGuiCol.TableBorderStrong, line), (ImGuiCol.TableBorderLight, line),
            (ImGuiCol.TableRowBg, Vector4.Zero), (ImGuiCol.TableRowBgAlt, surface with { W = 0.55f }),
            (ImGuiCol.CheckMark, gold), (ImGuiCol.SliderGrab, gold with { W = 0.75f }), (ImGuiCol.SliderGrabActive, gold),
            (ImGuiCol.ResizeGrip, line), (ImGuiCol.ResizeGripHovered, border), (ImGuiCol.ResizeGripActive, gold),
            (ImGuiCol.ScrollbarBg, bg), (ImGuiCol.ScrollbarGrab, Rgb(p.ScrollGrab)),
            (ImGuiCol.ScrollbarGrabHovered, border), (ImGuiCol.ScrollbarGrabActive, gold),
            (ImGuiCol.TextSelectedBg, gold with { W = 0.28f }),
            (ImGuiCol.DragDropTarget, gold),
            (ImGuiCol.NavHighlight, gold),
            (ImGuiCol.ModalWindowDimBg, new Vector4(0.06f, 0.02f, 0.03f, 0.55f)),
        ];
    }

    private static Vector4 Rgb(uint rgb) => new(
        ((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);

    private readonly record struct Palette(
        uint Background, uint Surface, uint Hover, uint Active, uint Header, uint Border, uint Line,
        uint Text, uint Dim, uint Accent, uint Gold, uint Bad, uint TabSelected,
        uint Control, uint ControlHover, uint ControlActive, uint TableHeader,
        uint TitleBg, uint TitleActive, uint ScrollGrab, uint Knob);
}
