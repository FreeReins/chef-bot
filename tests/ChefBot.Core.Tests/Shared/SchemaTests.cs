using ChefBot.ResourceAccess;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.Core.Tests.Shared;

/// <summary>
/// Checks the database model without a database: building the model needs the provider, not a connection.
/// </summary>
public class SchemaTests
{
    /// <summary>Tables a backup leaves out on purpose, and why.</summary>
    private static readonly Dictionary<Type, string> NotBackedUp = new()
    {
        [typeof(AccessLinkEntity)] = "sign-in and invite links are short-lived; new ones are made after a restore",
        [typeof(ApiTokenEntity)] = "a token revoked since the backup must not come back",
        [typeof(StagedRecipeEntity)] = "recipes a feed found are passing news; the next check of the restored feeds finds them again",
    };

    private static ChefBotDbContext Context() =>
        new(new DbContextOptionsBuilder<ChefBotDbContext>().UseNpgsql("Host=unused").Options);

    [Test]
    public async Task Every_enum_column_is_stored_by_name()
    {
        using var db = Context();
        var byNumber = db.Model.GetEntityTypes()
            .SelectMany(entity => entity.GetProperties())
            .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType).IsEnum)
            .Where(property => property.GetProviderClrType() != typeof(string) || property.GetMaxLength() != 20)
            .Select(property => $"{property.DeclaringType.ClrType.Name}.{property.Name}")
            .ToList();

        await Assert.That(byNumber).IsEmpty();
    }

    [Test]
    public async Task Every_table_is_backed_up_or_left_out_on_purpose()
    {
        using var db = Context();
        var covered = BackupTables.All.Select(table => table.EntityType).ToHashSet();

        // Children are written inside their parents, through the collections a table includes.
        var parents = new Queue<Type>(covered);
        while (parents.TryDequeue(out var parent))
        {
            foreach (var child in db.Model.FindEntityType(parent)!.GetNavigations().Where(n => n.IsCollection))
            {
                if (covered.Add(child.TargetEntityType.ClrType))
                {
                    parents.Enqueue(child.TargetEntityType.ClrType);
                }
            }
        }

        var missing = db.Model.GetEntityTypes()
            .Select(entity => entity.ClrType)
            .Where(type => !covered.Contains(type) && !NotBackedUp.ContainsKey(type))
            .Select(type => type.Name)
            .ToList();

        await Assert.That(missing).IsEmpty()
            .Because("a new table needs a line in BackupTables.All, or an entry in NotBackedUp saying why not");
    }

    [Test]
    public async Task Backup_tables_come_after_the_tables_they_point_at()
    {
        // So a restore of ChefBot's own backups takes one pass over the file, which lists tables in this order.
        using var db = Context();
        var dependencies = BackupTables.Dependencies(db.Model);
        var position = BackupTables.All.Select((table, index) => (table.Name, index)).ToDictionary();

        var backwards = dependencies
            .SelectMany(entry => entry.Value.Where(principal => position[principal] > position[entry.Key]).Select(principal => $"{entry.Key} -> {principal}"))
            .ToList();

        await Assert.That(backwards).IsEmpty().Because("a table must come after the tables it has a foreign key to");
        await Assert.That(dependencies["mealPlans"].Contains("recipes")).IsTrue();
        await Assert.That(dependencies["recipeImageData"].Contains("recipes")).IsTrue();
    }

    [Test]
    public async Task Backup_table_names_are_unique()
    {
        var names = BackupTables.All.Select(table => table.Name).ToList();
        await Assert.That(names.Distinct().Count()).IsEqualTo(names.Count);
    }
}
