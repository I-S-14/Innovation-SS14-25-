// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Client._IS14.Controls;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;
using static Content.Shared.Access.Components.IdCardConsoleComponent;

namespace Content.Client.Access.UI;

public sealed partial class IdCardConsoleWindow
{
    private readonly List<ChoiceStripItem> _jobIconChoices = new();
    private bool _iconDirty;

    private Texture JobIconTexture(ProtoId<JobIconPrototype> id)
    {
        return IoCManager.Resolve<IEntityManager>().System<SpriteSystem>().Frame0(_prototypeManager.Index(id).Icon);
    }

    private void InitializeJobIconChoices()
    {
        JobPresetDropDown.SetItems(_jobPrototypeIds.Select(id =>
        {
            var job = _prototypeManager.Index<JobPrototype>(id);
            return new ChoiceStripItem(id, job.LocalizedName, Icon: JobIconTexture(job.Icon));
        }).ToList(), _defaultJob.Id);

        var jobNames = _prototypeManager.EnumeratePrototypes<JobPrototype>().GroupBy(job => job.Icon.Id)
            .ToDictionary(group => group.Key, group => group.First().LocalizedName);
        foreach (var icon in _prototypeManager.EnumeratePrototypes<JobIconPrototype>())
        {
            if (!icon.AllowSelection)
                continue;
            var caption = !string.IsNullOrEmpty(icon.JobName) ? icon.LocalizedJobName
                : jobNames.GetValueOrDefault(icon.ID);
            if (icon.ID == "JobIconUnknown")
                caption = Loc.GetString("is14-id-job-icon-unknown");
            if (caption == null)
                continue;
            _jobIconChoices.Add(new ChoiceStripItem(icon.ID, caption, Icon: JobIconTexture(icon.ID)));
        }
        _jobIconChoices.Sort((a, b) => string.Compare(a.Caption, b.Caption, StringComparison.CurrentCulture));
        JobIconDropDown.SetItems(_jobIconChoices, "JobIconUnknown");
        JobIconDropDown.OnItemSelected += id =>
        {
            _iconDirty = id != (_lastState?.TargetIdJobIcon.Id ?? "JobIconUnknown");
            RefreshAccessActions();
        };
    }

    private void UpdateJobIconChoice(IdCardConsoleBoundUserInterfaceState state, bool reset)
    {
        var selected = reset || !_iconDirty ? state.TargetIdJobIcon.Id : JobIconDropDown.SelectedId;
        SetJobIconChoice(selected ?? "JobIconUnknown");
    }

    private void SetJobIconChoice(string selected)
    {
        if (_jobIconChoices.All(item => item.Id != selected)
            && _prototypeManager.TryIndex<JobIconPrototype>(selected, out var icon))
        {
            _jobIconChoices.Add(new ChoiceStripItem(selected,
                string.IsNullOrEmpty(icon.JobName) ? Loc.GetString("is14-id-job-icon-current") : icon.LocalizedJobName,
                Icon: JobIconTexture(selected)));
        }
        JobIconDropDown.SetItems(_jobIconChoices, selected);
    }
}
