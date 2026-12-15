using System.Text.Json;

namespace ChefBot.Core.Tests.Shared;

/// <summary>
/// Checks that the ChefBot.Api build carries every assembly ChefBot's own code needs. The host loads only what
/// ChefBot.Api.deps.json lists and the shared frameworks its runtimeconfig names, and this test project references
/// every ChefBot project directly, so a package that doesn't flow up to ChefBot.Api (for example through a
/// <c>PrivateAssets="all"</c> project reference) passes every other test and fails only in the running app, with
/// "Could not load file or assembly". It reads the Api's deps file from this build's output, so Release-only package
/// references aren't covered.
/// </summary>
public class PublishedAppTests
{
    [Test]
    public async Task Every_assembly_a_ChefBot_project_references_ships_with_the_app()
    {
        var shipped = ShippedAssemblies();
        var framework = FrameworkAssemblies();

        var missing = new List<string>();
        foreach (var project in shipped.Where(name => name.StartsWith("ChefBot.", StringComparison.Ordinal)).Order())
        {
            foreach (var reference in System.Reflection.Assembly.Load(project).GetReferencedAssemblies())
            {
                var name = reference.Name!;
                if (!shipped.Contains(name) && !framework.Contains(name))
                {
                    missing.Add($"{project} needs {name}");
                }
            }
        }

        await Assert.That(shipped).Contains("ChefBot.Recipes");
        await Assert.That(missing).IsEmpty();
    }

    /// <summary>
    /// The assembly names ChefBot.Api.deps.json (copied next to the tests) lists as runtime assets, including those a
    /// package ships per platform under runtimeTargets.
    /// </summary>
    private static HashSet<string> ShippedAssemblies()
    {
        using var deps = ReadJson("ChefBot.Api.deps.json");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in deps.RootElement.GetProperty("targets").EnumerateObject())
        {
            foreach (var library in target.Value.EnumerateObject())
            {
                if (library.Value.TryGetProperty("runtime", out var runtime))
                {
                    foreach (var file in runtime.EnumerateObject())
                    {
                        names.Add(Path.GetFileNameWithoutExtension(file.Name));
                    }
                }

                if (library.Value.TryGetProperty("runtimeTargets", out var runtimeTargets))
                {
                    foreach (var file in runtimeTargets.EnumerateObject())
                    {
                        if (file.Value.TryGetProperty("assetType", out var assetType) && assetType.GetString() == "runtime")
                        {
                            names.Add(Path.GetFileNameWithoutExtension(file.Name));
                        }
                    }
                }
            }
        }

        return names;
    }

    /// <summary>
    /// The assemblies of the shared frameworks ChefBot.Api.runtimeconfig.json names, each at the newest installed
    /// version with the major and minor version it asks for, as the host picks it.
    /// </summary>
    private static HashSet<string> FrameworkAssemblies()
    {
        using var config = ReadJson("ChefBot.Api.runtimeconfig.json");
        var shared = Directory.GetParent(Path.GetDirectoryName(typeof(object).Assembly.Location)!)!.Parent!;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var framework in config.RootElement.GetProperty("runtimeOptions").GetProperty("frameworks").EnumerateArray())
        {
            var name = framework.GetProperty("name").GetString()!;
            var requested = Version.Parse(framework.GetProperty("version").GetString()!);
            var folder = new DirectoryInfo(Path.Combine(shared.FullName, name)).EnumerateDirectories()
                .Select(directory => (Directory: directory, Version: Version.TryParse(directory.Name, out var version) ? version : null))
                .Where(installed => installed.Version is not null
                    && installed.Version.Major == requested.Major && installed.Version.Minor == requested.Minor)
                .MaxBy(installed => installed.Version)
                .Directory ?? throw new InvalidOperationException($"No {name} {requested.Major}.{requested.Minor} is installed in {shared.FullName}.");
            foreach (var file in folder.EnumerateFiles("*.dll"))
            {
                names.Add(Path.GetFileNameWithoutExtension(file.Name));
            }
        }

        return names;
    }

    private static JsonDocument ReadJson(string fileName) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName)));
}
