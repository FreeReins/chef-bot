using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

/// <summary>Steps, times, metadata and photos on recipes: typed in, uploaded and imported.</summary>
public class RecipeDetailsTests
{
    private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];

    private static RecipeDraft Draft(string name = "Chili") => new(
        name,
        RecipeCourse.Main,
        ["1 lb ground beef, browned", "1 can beans"],
        Description: "  Weeknight chili. ",
        Instructions: ["Brown the beef.", "  ", "Simmer."],
        PrepMinutes: 10,
        CookMinutes: 40,
        TotalMinutes: 50,
        SourceUrl: "https://example.com/chili",
        Author: "Sam",
        YieldText: "one big pot",
        Notes: "Better the next day.",
        Tags: ["Spicy", "spicy", "quick"]);

    [Test]
    public async Task A_typed_in_recipe_keeps_its_details_and_ingredient_lines_as_written()
    {
        var recipes = new TestCore().RecipeManager();

        var chili = await recipes.CreateAsync(Draft(), CancellationToken.None);

        await Assert.That(chili.Description).IsEqualTo("Weeknight chili.");
        await Assert.That(chili.Instructions).IsEquivalentTo(["Brown the beef.", "Simmer."]);
        await Assert.That(chili.PrepMinutes).IsEqualTo(10);
        await Assert.That(chili.CookMinutes).IsEqualTo(40);
        await Assert.That(chili.TotalMinutes).IsEqualTo(50);
        await Assert.That(chili.SourceUrl).IsEqualTo("https://example.com/chili");
        await Assert.That(chili.Author).IsEqualTo("Sam");
        await Assert.That(chili.YieldText).IsEqualTo("one big pot");
        await Assert.That(chili.Notes).IsEqualTo("Better the next day.");
        await Assert.That(chili.Tags).IsEquivalentTo(["Spicy", "quick"]);
        await Assert.That(chili.Ingredients[0]).IsEqualTo("1 lb ground beef, browned");
        await Assert.That(chili.IngredientDetails[0].Quantity).IsEqualTo(1m);
        await Assert.That(chili.IngredientDetails[0].Unit).IsEqualTo("lb");
    }

    [Test]
    public async Task An_edit_replaces_the_details()
    {
        var recipes = new TestCore().RecipeManager();
        var chili = await recipes.CreateAsync(Draft(), CancellationToken.None);

        var edited = await recipes.UpdateAsync(chili.Id, new RecipeDraft("Chili", RecipeCourse.Main, ["1 can beans"], Instructions: ["Heat."]), CancellationToken.None);

        await Assert.That(edited.Instructions).IsEquivalentTo(["Heat."]);
        await Assert.That(edited.Description).IsNull();
        await Assert.That(edited.Tags).IsEmpty();
        await Assert.That(edited.Ingredients).IsEquivalentTo(["1 can beans"]);
    }

    [Test]
    public async Task Times_and_the_source_link_are_checked()
    {
        var recipes = new TestCore().RecipeManager();

        var negative = await TestData.Caught<RuleViolationException>(() => recipes.CreateAsync(Draft() with { PrepMinutes = -5 }, CancellationToken.None));
        var tooLong = await TestData.Caught<RuleViolationException>(() => recipes.CreateAsync(Draft() with { CookMinutes = 20000 }, CancellationToken.None));
        var badLink = await TestData.Caught<RuleViolationException>(() => recipes.CreateAsync(Draft() with { SourceUrl = "example.com/chili" }, CancellationToken.None));

        await Assert.That(negative!.Message).Contains("Prep time");
        await Assert.That(tooLong!.Message).Contains("Cook time");
        await Assert.That(badLink!.Message).Contains("http://");
    }

    [Test]
    public async Task An_uploaded_photo_is_stored_served_and_removed()
    {
        var core = new TestCore();
        var recipes = core.RecipeManager();
        var chili = await recipes.CreateAsync(Draft(), CancellationToken.None);

        var withPhoto = await recipes.AddImageAsync(chili.Id, new AddRecipeImageRequest(Png), CancellationToken.None);
        var photo = withPhoto.Images.Single();
        var served = await recipes.GetImageAsync(chili.Id, photo.Id, CancellationToken.None);

        await Assert.That(photo.Url).IsEqualTo($"/api/recipes/{chili.Id}/images/{photo.Id}");
        await Assert.That(served.ContentType).IsEqualTo("image/png");
        await Assert.That(served.Data).IsEquivalentTo(Png);

        var without = await recipes.RemoveImageAsync(chili.Id, photo.Id, CancellationToken.None);

        await Assert.That(without.Images).IsEmpty();
        await Assert.That(core.Recipes.ImageFiles).IsEmpty();
        await Assert.That(await TestData.Caught<NotFoundException>(() => recipes.GetImageAsync(chili.Id, photo.Id, CancellationToken.None))).IsNotNull();
    }

    [Test]
    public async Task Only_photos_of_a_sensible_size_are_accepted()
    {
        var recipes = new TestCore().RecipeManager();
        var chili = await recipes.CreateAsync(Draft(), CancellationToken.None);

        var text = await TestData.Caught<RuleViolationException>(() => recipes.AddImageAsync(chili.Id, new AddRecipeImageRequest("hello"u8.ToArray()), CancellationToken.None));
        var empty = await TestData.Caught<RuleViolationException>(() => recipes.AddImageAsync(chili.Id, new AddRecipeImageRequest(null), CancellationToken.None));
        var huge = new byte[(5 * 1024 * 1024) + 1];
        Png.CopyTo(huge, 0);
        var tooBig = await TestData.Caught<RuleViolationException>(() => recipes.AddImageAsync(chili.Id, new AddRecipeImageRequest(huge), CancellationToken.None));

        await Assert.That(text!.Message).Contains("JPEG, PNG, WebP or GIF");
        await Assert.That(empty!.Message).Contains("empty");
        await Assert.That(tooBig!.Message).Contains("5 MB");
    }

    [Test]
    public async Task Photos_waiting_from_an_import_are_downloaded_afterwards()
    {
        var core = new TestCore();
        core.Images.Files["https://img/stew.png"] = Png;
        var stew = TestData.NewRecipe("Stew", RecipeCourse.Main, false, "1 lb beef");
        stew.Images.Add(new RecipeImage { SourceUrl = "https://img/stew.png" });
        stew.Images.Add(new RecipeImage { SourceUrl = "https://img/missing.png" });
        core.Recipes.Rows.Add(stew);

        var problems = await core.RecipeImportManager().FetchImagesAsync(new FetchRecipeImages(stew.Id), CancellationToken.None);

        var stored = core.Recipes.Rows.Single();
        await Assert.That(problems.Single()).Contains("missing.png");
        await Assert.That(stored.Images.Single(image => image.IsStored).SourceUrl).IsEqualTo("https://img/stew.png");
        await Assert.That(stored.Images.Single(image => !image.IsStored).SourceUrl).IsEqualTo("https://img/missing.png");
        var listed = (await core.RecipeManager().ListAsync(CancellationToken.None)).Single();
        await Assert.That(listed.Images.Count).IsEqualTo(1);
    }

    private static readonly byte[] HugePng = MakeHugePng();

    private static byte[] MakeHugePng()
    {
        var huge = new byte[(5 * 1024 * 1024) + 1];
        Png.CopyTo(huge, 0);
        return huge;
    }

    private static (TestCore Core, Recipe Stew) WithWaitingPhoto(string url)
    {
        var core = new TestCore();
        var stew = TestData.NewRecipe("Stew", RecipeCourse.Main, false, "1 lb beef");
        stew.Images.Add(new RecipeImage { SourceUrl = url });
        core.Recipes.Rows.Add(stew);
        return (core, stew);
    }

    [Test]
    public async Task A_photo_too_large_to_keep_is_downloaded_from_its_alternates_in_order()
    {
        var (core, stew) = WithWaitingPhoto("https://img/stew-full.png");
        core.Images.Files["https://img/stew-full.png"] = HugePng;
        core.Images.Files["https://img/stew-large.png"] = HugePng;
        core.Images.Files["https://img/stew-small.png"] = Png;
        var alternates = new Dictionary<string, IReadOnlyList<string>>
        {
            ["https://img/stew-full.png"] = ["https://img/stew-large.png", "https://img/stew-small.png"],
        };

        var problems = await core.RecipeImportManager().FetchImagesAsync(new FetchRecipeImages(stew.Id, alternates), CancellationToken.None);

        var photo = core.Recipes.Rows.Single().Images.Single();
        await Assert.That(problems).IsEmpty();
        await Assert.That(photo.IsStored).IsTrue();
        await Assert.That(photo.SourceUrl).IsEqualTo("https://img/stew-small.png");
        await Assert.That(string.Join(" ", core.Images.Requested))
            .IsEqualTo("https://img/stew-full.png https://img/stew-large.png https://img/stew-small.png");
    }

    [Test]
    public async Task A_photo_that_fails_to_download_keeps_its_address_and_skips_its_alternates()
    {
        var (core, stew) = WithWaitingPhoto("https://img/missing.png");
        core.Images.Files["https://img/step-one.png"] = Png;
        var alternates = new Dictionary<string, IReadOnlyList<string>> { ["https://img/missing.png"] = ["https://img/step-one.png"] };

        var problems = await core.RecipeImportManager().FetchImagesAsync(new FetchRecipeImages(stew.Id, alternates), CancellationToken.None);

        var photo = core.Recipes.Rows.Single().Images.Single();
        await Assert.That(problems.Single()).Contains("missing.png");
        await Assert.That(photo.IsStored).IsFalse();
        await Assert.That(photo.SourceUrl).IsEqualTo("https://img/missing.png");
        await Assert.That(core.Images.Requested.Single()).IsEqualTo("https://img/missing.png");
    }

    [Test]
    public async Task A_photo_in_a_format_that_cannot_be_shown_is_downloaded_from_its_alternates()
    {
        var (core, stew) = WithWaitingPhoto("https://img/stew.avif");
        core.Images.Files["https://img/stew.avif"] = "not a photo ChefBot can show"u8.ToArray();
        core.Images.Files["https://img/stew.png"] = Png;
        var alternates = new Dictionary<string, IReadOnlyList<string>> { ["https://img/stew.avif"] = ["https://img/stew.png"] };

        var problems = await core.RecipeImportManager().FetchImagesAsync(new FetchRecipeImages(stew.Id, alternates), CancellationToken.None);

        var photo = core.Recipes.Rows.Single().Images.Single();
        await Assert.That(problems).IsEmpty();
        await Assert.That(photo.IsStored).IsTrue();
        await Assert.That(photo.SourceUrl).IsEqualTo("https://img/stew.png");
    }

    [Test]
    public async Task A_photo_none_of_whose_addresses_can_be_kept_says_why_for_each()
    {
        var (core, stew) = WithWaitingPhoto("https://img/stew-full.png");
        core.Images.Files["https://img/stew-full.png"] = HugePng;
        var alternates = new Dictionary<string, IReadOnlyList<string>> { ["https://img/stew-full.png"] = ["https://img/gone.png"] };

        var problems = await core.RecipeImportManager().FetchImagesAsync(new FetchRecipeImages(stew.Id, alternates), CancellationToken.None);

        var photo = core.Recipes.Rows.Single().Images.Single();
        await Assert.That(problems.Single()).Contains("stew-full.png is larger than 5 MB");
        await Assert.That(problems.Single()).Contains("Nothing at https://img/gone.png.");
        await Assert.That(photo.IsStored).IsFalse();
        await Assert.That(photo.SourceUrl).IsEqualTo("https://img/stew-full.png");
    }
}
