// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Roles;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using static Content.Shared.Access.Components.IdCardConsoleComponent;

namespace Content.IntegrationTests.Tests._IS14;

public sealed class StationAccessTest : GameTest
{
    private const string NewAccess = "Morgue,MorgueSecure,Surgery,Virology,Psychology,EVA,Vault,AIUpload,Mining";

    [TestCase("Captain", NewAccess, "")]
    [TestCase("HeadOfPersonnel", NewAccess, "")]
    [TestCase("ChiefMedicalOfficer", "Morgue,MorgueSecure,Surgery,Virology,Psychology,EVA", "Vault,AIUpload,Mining")]
    [TestCase("SeniorPhysician", "Morgue,MorgueSecure,Surgery,Virology,Psychology", "Vault,AIUpload,Mining")]
    [TestCase("MedicalDoctor", "Morgue,MorgueSecure,Surgery", "Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Surgeon", "Morgue,MorgueSecure,Surgery", "Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Virologist", "Morgue,Virology", "MorgueSecure,Surgery,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Psychologist", "Morgue,Psychology", "MorgueSecure,Surgery,Virology,Vault,AIUpload,Mining")]
    [TestCase("Chemist", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("MedicalIntern", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Paramedic", "Morgue,EVA", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("JobMedOfficer", "Morgue,MorgueSecure,Surgery,EVA", "Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("JobInvestigator", "Morgue,MorgueSecure,EVA", "Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Detective", "Morgue,MorgueSecure,EVA", "Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("JobHosMilitia", "Morgue,MorgueSecure,Vault,EVA", "AIUpload,Mining,Virology,Psychology")]
    [TestCase("HeadOfSecurity", "Morgue,MorgueSecure,Vault,EVA", "AIUpload,Mining,Virology,Psychology")]
    [TestCase("Quartermaster", "Mining,Vault,EVA", "AIUpload,Virology,Surgery,Psychology")]
    [TestCase("SalvageSpecialist", "Mining,EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("SeniorExpeditioner", "Mining,EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("ShaftMiner", "Mining,EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("ChiefEngineer", "AIUpload,EVA", "Vault,Mining,Virology,Surgery,Psychology")]
    [TestCase("ResearchDirector", "AIUpload,EVA", "Vault,Mining,Virology,Surgery,Psychology")]
    [TestCase("StationEngineer", "EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("Chaplain", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("ChurchServant", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Passenger", "Maintenance", NewAccess)]
    public async Task JobsGrantTheirScopeWithoutGrantingOtherSpecialities(string jobId, string granted, string denied)
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var prototypes = Pair.Server.ResolveDependency<IPrototypeManager>();
            var system = Pair.Server.System<SharedAccessSystem>();
            var card = SSpawn("PassengerIDCard");
            foreach (var extended in new[] { false, true })
            {
                system.SetAccessToJob(card, prototypes.Index<JobPrototype>(jobId), extended);
                var tags = SComp<AccessComponent>(card).Tags;
                foreach (var tag in Parse(granted))
                    Assert.That(tags, Does.Contain(tag), $"{jobId}, extended={extended}: missing {tag}");
                foreach (var tag in Parse(denied))
                    Assert.That(tags, Does.Not.Contain(tag), $"{jobId}, extended={extended}: unexpected {tag}");
            }
        });
    }

    [Test]
    public async Task InitialisedReadersUseSpecialisedAccessWithoutBroadFallbacks()
    {
        var map = await Pair.CreateTestMap();
        await Pair.Server.WaitAssertion(() =>
        {
            var access = Pair.Server.System<SharedAccessSystem>();
            var reader = Pair.Server.System<AccessReaderSystem>();
            var card = SSpawnAtPosition("PassengerIDCard", map.GridCoords);
            var doors = new Dictionary<string, string>
            {
                ["AirlockMedicalMorgueLocked"] = "Morgue",
                ["AirlockMedicalMorgueGlassLocked"] = "Morgue",
                ["IS14AirlockMedicalMorgueLocked"] = "Morgue",
                ["IS14AirlockMedicalMorgueGlassLocked"] = "Morgue",
                ["AirlockVirologyLocked"] = "Virology",
                ["AirlockVirologyGlassLocked"] = "Virology",
                ["IS14AirlockVirologyLocked"] = "Virology",
                ["IS14AirlockVirologyGlassLocked"] = "Virology",
                ["AirlockEVALocked"] = "EVA",
                ["AirlockEVAGlassLocked"] = "EVA",
                ["IS14AirlockEVALocked"] = "EVA",
                ["IS14AirlockEVAGlassLocked"] = "EVA",
                ["AirlockVaultLocked"] = "Vault",
                ["IS14AirlockVaultLocked"] = "Vault",
                ["AirlockMiningLocked"] = "Mining",
                ["AirlockMiningGlassLocked"] = "Mining",
                ["IS14AirlockMiningLocked"] = "Mining",
                ["IS14AirlockMiningGlassLocked"] = "Mining",
                ["IS14AirlockMorgueSecureLocked"] = "MorgueSecure",
                ["IS14AirlockMorgueSecureGlassLocked"] = "MorgueSecure",
                ["IS14AirlockSurgeryLocked"] = "Surgery",
                ["IS14AirlockSurgeryGlassLocked"] = "Surgery",
                ["IS14AirlockPsychologyLocked"] = "Psychology",
                ["IS14AirlockPsychologyGlassLocked"] = "Psychology",
                ["IS14AirlockAIUploadLocked"] = "AIUpload",
                ["IS14AirlockAIUploadGlassLocked"] = "AIUpload",
                ["StationAiUploadComputer"] = "AIUpload",
                ["CrateEVASecure"] = "EVA",
                ["LockerFreezerVaultFilled"] = "Vault",
            };
            foreach (var (prototype, required) in doors)
            {
                var door = SSpawnAtPosition(prototype, map.GridCoords);
                Assert.That(reader.GetMainAccessReader(door, out var main), Is.True, prototype);
                Assert.That(main.Value.Comp.AccessLists.SelectMany(list => list),
                    Is.EquivalentTo(Parse(required)), prototype);
                access.TrySetTags(card, Parse(required));
                Assert.That(reader.IsAllowed(card, door), Is.True, $"{prototype} must accept {required}");
                access.TrySetTags(card, Parse("Medical,Security,Command,External,Salvage,ResearchDirector"));
                Assert.That(reader.IsAllowed(card, door), Is.False,
                    $"{prototype} must require its specialised access");
                SEntMan.DeleteEntity(door);
            }
        });
    }

    [Test]
    public async Task PresetCardsReceiveTheNewAccessAndTheConsoleCanWriteIt()
    {
        var map = await Pair.CreateTestMap();
        await Pair.Server.WaitAssertion(() =>
        {
            var doctor = SSpawnAtPosition("MedicalIDCard", map.GridCoords);
            Assert.That(SComp<AccessComponent>(doctor).Tags,
                Does.Contain(new ProtoId<AccessLevelPrototype>("Surgery")));
            var miner = SSpawnAtPosition("SalvageIDCard", map.GridCoords);
            Assert.That(SComp<AccessComponent>(miner).Tags, Does.Contain(new ProtoId<AccessLevelPrototype>("Mining")));
            var captain = SSpawnAtPosition("CaptainIDCard", map.GridCoords);
            foreach (var tag in Parse(NewAccess))
                Assert.That(SComp<AccessComponent>(captain).Tags, Does.Contain(tag));

            var console = SSpawnAtPosition("ComputerId", map.GridCoords);
            var target = SSpawnAtPosition("PassengerIDCard", map.GridCoords);
            var slots = Pair.Server.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(console, PrivilegedIdCardSlotId, captain, null), Is.True);
            Assert.That(slots.TryInsert(console, TargetIdCardSlotId, target, null), Is.True);
            var desired = Parse(NewAccess).ToList();
            var component = SComp<IdCardConsoleComponent>(console);
            foreach (var tag in desired)
                Assert.That(component.AccessLevels, Does.Contain(tag));
            SEntMan.EventBus.RaiseLocalEvent(console, new WriteToTargetIdMessage("New access", "Test", desired, null)
            {
                Actor = target, UiKey = IdCardConsoleUiKey.Key, Target = SEntMan.GetNetEntity(target),
                RequestId = Guid.NewGuid(), ExpectedAccess = SComp<AccessComponent>(target).Tags.ToList(),
            });
            Assert.That(component.WriteAccepted, Is.True);
            Assert.That(SComp<AccessComponent>(target).Tags, Is.EquivalentTo(Parse(NewAccess)));
        });
    }

    private static ProtoId<AccessLevelPrototype>[] Parse(string tags)
    {
        return tags.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(tag => new ProtoId<AccessLevelPrototype>(tag)).ToArray();
    }
}
