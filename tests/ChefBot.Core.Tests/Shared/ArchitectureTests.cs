using System.Reflection;
using System.Text.RegularExpressions;
using ChefBot.Contracts.Services;
using ChefBot.ResourceAccess;
using ChefBot.ResourceAccess.Contracts.Services;

namespace ChefBot.Core.Tests.Shared;

/// <summary>
/// Keeps the layers honest. Calls only go down: clients call managers, managers call engines and resource
/// accessors, engines call accessors (only the *ValidationEngine ones do), and nothing calls sideways within a layer.
/// Dependencies are read from constructors, which is how every component gets the ones it uses.
/// </summary>
public class ArchitectureTests
{
    private static readonly Assembly Contracts = typeof(IPlanManager).Assembly;

    private static readonly Assembly Utilities = typeof(ChefBot.Utilities.UtilitiesRegistration).Assembly;

    private static readonly Assembly ResourceAccess = typeof(ResourceAccessRegistration).Assembly;

    private static readonly Assembly Engines = typeof(ChefBot.Engines.MealRequirements).Assembly;

    private static readonly Assembly Core = typeof(CoreRegistration).Assembly;

    private static readonly Assembly Api = System.Reflection.Assembly.Load("ChefBot.Api");

    /// <summary>The subsystem projects: each holds managers and the engines only it uses, and never references another.</summary>
    private static readonly Assembly[] Subsystems =
    [
        typeof(ChefBot.Accounts.AccountsRegistration).Assembly,
        typeof(ChefBot.Operations.OperationsRegistration).Assembly,
        typeof(ChefBot.Recipes.RecipesRegistration).Assembly,
        typeof(ChefBot.Planning.PlanningRegistration).Assembly,
    ];

    /// <summary>What every subsystem project may reference.</summary>
    private static readonly string[] BelowSubsystems = ["ChefBot.Contracts", "ChefBot.Utilities", "ChefBot.ResourceAccess", "ChefBot.Engines"];

    /// <summary>The ChefBot projects each project may reference (MAP §1): references only point down.</summary>
    private static readonly Dictionary<Assembly, string[]> AllowedReferences = new Dictionary<Assembly, string[]>
    {
        [Contracts] = [],
        [Utilities] = ["ChefBot.Contracts"],
        [ResourceAccess] = ["ChefBot.Contracts", "ChefBot.Utilities"],
        [Engines] = ["ChefBot.Contracts", "ChefBot.Utilities", "ChefBot.ResourceAccess"],
        [Core] = [.. BelowSubsystems, .. Subsystems.Select(subsystem => subsystem.GetName().Name!)],
        [Api] = ["ChefBot.Contracts", "ChefBot.Core"],
    }.Concat(Subsystems.Select(subsystem => KeyValuePair.Create(subsystem, BelowSubsystems))).ToDictionary();

    /// <summary>The projects that hold managers and engines: ChefBot.Core and the subsystems.</summary>
    private static IEnumerable<Type> Layered() => Subsystems.Append(Core).SelectMany(assembly => assembly.GetTypes());

    private static IEnumerable<Type> Everything() =>
        new[] { Contracts, Utilities, ResourceAccess, Engines }.SelectMany(assembly => assembly.GetTypes()).Concat(Layered());

    /// <summary>
    /// The types of one layer: Managers is every <c>.Managers</c> folder of ChefBot.Core and the subsystems; Engines
    /// is ChefBot.Engines plus every <c>.Engines</c> folder of those; the others are projects.
    /// </summary>
    private static IEnumerable<Type> In(string area) => area switch
    {
        "ResourceAccess" => ResourceAccess.GetTypes(),
        "Utilities" => Utilities.GetTypes(),
        "Engines" => Engines.GetTypes().Concat(Layered().Where(InEnginesFolder)),
        "Managers" => Layered().Where(InManagersFolder),
        _ => throw new ArgumentOutOfRangeException(nameof(area), area, "No such layer."),
    };

    private static bool InManagersFolder(Type type) => type.Namespace?.EndsWith(".Managers", StringComparison.Ordinal) == true;

    private static bool IsManager(Type type) =>
        InManagersFolder(type) && type.Name.EndsWith("Manager", StringComparison.Ordinal)
        || type.Namespace == "ChefBot.Contracts.Services";

    private static bool InEnginesFolder(Type type) => type.Namespace?.Split('.').Contains("Engines") == true;

    private static bool IsEngine(Type type) => InEnginesFolder(type) && type.Name.EndsWith("Engine", StringComparison.Ordinal);

    private static bool IsAccessor(Type type) => type.Namespace == "ChefBot.ResourceAccess.Contracts.Services" && type.IsInterface;

    private static IEnumerable<(Type Owner, Type Dependency)> Dependencies(IEnumerable<Type> owners) =>
        owners
            .Where(type => type.IsClass && !type.IsAbstract)
            .SelectMany(type => type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .SelectMany(constructor => constructor.GetParameters())
                .Select(parameter => (type, parameter.ParameterType)));

