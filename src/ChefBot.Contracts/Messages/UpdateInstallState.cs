using System.Text.Json.Serialization;

namespace ChefBot.Contracts.Messages;

/// <summary>Where the Windows updater got to with its last update.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<UpdateInstallState>))]
public enum UpdateInstallState
{
    /// <summary>Downloading or installing; ChefBot restarts when it is done.</summary>
    Installing,

    /// <summary>The release is installed (or was already).</summary>
    Installed,

    /// <summary>It stopped, leaving the version that was installed before.</summary>
    Failed,
}
