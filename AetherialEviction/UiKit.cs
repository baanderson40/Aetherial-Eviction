using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Utility;

namespace AetherialEviction;

/// <summary>Shared widgets: cards, pills, switches, segmented controls, sliders and tooltips. Colours come from <see cref="UiTheme.Current"/>.</summary>
internal static class UiKit
{
    private static float S => ImGuiHelpers.GlobalScale;
    private static UiTheme T => UiTheme.Current;
    private static uint U32(Vector4 color) => ImGui.GetColorU32(color);

    private static bool _gateOpen;
    private static string? _gateNote;

    private static Vector2 _cardStart;
    private static float _cardWidth;
    private static bool _inCard;

    private static string? _activeNumber;
    private static readonly Dictionary<string, string> NumberBuffers = [];

    internal static Vector4 Tint(Vector4 color, float amount) => UiTheme.Blend(T.Card, color, amount);

    // ---------------------------------------------------------------- tooltips and gating

    /// <summary>Grey out controls until <see cref="EndGate"/> when <paramref name="applies"/> is false; the note shows in their tooltips.</summary>
    internal static void Gate(bool applies, string note)
    {
        if (applies)
            return;
        ImGui.BeginDisabled();
        _gateNote = note;
        _gateOpen = true;
    }

    internal static void EndGate()
    {
        if (!_gateOpen)
            return;
        ImGui.EndDisabled();
        _gateNote = null;
        _gateOpen = false;
    }

