// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;
using static Content.Shared.Access.Components.IdCardConsoleComponent;

namespace Content.Shared._IS14.Access;

/// <summary>Individual acknowledgement: shared UI state may coalesce writes from multiple operators.</summary>
[Serializable, NetSerializable]
public sealed class IdCardWriteResultMessage : BoundUserInterfaceMessage
{
    public IdCardConsoleBoundUserInterfaceState State;

    public IdCardWriteResultMessage(IdCardConsoleBoundUserInterfaceState state)
    {
        State = state;
    }
}
