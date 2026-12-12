using Castaway;

namespace ChefBot.ResourceAccess.Contracts.Messages;

/// <summary>Sign-in rules an admin can change while ChefBot is running.</summary>
public sealed class SecuritySettings
{
    /// <summary>Wrong passwords in a row before an account is locked. Zero turns lockout off.</summary>
    public int MaxFailedSignIns { get; set; } = 5;

    /// <summary>How long a locked account stays locked.</summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>Send anyone arriving over plain HTTP to the HTTPS address.</summary>
    public bool RequireHttps { get; set; }

    /// <summary>False until these rules are first saved: until then they are the defaults. Not stored itself: true for any read from the row.</summary>
    [MapValue(true)]
    public bool IsSaved { get; set; }
}
