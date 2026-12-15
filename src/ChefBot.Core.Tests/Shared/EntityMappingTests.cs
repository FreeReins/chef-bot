using System.CodeDom.Compiler;
using System.Collections;
using System.Reflection;
using System.Text.Json;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.Core.Tests.Shared;

/// <summary>
/// Every stored entity maps to its contract and back without losing a value. The mappings Castaway generates
/// (<c>[MapsTo]</c>) are checked all at once; the tests after those check what the generic ones can't see: rows that
/// point at their parent, lists read in order, shared recipes, and mappings that take <c>Inputs</c>.
/// </summary>
public class EntityMappingTests
{
    private static readonly Assembly ResourceAccess = typeof(RecipeEntity).Assembly;

    /// <summary>Entities with no contract, and why. Everything else in Persistence must be <c>[MapsTo]</c>.</summary>
    private static readonly HashSet<string> Unmapped =
    [
        nameof(RecipeImageDataEntity), // raw photo bytes, never turned into a contract
    ];

    /// <summary>
    /// Contract properties read from a row but never written back, which the filler leaves at their default so a round
    /// trip keeps them.
    /// </summary>
    private static readonly HashSet<PropertyInfo> ReadOnly =
    [
        typeof(PlannedMeal).GetProperty(nameof(PlannedMeal.Recipe))!, // [MapIgnore(Direction = MapDirection.From)]
    ];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    [Test]
    public async Task Every_entity_is_generated_or_listed_as_unmapped()
    {
        var unmapped = Entities()
            .Where(entity => MapsTo(entity) is null && !Unmapped.Contains(entity.Name))
            .Select(entity => entity.Name)
            .ToList();
        var listedButGenerated = Entities()
            .Where(entity => MapsTo(entity) is not null && Unmapped.Contains(entity.Name))
            .Select(entity => entity.Name)
            .ToList();

        await Assert.That(unmapped).IsEmpty();
        await Assert.That(listedButGenerated).IsEmpty();
    }

    [Test]
    public async Task Every_generated_mapping_round_trips_every_property()
    {
        var mapped = WithoutInputs().ToList();
        var lost = new List<string>();
        foreach (var entity in mapped)
        {
            var contract = MapsTo(entity)!;
            var toEntity = Mapping(contract, entity, "ToEntity");
            var toContract = Mapping(entity, contract, "ToContract");

            var original = new Filler().Fill(contract);
            var back = toContract.Invoke(null, [toEntity.Invoke(null, [original])]);

            if (Show(original) != Show(back))
            {
                lost.Add($"{entity.Name}: {Show(original)} became {Show(back)}");
            }
        }

        await Assert.That(mapped.Count).IsGreaterThan(20);
        await Assert.That(lost).IsEmpty();
    }

    /// <summary>
    /// Most accessors save over a tracked row with the generated update method (<c>contract.ToEntity(tracked)</c>), so
    /// it must set every column. The settings, recipe and plan accessors instead copy a fresh <c>ToEntity()</c> over
    /// the row, which the round-trip test covers.
    /// </summary>
    [Test]
    public async Task Every_generated_update_sets_every_property_of_a_stored_row()
    {
        var mapped = WithoutInputs().ToList();
        var lost = new List<string>();
        foreach (var entity in mapped)
        {
            var contract = MapsTo(entity)!;
            var toEntity = Mapping(contract, entity, "ToEntity");
            var toContract = Mapping(entity, contract, "ToContract");
            var update = entity.Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                .Single(method => method.Name == "ToEntity" && method.ReturnType == typeof(void)
                    && method.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual([contract, entity]));

            var filler = new Filler();
            var stored = toEntity.Invoke(null, [filler.Fill(contract)]);
            var wanted = filler.Fill(contract);
            update.Invoke(null, [wanted, stored]);

            if (Show(toContract.Invoke(null, [stored])) != Show(wanted))
            {
                lost.Add($"{entity.Name}: {Show(wanted)} became {Show(toContract.Invoke(null, [stored]))}");
            }
        }

        await Assert.That(mapped.Count).IsGreaterThan(20);
        await Assert.That(lost).IsEmpty();
    }

