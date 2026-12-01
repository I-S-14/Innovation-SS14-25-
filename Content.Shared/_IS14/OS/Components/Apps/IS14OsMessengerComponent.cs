using Robust.Shared.Audio;
using Content.Shared._IS14.OS.Files;

namespace Content.Shared._IS14.OS.Components.Apps;

/// <summary>
///     Messenger data. It lives on the device, not on the ID card: your conversations are the
///     device's, so a stolen PDA is a stolen inbox — which is the interesting outcome.
/// </summary>
[RegisterComponent]
public sealed partial class IS14OsMessengerComponent : Component
{
    /// <summary>Station that issued this device to a round-start or late-joining crew member.</summary>
    [ViewVariables]
    public EntityUid? DirectoryStation;

    /// <summary>Crew member this device was issued to, including devices without an ID slot.</summary>
    [ViewVariables]
    public string? DirectoryName;

    /// <summary>Conversations keyed by the other device's network address.</summary>
    [DataField]
    public Dictionary<string, OsChatLog> Chats = new();

    [ViewVariables]
    public string? OpenChat;

    /// <summary>Whether the directory tab is showing, so it is only built when looked at.</summary>
    [ViewVariables]
    public bool ShowDirectory;

    /// <summary>Attachment explicitly opened by the reader. Never saved to device storage.</summary>
    [ViewVariables]
    public int? ViewAttachment;

    /// <summary>Negative IDs distinguish chat attachments from files in device storage.</summary>
    [DataField]
    public int NextAttachmentId = -1;

    [DataField]
    public bool Muted;

    [DataField]
    public int MaxChats = 40;

    [DataField]
    public int MaxMessagesPerChat = 60;

    [DataField]
    public int MaxMessageLength = 256;

    /// <summary>Rate limit, so a spammer cannot flood someone's inbox from a macro.</summary>
    [DataField]
    public TimeSpan SendCooldown = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public TimeSpan LastSend;

    [ViewVariables]
    public string? Error;

    /// <summary>
    ///     Fallback for a device with no ringer of its own. Anything that has one rings the
    ///     tune its owner set in Settings instead.
    /// </summary>
    [DataField]
    public SoundSpecifier NotifySound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");
}

[DataDefinition]
public sealed partial class OsChatLog
{
    [DataField]
    public string Name = string.Empty;

    [DataField]
    public string? Job;

    [DataField]
    public List<OsChatEntry> Messages = new();

    [DataField]
    public bool Unread;
}

[DataDefinition]
public sealed partial class OsChatEntry
{
    [DataField]
    public bool Outgoing;

    [DataField]
    public string Text = string.Empty;

    [DataField]
    public TimeSpan Time;

    /// <summary>Id of the attached file on *this* device, once it has been copied over.</summary>
    [DataField]
    public int? Attachment;

    /// <summary>Snapshot offered in the chat; saved to device storage only on request.</summary>
    [DataField]
    public OsFile? OfferedAttachment;
}
