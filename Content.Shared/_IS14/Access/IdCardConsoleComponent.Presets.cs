// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

// Extends the upstream component without requiring replacement prototypes on every map.
namespace Content.Shared.Access.Components;

public sealed partial class IdCardConsoleComponent
{
    public const int MaxAccessPresets = 16;
    public const int MaxAccessPresetName = 48;

    /// <summary>Disable on restricted consoles that provide an explicit AccessLevels whitelist.</summary>
    [DataField]
    public bool UseAccessGroups = true;

    /// <summary>Shared by operators of this console; retained when serializing the entity.</summary>
    [DataField]
    public Dictionary<string, List<ProtoId<AccessLevelPrototype>>> AccessPresets = new();

    public Guid WriteRequestId;
    public bool WriteAccepted;
    public bool AccessGroupsInitialized;
}
