namespace ChefBot.ResourceAccess;

/// <summary>Where the resource accessors find ChefBot's database and files, resolved from settings by ChefBot.Core.</summary>
/// <param name="ConnectionString">The PostgreSQL connection string (ConnectionStrings:ChefBot).</param>
/// <param name="BackupFolder">The folder backups are written to and read from (Data:Backups).</param>
/// <param name="SampleRecipesFile">The sample recipes shipped with ChefBot (Data:SampleRecipes).</param>
/// <param name="KnownStoresFile">The grocery stores ChefBot knows (Data:KnownStores).</param>
/// <param name="PlanStylesFile">The starter plan styles (Data:PlanStyles).</param>
/// <param name="UpdaterFolder">
/// The Windows updater's folder, when ChefBot runs as the Windows installer's service (Updates:WindowsInstaller);
/// otherwise null, and ChefBot can't update itself.
/// </param>
public sealed record ResourceAccessOptions(
    string ConnectionString,
    string BackupFolder,
    string SampleRecipesFile,
    string KnownStoresFile,
    string PlanStylesFile,
    string? UpdaterFolder = null);
