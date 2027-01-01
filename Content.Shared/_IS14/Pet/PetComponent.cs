using Content.Shared.Actions;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._IS14.Pet.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PetComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid? Overlord;

    [DataField]
    public List<ProtoId<PetOrderPrototype>> AvailableOrders = new();
    [DataField, AutoNetworkedField]
    public PetOrderType CurrentOrder;
}

[RegisterComponent]
public sealed partial class PetCreatorComponent : Component;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class PetOverlordComponent : Component
{
    [DataField]
    public HashSet<EntityUid> Pets = new HashSet<EntityUid>();

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    [AutoNetworkedField]
    public PetOrderType CurrentOrder = PetOrderType.Follow;

    [DataField]
    public EntProtoId StayAction = "IS14ActionPetStay";

    [DataField, AutoNetworkedField]
    public EntityUid? StayActionEntity;

    [DataField]
    public EntProtoId AttackAction = "IS14ActionPetAttack";

    [DataField, AutoNetworkedField]
    public EntityUid? AttackActionEntity;

    [DataField]
    public EntProtoId FollowAction = "IS14ActionPetFollow";

    [DataField, AutoNetworkedField]
    public EntityUid? FollowActionEntity;

    [DataField]
    public Dictionary<PetOrderType, LocId> BasePhrases = new Dictionary<PetOrderType, LocId>()
    {
        { PetOrderType.Attack, "PetBasePhraseAttack" },
        { PetOrderType.Follow, "PetBasePhraseFollow" },
        { PetOrderType.Stay, "PetBasePhraseStay" }
    };
}

[RegisterComponent]
public sealed partial class PetMakeOverlordOnOpenComponent : Component
{
    [DataField]
    public EntProtoId PetToSpawn = "IS14HoSDog";
}

[Serializable, NetSerializable]
public enum PetOrderType : byte
{
    Stay,
    Follow,
    Attack
}

public sealed partial class PetOrderActionEvent : InstantActionEvent
{
    [DataField("type")]
    public PetOrderType Type;
}
