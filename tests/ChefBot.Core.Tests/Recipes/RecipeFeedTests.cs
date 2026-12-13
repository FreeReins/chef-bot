using ChefBot.Contracts;
using ChefBot.Contracts.Messages;
using ChefBot.Recipes.Engines;
using ChefBot.Recipes.Engines.Contracts;
using ChefBot.Recipes.Engines.Transformation;
using ChefBot.ResourceAccess.Contracts.Messages;

namespace ChefBot.Core.Tests.Recipes;

public class RecipeFeedTests
{
    private static readonly RecipeFeedEngine Engine = new([new StandardFeed()]);

    private const string FeedUrl = "https://blog.example/feed";
    private const string SoupUrl = "https://blog.example/recipes/soup";
    private const string StewUrl = "https://blog.example/recipes/stew";
    private const string NewsUrl = "https://blog.example/news/our-new-kitchen";

    private static string Rss(params string[] links) => $"""
        <?xml version="1.0" encoding="utf-8"?>
        <rss version="2.0"><channel><title>The Blog's Kitchen</title>
        {string.Concat(links.Select(link => $"<item><title>A post</title><link>{link}</link></item>"))}
        </channel></rss>
        """;

    private static string RecipePage(string name) => $$"""
        <!doctype html><html><head><title>{{name}}</title>
        <script type="application/ld+json">
        { "@context": "https://schema.org", "@type": "Recipe", "name": "{{name}}", "totalTime": "PT40M",
          "image": "/img/{{name.Replace(' ', '-')}}.jpg", "recipeIngredient": ["2 lb tomatoes", "1 cup basil"] }
        </script></head><body></body></html>
        """;

    private const string NewsPage = "<!doctype html><html><body><h1>We moved our kitchen</h1></body></html>";

    /// <summary>A core with a feed listing soup, a news post and stew, and those pages on the web.</summary>
    private static TestCore WithFeed()
    {
        var core = new TestCore();
        core.Web.Pages[FeedUrl] = Rss(SoupUrl, NewsUrl, StewUrl);
        core.Web.Pages[SoupUrl] = RecipePage("Tomato Soup");
        core.Web.Pages[NewsUrl] = NewsPage;
        core.Web.Pages[StewUrl] = RecipePage("Tomato Stew");
        return core;
    }

