// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Client._IS14.Access;
using Content.Client._IS14.Controls;
using Content.Shared._IS14.Access;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Prototypes;
using static Content.Shared.Access.Components.IdCardConsoleComponent;

namespace Content.Client.Access.UI;

public sealed partial class IdCardConsoleWindow
{
    private sealed record AccessSection(string Id, string Name, Color Accent,
        List<ProtoId<AccessLevelPrototype>> Access);

    private readonly List<AccessSection> _accessGroups = new();
    private readonly List<ProtoId<AccessLevelPrototype>> _visibleAccess = new();
    private readonly Dictionary<string, (IconTile Choice, IS14GroupToggleButton Toggle)> _groupRows = new();
    private IdCardConsoleBoundUserInterfaceState? _lastState;
    private string? _selectedGroup;
    private string? _pendingPresetName;
    private bool _accessDirty;
    private bool _jobPresetDirty;
    private bool _editorEnabled;
    private Guid _pendingWrite;
    private bool _writeRejected;
    private List<ProtoId<AccessLevelPrototype>>? _draftExpectedAccess;

    public void ReceiveWriteResult(IdCardConsoleBoundUserInterfaceState state)
    {
        if (_pendingWrite != Guid.Empty && state.WriteRequestId == _pendingWrite)
            UpdateState(state);
    }

    private void InitializeAccessEditor()
    {
        PresetDropDown.SetItems(Array.Empty<ChoiceStripItem>(), null);
        PresetNameEdit.IsValid = text => text.Length <= MaxAccessPresetName && !text.Any(char.IsControl);
        PresetNameEdit.OnTextChanged += _ => RefreshAccessActions();

        PresetAddButton.OnPressed += _ => LoadAccessPreset(false);
        PresetReplaceButton.OnPressed += _ => LoadAccessPreset(true);
        PresetSaveButton.OnPressed += _ => SaveAccessPreset();
        PresetDeleteButton.OnPressed += _ =>
        {
            if (PresetDropDown.SelectedId is { } name)
                _owner.SavePreset(name, new(), true);
        };
        GrantVisibleButton.OnPressed += _ => SetAccessGroup(_visibleAccess, true);
        RevokeVisibleButton.OnPressed += _ => SetAccessGroup(_visibleAccess, false);

        // Reuse the upstream state adapter, with stable IS14 rows in place of the old button grid.
        var levels = _accessButtons.ButtonsList.Select(x => (x.Key, x.Value.Text)).ToList();
        _accessButtons.RemoveAllChildren();
        _accessButtons.ButtonsList.Clear();
        foreach (var (id, text) in levels)
        {
            _accessButtons.ButtonsList.Add(id, new IS14SelectionButton
            {
                Name = $"Access_{id.Id}", Text = text,
            });
        }

        var remaining = _accessButtons.ButtonsList.Keys.ToHashSet();
        foreach (var group in _prototypeManager.EnumeratePrototypes<IdCardAccessGroupPrototype>()
                     .OrderBy(x => x.Order).ThenBy(x => x.ID))
        {
            var access = group.Access.Where(remaining.Remove).ToList();
            if (access.Count > 0)
                AddAccessGroup(group.ID, Loc.GetString(group.Name), DepartmentColor(group.ID), access);
        }
        if (remaining.Count > 0)
            AddAccessGroup("other", Loc.GetString("is14-id-other"), IS14Palette.Muted, remaining.ToList());
        _selectedGroup = _accessGroups.FirstOrDefault()?.Id;

        ApplyAccessButton.OnPressed += _ => SubmitData();
        ResetAccessButton.OnPressed += _ => ResetAccessDraft();
        FullNameLineEdit.OnTextChanged += _ => RefreshAccessActions();
        JobTitleLineEdit.OnTextChanged += _ => RefreshAccessActions();
        PresetDropDown.OnItemSelected += id =>
        {
            PresetNameEdit.Text = id;
            RefreshAccessActions();
        };
        RefreshAccessActions();
    }

