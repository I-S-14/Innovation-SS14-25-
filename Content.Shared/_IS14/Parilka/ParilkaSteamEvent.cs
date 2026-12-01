using Robust.Shared.GameObjects;

namespace Content.Shared._IS14.Parilka;

public sealed class ParilkaSteamEvent : EntityEventArgs
{
    public float SteamMoles;

    public ParilkaSteamEvent(float steamMoles)
    {
        SteamMoles = steamMoles;
    }
}
