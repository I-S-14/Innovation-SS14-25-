// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.IntegrationTests.Fixtures;
using Content.Shared._IS14.CardSticker;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Preferences;
using Content.Shared.Station.Systems;
using Robust.Client.GameObjects;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._IS14;

public sealed class IdCardRespriteTest : GameTest
{
    [TestCase("IS14_IdCardHosMilitia", "head_of_security")]
    [TestCase("IS14_IdCardMedOfficer", "brigmedic")]
    [TestCase("IS14_IdCardPilot", "pilot")]
    [TestCase("IS14_IdCardIVK", "justice_officer")]
    [TestCase("IS14_IdCardAgitator", "agitator")]
    [TestCase("IS14_IdCardStateProtectionOfficer", "state_protection_officer")]
    public async Task CardDisplaysItsRoleSprite(string prototype, string expectedState)
    {
        EntityUid card = default;
        await Client.WaitPost(() => card = CSpawn(prototype));
        await Pair.RunTicksSync(2);
        await Client.WaitAssertion(() =>
        {
            var sprites = Client.System<SpriteSystem>();
            Assert.That(sprites.LayerMapTryGet(card, IdCardVisualLayers.Base, out var layerIndex, false), Is.True);
            Assert.That(sprites.TryGetLayer(card, layerIndex, out var layer, false), Is.True);
            Assert.That(layer.State.ToString(), Is.EqualTo(expectedState));
            Assert.That(layer.ActualRsi, Is.Not.Null);
            Assert.That(layer.ActualRsi!.TryGetState(expectedState, out _), Is.True);
        });
    }

    [Test]
    public async Task StateProtectionOfficerSpawnsWithItsOwnCard()
    {
        var map = await Pair.CreateTestMap();
        EntityUid officer = default;
        await Server.WaitAssertion(() =>
        {
            officer = Server.System<StationSpawningSystem>().SpawnPlayerMob(
                map.GridCoords, "BlueshieldOfficer", HumanoidCharacterProfile.DefaultWithSpecies(), null);
            Assert.That(Server.System<InventorySystem>().TryGetSlotEntity(officer, "id", out var pda), Is.True);
            var card = SComp<PdaComponent>(pda!.Value).ContainedId;
            Assert.That(card, Is.Not.Null);
            Assert.That(SComp<MetaDataComponent>(card!.Value).EntityPrototype!.ID,
                Is.EqualTo("IS14_IdCardStateProtectionOfficer"));
        });
        await Server.WaitPost(() =>
        {
            SEntMan.DeleteEntity(officer);
            Server.System<SharedMapSystem>().DeleteMap(map.MapId);
        });
    }
}