    private static Color DepartmentColor(string id) => id switch
    {
        "IS14Medical" => Color.FromHex("#6DBBDE"),
        "IS14Engineering" => Color.FromHex("#E4B85B"),
        "IS14Security" => Color.FromHex("#D97979"),
        "IS14Science" => Color.FromHex("#B39ADB"),
        "IS14Cargo" => Color.FromHex("#C29D70"),
        "IS14Service" => Color.FromHex("#84B98A"),
        "IS14Command" => Color.FromHex("#6B91D6"),
        "IS14CentralCommand" => Color.FromHex("#67B3A1"),
        _ => IS14Palette.Muted,
    };

    private void AddAccessGroup(string id, string name, Color accent, List<ProtoId<AccessLevelPrototype>> access)
    {
        var group = new AccessSection(id, name, accent, access);
        _accessGroups.Add(group);
        var row = new IdCardAccessGroupRow();
        var toggle = row.Toggle;
        toggle.Name = $"GroupToggle_{id}";
        var choice = row.Choice;
        choice.Name = $"Department_{id}";
        choice.Caption = name;
        choice.OnPressed += _ =>
        {
            _selectedGroup = id;
            AccessScroll.VScroll = 0;
            RefreshAccessActions();
        };
        toggle.OnPressed += _ =>
        {
            var editable = access.Where(level => !_accessButtons.ButtonsList[level].Disabled).ToList();
            if (editable.Count > 0)
                SetAccessGroup(editable, !editable.All(level => _accessButtons.ButtonsList[level].Pressed));
        };
        GroupNavigation.AddChild(row);
        _groupRows.Add(id, (choice, toggle));
        foreach (var level in access.OrderBy(x => _accessButtons.ButtonsList[x].Text, StringComparer.CurrentCulture))
            AccessLevelControlContainer.AddChild(_accessButtons.ButtonsList[level]);
    }

    private void SetAccessGroup(IEnumerable<ProtoId<AccessLevelPrototype>> access, bool enabled)
    {
        foreach (var id in access)
        {
            if (_accessButtons.ButtonsList.TryGetValue(id, out var button) && !button.Disabled)
                button.Pressed = enabled;
        }
        MarkAccessDraft();
    }

    private void ResetAccessDraft()
    {
        if (_lastState == null)
            return;
        _accessDirty = false;
        _jobPresetDirty = false;
        _draftExpectedAccess = null;
        _writeRejected = false;
        FullNameLineEdit.Text = _lastState.TargetIdFullName ?? string.Empty;
        JobTitleLineEdit.Text = _lastState.TargetIdJobTitle ?? string.Empty;
        UpdateState(_lastState);
    }

    private void LoadAccessPreset(bool replace)
    {
        if (_lastState == null || PresetDropDown.SelectedId is not { } name
            || !_lastState.Presets.TryGetValue(name, out var access))
            return;
        if (replace)
            SetAllAccess(false);
        SetAccessGroup(access, true);
    }

    private void SaveAccessPreset()
    {
        var name = PresetNameEdit.Text.Trim();
        if (name.Length == 0)
            return;
        _pendingPresetName = name;
        _owner.SavePreset(name, _accessButtons.ButtonsList
            .Where(x => x.Value.Pressed && !x.Value.Disabled).Select(x => x.Key).ToList());
    }

    private bool BeginAccessState(IdCardConsoleBoundUserInterfaceState state, bool enabled)
    {
        if (_pendingWrite != Guid.Empty && state.WriteRequestId == _pendingWrite)
            _writeRejected = !state.WriteAccepted;
        var reset = _lastState == null || state.Target != _lastState.Target
            || state.Privileged != _lastState.Privileged
            || !enabled || (_pendingWrite != Guid.Empty && state.WriteRequestId == _pendingWrite)
            || !(state.AllowedModifyAccessList ?? new()).ToHashSet()
                .SetEquals(_lastState.AllowedModifyAccessList ?? new());
        if (reset)
        {
            _accessDirty = false;
            _jobPresetDirty = false;
            _pendingWrite = Guid.Empty;
            _draftExpectedAccess = null;
        }
        _lastState = state;
        _editorEnabled = enabled;
        return reset;
    }

