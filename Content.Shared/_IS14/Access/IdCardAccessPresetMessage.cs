// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Access;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._IS14.Access;

[Serializable, NetSerializable]
public sealed class IdCardAccessPresetMessage : BoundUserInterfaceMessage
{
    public string Name;
    public List<ProtoId<AccessLevelPrototype>> Access;
    public bool Delete;

    public IdCardAccessPresetMessage(string name, List<ProtoId<AccessLevelPrototype>> access, bool delete)
    {
        Name = name;
        Access = access;
        Delete = delete;
    }
}
