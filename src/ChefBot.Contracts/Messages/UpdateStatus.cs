using System.Text.Json.Serialization;

namespace ChefBot.Contracts.Messages;

/// <summary>How the running version of ChefBot compares with the latest release.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UpdateStatus>))]
public enum UpdateStatus
{
    /// <summary>This is the latest release, or newer.</summary>
    UpToDate,

    /// <summary>A newer release is out.</summary>
    UpdateAvailable,

    /// <summary>This build wasn't made for a release, so it can't be compared.</summary>
    DevelopmentBuild,

    /// <summary>The latest release couldn't be found out.</summary>
    Unknown,
}