    private void UpdateAccessDraft(IdCardConsoleBoundUserInterfaceState state, bool enabled)
    {
        PrivilegedIdButton.IconPath = state.IsPrivilegedIdPresent
            ? "/Textures/Interface/VerbIcons/eject.svg.192dpi.png"
            : "/Textures/Interface/VerbIcons/insert.svg.192dpi.png";
        TargetIdButton.IconPath = state.IsTargetIdPresent
            ? "/Textures/Interface/VerbIcons/eject.svg.192dpi.png"
            : "/Textures/Interface/VerbIcons/insert.svg.192dpi.png";

        PrivilegedIdButton.Accent = state.IsPrivilegedIdPresent ? IS14Palette.Warn : IS14Palette.Good;
        TargetIdButton.Accent = state.IsTargetIdPresent ? IS14Palette.Warn : IS14Palette.Good;

        var selected = _accessDirty
            ? _accessButtons.ButtonsList.Where(x => x.Value.Pressed).Select(x => x.Key).ToList()
            : state.TargetIdAccessList?.ToList() ?? new();
        _accessButtons.UpdateState(selected, enabled && _pendingWrite == Guid.Empty
            ? state.AllowedModifyAccessList?.ToList() ?? new() : new());

        var selectedPreset = PresetDropDown.SelectedId;
        if (_pendingPresetName != null && state.Presets.ContainsKey(_pendingPresetName))
        {
            selectedPreset = _pendingPresetName;
            _pendingPresetName = null;
        }
        if (selectedPreset == null || !state.Presets.ContainsKey(selectedPreset))
            selectedPreset = state.Presets.Keys.OrderBy(x => x, StringComparer.CurrentCulture).FirstOrDefault();
        PresetDropDown.SetItems(state.Presets.Keys.OrderBy(x => x, StringComparer.CurrentCulture)
            .Select(name => new ChoiceStripItem(name, name)).ToList(), selectedPreset);
        RefreshAccessActions();
    }

    private void MarkAccessDraft()
    {
        if (!_accessDirty)
            _draftExpectedAccess = _lastState?.TargetIdAccessList?.ToList();
        _writeRejected = false;
        _accessDirty = true;
        RefreshAccessActions();
    }

