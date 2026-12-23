// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using Content.Client._IS14.Controls;
using Content.Client._IS14.Access;
using Content.Client.Access.UI;
using Content.IntegrationTests.Fixtures;
using Content.Shared._IS14.Access;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Server.GameObjects;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Localization;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.Input;
using Robust.Client.Graphics;
using Robust.Shared.Input;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using static Content.Shared.Access.Components.IdCardConsoleComponent;

namespace Content.IntegrationTests.Tests._IS14;

public sealed class IdCardConsoleAccessTest : GameTest
{
    [TestCase("ru-RU")]
    [TestCase("en-US")]
    public async Task DepartmentSelectorsAreNeutralAndHeadingFollowsTheSelection(string culture)
    {
        await Pair.Client.WaitAssertion(() =>
        {
            var localization = Pair.Client.ResolveDependency<ILocalizationManager>();
            var previous = localization.DefaultCulture;
            try
            {
                localization.SetCulture(CultureInfo.GetCultureInfo(culture));
                var prototypes = Pair.Client.ResolveDependency<IPrototypeManager>();
                var groups = prototypes.EnumeratePrototypes<IdCardAccessGroupPrototype>().ToList();
                using var owner = new IdCardConsoleBoundUserInterface(EntityUid.Invalid, IdCardConsoleUiKey.Key);
                using var window = new IdCardConsoleWindow(owner, prototypes,
                    groups.SelectMany(group => group.Access).ToList());
                window.OpenCentered();
                window.Measure(new Vector2(960, 720));
                window.Arrange(UIBox2.FromDimensions(Vector2.Zero, new Vector2(960, 720)));
                var scroll = window.FindControl<ScrollContainer>("DepartmentsScroll");
                var scrollbar = GetControls<VScrollBar>(scroll).Single();
                Assert.That(scrollbar.Visible, Is.False, "All departments must fit at the default window size.");
                var choices = GetControls<IdCardAccessDepartmentButton>(window).ToList();
                Assert.That(choices, Has.Count.EqualTo(10));
                foreach (var group in groups)
                {
                    var choice = choices.Single(button => button.Name == $"Department_{group.ID}");
                    Assert.That(((StyleBoxFlat) choice.StyleBoxOverride!).BackgroundColor,
                        Is.EqualTo(choice.Selected ? IS14Palette.Panel : IS14Palette.PanelRaised), group.ID);
                    Assert.That(GetControls<Label>(choice).Single().FontColorOverride,
                        Is.EqualTo(IS14Palette.Text), group.ID);
                    Assert.That(GetControls<Label>(choice).Single().GlobalRect.Right,
                        Is.LessThanOrEqualTo(scroll.GlobalRect.Right - scrollbar.DesiredSize.X), group.ID);
                    Assert.That(Loc.GetString(group.Name), Does.Not.StartWith("is14-id-"), group.ID);
                }
                var selected = groups.OrderBy(group => group.Order).ThenBy(group => group.ID).First();
                var title = window.FindControl<RichTextLabel>("GroupTitleLabel");
                Assert.That(title.GetMessage(), Is.EqualTo(Loc.GetString(selected.Name)));
                Assert.That(title.Parent, Is.Not.TypeOf<PanelContainer>());
            }
            finally
            {
                localization.SetCulture(previous);
            }
        });
    }

