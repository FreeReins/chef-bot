using ChefBot.Contracts.Messages;
using ChefBot.Planning.Engines.Contracts;
using ChefBot.Planning.Extensions;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Planning;

public class ShoppingTests
{
    /// <summary>Three dinners sized to cook each recipe exactly once.</summary>
    private static MealPlan PlanOf(params Recipe[] recipes)
    {
        var plan = new MealPlan { WeekStart = TestData.Sunday };
        for (var index = 0; index < recipes.Length; index++)
        {
            plan.Meals.Add(TestData.Meal(recipes[index], MealSlot.Dinner, TestData.Sunday.AddDays(index * 2), portions: 4));
        }

        return plan;
    }

    private static ShoppingItem? Find(ShoppingDraft draft, string key) => draft.Items.FirstOrDefault(item => item.Key == key);

    [Test]
    public async Task Totals_an_ingredient_shared_by_two_meals()
    {
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos, TestData.Bowls), PantrySnapshot.Empty, []);
        var cabbage = Find(draft, "cabbage");
        var cilantro = Find(draft, "cilantro");

        await Assert.That(cabbage?.Quantity == 1m).IsTrue();
        await Assert.That(cabbage?.Unit).IsEqualTo("head");
        await Assert.That(cilantro?.Quantity == 1.5m).IsTrue();
        await Assert.That(draft.Items.Count(item => item.Key == "cabbage")).IsEqualTo(1);
    }

    [Test]
    public async Task Scales_to_the_portions_being_cooked()
    {
        var plan = PlanOf(TestData.Tacos);
        plan.Meals[0].Portions = 6; // one and a half batches of a recipe that serves four

        var draft = TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []);

        await Assert.That(Find(draft, "cabbage")?.Quantity == 0.75m).IsTrue();
        await Assert.That(Find(draft, "tortilla")?.Quantity == 12m).IsTrue();
    }

    [Test]
    public async Task Puts_staples_such_as_salt_on_the_list()
    {
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Stew), PantrySnapshot.Empty, []);

        // A staple is bought by the jar or bottle, so it has no amount.
        await Assert.That(Find(draft, "salt")).IsNotNull();
        await Assert.That(Find(draft, "salt")?.Quantity).IsNull();
        await Assert.That(Find(draft, "salt")?.Unit).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task A_staple_in_the_pantry_stays_off_the_list_until_it_runs_short()
    {
        var jar = TestData.PantryOf(TestData.Stocked("salt"));
        var plenty = TestData.PantryOf(TestData.Stocked("salt", 2m, "tsp"));
        var short_ = TestData.PantryOf(TestData.Stocked("salt", 0.25m, "tsp"));

        var withJar = TestData.Shopping.BuildList(PlanOf(TestData.Stew), jar, []);
        var withPlenty = TestData.Shopping.BuildList(PlanOf(TestData.Stew), plenty, []);
        var withTooLittle = TestData.Shopping.BuildList(PlanOf(TestData.Stew), short_, []);

        // Stock with no amount is a whole jar; a recorded amount is compared, and a shortfall lists the staple, with no amount.
        await Assert.That(Find(withJar, "salt")).IsNull();
        await Assert.That(Find(withPlenty, "salt")).IsNull();
        await Assert.That(Find(withTooLittle, "salt")).IsNotNull();
        await Assert.That(Find(withTooLittle, "salt")?.Quantity).IsNull();
    }

    [Test]
    public async Task Pantry_stock_set_to_nothing_left_counts_as_run_out()
    {
        var empty = TestData.Stocked("salt", 1m, "tsp");
        empty.Quantity = 0m;

        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Stew), TestData.PantryOf(empty), []);

        await Assert.That(Find(draft, "salt")).IsNotNull();
        await Assert.That(draft.CoveredByPantry.Contains("salt")).IsFalse();
    }

    [Test]
    public async Task Cooking_uses_up_staples_recorded_with_an_amount_and_leaves_the_rest()
    {
        var meal = TestData.Meal(TestData.Stew, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var measured = TestData.Stocked("salt", 3m, "tsp");
        var jar = TestData.Stocked("salt");

        TestData.Shopping.DeductCooked([measured, jar], meal);

        await Assert.That(measured.Quantity).IsEqualTo(2m);
        await Assert.That(jar.Quantity).IsNull();
    }

    [Test]
    public async Task Rebuilding_a_list_keeps_the_ids_of_items_still_to_buy()
    {
        var plan = PlanOf(TestData.Tacos);
        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []));
        var before = plan.ShoppingItems.ToDictionary(item => item.Key, item => item.Id);

        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []));

        await Assert.That(plan.ShoppingItems.ToDictionary(item => item.Key, item => item.Id)).IsEquivalentTo(before);
    }

    [Test]
    public async Task Leaves_water_off_the_list()
    {
        var soup = TestData.NewRecipe("Broth", RecipeCourse.Main, false, "4 cups water", "1 tsp salt");

        var draft = TestData.Shopping.BuildList(PlanOf(soup), PantrySnapshot.Empty, []);

        await Assert.That(Find(draft, "water")).IsNull();
        await Assert.That(Find(draft, "salt")).IsNotNull();
    }

    [Test]
    public async Task Keeps_the_exact_cut_of_meat_on_the_list()
    {
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos, TestData.Bowls), PantrySnapshot.Empty, []);

        await Assert.That(Find(draft, "cod")?.DisplayName).IsEqualTo("cod");
        await Assert.That(Find(draft, "chicken thigh")?.DisplayName).IsEqualTo("chicken thigh");
    }

    [Test]
    public async Task Buys_only_what_the_pantry_is_short_of()
    {
        var pantry = TestData.PantryOf(TestData.Stocked("cabbage", 0.5m, "head"));
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos, TestData.Bowls), pantry, []);

        await Assert.That(Find(draft, "cabbage")?.Quantity == 0.5m).IsTrue();
    }

    [Test]
    public async Task Enough_in_the_pantry_means_nothing_to_buy()
    {
        var pantry = TestData.PantryOf(TestData.Stocked("cabbage", 2m, "head"));
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos, TestData.Bowls), pantry, []);

        await Assert.That(Find(draft, "cabbage") is null).IsTrue();
        await Assert.That(draft.CoveredByPantry.Contains("cabbage")).IsTrue();
    }

    [Test]
    public async Task An_untracked_amount_in_the_pantry_counts_as_enough()
    {
        var pantry = TestData.PantryOf(TestData.Stocked("cabbage"));
        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos), pantry, []);

        await Assert.That(Find(draft, "cabbage") is null).IsTrue();
    }

    [Test]
    public async Task Expired_food_does_not_count()
    {
        var expired = TestData.Stocked("cabbage", 2m, "head");
        expired.ExpiresOn = TestData.Sunday.AddDays(-1);

        var draft = TestData.Shopping.BuildList(PlanOf(TestData.Tacos, TestData.Bowls), TestData.PantryOf(expired), []);

        await Assert.That(Find(draft, "cabbage")?.Quantity == 1m).IsTrue();
    }

    [Test]
    public async Task Cooked_meals_and_leftovers_need_no_groceries()
    {
        var plan = TestData.PlanWeek(TestData.Sunday).Plan;
        foreach (var meal in plan.Meals.Where(meal => !meal.IsLeftover))
        {
            meal.Status = MealStatus.Cooked;
        }

        var draft = TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []);

        await Assert.That(draft.Items.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Groceries_only_optional_meals_need_are_marked_optional()
    {
        var plan = TestData.PlanWeek(TestData.Sunday).Plan;
        var draft = TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []);

        // Oats are only used by the optional oatmeal breakfast.
        await Assert.That(Find(draft, "oats")?.IsOptional == true).IsTrue();
        await Assert.That(Find(draft, "cabbage")?.IsOptional == false).IsTrue();
    }

    [Test]
    public async Task Rebuilding_the_list_keeps_what_was_already_bought()
    {
        var plan = PlanOf(TestData.Tacos);
        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []));
        var cod = plan.ShoppingItems.Single(item => item.Key == "cod");
        cod.IsPurchased = true;

        // The cod is now in the pantry, so the rebuilt list no longer asks for it.
        var pantry = TestData.PantryOf(TestData.Stocked("cod", 1m, "lb"));
        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, pantry, []));

        await Assert.That(plan.ShoppingItems.Count(item => item.Key == "cod")).IsEqualTo(1);
        await Assert.That(plan.ShoppingItems.Single(item => item.Key == "cod").IsPurchased).IsTrue();
    }

    [Test]
    public async Task The_ingredients_view_says_where_each_ingredient_comes_from()
    {
        var plan = PlanOf(TestData.Tacos, TestData.Stew);
        var cabbage = TestData.Stocked("cabbage", 1m, "head");
        var apples = TestData.Stocked("apples", 4m);
        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, TestData.PantryOf(cabbage, apples), []));

        var overview = TestData.Shopping.BuildOverview(plan, [cabbage, apples], TestData.Sunday, AdvancedSettings.DefaultExpiringSoonDays);

        IngredientStatus StatusOf(string name) => overview.Ingredients.First(line => line.Name == name).Status;

        await Assert.That(StatusOf("cabbage")).IsEqualTo(IngredientStatus.InPantry);
        await Assert.That(StatusOf("cod")).IsEqualTo(IngredientStatus.ToBuy);
        await Assert.That(StatusOf("salt")).IsEqualTo(IngredientStatus.ToBuy);
        await Assert.That(overview.Ingredients.First(line => line.Name == "cabbage").UsedIn.Contains(TestData.Tacos.Name)).IsTrue();

        // The pantry list flags what the plan won't touch, which is what a swap could use up.
        await Assert.That(overview.Pantry.Single(line => line.Item.Key == "cabbage").UsedByPlan).IsTrue();
        await Assert.That(overview.Pantry.Single(line => line.Item.Key == "apple").UsedByPlan).IsFalse();
    }

    [Test]
    public async Task Each_line_says_which_part_of_the_store_it_is_in()
    {
        var plan = PlanOf(TestData.Tacos, TestData.NewRecipe("Hot Rice", RecipeCourse.Main, false, "2 cups brown rice", "1 can diced tomatoes", "1 jar sriracha"));
        TestData.Shopping.ApplyList(plan, TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []));

        var lines = TestData.Shopping.BuildOverview(plan, [], TestData.Sunday, AdvancedSettings.DefaultExpiringSoonDays).Ingredients;

        StoreArea AreaOf(string name) => lines.First(line => line.Name.Contains(name)).Area;

        await Assert.That(AreaOf("cabbage")).IsEqualTo(StoreArea.Produce);
        await Assert.That(AreaOf("cod")).IsEqualTo(StoreArea.MeatAndSeafood);
        await Assert.That(AreaOf("tortilla")).IsEqualTo(StoreArea.Bakery);
        await Assert.That(AreaOf("brown rice")).IsEqualTo(StoreArea.GrainsAndPasta);
        await Assert.That(AreaOf("tomatoes")).IsEqualTo(StoreArea.CannedAndDry);
        await Assert.That(AreaOf("sriracha")).IsEqualTo(StoreArea.Other);
    }

    [Test]
    public async Task The_pantry_view_lists_the_meals_that_use_each_item_soonest_first()
    {
        var plan = PlanOf(TestData.Bowls, TestData.Tacos, TestData.Bowls);
        var cabbage = TestData.Stocked("cabbage", 1m, "head");

        var line = TestData.Shopping.BuildOverview(plan, [cabbage], TestData.Sunday, AdvancedSettings.DefaultExpiringSoonDays).Pantry.Single();

        // Bowls are cooked once for two dinners, but both dinners are listed.
        await Assert.That(line.UsedFor.Select(meal => meal.Id)).IsEquivalentTo(plan.Meals.Select(meal => meal.Id), TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_pantry_view_leaves_out_meals_already_cooked_and_leftovers()
    {
        var plan = PlanOf(TestData.Tacos, TestData.Bowls);
        var dinners = TestData.Dinners(plan);
        dinners[0].Status = MealStatus.Cooked;
        plan.Meals.Add(new PlannedMeal
        {
            Slot = MealSlot.Lunch, Date = TestData.Sunday.AddDays(3), Title = "Leftovers", LeftoverOfMealId = dinners[1].Id,
        });
        var cabbage = TestData.Stocked("cabbage", 1m, "head");
        var apples = TestData.Stocked("apples", 4m);

        var pantry = TestData.Shopping.BuildOverview(plan, [cabbage, apples], TestData.Sunday, AdvancedSettings.DefaultExpiringSoonDays).Pantry;

        await Assert.That(pantry.Single(line => line.Item.Key == "cabbage").UsedFor.Select(meal => meal.Id)).IsEquivalentTo([dinners[1].Id]);
        await Assert.That(pantry.Single(line => line.Item.Key == "apple").UsedFor).IsEmpty();
    }

    [Test]
    public async Task Adds_up_amounts_written_in_different_units()
    {
        var dressing = TestData.NewRecipe("Dressing", RecipeCourse.Main, false, "2 tbsp tomato paste", "½ cup tomato paste");
        var draft = TestData.Shopping.BuildList(PlanOf(dressing), PantrySnapshot.Empty, []);

        var lines = draft.Items.Where(item => item.Key == "tomato paste").ToList();
        await Assert.That(lines.Count).IsEqualTo(1);
        await Assert.That(lines[0].Quantity).IsEqualTo(0.63m);
        await Assert.That(lines[0].Unit).IsEqualTo("cup");
    }

    [Test]
    public async Task Pantry_stock_in_another_unit_counts()
    {
        var stew = TestData.NewRecipe("Stew", RecipeCourse.Main, false, "½ lb stew meat", "1 lb cod");
        var pantry = TestData.PantryOf(TestData.Stocked("stew meat", 8m, "oz"), TestData.Stocked("cod", 4m, "oz"));

        var draft = TestData.Shopping.BuildList(PlanOf(stew), pantry, []);

        await Assert.That(Find(draft, "stew meat") is null).IsTrue();
        await Assert.That(Find(draft, "cod")?.Quantity).IsEqualTo(12m);
        await Assert.That(Find(draft, "cod")?.Unit).IsEqualTo("oz");
    }

    [Test]
    public async Task Cooking_takes_converted_amounts_from_the_pantry()
    {
        var rice = TestData.NewRecipe("Rice", RecipeCourse.Main, false, "1 cup brown rice");
        var meal = TestData.Meal(rice, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var stock = TestData.Stocked("brown rice", 500m, "ml");

        var finished = TestData.Shopping.DeductCooked([stock], meal);

        await Assert.That(finished).IsEmpty();
        await Assert.That(Math.Round(stock.Quantity!.Value)).IsEqualTo(263m);
    }

    [Test]
    [Arguments("¼ cup fresh lemon juice")]
    [Arguments("1 tbsp finely grated lemon zest")]
    [Arguments("Zest of 1 medium lemon")]
    public async Task Cooking_uses_up_the_lemons_bought_for_it(string line)
    {
        var shortbread = TestData.NewRecipe("Shortbread", RecipeCourse.Sweet, false, line);
        var meal = TestData.Meal(shortbread, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var listed = Find(TestData.Shopping.BuildList(new MealPlan { WeekStart = TestData.Sunday, Meals = [meal] }, PantrySnapshot.Empty, []), "lemon")!;
        var bought = TestData.Stocked("lemon", listed.Quantity, listed.Unit);

        var finished = TestData.Shopping.DeductCooked([bought], meal);

        await Assert.That(finished).Contains(bought);
    }

    [Test]
    public async Task Juice_and_zest_of_one_meal_share_a_lemon()
    {
        var bars = TestData.NewRecipe("Lemon Bars", RecipeCourse.Sweet, false, "2 tbsp lemon juice", "1 tsp lemon zest");
        var meal = TestData.Meal(bars, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var lemons = TestData.Stocked("lemon", 3m);

        TestData.Shopping.DeductCooked([lemons], meal);

        await Assert.That(lemons.Quantity).IsEqualTo(2m);
    }

    [Test]
    public async Task A_half_lemon_on_hand_stays_when_a_whole_one_is_used()
    {
        var dressing = TestData.NewRecipe("Dressing", RecipeCourse.Main, false, "1 tsp lemon zest");
        var meal = TestData.Meal(dressing, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var lemons = TestData.Stocked("lemon", 2.5m);

        TestData.Shopping.DeductCooked([lemons], meal);

        await Assert.That(lemons.Quantity).IsEqualTo(1.5m);
    }

    [Test]
    public async Task A_partly_used_lemon_counts_as_used()
    {
        var dressing = TestData.NewRecipe("Dressing", RecipeCourse.Main, false, "2 tbsp lemon juice");
        var meal = TestData.Meal(dressing, MealSlot.Dinner, TestData.Sunday, portions: 4);
        var lemons = TestData.Stocked("lemon", 3m);

        var finished = TestData.Shopping.DeductCooked([lemons], meal);

        await Assert.That(finished).IsEmpty();
        await Assert.That(lemons.Quantity).IsEqualTo(2m);
    }

    [Test]
    public async Task A_lemon_and_its_juice_and_zest_are_one_line_of_whole_lemons()
    {
        var bars = TestData.NewRecipe("Lemon Bars", RecipeCourse.Sweet, false, "2 lemons", "2 tbsp lemon juice", "1 tsp lemon zest");
        var draft = TestData.Shopping.BuildList(PlanOf(bars), PantrySnapshot.Empty, []);

        var lemons = draft.Items.Where(item => item.Key == "lemon").ToList();
        await Assert.That(lemons.Count).IsEqualTo(1);
        await Assert.That(lemons[0].Quantity).IsEqualTo(3m);
        await Assert.That(lemons[0].Unit).IsEqualTo(string.Empty);
        await Assert.That(lemons[0].ExtraAmounts).IsEmpty();
    }

    [Test]
    public async Task Garlic_by_the_clove_and_by_the_spoon_is_counted_in_cloves()
    {
        var stir = TestData.NewRecipe("Stir Fry", RecipeCourse.Main, false, "3 cloves garlic", "2 tsp garlic");
        var draft = TestData.Shopping.BuildList(PlanOf(stir), PantrySnapshot.Empty, []);

        var garlic = draft.Items.Single(item => item.Key == "garlic");
        await Assert.That(garlic.Quantity).IsEqualTo(5m);
        await Assert.That(garlic.Unit).IsEqualTo("clove");
    }

    [Test]
    public async Task Amounts_that_cannot_be_added_share_one_line()
    {
        var curry = TestData.NewRecipe("Curry", RecipeCourse.Main, false, "1 cup cilantro", "1 bunch cilantro");
        var draft = TestData.Shopping.BuildList(PlanOf(curry), PantrySnapshot.Empty, []);

        var cilantro = draft.Items.Where(item => item.Key == "cilantro").ToList();
        await Assert.That(cilantro.Count).IsEqualTo(1);
        await Assert.That(cilantro[0].Quantity).IsEqualTo(1m);
        await Assert.That(cilantro[0].Unit).IsEqualTo("cup");
        await Assert.That(cilantro[0].ExtraAmounts).IsEquivalentTo([new ShoppingAmount(1m, "bunch")]);
    }

    [Test]
    public async Task A_meal_without_amounts_adds_to_a_recipe_line_rather_than_beside_it()
    {
        var plan = PlanOf(TestData.NewRecipe("Lemon Fish", RecipeCourse.Main, false, "2 lemons"));
        plan.Meals.Add(new PlannedMeal
        {
            Slot = MealSlot.Lunch, Date = TestData.Sunday, Title = "Salad", Portions = 2,
            CustomIngredients = TestData.Ingredients.ToMealIngredients(["lemon"]),
        });

        var draft = TestData.Shopping.BuildList(plan, PantrySnapshot.Empty, []);

        await Assert.That(draft.Items.Count(item => item.Key == "lemon")).IsEqualTo(1);
        await Assert.That(Find(draft, "lemon")?.Quantity).IsEqualTo(2m);
    }

    [Test]
    public async Task A_variety_keeps_its_own_line_and_names_what_it_could_be_swapped_for()
    {
        var plan = PlanOf(
            TestData.NewRecipe("Vinaigrette", RecipeCourse.Main, false, "2 shallots"),
            TestData.NewRecipe("Soup", RecipeCourse.Main, false, "1 onion"));
        var pantry = TestData.PantryOf(TestData.Stocked("onion", 5m));

        var draft = TestData.Shopping.BuildList(plan, pantry, []);
        TestData.Shopping.ApplyList(plan, draft);
        var overview = TestData.Shopping.BuildOverview(plan, pantry.Usable, TestData.Sunday, AdvancedSettings.DefaultExpiringSoonDays);

        await Assert.That(Find(draft, "shallot")?.Quantity).IsEqualTo(2m);
        await Assert.That(Find(draft, "shallot")?.DisplayName).IsEqualTo("shallot");
        await Assert.That(Find(draft, "onion") is null).IsTrue();
        await Assert.That(overview.Ingredients.Single(line => line.Name == "shallot").Status).IsEqualTo(IngredientStatus.ToBuy);
        await Assert.That(overview.Ingredients.Single(line => line.Name == "shallot").OrInstead).IsEqualTo("onion");
        await Assert.That(overview.Ingredients.Single(line => line.Name == "onion").OrInstead is null).IsTrue();
    }

    [Test]
    public async Task Lemon_juice_in_the_pantry_counts_against_whole_lemons()
    {
        var bars = TestData.NewRecipe("Lemon Bars", RecipeCourse.Main, false, "3 lemons");
        var pantry = TestData.PantryOf(TestData.Stocked("lemon juice", 6m, "tbsp"));

        var draft = TestData.Shopping.BuildList(PlanOf(bars), pantry, []);

        await Assert.That(Find(draft, "lemon")?.Quantity).IsEqualTo(1m);
    }
}