    /// <summary>
    /// Some accessors read with the generated <c>ProjectToContract</c>, which Entity Framework turns into SQL only when the
    /// query runs. Writing out each one's SQL here, with no database, finds one it can't translate.
    /// </summary>
    [Test]
    public async Task Every_generated_projection_translates_to_sql()
    {
        using var db = new ChefBotDbContext(new DbContextOptionsBuilder<ChefBotDbContext>().UseNpgsql("Host=unused").Options);
        var set = typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!;
        var mapped = WithoutInputs().ToList();
        var failed = new List<string>();
        foreach (var entity in mapped)
        {
            var project = entity.Assembly.GetTypes()
                .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
                .Single(method => method.Name == "ProjectToContract"
                    && method.GetParameters() is [{ } only] && only.ParameterType == typeof(IQueryable<>).MakeGenericType(entity));
            try
            {
                var rows = (IQueryable)set.MakeGenericMethod(entity).Invoke(db, null)!;
                var sql = ((IQueryable)project.Invoke(null, [rows])!).ToQueryString();
                if (!sql.Contains("SELECT", StringComparison.Ordinal))
                {
                    failed.Add($"{entity.Name}: {sql}");
                }
            }
            catch (Exception exception)
            {
                failed.Add($"{entity.Name}: {(exception as TargetInvocationException)?.InnerException?.Message ?? exception.Message}");
            }
        }

        await Assert.That(mapped.Count).IsGreaterThan(20);
        await Assert.That(failed).IsEmpty();
    }

    [Test]
    public async Task A_recipe_round_trips_and_its_rows_point_at_it()
    {
        var recipe = new Filler().Fill<Recipe>();
        recipe.Ingredients.Reverse();

        var entity = recipe.ToEntity();
        var back = entity.ToContract();

        await Assert.That(entity.Ingredients.All(row => row.RecipeId == recipe.Id)).IsTrue();
        await Assert.That(entity.Images.All(row => row.RecipeId == recipe.Id)).IsTrue();
        recipe.Ingredients.Reverse();
        await Assert.That(Show(back)).IsEqualTo(Show(recipe));
    }

    [Test]
    public async Task A_meal_plan_round_trips_and_its_rows_point_at_it()
    {
        var plan = new Filler().Fill<MealPlan>(); // leaves each meal's Recipe out: it's never written through the plan

        var entity = plan.ToEntity();
        var back = entity.ToContract();

        await Assert.That(entity.Meals.All(row => row.MealPlanId == plan.Id)).IsTrue();
        await Assert.That(entity.ShoppingItems.All(row => row.MealPlanId == plan.Id)).IsTrue();
        await Assert.That(entity.Meals.All(meal => meal.CustomIngredients.All(row => row.PlannedMealId == meal.Id))).IsTrue();
        await Assert.That(Show(back)).IsEqualTo(Show(plan));
    }

    [Test]
    public async Task Meals_that_follow_the_same_recipe_share_one_copy()
    {
        var recipe = new Filler().Fill<Recipe>().ToEntity();
        var entity = new MealPlanEntity
        {
            Meals =
            [
                new PlannedMealEntity { Id = Guid.NewGuid(), RecipeId = recipe.Id, Recipe = recipe },
                new PlannedMealEntity { Id = Guid.NewGuid(), RecipeId = recipe.Id, Recipe = recipe },
            ],
        };

        var plan = entity.ToContract();

        await Assert.That(plan.Meals[0].Recipe).IsNotNull();
        await Assert.That(ReferenceEquals(plan.Meals[0].Recipe, plan.Meals[1].Recipe)).IsTrue();
    }

    [Test]
    public async Task A_favourite_round_trips_with_the_name_it_is_read_with()
    {
        var favourite = new Filler().Fill<RecipeFavourite>();

        var back = favourite.ToEntity().ToContract(favourite.UserName);

        await Assert.That(Show(back)).IsEqualTo(Show(favourite));
    }

    [Test]
    public async Task A_favourite_update_sets_every_property_with_the_name_it_is_read_with()
    {
        var filler = new Filler();
        var row = filler.Fill<RecipeFavourite>().ToEntity();
        var read = filler.Fill<RecipeFavourite>();
        var wanted = filler.Fill<RecipeFavourite>();

        wanted.ToEntity(row);
        row.ToContract(read, wanted.UserName);

        await Assert.That(Show(read)).IsEqualTo(Show(wanted));
    }

    [Test]
    public async Task A_favourite_projection_reads_the_name_as_a_query_parameter()
    {
        using var db = new ChefBotDbContext(new DbContextOptionsBuilder<ChefBotDbContext>().UseNpgsql("Host=unused").Options);

        var sql = db.RecipeFavourites.ProjectToContract("Sam").ToQueryString();

        // ToQueryString shows each parameter's value in a comment above the query; the query itself must not hold it.
        var query = string.Join('\n', sql.Split('\n').Where(line => !line.StartsWith("--", StringComparison.Ordinal)));

        await Assert.That(query).Contains("SELECT");
        await Assert.That(query).Contains("@");
        await Assert.That(query).DoesNotContain("Sam");
    }

    [Test]
    public async Task Settings_read_from_a_row_are_saved()
    {
        await Assert.That(new SecuritySettingsEntity().ToContract().IsSaved).IsTrue();
        await Assert.That(new PlannerSettingsEntity().ToContract().IsSaved).IsTrue();
        await Assert.That(new CalendarSettingsEntity().ToContract().IsSaved).IsTrue();
        await Assert.That(new AdvancedSettingsEntity().ToContract().IsSaved).IsTrue();
    }

