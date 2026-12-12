using Castaway;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.ResourceAccess.Persistence;

// Settings: one row, with Id 1.
[MapsTo(typeof(SecuritySettings))]
internal sealed class SecuritySettingsEntity
{
    [MapIgnore]
    public int Id { get; set; } = 1;

    public int MaxFailedSignIns { get; set; }

    public int LockoutMinutes { get; set; }

    public bool RequireHttps { get; set; }
}