    private void RefreshAccessActions()
    {
        var enabled = _editorEnabled && _pendingWrite == Guid.Empty;
        var original = _lastState?.TargetIdAccessList?.ToHashSet() ?? new();
        var added = _accessButtons.ButtonsList.Count(x => x.Value.Pressed && !original.Contains(x.Key));
        var removed = _accessButtons.ButtonsList.Count(x => !x.Value.Pressed && original.Contains(x.Key));
        var dirty = added + removed > 0 || FullNameLineEdit.Text != (_lastFullName ?? string.Empty)
            || JobTitleLineEdit.Text != (_lastJobTitle ?? string.Empty)
            || _jobPresetDirty;
        ApplyAccessButton.Disabled = !enabled || !dirty;
        ResetAccessButton.Disabled = !enabled || !dirty;
        JobPresetDropDown.Disabled = !enabled;
        FullNameLineEdit.Editable = JobTitleLineEdit.Editable = enabled;
        SelectAllButton.Disabled = DeselectAllButton.Disabled = !enabled;
        PresetNameEdit.Editable = enabled;
        var hasPreset = _lastState?.Presets.ContainsKey(PresetDropDown.SelectedId ?? string.Empty) == true;
        PresetDropDown.Disabled = !enabled || !hasPreset;
        PresetAddButton.Disabled = PresetReplaceButton.Disabled = PresetDeleteButton.Disabled = !enabled || !hasPreset;
        var presetName = PresetNameEdit.Text.Trim();
        var overwrite = _lastState?.Presets.ContainsKey(presetName) == true;
        PresetSaveButton.Disabled = !enabled || presetName.Length == 0
            || (!overwrite && _lastState?.Presets.Count >= MaxAccessPresets);
        PresetSaveButton.Text = Loc.GetString(overwrite ? "is14-id-overwrite-preset" : "is14-id-save-preset");
        PresetSaveButton.Accent = overwrite ? IS14Palette.Warn : IS14Palette.Good;
        PresetCountLabel.Text = $"{_lastState?.Presets.Count ?? 0}/{MaxAccessPresets}";
        PresetCountLabel.ToolTip = Loc.GetString("is14-id-preset-help");

        foreach (var (id, button) in _accessButtons.ButtonsList)
        {
            if (_pendingWrite != Guid.Empty)
                button.Disabled = true;
            if (button is IS14SelectionButton row)
            {
                row.ReadOnly = !_editorEnabled || _lastState?.AllowedModifyAccessList?.Contains(id) != true;
                row.Changed = button.Pressed != original.Contains(id);
            }
        }
        var status = !_editorEnabled ? MissingCardStatus()
            : _pendingWrite != Guid.Empty ? "is14-id-pending" : _writeRejected ? "is14-id-rejected"
            : dirty ? "is14-id-draft" : "is14-id-saved";
        DraftStatusLabel.Text = Loc.GetString(status);
        DraftStatusLabel.FontColorOverride = _writeRejected ? IS14Palette.Bad
            : dirty ? IS14Palette.Warn : IS14Palette.Text;
        ChangesLabel.Text = Loc.GetString("is14-id-change-summary", ("added", added), ("removed", removed));
        AuthorizationStatus.Text = Loc.GetString(_lastState?.IsPrivilegedIdAuthorized == true
            ? "is14-id-authorized" : "is14-id-not-authorized");
        AuthorizationStatus.FontColorOverride = _lastState?.IsPrivilegedIdAuthorized == true
            ? IS14Palette.Good : IS14Palette.Muted;
        if (_lastState?.IsPrivilegedIdPresent != true)
            PrivilegedIdLabel.Text = Loc.GetString("is14-id-empty-slot");
        if (_lastState?.IsTargetIdPresent != true)
            TargetIdLabel.Text = Loc.GetString("is14-id-empty-slot");
        PrivilegedIdLabel.ToolTip = PrivilegedIdLabel.Text;
        TargetIdLabel.ToolTip = TargetIdLabel.Text;
        foreach (var group in _accessGroups)
        {
            var editable = group.Access.Where(id => _lastState?.AllowedModifyAccessList?.Contains(id) == true)
                .ToList();
            var count = editable.Count(id => _accessButtons.ButtonsList[id].Pressed);
            var (choice, toggle) = _groupRows[group.Id];
            choice.Selected = group.Id == _selectedGroup;
            choice.Detail = $"{count}/{editable.Count}";
            toggle.State = count == 0 ? IS14GroupToggleButton.SelectionState.None
                : count == editable.Count ? IS14GroupToggleButton.SelectionState.All
                : IS14GroupToggleButton.SelectionState.Partial;
            toggle.Disabled = !enabled || editable.Count == 0;
        }
        FilterAccessGroups();
    }

    private string MissingCardStatus()
    {
        if (_lastState?.IsPrivilegedIdPresent != true)
            return "is14-id-need-authorization";
        return _lastState.IsPrivilegedIdAuthorized ? "is14-id-need-target" : "is14-id-access-denied";
    }

    private void FilterAccessGroups()
    {
        _visibleAccess.Clear();
        foreach (var group in _accessGroups)
        {
            foreach (var id in group.Access)
            {
                var button = _accessButtons.ButtonsList[id];
                button.Visible = group.Id == _selectedGroup;
                if (button.Visible)
                    _visibleAccess.Add(id);
            }
        }
        var section = _accessGroups.FirstOrDefault(x => x.Id == _selectedGroup);
        GroupTitleLabel.Text = section?.Name;
        GroupTitleLabel.FontColorOverride = section?.Accent ?? IS14Palette.Accent;
        GroupSummaryLabel.Text = Loc.GetString("is14-id-visible-summary", ("count", _visibleAccess.Count),
            ("selected", _visibleAccess.Count(x => _accessButtons.ButtonsList[x].Pressed)));
        var canModify = _editorEnabled && _pendingWrite == Guid.Empty
            && _visibleAccess.Any(x => !_accessButtons.ButtonsList[x].Disabled);
        GrantVisibleButton.Disabled = RevokeVisibleButton.Disabled = !canModify;
        EmptyAccessLabel.Visible = _visibleAccess.Count == 0;
    }
}