    [TestCase("ru-RU")]
    [TestCase("en-US")]
    public async Task DepartmentTogglesAndJobTemplatesKeepTheDraft(string culture)
    {
        IdCardConsoleWindow window = default!;
        IdCardConsoleBoundUserInterface owner = default!;
        CultureInfo previous = default!;
        IS14SelectionButton chemistry = default!;
        IS14SelectionButton engineering = default!;
        var state = new IdCardConsoleBoundUserInterfaceState(true, true, true,
            "Patient", "Doctor", new() { "Medical", "Paramedic" },
            new() { "Medical", "Chemistry", "Engineering" },
            "Passenger", "Authorization", "Patient");
        try
        {
            await Pair.Client.WaitAssertion(() =>
            {
                var localization = Pair.Client.ResolveDependency<ILocalizationManager>();
                previous = localization.DefaultCulture;
                localization.SetCulture(CultureInfo.GetCultureInfo(culture));
                var prototypes = Pair.Client.ResolveDependency<IPrototypeManager>();
                owner = new IdCardConsoleBoundUserInterface(EntityUid.Invalid, IdCardConsoleUiKey.Key);
                window = new IdCardConsoleWindow(owner, prototypes,
                    new() { "Medical", "Chemistry", "Paramedic", "Engineering" });
                window.UpdateState(state);
                window.OpenCentered();
                chemistry = GetButtons(window).OfType<IS14SelectionButton>()
                    .Single(x => x.Name == "Access_Chemistry");
                engineering = GetButtons(window).OfType<IS14SelectionButton>()
                    .Single(x => x.Name == "Access_Engineering");
            });
            await Pair.RunTicksSync(3);
            var medicalToggle = GetButtons(window).OfType<IS14GroupToggleButton>()
                .Single(x => x.Name == "GroupToggle_IS14Medical");
            var paramedic = GetButtons(window).OfType<IS14SelectionButton>()
                .Single(x => x.Name == "Access_Paramedic");
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.Partial));
                Assert.That(chemistry.Label.Align, Is.EqualTo(Label.AlignMode.Left));
                Assert.That(engineering.Label.Align, Is.EqualTo(Label.AlignMode.Left));
                Assert.That(paramedic.Disabled, Is.True);
            });
            await Click(medicalToggle);
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(chemistry.Pressed, Is.True);
                Assert.That(chemistry.Changed, Is.True);
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.All));
                window.UpdateState(state);
                Assert.That(chemistry.Pressed, Is.True);
                Assert.That(window.FindControl<IS14TextButton>("ApplyAccessButton").Disabled, Is.False);
            });
            await Click(GetControls<IdCardAccessDepartmentButton>(window)
                .Single(x => x.Name == "Department_IS14Engineering"));
            await Click(medicalToggle);
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(engineering.Visible, Is.True);
                var heading = window.FindControl<RichTextLabel>("GroupTitleLabel");
                Assert.That(heading.GetMessage(), Is.EqualTo(Loc.GetString("is14-id-group-engineering")));
                Assert.That(chemistry.Visible, Is.False);
                Assert.That(chemistry.Pressed, Is.False);
                Assert.That(paramedic.Pressed, Is.True, "Protected access must survive a bulk revoke.");
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.None));
            });
            await Click(medicalToggle);
            await Pair.Client.WaitAssertion(() =>
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.All)));
            await Click(window.FindControl<IS14TextButton>("ResetAccessButton"));
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(chemistry.Pressed, Is.False);
                Assert.That(chemistry.Changed, Is.False);
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.Partial));
                Assert.That(window.FindControl<IS14TextButton>("ApplyAccessButton").Disabled, Is.True);
            });

            await Click(window.FindControl<DropDown>("JobPresetDropDown"));
            var modalRoot = Pair.Client.ResolveDependency<IUserInterfaceManager>().ModalRoot;
            var jobItems = GetControls<IconTile>(modalRoot).ToList();
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(jobItems, Is.Not.Empty);
                Assert.That(jobItems.All(item => item.Icon != null), Is.True);
            });
            await Click(jobItems[0]);
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(window.FindControl<LineEdit>("JobTitleLineEdit").Text, Is.EqualTo(jobItems[0].Caption));
                Assert.That(paramedic.Pressed, Is.True, "A job template must preserve protected access.");
                Assert.That(window.FindControl<IS14TextButton>("ApplyAccessButton").Disabled, Is.False);
            });
            await Click(window.FindControl<IS14TextButton>("ResetAccessButton"));
            await Pair.Client.WaitAssertion(() =>
            {
                Assert.That(window.FindControl<IS14TextButton>("ApplyAccessButton").Disabled, Is.True);
                window.SetSize = new Vector2(960, 600);
            });
            await Pair.RunTicksSync(3);
            await Pair.Client.WaitAssertion(() =>
            {
                var apply = window.FindControl<IS14TextButton>("ApplyAccessButton");
                var scroll = window.FindControl<ScrollContainer>("AccessScroll");
                Assert.That(apply.GlobalPosition.Y, Is.GreaterThanOrEqualTo(scroll.GlobalPosition.Y + scroll.Size.Y));
                Assert.That(apply.GlobalPosition.X + apply.Size.X,
                    Is.LessThanOrEqualTo(window.GlobalPosition.X + window.Size.X));
                Assert.That(window.FindControl<ScrollContainer>("PresetsScroll").ReserveScrollbarSpace, Is.True);
                var column = window.FindControl<BoxContainer>("EmployeeColumn");
                var commit = window.FindControl<PanelContainer>("CommitPanel");
                var employee = window.FindControl<PanelContainer>("EmployeePanel");
                var employeeFields = window.FindControl<BoxContainer>("EmployeeFields");
                Assert.That(employeeFields.Size.Y, Is.GreaterThanOrEqualTo(employeeFields.DesiredSize.Y));
                var manifest = window.FindControl<IS14IconButton>("CrewManifestButton");
                Assert.That(manifest.GlobalPosition.Y + manifest.Size.Y,
                    Is.LessThanOrEqualTo(employee.GlobalPosition.Y + employee.Size.Y));
                var presets = window.FindControl<PanelContainer>("PresetsPanel");
                Assert.That(column.GlobalPosition.Y + column.Size.Y,
                    Is.EqualTo(commit.GlobalPosition.Y + commit.Size.Y).Within(1));
                Assert.That(commit.GlobalPosition.X, Is.GreaterThanOrEqualTo(column.GlobalPosition.X + column.Size.X));
                Assert.That(presets.GlobalPosition.Y,
                    Is.GreaterThanOrEqualTo(employee.GlobalPosition.Y + employee.Size.Y));
                Assert.That(GetControls<DropDown>(window).Any(control => control.Name == "JobIconDropDown"), Is.False);
                window.UpdateState(new IdCardConsoleBoundUserInterfaceState(true, true, true,
                    "Patient", "Doctor", new() { "Medical" }, new() { "Medical" }, "Passenger", "Auth", "Target"));
                Assert.That(medicalToggle.State, Is.EqualTo(IS14GroupToggleButton.SelectionState.All),
                    "Unavailable Chemistry and Paramedic must not prevent the full state.");
                window.UpdateState(new IdCardConsoleBoundUserInterfaceState(false, false, false,
                    null, null, null, null, "Passenger", "", ""));
                Assert.That(medicalToggle.Disabled, Is.True);
            });
        }
        finally
        {
            await Pair.Client.WaitPost(() =>
            {
                window?.Close();
                owner?.Dispose();
                Pair.Client.ResolveDependency<ILocalizationManager>().SetCulture(previous);
            });
        }
    }

    private async Task Click(Control control)
    {
        await Pair.RunTicksSync(2);
        var coords = new ScreenCoordinates(control.GlobalPixelPosition + control.PixelSize / 2,
            control.Window?.Id ?? default);
        foreach (var state in new[] { BoundKeyState.Down, BoundKeyState.Up })
        {
            await Pair.Client.DoGuiEvent(control, new GUIBoundKeyEventArgs(EngineKeyFunctions.UIClick,
                state, coords, default, coords.Position / control.UIScale - control.GlobalPosition,
                coords.Position - control.GlobalPixelPosition));
        }
    }

    [TestCase("ru-RU")]
    [TestCase("en-US")]
    public async Task EditorLoadsCardDataAndDisablesUnauthorizedControls(string culture)
    {
        await Pair.Client.WaitAssertion(() =>
        {
            var localization = Pair.Client.ResolveDependency<ILocalizationManager>();
            var previous = localization.DefaultCulture;
            try
            {
                localization.SetCulture(CultureInfo.GetCultureInfo(culture));
                var prototypes = Pair.Client.ResolveDependency<IPrototypeManager>();
                using var owner = new IdCardConsoleBoundUserInterface(EntityUid.Invalid, IdCardConsoleUiKey.Key);
                using var window = new IdCardConsoleWindow(owner, prototypes, new() { "Medical", "Chemistry" });
                var state = new IdCardConsoleBoundUserInterfaceState(true, true, true,
                    "Patient", "Doctor", new() { "Medical" }, new() { "Medical" }, "Passenger", "Auth", "Target");
                window.UpdateState(state);
                var buttons = GetButtons(window).ToList();
                var medicalName = prototypes.Index(new ProtoId<AccessLevelPrototype>("Medical"))
                    .GetAccessLevelName();
                var chemistryName = prototypes.Index(new ProtoId<AccessLevelPrototype>("Chemistry"))
                    .GetAccessLevelName();
                var medical = buttons.Single(x => x.Text == medicalName);
                var chemistry = buttons.Single(x => x.Text == chemistryName);
                Assert.That(medical.Pressed, Is.True);
                Assert.That(medical.Disabled, Is.False);
                Assert.That(chemistry.Disabled, Is.True);
                Assert.That(buttons.Single(x => x.Text == Loc.GetString("is14-id-apply")).Disabled, Is.True);
                // The fallback job displayed for a blank card must not itself create an unsaved edit.
                window.UpdateState(new IdCardConsoleBoundUserInterfaceState(true, true, true,
                    "Patient", "Doctor", new() { "Medical" }, new() { "Medical" }, "", "Auth", "Target"));
                Assert.That(buttons.Single(x => x.Text == Loc.GetString("is14-id-apply")).Disabled, Is.True);
                window.UpdateState(new IdCardConsoleBoundUserInterfaceState(false, false, false,
                    null, null, null, null, "Passenger", "", ""));
                Assert.That(medical.Disabled, Is.True);
                Assert.That(medical.Pressed, Is.False);
            }
            finally
            {
                localization.SetCulture(previous);
            }
        });
    }

    private static IEnumerable<Button> GetButtons(Control control) => GetControls<Button>(control);

    private static IEnumerable<T> GetControls<T>(Control control) where T : Control
    {
        if (control is T match)
            yield return match;
        foreach (var child in control.Children)
        foreach (var descendant in GetControls<T>(child))
            yield return descendant;
    }

    [TestCase("icon")]
    [TestCase("role-custom")]
    [TestCase("invalid")]
    [TestCase("restricted")]
    public async Task IconWritesAreIndependentAndValidated(string scenario)
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var entities = Pair.Server.EntMan;
            var console = SSpawn("ComputerId");
            var target = SSpawn("PassengerIDCard");
            var privileged = SSpawn("PassengerIDCard");
            entities.RemoveComponent<AccessReaderComponent>(console);
            var access = Pair.Server.System<SharedAccessSystem>();
            access.TrySetTags(privileged, new ProtoId<AccessLevelPrototype>[] { "Medical" });
            access.TrySetTags(target, new ProtoId<AccessLevelPrototype>[] { "Medical" });
            var prototypes = Pair.Server.ResolveDependency<IPrototypeManager>();
            var passenger = prototypes.Index(new ProtoId<JobPrototype>("Passenger"));
            var doctor = prototypes.Index(new ProtoId<JobPrototype>("MedicalDoctor"));
            var card = SComp<IdCardComponent>(target);
            card.JobPrototype = passenger.ID;
            Pair.Server.System<SharedIdCardSystem>().TryChangeJobIcon(target, prototypes.Index(passenger.Icon));
            var beforeName = card.FullName;
            var slots = Pair.Server.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(console, PrivilegedIdCardSlotId, privileged, null), Is.True);
            Assert.That(slots.TryInsert(console, TargetIdCardSlotId, target, null), Is.True);
            var requested = scenario switch
            {
                "role-custom" => passenger.Icon,
                "invalid" => new ProtoId<JobIconPrototype>("IS14MissingJobIcon"),
                "restricted" => new ProtoId<JobIconPrototype>("JobIconCommandMaid"),
                _ => doctor.Icon,
            };
            var message = new WriteToTargetIdMessage("Icon owner", "Custom title", new() { "Medical" },
                scenario == "role-custom" ? new ProtoId<JobPrototype>(doctor.ID) : (ProtoId<JobPrototype>?)null)
            {
                Actor = target, UiKey = IdCardConsoleUiKey.Key, Target = entities.GetNetEntity(target),
                ExpectedAccess = new() { "Medical" }, RequestId = Guid.NewGuid(), JobIcon = requested,
            };
            entities.EventBus.RaiseLocalEvent(console, message);
            var accepted = scenario is "icon" or "role-custom";
            Assert.That(SComp<IdCardConsoleComponent>(console).WriteAccepted, Is.EqualTo(accepted));
            Assert.That(card.JobIcon, Is.EqualTo(accepted ? requested : passenger.Icon));
            Assert.That(card.JobPrototype?.Id, Is.EqualTo(scenario == "role-custom" ? doctor.ID : passenger.ID));
            Assert.That(card.FullName, Is.EqualTo(accepted ? "Icon owner" : beforeName));
            Assert.That(SComp<AccessComponent>(target).Tags,
                Is.EquivalentTo(new[] { new ProtoId<AccessLevelPrototype>("Medical") }));
            Assert.That(Pair.Server.System<UserInterfaceSystem>()
                .TryGetUiState<IdCardConsoleBoundUserInterfaceState>(console, IdCardConsoleUiKey.Key, out var state),
                Is.True);
            Assert.That(state.TargetIdJobIcon, Is.EqualTo(card.JobIcon));
        });
    }

    [TestCase("bulk")]
    [TestCase("unauthorized")]
    [TestCase("replaced")]
    [TestCase("stale")]
    public async Task WritesAreAtomicAndBoundToTheOriginalCard(string scenario)
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var entities = Pair.Server.EntMan;
            var console = SSpawn("ComputerId");
            var target = SSpawn("PassengerIDCard");
            var privileged = SSpawn("PassengerIDCard");
            entities.RemoveComponent<AccessReaderComponent>(console);
            var access = Pair.Server.System<SharedAccessSystem>();
            access.TrySetTags(privileged, new ProtoId<AccessLevelPrototype>[] { "Medical", "Chemistry" });
            // Syndicate access is deliberately invisible to this console and must survive every write.
            access.TrySetTags(target, new ProtoId<AccessLevelPrototype>[] { "Medical", "SyndicateAgent" });
            var slots = Pair.Server.System<ItemSlotsSystem>();
            Assert.That(slots.TryInsert(console, PrivilegedIdCardSlotId, privileged, null), Is.True);
            Assert.That(slots.TryInsert(console, TargetIdCardSlotId, target, null), Is.True);
            var component = SComp<IdCardConsoleComponent>(console);
            Assert.That(component.AccessLevels, Does.Contain(new ProtoId<AccessLevelPrototype>("Paramedic")));

            var name = SComp<IdCardComponent>(target).FullName ?? string.Empty;
            var expected = SComp<AccessComponent>(target).Tags.ToList();
            var desired = new List<ProtoId<AccessLevelPrototype>> { "Medical", "Chemistry" };
            if (scenario == "unauthorized")
                desired.Add("Captain");
            if (scenario == "stale")
                SComp<AccessComponent>(target).Tags.Add("Chemistry");
            var before = SComp<AccessComponent>(target).Tags.ToHashSet();
            var message = new WriteToTargetIdMessage("New name", "New title", desired, null)
            {
                Actor = target,
                UiKey = IdCardConsoleUiKey.Key,
                Target = entities.GetNetEntity(scenario == "replaced" ? privileged : target),
                ExpectedAccess = expected,
                RequestId = Guid.NewGuid(),
            };
            entities.EventBus.RaiseLocalEvent(console, message);

            Assert.That(component.WriteRequestId, Is.EqualTo(message.RequestId));
            if (scenario == "bulk")
            {
                Assert.That(component.WriteAccepted, Is.True);
                Assert.That(SComp<IdCardComponent>(target).FullName, Is.EqualTo("New name"));
                Assert.That(SComp<AccessComponent>(target).Tags,
                    Is.EquivalentTo(new[] { "Medical", "Chemistry", "SyndicateAgent" }
                        .Select(x => new ProtoId<AccessLevelPrototype>(x))));
            }
            else
            {
                Assert.That(component.WriteAccepted, Is.False);
                Assert.That(SComp<IdCardComponent>(target).FullName ?? string.Empty, Is.EqualTo(name));
                Assert.That(SComp<AccessComponent>(target).Tags, Is.EquivalentTo(before));
            }
        });
    }

    [Test]
    public async Task PresetsRequireAuthorizationAndRespectLimits()
    {
        await Pair.Server.WaitAssertion(() =>
        {
            var entities = Pair.Server.EntMan;
            var console = SSpawn("ComputerId");
            var privileged = SSpawn("PassengerIDCard");
            entities.RemoveComponent<AccessReaderComponent>(console);
            Pair.Server.System<SharedAccessSystem>()
                .TrySetTags(privileged, new ProtoId<AccessLevelPrototype>[] { "Medical", "Chemistry" });
            var component = SComp<IdCardConsoleComponent>(console);
            void Send(string name, List<ProtoId<AccessLevelPrototype>> access, bool delete = false)
            {
                entities.EventBus.RaiseLocalEvent(console, new IdCardAccessPresetMessage(name, access, delete)
                {
                    Actor = privileged,
                    UiKey = IdCardConsoleUiKey.Key,
                });
            }

            Send("No authorization", new() { "Medical" });
            Assert.That(component.AccessPresets, Is.Empty);
            Assert.That(Pair.Server.System<ItemSlotsSystem>()
                .TryInsert(console, PrivilegedIdCardSlotId, privileged, null), Is.True);
            Send("Medical", new() { "Medical", "Chemistry" });
            Assert.That(component.AccessPresets["Medical"], Has.Count.EqualTo(2));
            Send("Forbidden", new() { "Captain" });
            Assert.That(component.AccessPresets.Keys, Does.Not.Contain("Forbidden"));
            Send("Medical", new() { "Medical" });
            Assert.That(component.AccessPresets["Medical"], Has.Count.EqualTo(1));
            Send("Medical", new(), true);
            Assert.That(component.AccessPresets, Is.Empty);
            for (var i = 0; i <= MaxAccessPresets; i++)
                Send($"Preset {i}", new() { "Medical" });
            Assert.That(component.AccessPresets, Has.Count.EqualTo(MaxAccessPresets));
            Send("Preset 0", new() { "Chemistry" });
            Assert.That(component.AccessPresets["Preset 0"],
                Is.EqualTo(new[] { new ProtoId<AccessLevelPrototype>("Chemistry") }));
        });
    }
}
