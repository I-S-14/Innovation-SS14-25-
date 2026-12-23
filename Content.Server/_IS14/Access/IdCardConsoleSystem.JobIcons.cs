// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Roles;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Components;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;

namespace Content.Server.Access.Systems;

public sealed partial class IdCardConsoleSystem
{
    private bool ValidateConsoleJobIcon(ProtoId<JobIconPrototype>? requested, ProtoId<JobPrototype>? jobId)
    {
        if (requested == null)
            return true;
        return _prototype.TryIndex(requested, out var icon)
            && (icon.AllowSelection || (_prototype.TryIndex(jobId, out var job)
                && job.OverrideConsoleVisibility.GetValueOrDefault(job.SetPreference) && job.Icon == requested));
    }

    private void ApplyConsoleJobIcon(EntityUid target, ProtoId<JobIconPrototype>? requested, EntityUid player)
    {
        if (!_prototype.TryIndex(requested, out var icon))
            return;
        _idCard.TryChangeJobIcon(target, icon, player: player);
        if (TryComp<StationRecordKeyStorageComponent>(target, out var storage)
            && storage.Key is { } key && _record.TryGetRecord<GeneralStationRecord>(key, out var record))
        {
            record.JobIcon = icon.ID;
            _record.Synchronize(key);
        }
    }
}
