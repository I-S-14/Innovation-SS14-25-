// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared._IS14.Access;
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
    private const string InfrastructureAccess = "Court,AISatellite,Telecommunications,TechnicalStorage";
    private const string EngineeringAccess = "Telecommunications,TechnicalStorage";
    private const string SecurityAccess = "Pilot,Brigmedic";
    private const string ScienceAccess = "Xenobiology,Xenoarchaeology";
    private const string OrganisationAccess = "CargoArmory,InternalControl,JusticeRepresentative";
    private const string NewAccess = "Morgue,MorgueSecure,Surgery,Virology,Psychology,EVA,Vault,AIUpload,Mining,"
        + ScienceAccess + "," + SecurityAccess + ",Court,Telecommunications,TechnicalStorage," + OrganisationAccess;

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
    [TestCase("JobMedOfficer", "Morgue,MorgueSecure,Surgery,EVA,Brigmedic",
        "Pilot,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("JobInvestigator", "Morgue,MorgueSecure,EVA,Court", "Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("Detective", "Morgue,MorgueSecure,EVA,Court", "Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("JobHosMilitia", "Morgue,MorgueSecure,Vault,EVA," + SecurityAccess + ",Court",
        "AIUpload,Mining,Virology,Psychology")]
    [TestCase("HeadOfSecurity", "Morgue,MorgueSecure,Vault,EVA," + SecurityAccess + ",Court",
        "AIUpload,Mining,Virology,Psychology")]
    [TestCase("Quartermaster", "Mining,Vault,EVA,CargoArmory", "AIUpload,Virology,Surgery,Psychology")]
    [TestCase("SalvageSpecialist", "Mining,EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("SeniorExpeditioner", "Mining,EVA,CargoArmory", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("ShaftMiner", "Mining,EVA", "Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("ChiefEngineer", "AIUpload,EVA,AISatellite," + EngineeringAccess,
        "Court,Vault,Mining,Virology,Surgery,Psychology")]
    [TestCase("ResearchDirector", "AIUpload,EVA,AISatellite," + ScienceAccess,
        "Court,Vault,Mining,Virology,Surgery,Psychology," + EngineeringAccess)]
    [TestCase("Scientist", ScienceAccess, "Robotics,AIUpload,Vault,Mining")]
    [TestCase("SeniorResearcher", ScienceAccess, "Robotics,AIUpload,Vault,Mining")]
    [TestCase("ResearchAssistant", ScienceAccess, "Robotics,AIUpload,Vault,Mining")]
    [TestCase("Roboticist", "Research,Robotics,TechnicalStorage",
        ScienceAccess + ",Court,AISatellite,Telecommunications")]
    [TestCase("StationEngineer", "EVA," + EngineeringAccess,
        "Court,AISatellite,Vault,AIUpload,Virology,Surgery,Psychology")]
    [TestCase("SeniorEngineer", "EVA," + EngineeringAccess, "Court,AISatellite,Vault,AIUpload")]
    [TestCase("TechnicalAssistant", "EVA," + EngineeringAccess, "Court,AISatellite,Vault,AIUpload")]
    [TestCase("AtmosphericTechnician", "EVA," + EngineeringAccess, "Court,AISatellite,Vault,AIUpload")]
    [TestCase("IS_JobLawyer", "Court", "AISatellite," + EngineeringAccess)]
    [TestCase("Lawyer", "Court", "AISatellite," + EngineeringAccess)]
    [TestCase("Magistrate", "Court", "AISatellite," + EngineeringAccess)]
    [TestCase("JobMupRepresentative", "Court,JusticeRepresentative,Lawyer", "AISatellite," + EngineeringAccess)]
    [TestCase("InternalControlExecutor", "InternalControl", "CargoArmory,JusticeRepresentative")]
    [TestCase("JobIvk", "InternalControl", "CargoArmory,JusticeRepresentative")]
    [TestCase("Warden", "Court", "AISatellite," + EngineeringAccess)]
    [TestCase("WardenHelper", "Court", "AISatellite," + EngineeringAccess)]
    [TestCase("Chaplain", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("ChurchServant", "Morgue", "MorgueSecure,Surgery,Virology,Psychology,Vault,AIUpload,Mining")]
    [TestCase("IS_JobPilot", "Pilot,EVA", "Brigmedic,Vault,AIUpload")]
    [TestCase("Pilot", "Pilot,EVA", "Brigmedic,Vault,AIUpload")]
    [TestCase("JobMilitia", "Security,Brig", SecurityAccess + "," + InfrastructureAccess + "," + OrganisationAccess)]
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
                ["IS14AirlockXenobiologyLocked"] = "Xenobiology",
                ["IS14AirlockXenobiologyGlassLocked"] = "Xenobiology",
                ["IS14AirlockXenoarchaeologyLocked"] = "Xenoarchaeology",
                ["IS14AirlockXenoarchaeologyGlassLocked"] = "Xenoarchaeology",
                ["IS14AirlockPilotLocked"] = "Pilot",
                ["IS14AirlockPilotGlassLocked"] = "Pilot",
                ["IS14AirlockBrigmedicLocked"] = "Brigmedic",
                ["IS14AirlockBrigmedicGlassLocked"] = "Brigmedic",
                ["IS14AirlockCourtLocked"] = "Court",
                ["IS14AirlockCourtGlassLocked"] = "Court",
                ["IS14AirlockAISatelliteLocked"] = "AIUpload,AISatellite",
                ["IS14AirlockAISatelliteGlassLocked"] = "AIUpload,AISatellite",
                ["IS14AirlockCargoArmoryLocked"] = "CargoArmory",
                ["IS14AirlockCargoArmoryGlassLocked"] = "CargoArmory",
                ["IS14AirlockInternalControlLocked"] = "InternalControl",
                ["IS14AirlockInternalControlGlassLocked"] = "InternalControl",
                ["IS14AirlockJusticeRepresentativeLocked"] = "JusticeRepresentative",
                ["IS14AirlockJusticeRepresentativeGlassLocked"] = "JusticeRepresentative",
                ["IS14AirlockTelecommunicationsLocked"] = "Telecommunications",
                ["IS14AirlockTelecommunicationsGlassLocked"] = "Telecommunications",
                ["IS14AirlockTechnicalStorageLocked"] = "TechnicalStorage",
                ["IS14AirlockTechnicalStorageGlassLocked"] = "TechnicalStorage",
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
                if (prototype.StartsWith("IS14AirlockAISatellite", StringComparison.Ordinal))
                {
                    foreach (var tag in Parse(required))
                    {
                        access.TrySetTags(card, new[] { tag });
                        Assert.That(reader.IsAllowed(card, door), Is.True,
                            $"{prototype} must accept unified and legacy AI permissions independently");
                    }
                }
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

    [Test]
    public async Task ConsoleCatalogMatchesTheTenDepartmentLayout()
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var prototypes = Pair.Server.ResolveDependency<IPrototypeManager>();
            var groups = prototypes.EnumeratePrototypes<IdCardAccessGroupPrototype>().ToList();
            Assert.That(groups, Has.Count.EqualTo(10));
            var access = groups.SelectMany(group => group.Access).ToList();
            Assert.That(access, Has.Count.EqualTo(57));
            Assert.That(access, Is.Unique, "An access must only be listed in one department.");
            var console = SSpawn("ComputerId");
            var captain = SSpawn("CaptainIDCard");
            Assert.That(Pair.Server.System<ItemSlotsSystem>()
                .TryInsert(console, PrivilegedIdCardSlotId, captain, null), Is.True);
            Assert.That(SComp<IdCardConsoleComponent>(console).AccessLevels, Is.EquivalentTo(access));
            var retired = new ProtoId<AccessLevelPrototype>("AISatellite");
            Assert.That(prototypes.Index(retired).CanAddToIdCard, Is.False);
            Assert.That(access, Does.Not.Contain(retired));
            var justice = groups.Single(group => group.ID == "IS14Justice");
            Assert.That(justice.Access, Is.EquivalentTo(Parse("InternalControl,JusticeRepresentative,Lawyer")));
        });
    }

    private static ProtoId<AccessLevelPrototype>[] Parse(string tags)
    {
        return tags.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(tag => new ProtoId<AccessLevelPrototype>(tag)).ToArray();
    }
}
