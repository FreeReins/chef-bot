# Adding a recipe site

This page is for developers. To ask for a site instead, [open an issue](https://github.com/FreeReins/chef-bot/issues/new/choose)
with a link to one of its recipes.

`SchemaOrgPage` reads the JSON-LD or microdata most recipe sites include for search engines, so most sites need
nothing. Add a reader when a site's data is missing or wrong: ingredients run together, the servings are
missing, the ingredients' sections (a cake and its frosting) are only in the HTML, or the recipe is only in the HTML.

1. Save the page in `src/ChefBot.Core.Tests/Pages/<site>.html`, trimmed to the parts the reader looks at:
   the JSON-LD script and the HTML around the recipe. Leave out the site's own text, photos and scripts.
2. Write `src/ChefBot.Recipes/Engines/Transformation/Sites/<Site>Page.cs`, implementing `IRecipePageReader`:
   - `Name` is shown after an import ("read with: ..."), so use the site's name.
   - `Handles` matches the site's host, including subdomains such as `www.`.
   - `PageToFetch` is optional: return the site's print or AMP version when it is easier to read.
   - `Read` gets an AngleSharp `IDocument`. Start from `SchemaRecipe.FromPage(page)` and fix only what the
     site gets wrong, with `recipe with { ... }` and `page.QuerySelectorAll(...)`. Pass text taken from the
     HTML through `SchemaRecipe.PageText`. Return null when there is no recipe, so the person is told so.
   - Give sections as heading lines among the ingredients or steps, such as `"Frosting:"`, before each section's
     first line. `BonAppetitPage` does this for ingredients, and keeps the schema.org lines when the page's list
     doesn't line up with them. Steps in a schema.org `HowToSection` already get its name as their heading. Pass a
     site's heading through `NameToHeadingLine`, which rewords one that wouldn't read as a heading, such as
     `3-Ingredient Glaze`.
   - It is a reader, not an engine: take `SchemaRecipe` in the constructor and nothing else.
3. Register it in `src/ChefBot.Recipes/RecipesRegistration.cs` before `SchemaOrgPage`.
4. Add a test in `src/ChefBot.Core.Tests/Recipes/WebRecipeTests.cs` that reads the saved page and checks the fields the reader fixes.
   `FakeSitePage` in the tests shows the shape.

## A site's recipe feed

`StandardFeed` reads any RSS 2.0, RSS 1.0 or Atom feed, taking each item's link as a page that may hold a recipe;
each page is then read by the page reader for its address, as above, and pages without a recipe are passed over. Add
a feed reader when a site's feed needs more, such as items whose recipe is on another page:

1. Write `src/ChefBot.Recipes/Engines/Transformation/Sites/<Site>Feed.cs`, implementing `IRecipeFeedReader`:
   `Handles` matches the feed's host, and `Read` gets the feed as an `XDocument` and returns its title and the pages
   to read, in the feed's order, or null when it isn't a feed the reader understands.
2. Register it in `src/ChefBot.Recipes/RecipesRegistration.cs` before `StandardFeed`.
3. Add a test in `src/ChefBot.Core.Tests/Recipes/RecipeFeedTests.cs` that reads a trimmed copy of the feed.
