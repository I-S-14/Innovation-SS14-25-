using Content.Shared._IS14.CardSticker;
using Content.Shared.PDA;
using Content.Shared.Preferences.Loadouts;

namespace Content.Shared.Station.Systems;

public sealed partial class StationSpawningSystem
{
    [Dependency] private readonly CardStickerSystem _cardStickerSystem = default!;

    private void ApplyCardStickerLoadout(EntityUid entity, RoleLoadout loadout)
    {
        if (!_inventory.TryGetSlotEntity(entity, "id", out var id))
            return;

        var card = id.Value;
        if (TryComp<PdaComponent>(card, out var pda))
        {
            if (pda.ContainedId is not { } containedId)
                return;

            card = containedId;
        }

        if (!TryComp<CardStickerTargetComponent>(card, out var target))
            return;

        foreach (var selections in loadout.SelectedLoadouts.Values)
        {
            foreach (var selection in selections)
            {
                if (!ProtoMan.Resolve(selection.Prototype, out var prototype) ||
                    !ProtoMan.Resolve(prototype.CardSticker, out var sticker))
                    continue;

                _cardStickerSystem.AttachStickerOnCard((card, target), sticker);
                return;
            }
        }
    }
}