    [Test]
    public async Task Advanced_settings_group_their_word_columns_into_one_object()
    {
        var entity = new AdvancedSettingsEntity { BreakfastWords = ["brunch"], MainWords = ["stew"] };

        var settings = entity.ToContract();

        await Assert.That(settings.Words.BreakfastWords).IsEquivalentTo(["brunch"]);
        await Assert.That(settings.Words.MainWords).IsEquivalentTo(["stew"]);
        await Assert.That(settings.ToEntity().BreakfastWords).IsEquivalentTo(["brunch"]);
    }

    private static IEnumerable<Type> Entities() =>
        ResourceAccess.GetTypes().Where(type => type.Namespace == typeof(RecipeEntity).Namespace
            && type.IsClass && !type.IsAbstract && type.Name.EndsWith("Entity", StringComparison.Ordinal));

    /// <summary>The contract a Castaway-generated mapping turns this entity into, if it has one.</summary>
    /// <remarks>The <c>[MapsTo]</c> attribute isn't kept in the assembly, so this looks for the generated class.</remarks>
    private static Type? MapsTo(Type entity) => GeneratedToContract(entity)?.ReturnType;

    /// <summary>
    /// The generated entities whose mapping needs no <c>Inputs</c> from the caller, which the generic tests can call.
    /// </summary>
    private static IEnumerable<Type> WithoutInputs() =>
        Entities().Where(entity => GeneratedToContract(entity)?.GetParameters().Length == 1);

    private static MethodInfo? GeneratedToContract(Type entity) =>
        ResourceAccess.GetTypes()
            .Where(type => type.GetCustomAttribute<GeneratedCodeAttribute>()?.Tool == "Castaway")
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .FirstOrDefault(method => method.Name == "ToContract" && method.GetParameters() is [{ } first, ..]
                && first.ParameterType == entity && method.ReturnType != typeof(void));

    private static MethodInfo Mapping(Type from, Type to, string name) =>
        ResourceAccess.GetTypes()
            .Where(type => type.IsAbstract && type.IsSealed)
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Single(method => method.Name == name && method.ReturnType == to
                && method.GetParameters() is [{ } only] && only.ParameterType == from);

    private static string Show(object? value) => JsonSerializer.Serialize(value, value?.GetType() ?? typeof(object), Json);

    /// <summary>Fills every settable property with a value no other property got, and never its default.</summary>
    private sealed class Filler
    {
        private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        private int next = 1;

        public T Fill<T>() => (T)Fill(typeof(T));

        public object Fill(Type type, int depth = 0)
        {
            var constructor = type.GetConstructors().OrderBy(candidate => candidate.GetParameters().Length).First();
            var instance = constructor.Invoke(
                constructor.GetParameters().Select(parameter => Value(parameter.ParameterType, null, depth)).ToArray());
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(property => property.SetMethod is { IsPublic: true } && !ReadOnly.Contains(property)))
            {
                property.SetValue(instance, Value(property.PropertyType, property.GetValue(instance), depth));
            }

            return instance;
        }

        private object? Value(Type type, object? current, int depth)
        {
            var n = next++;
            var underlying = Nullable.GetUnderlyingType(type) ?? type;
            if (underlying.IsEnum)
            {
                var values = Enum.GetValues(underlying);
                var index = current is null ? n : Array.IndexOf(values, current) + 1;
                return values.GetValue(index % values.Length);
            }

            if (underlying.IsGenericType && (underlying.GetGenericTypeDefinition() == typeof(List<>)
                || underlying.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)))
            {
                var item = underlying.GetGenericArguments()[0];
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(item))!;
                list.Add(Value(item, null, depth + 1));
                list.Add(Value(item, null, depth + 1));
                return list;
            }

            return underlying switch
            {
                _ when underlying == typeof(string) => $"text {n}",
                _ when underlying == typeof(Guid) => new Guid(n, 0, 0, new byte[8]),
                _ when underlying == typeof(int) => n,
                _ when underlying == typeof(decimal) => n + 0.5m,
                _ when underlying == typeof(double) => n + 0.5,
                _ when underlying == typeof(bool) => current is not true,
                _ when underlying == typeof(DateTimeOffset) => Start.AddMinutes(n),
                _ when underlying == typeof(DateOnly) => DateOnly.FromDateTime(Start.AddDays(n).Date),
                _ when underlying == typeof(TimeOnly) => new TimeOnly(n % 24, n % 60),
                _ when underlying == typeof(byte[]) => new[] { (byte)n },
                _ when underlying.IsClass && depth < 6 => Fill(underlying, depth + 1),
                _ => throw new NotSupportedException($"The filler can't make a {underlying.Name}: add it."),
            };
        }
    }
}
