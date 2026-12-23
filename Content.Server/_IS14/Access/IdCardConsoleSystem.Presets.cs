// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._IS14.Access;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Robust.Shared.Prototypes;

namespace Content.Server.Access.Systems;

public sealed partial class IdCardConsoleSystem
{
    private void InitializeAccessPresets()
    {
        SubscribeLocalEvent<IdCardConsoleComponent, IdCardAccessPresetMessage>(OnAccessPreset);
    }

    private void EnsureAccessGroups(EntityUid uid, IdCardConsoleComponent component)
    {
        if (component.AccessGroupsInitialized)
            return;

        component.AccessGroupsInitialized = true;
        if (!component.UseAccessGroups)
            return;

        component.AccessLevels = component.AccessLevels
            .Concat(_prototype.EnumeratePrototypes<IdCardAccessGroupPrototype>().SelectMany(x => x.Access))
            .Where(x => _prototype.Index(x).CanAddToIdCard).Distinct().ToList();
        Dirty(uid, component);
    }

    private bool ValidateAccessEdit(IdCardConsoleComponent component, EntityUid target, EntityUid privileged,
        List<ProtoId<AccessLevelPrototype>> requested)
    {
        if (requested.Count > component.AccessLevels.Count || !requested.All(component.AccessLevels.Contains))
            return false;

        var old = _access.TryGetTags(target) ?? Array.Empty<ProtoId<AccessLevelPrototype>>();
        var permissions = _accessReader.FindAccessTags(privileged);
        return requested.Except(old).Concat(old.Except(requested))
            .Intersect(component.AccessLevels).All(permissions.Contains);
    }

    private void OnAccessPreset(EntityUid uid, IdCardConsoleComponent component, IdCardAccessPresetMessage args)
    {
        if (args.Actor is not { Valid: true } || !PrivilegedIdIsAuthorized(uid, component, out var privileged))
            return;

        var name = args.Name.Trim();
        if (name.Length is 0 or > IdCardConsoleComponent.MaxAccessPresetName || name.Any(char.IsControl))
            return;

        if (args.Delete)
        {
            component.AccessPresets.Remove(name);
        }
        else
        {
            var permissions = _accessReader.FindAccessTags(privileged.Value);
            if (args.Access.Count > component.AccessLevels.Count
                || !args.Access.All(x => component.AccessLevels.Contains(x) && permissions.Contains(x))
                || (!component.AccessPresets.ContainsKey(name)
                    && component.AccessPresets.Count >= IdCardConsoleComponent.MaxAccessPresets))
                return;

            component.AccessPresets[name] = args.Access.Distinct().ToList();
        }

        UpdateUserInterface(uid, component, args);
    }
}
