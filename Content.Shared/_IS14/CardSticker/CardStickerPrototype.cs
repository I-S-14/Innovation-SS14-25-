using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._IS14.CardSticker;

[Prototype]
public sealed partial class CardStickerPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField] public LocId Name { get; private set; } = default!;

    [DataField(required: true)]
    public SpriteSpecifier Icon { get; private set; } = default!;
}
