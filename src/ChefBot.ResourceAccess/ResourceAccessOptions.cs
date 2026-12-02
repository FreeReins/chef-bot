namespace ChefBot.ResourceAccess;

/// <summary>Where the resource accessors find ChefBot's database and files, resolved from settings by ChefBot.Core.</summary>
/// <param name="ConnectionString">The PostgreSQL connection string (ConnectionStrings:ChefBot).</param>
/// <param name="BackupFolder">The folder backups are written to and read from (Data:Backups).</param>
/// <param name="SampleRecipesFile">The sample recipes shipped with ChefBot (Data:SampleRecipes).</param>
/// <param name="KnownStoresFile">The grocery stores ChefBot knows (Data:KnownStores).</param>
/// <param name="PlanStylesFile">The starter plan styles (Data:PlanStyles).</param>
public sealed record ResourceAccessOptions(
    string ConnectionString,
    string BackupFolder,
    string SampleRecipesFile,
    string KnownStoresFile,
    string PlanStylesFile);
