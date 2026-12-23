// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Access;
using Robust.Shared.Prototypes;

namespace Content.Shared._IS14.Access;

/// <summary>
/// Console sections and bulk selection. Unlike job access groups, these never grant access at spawn.
/// Adding an access here also makes it available on consoles with UseAccessGroups enabled.
/// </summary>
[Prototype]
public sealed partial class IdCardAccessGroupPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public int Order;

    [DataField(required: true)]
    public Color BackgroundColor;

    [DataField(required: true)]
    public Color TextColor;

    [DataField(required: true)]
    public List<ProtoId<AccessLevelPrototype>> Access = new();
}