    /// <summary>Tooltip for the item just drawn; also shown while the item is greyed out.</summary>
    internal static void Tip(string text)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            return;
        // Tooltips for greyed-out controls are submitted while ImGui's disabled state is active; force full opacity.
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24f);
        ImGui.PushStyleColor(ImGuiCol.Text, T.Text);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
        if (_gateNote != null)
        {
            ImGui.Spacing();
            ImGui.TextColored(T.Gold, _gateNote);
        }

        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar();
    }

    // ---------------------------------------------------------------- text

    /// <summary>Wrapped text in the given colour (theme text by default).</summary>
    internal static void Wrapped(string text, Vector4? color = null)
    {
        if (color is { } c)
            ImGui.PushStyleColor(ImGuiCol.Text, c);
        ImGui.TextWrapped(text);
        if (color is not null)
            ImGui.PopStyleColor();
    }

    /// <summary>One-line text cut with "..." to the available width; the full text shows on hover.</summary>
    internal static void EllipsizedText(string text, Vector4? color = null)
    {
        var display = Ellipsize(text, AvailableWidth());
        if (color is { } c)
            ImGui.PushStyleColor(ImGuiCol.Text, c);
        ImGui.TextUnformatted(display);
        if (color is not null)
            ImGui.PopStyleColor();
        if (display != text)
            Tip(text);
    }

    internal static string Ellipsize(string text, float maxWidth)
    {
        if (ImGui.CalcTextSize(text).X <= maxWidth)
            return text;
        const string dots = "...";
        var room = maxWidth - ImGui.CalcTextSize(dots).X;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid]).X <= room) lo = mid; else hi = mid - 1;
        }

        return text[..lo].TrimEnd() + dots;
    }

    /// <summary>Width from the cursor to the open card's inner edge, or to the window's content edge outside cards.</summary>
    internal static float AvailableWidth()
    {
        if (!_inCard)
            return Math.Max(1f, ImGui.GetContentRegionAvail().X);
        return Math.Max(1f, _cardStart.X + _cardWidth - 10f * S - ImGui.GetCursorScreenPos().X);
    }

    /// <summary>Standard width for fields, sliders and segmented rows.</summary>
    internal static float ControlWidth => Math.Max(120f * S, Math.Min(AvailableWidth(), 320f * S));

    // ---------------------------------------------------------------- cards and headers

    /// <summary>Open a rounded card with a gold icon and title, an optional pill and a dim subtitle. Pair with <see cref="EndCard"/>.</summary>
    internal static void BeginCard(FontAwesomeIcon icon, string title, string? pill = null, Vector4? pillColor = null, string? pillTip = null)
    {
        var s = S;
        var pad = 10f * s;
        var dl = ImGui.GetWindowDrawList();
        _cardStart = ImGui.GetCursorScreenPos();
        _cardWidth = Math.Max(120f * s, ImGui.GetContentRegionAvail().X);
        _inCard = true;
        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(_cardStart + new Vector2(pad, pad * 0.8f));
        ImGui.BeginGroup();
        // Wrap positions are window-local.
        ImGui.PushTextWrapPos(_cardStart.X - ImGui.GetWindowPos().X + ImGui.GetScrollX() + _cardWidth - pad);
        using (Plugin.PluginInterface.UiBuilder.IconFontHandle.Push())
            ImGui.TextColored(T.Gold, icon.ToIconString());
        ImGui.SameLine();
        ImGui.TextColored(T.Gold, title);
        if (pill != null)
        {
            ImGui.SameLine();
            Pill(pill, pillColor ?? T.Accent);
            if (pillTip != null)
                Tip(pillTip);
        }

        ImGui.Spacing();
    }

    internal static void EndCard()
    {
        var s = S;
        ImGui.PopTextWrapPos();
        ImGui.EndGroup();
        var bottom = ImGui.GetItemRectMax().Y + 10f * s * 0.8f;
        var round = 4f * s;
        var dl = ImGui.GetWindowDrawList();
        dl.ChannelsSetCurrent(0);
        dl.AddRectFilled(_cardStart, new Vector2(_cardStart.X + _cardWidth, bottom), U32(T.Card), round);
        dl.AddRect(_cardStart, new Vector2(_cardStart.X + _cardWidth, bottom), U32(T.Grid), round);
        dl.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(_cardStart.X, bottom));
        ImGui.Dummy(new Vector2(1f, 8f * s));
        _inCard = false;
    }

    /// <summary>A gold sub-title with a thin gold rule beneath it, for groups inside a card.</summary>
    internal static void SectionHeader(string title)
    {
        ImGui.TextColored(T.Gold, title);
        var p = ImGui.GetCursorScreenPos();
        var y = p.Y - ImGui.GetStyle().ItemSpacing.Y * 0.5f;
        ImGui.GetWindowDrawList().AddLine(new Vector2(p.X, y), new Vector2(p.X + AvailableWidth(), y),
            U32(T.Gold with { W = 0.35f }), Math.Max(1f, S));
        ImGui.Dummy(new Vector2(1f, 2f * S));
    }

    // ---------------------------------------------------------------- pills

    private static Vector2 PillSize(string text)
    {
        var t = ImGui.CalcTextSize(text);
        return new Vector2(t.X + 12f * S, t.Y + 2f * S);
    }

    /// <summary>Small read-only rounded badge on the current line.</summary>
    internal static void Pill(string text, Vector4 color)
    {
        var s = S;
        var size = PillSize(text);
        var h = ImGui.GetTextLineHeight();
        var p = ImGui.GetCursorScreenPos();
        p.Y += MathF.Round(Math.Max(0f, (h - size.Y) * 0.5f));
        ImGui.Dummy(new Vector2(size.X, h));
        var dl = ImGui.GetWindowDrawList();
        dl.AddRectFilled(p, p + size, U32(Tint(color, 0.18f)), size.Y * 0.5f);
        dl.AddRect(p, p + size, U32(Tint(color, 0.55f)), size.Y * 0.5f);
        dl.AddText(p + new Vector2(6f * s, 1f * s), U32(color), text);
    }

    /// <summary>"Label  [active]" status row with a hover tooltip over the label and pill.</summary>
    internal static void StatusRow(string label, bool active, string tip, string on = "active", string off = "inactive")
    {
        ImGui.TextUnformatted(label);
        ImGui.SameLine();
        Pill(active ? on : off, active ? T.Accent : T.Dim);
        Tip(tip);
    }

    // ---------------------------------------------------------------- buttons

    /// <summary>Red-tinted button for destructive actions.</summary>
    internal static bool DangerButton(string label, string tip)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Tint(T.Bad, 0.30f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Tint(T.Bad, 0.45f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Tint(T.Bad, 0.60f));
        ImGui.PushStyleColor(ImGuiCol.Border, Tint(T.Bad, 0.70f));
        var clicked = ImGui.Button(label);
        ImGui.PopStyleColor(4);
        Tip(tip);
        return clicked;
    }

    internal static bool Button(string label, string tip)
    {
        var clicked = ImGui.Button(label);
        Tip(tip);
        return clicked;
    }

    // ---------------------------------------------------------------- switches

    /// <summary>Just the on/off switch (no label). True when clicked; the value flips unless the control is gated.</summary>
    internal static bool Switch(string id, ref bool value, string tip)
    {
        var s = S;
        var size = new Vector2(34f * s, 18f * s);
        var p = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##{id}", size);
        var hovered = ImGui.IsItemHovered();
        Tip(tip);
        var dl = ImGui.GetWindowDrawList();
        var track = value ? Tint(T.Accent, hovered ? 0.95f : 0.8f) : hovered ? T.ControlHover : T.Control;
        dl.AddRectFilled(p, p + size, U32(track), size.Y * 0.5f);
        if (!value)
            dl.AddRect(p, p + size, U32(T.Edge), size.Y * 0.5f);
        if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible)
            dl.AddRect(p - new Vector2(2f * s), p + size + new Vector2(2f * s), U32(T.Gold), size.Y * 0.5f + 2f * s);
        var knobX = value ? p.X + size.X - size.Y * 0.5f : p.X + size.Y * 0.5f;
        dl.AddCircleFilled(new Vector2(knobX, p.Y + size.Y * 0.5f), size.Y * 0.5f - 2.5f * s, U32(value ? T.Knob : T.Dim));
        if (clicked)
            value = !value;
        return clicked;
    }

    /// <summary>On/off switch with a wrapped label to its right. Clicking the label toggles it too.</summary>
    internal static bool Toggle(string id, string label, ref bool value, string tip)
    {
        var clicked = Switch(id, ref value, tip);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextWrapped(label);
        if (ImGui.IsItemClicked() && !_gateOpen)
        {
            value = !value;
            clicked = true;
        }

        Tip(tip);
        return clicked;
    }

    // ---------------------------------------------------------------- segmented control

    /// <summary>Choice shown as joined, equal-width buttons. The selected one is gold; one tooltip covers the row.</summary>
    internal static bool Segmented(string id, string[] labels, ref int selected, string tip)
    {
        var s = S;
        var height = ImGui.GetFrameHeight();
        var radius = Math.Min(8f * s, height * 0.5f);
        var need = (labels.Max(l => ImGui.CalcTextSize(l).X) + 16f * s) * labels.Length;
        var width = Math.Max(20f * s, Math.Min(Math.Max(ControlWidth, need), Math.Max(ControlWidth, AvailableWidth())));
        var each = MathF.Floor(width / labels.Length);
        var changed = false;
        var dl = ImGui.GetWindowDrawList();
        ImGui.PushID(id);
        ImGui.BeginGroup();
        for (var i = 0; i < labels.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine(0f, 0f);
            var w = i == labels.Length - 1 ? width - each * (labels.Length - 1) : each;
            var p = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"##seg{i}", new Vector2(w, height)) && selected != i)
            {
                selected = i;
                changed = true;
            }

            var hovered = ImGui.IsItemHovered();
            if (hovered)
                ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
            var on = selected == i;
            var flags = labels.Length == 1 ? ImDrawFlags.RoundCornersAll
                : i == 0 ? ImDrawFlags.RoundCornersLeft
                : i == labels.Length - 1 ? ImDrawFlags.RoundCornersRight : ImDrawFlags.RoundCornersNone;
            var max = p + new Vector2(w, height);
            dl.AddRectFilled(p, max, U32(on ? Tint(T.Gold, hovered ? 0.42f : 0.34f) : hovered ? T.ControlHover : T.Control), radius, flags);
            dl.AddRect(p, max, U32(on ? T.Gold : T.Edge), radius, flags);
            if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible)
                dl.AddRect(p - new Vector2(s), max + new Vector2(s), U32(T.Gold), radius, flags);
            var size = ImGui.CalcTextSize(labels[i]);
            dl.PushClipRect(p, max, true);
            dl.AddText(new Vector2(p.X + Math.Max(6f * s, (w - size.X) * 0.5f), p.Y + (height - size.Y) * 0.5f),
                U32(on ? T.Text : T.Dim), labels[i]);
            dl.PopClipRect();
        }

        ImGui.EndGroup();
        ImGui.PopID();
        Tip(tip);
        return changed;
    }

    // ---------------------------------------------------------------- sliders and fields

    /// <summary>Write a slider's value inside its bar, at the end away from the thumb. Call right after the slider.</summary>
    private static void SliderValue(string text, float frac)
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var size = ImGui.CalcTextSize(text);
        var x = frac < 0.5f ? max.X - size.X - 8f * S : min.X + 8f * S;
        ImGui.GetWindowDrawList().AddText(new Vector2(x, min.Y + (max.Y - min.Y - size.Y) * 0.5f), U32(T.Text), text);
    }

    internal static bool SliderInt(string id, string label, ref int value, int min, int max, string tip)
    {
        ImGui.TextWrapped(label);
        ImGui.SetNextItemWidth(ControlWidth);
        var changed = ImGui.SliderInt($"##{id}", ref value, min, max, "");
        SliderValue(value.ToString(CultureInfo.CurrentCulture), max > min ? (value - min) / (float)(max - min) : 0f);
        Tip(tip);
        return changed;
    }

    /// <summary>Float input with its label above the field.</summary>
    internal static bool InputFloat(string id, string label, ref float value, float step, float stepFast, string format, string tip)
    {
        ImGui.TextWrapped(label);
        ImGui.SetNextItemWidth(Math.Min(ControlWidth, 160f * S));
        var changed = ImGui.InputFloat($"##{id}", ref value, step, stepFast, format);
        Tip(tip);
        return changed;
    }

    /// <summary>
    /// Whole-number input with thousands separators. Only digits are read while typing, so "3,600" can be pasted.
    /// The value is clamped to <paramref name="min"/>-<paramref name="max"/>.
    /// </summary>
    internal static bool NumberField(string id, string label, ref int value, int min, int max, string tip)
    {
        ImGui.TextWrapped(label);
        var text = _activeNumber == id && NumberBuffers.TryGetValue(id, out var typed)
            ? typed
            : value.ToString("N0", CultureInfo.CurrentCulture);
        ImGui.SetNextItemWidth(Math.Min(ControlWidth, 160f * S));
        var edited = ImGui.InputText($"##{id}", ref text, 16, ImGuiInputTextFlags.AutoSelectAll);
        var active = ImGui.IsItemActive();
        Tip(tip);
        if (active)
        {
            _activeNumber = id;
            NumberBuffers[id] = text;
        }
        else if (_activeNumber == id)
        {
            _activeNumber = null;
            NumberBuffers.Remove(id);
        }

        if (!edited)
            return false;
        var digits = new string(text.Where(char.IsAsciiDigit).ToArray());
        long parsed = digits.Length == 0 ? min : long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : max;
        var clamped = (int)Math.Clamp(parsed, min, max);
        if (clamped == value)
            return false;
        value = clamped;
        return true;
    }
}
