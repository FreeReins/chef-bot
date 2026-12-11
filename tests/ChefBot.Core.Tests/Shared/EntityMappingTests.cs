using System.CodeDom.Compiler;
using System.Collections;
using System.Reflection;
using System.Text.Json;
using ChefBot.ResourceAccess.Contracts.Messages;
using ChefBot.ResourceAccess.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ChefBot.Core.Tests.Shared;

/// <summary>
/// Every stored entity maps to its contract and back without losing a value: the ones Castaway generates
/// (<c>[MapsTo]</c>), checked all at once, and the hand-written ones, one test each.
/// </summary>
public class EntityMappingTests
{
    private static readonly Assembly ResourceAccess = typeof(RecipeEntity).Assembly;

    /// <summary>Entities mapped by hand, and why. Everything else in Persistence must be <c>[MapsTo]</c>.</summary>
    private static readonly HashSet<string> HandWritten =
    [
        nameof(MealPlanEntity), // meals that follow the same recipe share one copy; children need the plan's id
        nameof(PlannedMealEntity), // part of MealPlanEntityMapping
        nameof(RecipeEntity), // children need the recipe's id, and are listed in Position order
        nameof(RecipeFavouriteEntity), // the contract carries the person's name from another table
        nameof(RecipeImageDataEntity), // raw photo bytes, never turned into a contract
        nameof(SecuritySettingsEntity), // these four: the contract's IsSaved says whether the row exists
        nameof(PlannerSettingsEntity),
        nameof(CalendarSettingsEntity),
        nameof(AdvancedSettingsEntity), // also groups its word lists into ClassifierWords
    ];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    [Test]
    public async Task Every_entity_is_generated_or_listed_as_hand_written()
    {
        var unmapped = Entities()
            .Where(entity => MapsTo(entity) is null && !HandWritten.Contains(entity.Name))
            .Select(entity => entity.Name)
            .ToList();
        var listedButGenerated = Entities()
            .Where(entity => MapsTo(entity) is not null && HandWritten.Contains(entity.Name))
            .Select(entity => entity.Name)
            .ToList();

        await Assert.That(unmapped).IsEmpty();
        await Assert.That(listedButGenerated).IsEmpty();
    }

    [Test]
    public async Task Every_generated_mapping_round_trips_every_property()
    {
        var mapped = Entities().Where(entity => MapsTo(entity) is not null).ToList();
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

    /// <summary>The accessors save over a tracked row with the generated update method, so it must set every column.</summary>
    [Test]
    public async Task Every_generated_update_sets_every_property_of_a_stored_row()
    {
        var mapped = Entities().Where(entity => MapsTo(entity) is not null).ToList();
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
        var mapped = Entities().Where(entity => MapsTo(entity) is not null).ToList();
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
        var plan = new Filler().Fill<MealPlan>();
        foreach (var meal in plan.Meals)
        {
            meal.Recipe = null; // a meal's recipe is read with the plan, never written through it
        }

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

    private static IEnumerable<Type> Entities() =>
        ResourceAccess.GetTypes().Where(type => type.Namespace == typeof(RecipeEntity).Namespace
            && type.IsClass && !type.IsAbstract && type.Name.EndsWith("Entity", StringComparison.Ordinal));

    /// <summary>The contract a Castaway-generated mapping turns this entity into, if it has one.</summary>
    /// <remarks>The <c>[MapsTo]</c> attribute isn't kept in the assembly, so this looks for the generated class.</remarks>
    private static Type? MapsTo(Type entity) =>
        ResourceAccess.GetTypes()
            .Where(type => type.GetCustomAttribute<GeneratedCodeAttribute>()?.Tool == "Castaway")
            .SelectMany(type => type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            .FirstOrDefault(method => method.Name == "ToContract" && method.GetParameters() is [{ } only] && only.ParameterType == entity)?
            .ReturnType;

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
                .Where(property => property.SetMethod is { IsPublic: true }))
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