    /// <summary>Adds the feed and runs the check it queued.</summary>
    private static async Task<RecipeFeedResponse> AddAndCheckAsync(TestCore core)
    {
        var feed = await core.RecipeFeedManager().AddFeedAsync(new RecipeFeedRequest(FeedUrl), default);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id), default);
        return feed;
    }

    [Test]
    public async Task Reads_the_pages_an_rss_feed_links_to()
    {
        var contents = Read(Rss("/recipes/soup", StewUrl, "mailto:someone@blog.example"));

        await Assert.That(contents.Title).IsEqualTo("The Blog's Kitchen");
        await Assert.That(string.Join(", ", contents.Pages)).IsEqualTo($"{SoupUrl}, {StewUrl}");
    }

    [Test]
    public async Task Reads_an_rss_item_with_only_a_permalink_guid()
    {
        var contents = Read("""
            <rss version="2.0"><channel><title>Guids</title>
            <item><guid>https://blog.example/recipes/soup</guid></item>
            <item><guid isPermaLink="false">tag:blog.example,2026:42</guid></item>
            </channel></rss>
            """);

        await Assert.That(string.Join(", ", contents.Pages)).IsEqualTo(SoupUrl);
    }

    [Test]
    public async Task Reads_an_atom_feed()
    {
        var contents = Read("""
            <feed xmlns="http://www.w3.org/2005/Atom"><title>Atom Kitchen</title>
            <entry><link rel="enclosure" href="https://blog.example/soup.mp3"/><link href="https://blog.example/recipes/soup"/></entry>
            <entry><link rel="alternate" href="/recipes/stew"/></entry>
            </feed>
            """);

        await Assert.That(contents.Title).IsEqualTo("Atom Kitchen");
        await Assert.That(string.Join(", ", contents.Pages)).IsEqualTo($"{SoupUrl}, {StewUrl}");
    }

    [Test]
    public async Task Reads_an_rss_1_feed()
    {
        var contents = Read("""
            <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#" xmlns="http://purl.org/rss/1.0/">
            <channel><title>RDF Kitchen</title></channel>
            <item><link>https://blog.example/recipes/soup</link></item>
            </rdf:RDF>
            """);

        await Assert.That(contents.Title).IsEqualTo("RDF Kitchen");
        await Assert.That(string.Join(", ", contents.Pages)).IsEqualTo(SoupUrl);
    }

    [Test]
    public async Task A_web_page_is_not_a_feed()
    {
        await Assert.That(() => Read("<!doctype html><html><body>Hello</body></html>")).Throws<RuleViolationException>();
        await Assert.That(() => Read("<html><body>Hello</body></html>")).Throws<RuleViolationException>();
    }

    [Test]
    public async Task Adding_a_feed_reads_it_and_queues_its_first_check()
    {
        var core = WithFeed();

        var feed = await core.RecipeFeedManager().AddFeedAsync(new RecipeFeedRequest("blog.example/feed"), default);

        await Assert.That(feed.Url).IsEqualTo(FeedUrl);
        await Assert.That(feed.Title).IsEqualTo("The Blog's Kitchen");
        await Assert.That(core.Messages.Published.OfType<CheckRecipeFeed>().Single().FeedId).IsEqualTo(feed.Id);
        await Assert.That(core.RecipeFeeds.Rows).IsEmpty();
    }

    [Test]
    public async Task Adding_refuses_what_isnt_a_feed_and_a_feed_already_added()
    {
        var core = WithFeed();
        core.Web.Pages["https://blog.example/"] = NewsPage;
        var feeds = core.RecipeFeedManager();

        await Assert.That(async () => await feeds.AddFeedAsync(new RecipeFeedRequest("not an address"), default)).Throws<RuleViolationException>();
        await Assert.That(async () => await feeds.AddFeedAsync(new RecipeFeedRequest("https://blog.example/"), default)).Throws<RuleViolationException>();
        await feeds.AddFeedAsync(new RecipeFeedRequest(FeedUrl), default);
        await Assert.That(async () => await feeds.AddFeedAsync(new RecipeFeedRequest("https://www.blog.example/feed/"), default)).Throws<ConflictException>();
        await Assert.That(core.RecipeFeeds.Feeds.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_check_stages_the_recipes_and_passes_over_other_pages()
    {
        var core = WithFeed();

        await AddAndCheckAsync(core);

        var staged = await core.RecipeFeedManager().ListStagedAsync(default);
        await Assert.That(string.Join(", ", staged.Select(recipe => recipe.Name).Order())).IsEqualTo("Tomato Soup, Tomato Stew");
        await Assert.That(staged.First(recipe => recipe.Name == "Tomato Soup").SourceUrl).IsEqualTo(SoupUrl);
        await Assert.That(staged.First().FeedName).IsEqualTo("The Blog's Kitchen");
        await Assert.That(staged.First().TotalMinutes).IsEqualTo(40);
        await Assert.That(core.RecipeFeeds.Rows.Single(row => row.PageUrl == NewsUrl).Status).IsEqualTo(StagedRecipeStatus.Skipped);
        await Assert.That(core.Recipes.Rows).IsEmpty();

        var feed = (await core.RecipeFeedManager().ListFeedsAsync(default)).Single();
        await Assert.That(feed.LastResult).IsEqualTo("Found 2 new recipes. 1 page had no recipe on it, such as an article or a round-up.");
        await Assert.That(feed.Waiting).IsEqualTo(2);
        await Assert.That(feed.CheckedAt).IsEqualTo(core.Clock.Now);
    }

    [Test]
    public async Task A_check_schedules_the_next_one_a_day_later()
    {
        var core = WithFeed();

        var feed = await AddAndCheckAsync(core);

        var (message, at) = core.Messages.Scheduled.Single();
        await Assert.That(at).IsEqualTo(core.Clock.Now.AddDays(1));
        await Assert.That(message).IsEqualTo(new CheckRecipeFeed(feed.Id, core.Clock.Now.AddDays(1)));
        await Assert.That(core.Messages.Published.OfType<RecipeFeedsChanged>().Count()).IsEqualTo(2);
    }

    [Test]
    public async Task The_next_check_is_due_on_a_whole_second_so_it_matches_once_stored()
    {
        var core = WithFeed();
        core.Clock.Now = core.Clock.Now.AddTicks(1_234_567);

        var feed = await AddAndCheckAsync(core);

        var due = core.Clock.Now.AddDays(1).AddTicks(-1_234_567);
        await Assert.That(core.RecipeFeeds.Feeds.Single().DueAt).IsEqualTo(due);
        await Assert.That(core.Messages.Scheduled.Single()).IsEqualTo(((object)new CheckRecipeFeed(feed.Id, due), due));
    }

    [Test]
    public async Task The_next_check_reads_only_new_pages()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);
        core.Web.Requested.Clear();
        core.Clock.Now = core.Clock.Now.AddDays(1);

        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);

        await Assert.That(string.Join(", ", core.Web.Requested)).IsEqualTo(FeedUrl);
        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_check_no_longer_due_does_nothing()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);
        core.Web.Requested.Clear();

        var outcome = await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now.AddHours(3)), default);

        await Assert.That(outcome).IsNull();
        await Assert.That(core.Web.Requested).IsEmpty();
    }

    [Test]
    public async Task Pages_already_in_the_library_are_not_read()
    {
        var core = WithFeed();
        var soup = TestData.NewRecipe("Grandma's Soup", RecipeCourse.Main, false, "1 lb tomatoes");
        soup.SourceUrl = "https://www.blog.example/recipes/soup/";
        core.Recipes.Rows.Add(soup);

        await AddAndCheckAsync(core);

        await Assert.That(core.Web.Requested.Select(url => url.AbsoluteUri)).DoesNotContain(SoupUrl);
        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
    }

    [Test]
    public async Task A_recipe_whose_name_is_in_the_library_is_not_offered()
    {
        var core = WithFeed();
        core.Recipes.Rows.Add(TestData.NewRecipe("tomato soup", RecipeCourse.Main, false, "1 lb tomatoes"));

        await AddAndCheckAsync(core);

        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
        await Assert.That(core.RecipeFeeds.Rows.Single(row => row.PageUrl == SoupUrl).Status).IsEqualTo(StagedRecipeStatus.Skipped);
        await Assert.That((await core.RecipeFeedManager().ListFeedsAsync(default)).Single().LastResult).IsEqualTo(
            "Found 1 new recipe. 1 page had no recipe on it, such as an article or a round-up. " +
            "1 recipe has the same name as one already in your recipes.");
    }

    [Test]
    public async Task A_page_the_reader_trips_over_is_passed_over_and_named()
    {
        var core = WithFeed();
        core.Web.Faults[SoupUrl] = new InvalidOperationException("Something unexpected happened");

        await AddAndCheckAsync(core);

        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
        await Assert.That(core.RecipeFeeds.Rows.Single(row => row.PageUrl == SoupUrl).Status).IsEqualTo(StagedRecipeStatus.Skipped);
        await Assert.That((await core.RecipeFeedManager().ListFeedsAsync(default)).Single().LastResult).IsEqualTo(
            "Found 1 new recipe. 1 page had no recipe on it, such as an article or a round-up. " +
            $"ChefBot couldn't read 1 page and won't try again; if one shows a recipe in your browser, type it in instead. The first was {SoupUrl}: Something unexpected happened.");
    }

    [Test]
    public async Task A_page_that_cant_be_downloaded_is_tried_again_next_time()
    {
        var core = WithFeed();
        core.Web.Pages.Remove(StewUrl);
        var feed = await AddAndCheckAsync(core);

        await Assert.That(core.RecipeFeeds.Rows.Any(row => row.PageUrl == StewUrl)).IsFalse();
        await Assert.That(core.RecipeFeeds.Feeds.Single().LastResult!).Contains("1 page couldn't be downloaded; the next check tries it again.");

        core.Web.Pages[StewUrl] = RecipePage("Tomato Stew");
        core.Clock.Now = core.Clock.Now.AddDays(1);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);

        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_feed_that_cant_be_read_says_so_and_is_checked_again_tomorrow()
    {
        var core = WithFeed();
        var feed = await core.RecipeFeedManager().AddFeedAsync(new RecipeFeedRequest(FeedUrl), default);
        core.Web.Pages[FeedUrl] = NewsPage;

        var outcome = await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id), default);

        await Assert.That(outcome!).StartsWith("The feed couldn't be read:");
        await Assert.That(core.Messages.Scheduled.Single().At).IsEqualTo(core.Clock.Now.AddDays(1));
    }

    [Test]
    public async Task Adding_a_staged_recipe_puts_it_in_the_library()
    {
        var core = WithFeed();
        await AddAndCheckAsync(core);
        var soup = (await core.RecipeFeedManager().ListStagedAsync(default)).Single(recipe => recipe.Name == "Tomato Soup");

        var recipe = await core.RecipeFeedManager().AddStagedAsync(soup.Id, default);

        await Assert.That(recipe.Name).IsEqualTo("Tomato Soup");
        await Assert.That(core.Recipes.Rows.Single().SourceUrl).IsEqualTo(SoupUrl);
        await Assert.That(core.Messages.Published.OfType<RecipesAdded>().Single().RecipeIds).IsEquivalentTo([recipe.Id]);
        await Assert.That(core.Messages.Published.OfType<FetchRecipeImages>().Single().RecipeId).IsEqualTo(recipe.Id);
        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
        await Assert.That(async () => await core.RecipeFeedManager().AddStagedAsync(soup.Id, default)).Throws<NotFoundException>();
    }

    [Test]
    public async Task A_staged_recipe_already_in_the_library_is_refused()
    {
        var core = WithFeed();
        await AddAndCheckAsync(core);
        var soup = (await core.RecipeFeedManager().ListStagedAsync(default)).Single(recipe => recipe.Name == "Tomato Soup");
        core.Recipes.Rows.Add(TestData.NewRecipe("Tomato Soup", RecipeCourse.Main, false, "1 lb tomatoes"));

        await Assert.That(async () => await core.RecipeFeedManager().AddStagedAsync(soup.Id, default)).Throws<ConflictException>();
    }

    [Test]
    public async Task A_dismissed_recipe_is_not_offered_again()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);
        var soup = (await core.RecipeFeedManager().ListStagedAsync(default)).Single(recipe => recipe.Name == "Tomato Soup");

        await core.RecipeFeedManager().DismissStagedAsync(soup.Id, default);
        core.Clock.Now = core.Clock.Now.AddDays(1);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);

        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
        await Assert.That(core.Recipes.Rows).IsEmpty();
    }

    [Test]
    public async Task A_staged_recipe_with_only_a_cook_time_shows_it()
    {
        var core = WithFeed();
        core.Web.Pages[SoupUrl] = """
            <!doctype html><html><head><script type="application/ld+json">
            { "@context": "https://schema.org", "@type": "Recipe", "name": "Tomato Soup", "cookTime": "PT30M",
              "recipeIngredient": ["2 lb tomatoes"] }
            </script></head><body></body></html>
            """;

        await AddAndCheckAsync(core);

        var soup = (await core.RecipeFeedManager().ListStagedAsync(default)).Single(recipe => recipe.Name == "Tomato Soup");
        await Assert.That(soup.TotalMinutes).IsEqualTo(30);
    }

    [Test]
    public async Task A_dismissed_recipe_stays_dismissed_when_the_feed_drops_it_and_lists_it_again()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);
        var soup = (await core.RecipeFeedManager().ListStagedAsync(default)).Single(recipe => recipe.Name == "Tomato Soup");
        await core.RecipeFeedManager().DismissStagedAsync(soup.Id, default);

        core.Web.Pages[FeedUrl] = Rss(StewUrl);
        core.Clock.Now = core.Clock.Now.AddDays(1);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);
        core.Web.Pages[FeedUrl] = Rss(SoupUrl, StewUrl);
        core.Clock.Now = core.Clock.Now.AddDays(1);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);

        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Single().Name).IsEqualTo("Tomato Stew");
    }

    [Test]
    public async Task Pages_the_feed_no_longer_lists_are_forgotten_unless_still_waiting()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);
        core.Web.Pages[FeedUrl] = Rss("https://blog.example/recipes/new");

        core.Clock.Now = core.Clock.Now.AddDays(1);
        await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id, core.Clock.Now), default);

        // The news post was passed over and is gone from the feed; the two recipes still wait for someone to decide.
        await Assert.That(core.RecipeFeeds.Rows.Any(row => row.PageUrl == NewsUrl)).IsFalse();
        await Assert.That((await core.RecipeFeedManager().ListStagedAsync(default)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task Removing_a_feed_removes_what_it_staged()
    {
        var core = WithFeed();
        var feed = await AddAndCheckAsync(core);

        await core.RecipeFeedManager().RemoveFeedAsync(feed.Id, default);

        await Assert.That(await core.RecipeFeedManager().ListStagedAsync(default)).IsEmpty();
        await Assert.That(await core.RecipeFeedManager().CheckFeedAsync(new CheckRecipeFeed(feed.Id), default)).IsNull();
        await Assert.That(async () => await core.RecipeFeedManager().RemoveFeedAsync(feed.Id, default)).Throws<NotFoundException>();
    }

    [Test]
    public async Task At_startup_due_feeds_are_checked_and_the_others_scheduled_again()
    {
        var core = new TestCore();
        var overdue = new RecipeFeed { Url = FeedUrl, DueAt = core.Clock.Now.AddHours(-2) };
        var later = new RecipeFeed { Url = "https://other.example/feed", DueAt = core.Clock.Now.AddHours(5) };
        core.RecipeFeeds.Feeds.AddRange([overdue, later]);

        await core.RecipeFeedManager().CheckDueFeedsAsync(default);

        await Assert.That(core.Messages.Published.OfType<CheckRecipeFeed>().Single()).IsEqualTo(new CheckRecipeFeed(overdue.Id, overdue.DueAt));
        await Assert.That(core.Messages.Scheduled.Single()).IsEqualTo(((object)new CheckRecipeFeed(later.Id, later.DueAt), later.DueAt!.Value));
    }

    [Test]
    public async Task The_outcome_says_what_was_found()
    {
        await Assert.That(Engine.Outcome(new FeedCheckTally())).IsEqualTo("No new recipes.");
        await Assert.That(Engine.Outcome(new FeedCheckTally(Found: 1, Later: 1)))
            .IsEqualTo("Found 1 new recipe. 1 more page is left for the next check.");
        await Assert.That(Engine.Outcome(new FeedCheckTally(Found: 1, NotRecipes: 2, InLibrary: 3, Failed: 2, Later: 5))).IsEqualTo(
            "Found 1 new recipe. 2 pages had no recipe on them, such as articles or round-ups. " +
            "3 recipes have the same name as ones already in your recipes. " +
            "2 pages couldn't be downloaded; the next check tries them again. 5 more pages are left for the next check.");
        await Assert.That(Engine.Outcome(new FeedCheckTally(Unreadable: 2, FirstProblem: "https://blog.example/a: Broken.")))
            .IsEqualTo("No new recipes. ChefBot couldn't read 2 pages and won't try again; if one shows a recipe in your browser, type it in instead. The first was https://blog.example/a: Broken.");
    }

    [Test]
    public async Task A_reader_problem_is_one_short_line()
    {
        var page = new Uri("https://blog.example/a#top");

        await Assert.That(Engine.ReaderProblem(page, new InvalidOperationException("Broken.\n   at Somewhere()")))
            .IsEqualTo("https://blog.example/a: Broken.");
        await Assert.That(Engine.ReaderProblem(page, new InvalidOperationException("")))
            .IsEqualTo("https://blog.example/a: an unexpected InvalidOperationException.");
        await Assert.That(Engine.ReaderProblem(page, new InvalidOperationException(new string('x', 500))).Length)
            .IsLessThan(260);
    }

    private static FeedContents Read(string xml)
    {
        var url = new Uri(FeedUrl);
        return Engine.Read(new StandardFeed(), url, new WebFeed(url, xml));
    }
}
