using System.Linq;
using Content.IntegrationTests.Pair;
using Content.Server._IS14.OS;
using Content.Server._IS14.OS.Apps;
using Content.Shared._IS14.OS.Components;
using Content.Shared._IS14.OS.Components.Apps;
using Content.Shared._IS14.OS.Files;
using Content.Shared._IS14.OS.UI;
using Content.Shared._IS14.OS.UI.Apps;
using Content.Shared.DeviceNetwork;
using Content.Shared.DeviceNetwork.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._IS14;

[TestFixture]
public sealed class OsMessengerAttachmentTest
{
    [TestCase(OsFileKind.Text)]
    [TestCase(OsFileKind.Photo)]
    public async Task AttachmentsAreSavedOnlyOnDownload(OsFileKind kind)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.EntMan;
        EntityUid sender = default;
        EntityUid recipient = default;

        await server.WaitPost(() =>
        {
            sender = entities.SpawnEntity("IS14_PdaAssistant", map.GridCoords);
            recipient = entities.SpawnEntity("IS14_PdaAssistant", map.GridCoords);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            var files = server.System<IS14OsFileSystem>();
            var memorySystem = server.System<IS14OsMemorySystem>();
            var senderMemory = entities.GetComponent<IS14OsMemoryComponent>(sender);
            var recipientMemory = entities.GetComponent<IS14OsMemoryComponent>(recipient);
            var senderDevice = entities.GetComponent<IS14OsDeviceComponent>(sender);
            var recipientDevice = entities.GetComponent<IS14OsDeviceComponent>(recipient);
            var senderMessenger = entities.GetComponent<IS14OsMessengerComponent>(sender);
            var recipientMessenger = entities.GetComponent<IS14OsMessengerComponent>(recipient);
            senderMessenger.SendCooldown = TimeSpan.Zero;
            recipientMessenger.Muted = true;

            var source = files.TryAdd((sender, senderDevice, senderMemory), "attachment", kind, 2,
                text: "[color=red]Original text[/color]", data: new byte[] { 1, 2, 3 });
            Assert.That(source, Is.Not.Null);
            var senderAddress = DeviceLocalizationHelpers.GetAddressFromId(entities.GetComponent<DeviceNetworkComponent>(sender));
            var recipientAddress = DeviceLocalizationHelpers.GetAddressFromId(entities.GetComponent<DeviceNetworkComponent>(recipient));
            var initialMemory = recipientMemory.UsedMemory;
            var initialFileMemory = recipientMemory.UsedFileMemory;
            var initialCount = recipientMemory.Files.Count;

            // Receiving many attachments must never reserve device storage.
            for (var i = 0; i < 3; i++)
                Raise(entities, sender, new OsMessengerSendEvent(recipientAddress, string.Empty, source!.Id));
            Assert.That(recipientMemory.UsedMemory, Is.EqualTo(initialMemory));
            Assert.That(recipientMemory.UsedFileMemory, Is.EqualTo(initialFileMemory));
            Assert.That(recipientMemory.Files.Count, Is.EqualTo(initialCount));

            Raise(entities, recipient, new OsMessengerOpenChatEvent(senderAddress));
            var state = GetState(entities, recipient);
            Assert.That(state.Messages.Count, Is.EqualTo(3));
            Assert.That(state.AttachmentPayload, Is.Null, "payload was sent without an open request");
            Assert.That(state.Messages.All(message => message.Attachment != null && !message.Downloaded), Is.True);
            var attachmentId = state.Messages[0].Attachment!.Id;

            // Editing/deleting the sender's original must not change the sent version.
            source!.Text = "Changed text";
            files.Remove(senderMemory, source.Id);
            Raise(entities, recipient, new OsMessengerOpenAttachmentEvent(attachmentId));
            var payload = GetState(entities, recipient).AttachmentPayload;
            Assert.That(payload, Is.Not.Null);
            Assert.That(payload!.Text, Is.EqualTo("[color=red]Original text[/color]"));
            Assert.That(payload.Data, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(recipientMemory.UsedMemory, Is.EqualTo(initialMemory), "opening saved the attachment");
            Assert.That(recipientMemory.Files.Count, Is.EqualTo(initialCount));

            // A full device may receive and open attachments, but cannot download them.
            var free = memorySystem.GetFreeMemory((recipient, recipientDevice, recipientMemory));
            var filler = files.TryAdd((recipient, recipientDevice, recipientMemory), "filler", OsFileKind.Text, free);
            Assert.That(filler, Is.Not.Null);
            Raise(entities, recipient, new OsMessengerDownloadAttachmentEvent(attachmentId));
            Assert.That(recipientMessenger.Error, Is.EqualTo("is14-os-messenger-no-memory"));
            Assert.That(recipientMemory.Files.Count, Is.EqualTo(initialCount + 1));
            Assert.That(GetState(entities, recipient).Messages[0].Downloaded, Is.False);
            files.Remove(recipientMemory, filler!.Id);

            Raise(entities, recipient, new OsMessengerDownloadAttachmentEvent(attachmentId));
            Assert.That(recipientMessenger.Error, Is.Null);
            Assert.That(recipientMemory.UsedMemory, Is.EqualTo(initialMemory + 2));
            Assert.That(recipientMemory.UsedFileMemory, Is.EqualTo(initialFileMemory + 2));
            Assert.That(GetState(entities, recipient).Messages[0].Downloaded, Is.True);
            var downloaded = recipientMemory.Files.Last();
            Assert.That(downloaded.Kind, Is.EqualTo(kind));
            Assert.That(downloaded.Text, Is.EqualTo(payload.Text));
            Assert.That(downloaded.Data, Is.EqualTo(payload.Data));

            Raise(entities, recipient, new OsMessengerDownloadAttachmentEvent(attachmentId));
            Assert.That(recipientMemory.Files.Count, Is.EqualTo(initialCount + 1), "download created a duplicate");
            Assert.That(recipientMemory.UsedMemory, Is.EqualTo(initialMemory + 2));

            // IDs supplied by the client cannot open or download arbitrary device files.
            Raise(entities, recipient, new OsMessengerOpenAttachmentEvent(downloaded.Id));
            Assert.That(GetState(entities, recipient).AttachmentPayload, Is.Null);
            Raise(entities, recipient, new OsMessengerDownloadAttachmentEvent(downloaded.Id));
            Assert.That(recipientMessenger.Error, Is.EqualTo("is14-os-messenger-no-file"));
            Assert.That(recipientMemory.Files.Count, Is.EqualTo(initialCount + 1));
            entities.DeleteEntity(sender);
            entities.DeleteEntity(recipient);
        });

        await pair.CleanReturnAsync();
    }

    private static void Raise(IEntityManager entities, EntityUid device, IS14OsAppEvent appEvent)
    {
        var ev = new OsAppEventRaised(IS14OsMessengerSystem.AppId, appEvent, device);
        entities.EventBus.RaiseLocalEvent(device, ref ev);
    }

    private static OsMessengerState GetState(IEntityManager entities, EntityUid device)
    {
        var ev = new OsAppGetStateEvent(IS14OsMessengerSystem.AppId);
        entities.EventBus.RaiseLocalEvent(device, ref ev);
        return (OsMessengerState) ev.State!;
    }
}
