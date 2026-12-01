using Content.Shared._IS14.CardSticker;
using Content.Shared.Inventory;
using Content.Shared.PDA;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Station.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._IS14;

[TestFixture]
public sealed class CardStickerLoadoutTest
{
    [TestCase(true)]
    [TestCase(false)]
    public async Task PassengerSpawnsWithSelectedSticker(bool selected)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var profile = HumanoidCharacterProfile.DefaultWithSpecies();
            var loadout = new RoleLoadout("JobPassenger");
            loadout.SetDefault(profile, null, prototypes);
            if (selected)
                loadout.SelectedLoadouts["ISCardSticker"] = [new Loadout { Prototype = "IS_CardStickerGalaxy" }];
            profile = profile.WithLoadout(loadout);

            var human = server.System<StationSpawningSystem>().SpawnPlayerMob(map.GridCoords, "Passenger", profile, null);
            var em = server.EntMan;
            Assert.That(server.System<InventorySystem>().TryGetSlotEntity(human, "id", out var id), Is.True);
            var card = em.GetComponent<PdaComponent>(id.Value).ContainedId!.Value;
            var sticker = em.GetComponent<CardStickerTargetComponent>(card);
            Assert.That(sticker.Current?.Id, Is.EqualTo(selected ? "IS_CardStickerGalaxy" : null));
        });
        await server.WaitPost(() => server.System<SharedMapSystem>().DeleteMap(map.MapId));
        await pair.RunTicksSync(3);
        await pair.CleanReturnAsync();
    }
}