    private static string Describe(IEnumerable<(Type Owner, Type Dependency)> found) =>
        string.Join("; ", found.Select(pair => $"{pair.Owner.Name} -> {pair.Dependency.Name}"));

    [Test]
    public async Task Managers_never_call_other_managers()
    {
        var sideways = Dependencies(In("Managers")).Where(pair => IsManager(pair.Dependency)).ToList();

        await Assert.That(Describe(sideways)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Engines_never_call_managers_or_other_engines()
    {
        var wrong = Dependencies(In("Engines")).Where(pair => IsManager(pair.Dependency) || IsEngine(pair.Dependency)).ToList();

        await Assert.That(Describe(wrong)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Only_validation_engines_read_through_accessors()
    {
        var readers = Dependencies(In("Engines")).Where(pair => IsAccessor(pair.Dependency)).Select(pair => pair.Owner).Distinct().ToList();

        await Assert.That(readers).IsNotEmpty();
        await Assert.That(string.Join(",", readers.Where(type => !type.Name.EndsWith("ValidationEngine", StringComparison.Ordinal)).Select(type => type.Name)))
            .IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Accessors_call_only_their_resources()
    {
        var upward = Dependencies(In("ResourceAccess"))
            .Where(pair => IsManager(pair.Dependency) || IsEngine(pair.Dependency) || IsAccessor(pair.Dependency))
            .ToList();

        await Assert.That(Describe(upward)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Only_managers_commit_and_publish_messages()
    {
        var others = Dependencies(Everything().Where(type => !InManagersFolder(type)))
            .Where(pair => pair.Dependency == typeof(IMessageAccess))
            .ToList();

        await Assert.That(Describe(others)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Utilities_depend_on_no_layer()
    {
        var wrong = Dependencies(In("Utilities"))
            .Where(pair => IsManager(pair.Dependency) || IsEngine(pair.Dependency) || IsAccessor(pair.Dependency))
            .ToList();

        await Assert.That(Describe(wrong)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Only_the_registration_is_public_in_the_core()
    {
        var exposed = Core.GetExportedTypes().Where(type => type != typeof(CoreRegistration)).Select(type => type.FullName).ToList();

        await Assert.That(string.Join(", ", exposed)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Only_the_registration_is_public_in_the_subsystems()
    {
        var exposed = Subsystems
            .SelectMany(subsystem => subsystem.GetExportedTypes())
            .Where(type => !type.Name.EndsWith("Registration", StringComparison.Ordinal))
            .Select(type => type.FullName)
            .ToList();

        await Assert.That(string.Join(", ", exposed)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Only_the_accessor_contracts_and_the_registration_are_public_in_resource_access()
    {
        var exposed = ResourceAccess.GetExportedTypes()
            .Where(type => type != typeof(ResourceAccessRegistration) && type != typeof(ResourceAccessOptions)
                && type.Namespace?.StartsWith("ChefBot.ResourceAccess.Contracts", StringComparison.Ordinal) != true)
            .Select(type => type.FullName)
            .ToList();

        await Assert.That(string.Join(", ", exposed)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Project_references_only_point_down()
    {
        var wrong = AllowedReferences
            .SelectMany(pair => pair.Key.GetReferencedAssemblies()
                .Select(reference => reference.Name!)
                .Where(name => name.StartsWith("ChefBot.", StringComparison.Ordinal) && !pair.Value.Contains(name))
                .Select(name => $"{pair.Key.GetName().Name} -> {name}"))
            .ToList();

        await Assert.That(string.Join("; ", wrong)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Every_manager_interface_has_one_implementation()
    {
        var unimplemented = typeof(IPlanManager).Assembly.GetTypes()
            .Where(type => type.IsInterface && type.Namespace == "ChefBot.Contracts.Services")
            .Where(service => In("Managers").Count(type => type.IsClass && service.IsAssignableFrom(type)) != 1)
            .Select(service => service.Name)
            .ToList();

        await Assert.That(string.Join(",", unimplemented)).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Exceptions_are_thrown_through_Rule()
    {
        var root = FindRoot();
        var thrown = new Regex(@"throw new (RuleViolation|NotFound|Conflict|NotAllowed)Exception\b");
        var outside = new[] { "ChefBot.Utilities", "ChefBot.ResourceAccess", "ChefBot.Engines", "ChefBot.Core" }
            .Concat(Subsystems.Select(subsystem => subsystem.GetName().Name!))
            .SelectMany(project => Directory.EnumerateFiles(Path.Combine(root, "src", project), "*.cs", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(path => Path.GetFileName(path) != "Rule.cs")
            .Where(path => thrown.IsMatch(File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .ToList();

        await Assert.That(outside).IsEmpty().Because("guard with Rule.Require, Rule.Found, .OrNotFound() and the rest, or throw Rule.Violation(...) from a catch");
    }

    private static string FindRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ChefBot.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("ChefBot.slnx wasn't found above the test folder.");
    }
}
