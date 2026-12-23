// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Client._IS14.Controls;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client.Access.UI;

public sealed partial class IdCardConsoleWindow
{
    private Texture JobIconTexture(ProtoId<JobIconPrototype> id)
    {
        return IoCManager.Resolve<IEntityManager>().System<SpriteSystem>().Frame0(_prototypeManager.Index(id).Icon);
    }

    private void InitializeJobPresetChoices()
    {
        JobPresetDropDown.SetItems(_jobPrototypeIds.Select(id =>
        {
            var job = _prototypeManager.Index<JobPrototype>(id);
            return new ChoiceStripItem(id, job.LocalizedName, Icon: JobIconTexture(job.Icon));
        }).ToList(), _defaultJob.Id);
    }
}
