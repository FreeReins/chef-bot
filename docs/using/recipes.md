# Recipes

ChefBot keeps its own recipe library: ingredients, steps, prep and cook times, description, tags, notes, source link
and photos. Everyone in the household shares it. This page covers adding, finding, grouping into cookbooks, scaling,
planning, rating and downloading recipes.

## Add a recipe

On the **Recipes** tab, press **Add recipe** and choose how. Once the household has a [cookbook](#cookbooks), the
dialog also has **Add to cookbook**: choose one, and every recipe added from the dialog goes in it, whichever way you
add them.

### From a link

1. Copy the address of a recipe page from your browser.
2. Choose **Add from a link**, paste it into **Address of a recipe page**, and press **Add**.

ChefBot reads the recipe from the page and downloads its main photo in the background, so it still shows if the site
goes away later. Most recipe sites work, because they describe their recipes for search engines in a standard way
(schema.org). If a site doesn't, ChefBot says so. See [Recipe import problems](../troubleshooting/recipe-imports.md).

When the page splits the ingredients or steps into parts, such as "Cookies" and "Glaze and Assembly", the recipe
keeps those parts. Sites that write the parts only in the page itself, not in their schema.org data, need their own reader in
ChefBot; Bon Appétit has one.

### Type one in

Choose **Type one in**. Write each ingredient on its own line, such as `2 cups kale` or `1 onion, diced`. ChefBot
works out the amount, unit and food from each line, so it can add up the shopping list.

For a recipe in parts, such as cookies and their glaze, put a heading on its own line before each part's
ingredients, and before its steps: a few words ending in a colon, such as `Glaze:`. The recipe's page shows each part
under its heading, and the steps are numbered on from one part to the next.
The shopping list and cooking mode's list of ingredients to set out still add the same food up across the parts, so
peppermint extract in both the cookies and the glaze is bought and set out once.

### From a photo

Read a recipe from a cookbook page, a recipe card or a screenshot. This needs an AI model, which an admin sets up
under [Settings → AI assistants](../admin/ai-assistants.md#ai-models-chefbot-uses). Without one, the tab says so; with **AI tools** off under
[Settings → Features](../admin/settings.md#features), there is no **From a photo** tab.

1. Choose **From a photo**.
2. Under **Photos of one recipe**, take or choose up to four photos: the pages of one recipe, in order.
3. Press **Read recipe**. It can take up to a minute.
4. The recipe form opens with what was read. Check it against the photo and fix anything misread.
5. Leave **Keep the first photo with the recipe** ticked to keep the photo, and press **Save recipe**.

Nothing is saved until you press **Save recipe**. The photos are made smaller on your device before they're sent. If
a photo won't read, see [Recipe import problems](../troubleshooting/recipe-imports.md#a-photo-wont-read).

### Import files from another app

Choose **Import files** and pick one or more files:

| File | From |
|---|---|
| A Mealie backup `.zip` | Mealie: **Settings → Backups**. Photos come along |
| `database.json` from a Mealie backup | Mealie, without photos |
| A Mealie recipe export | Mealie |
| schema.org recipe JSON | Websites, Tandoor and other apps |
| ChefBot JSON | ChefBot, or a file you made by hand |

Recipes whose names are already in your library are skipped, so you can import a newer backup and only get what's
new. A skipped recipe that has no photos gets the backup's photos.

### From recipe feeds

An admin can add RSS or Atom feeds from recipe sites under **Settings → Recipe feeds** (see
[Recipe feeds](#recipe-feeds)). ChefBot reads them every day. On the **Recipes** tab, **From your feeds** beside
**Add recipe** shows how many recipes they found, and opens them in a dialog, five to a page, where each one waits until
someone decides:

- The recipe's name opens its page on the site, so you can look before you add it.
- **Add** puts it in your recipes, as adding it from a link would, and downloads its photo.
- **Dismiss** sets it aside; that feed won't offer it again.

Recipes waiting here aren't in your library yet: they can't be planned, and they don't show photos until they are added.

### From the samples

On the **Recipes** tab, an admin can open the **⋯** menu beside **Add recipe** and choose **Browse sample recipes**. It
lists 28 sample recipes, each with a short description and how long it takes. Tick the ones you want.

## How recipes are sorted into courses

Each recipe is a main, breakfast, snack, sweet, drink, or **not a meal** (sides, sauces and the like, which are
never planned on their own). Imported recipes are sorted by their tags, categories and tools: a recipe tagged
"dessert" becomes a sweet, and one tagged "slow cooker" is marked as made in a slow cooker. Change the course on the
recipe itself at any time. An admin can change the words used for sorting under
[Settings → Advanced](../admin/settings.md#advanced).

## Find a recipe

Search by name, ingredient or tag. Filter by course, **Cookbook** (once there are any), tags, **My favourites**,
**Anyone's favourites**, **Slow cooker only**, how long a recipe takes, or **Has suggestions** (when an AI model is set
up). Show them as **Cards** or a **List**.

## Cookbooks

A cookbook is a named group of recipes, such as weeknight dinners or a family's recipes. A recipe can be in several
cookbooks, or in none: recipes don't need a cookbook, and nothing about cookbooks shows on the **Recipes** tab until
someone makes one. To hide them altogether, switch off **Cookbooks** under
[Settings → Features](../admin/settings.md#features).

### Make a cookbook and add recipes to it

1. Open a recipe, open the **⋯** menu and choose **Add to cookbook**.
2. Type a name under **New cookbook**, such as `Weeknight dinners`, and press **Make and add**. The recipe goes in it.
3. To put the recipe in cookbooks that already exist, tick them under **Keep … in**. Unticking takes it out again.
   Changes save as you tick them.
4. Press **Done**.

Once a recipe is in a cookbook, the **⋯** menu says **Cookbooks** with how many it's in, and the recipe's page lists
its cookbooks under its tags. Press one to see that cookbook's recipes. Names must be different from each other,
ignoring case.

### See one cookbook

On the **Recipes** tab, open **Filters** and choose a **Cookbook**. The search and the other filters still work
within it. Above the recipes, the cookbook shows its name, description and how many recipes it has, with:

- **Rename:** change its name, or add a **Description**.
- **Download:** the cookbook's recipes in one file named after it, in the formats under
  [Download recipes](#download-recipes).
- **Delete cookbook:** removes the cookbook. Its recipes stay in the library and in any other cookbooks they're in.

Archived recipes stay in their cookbooks but aren't counted or shown, as everywhere else in the library.

Cookbooks also work elsewhere:

- **Plan styles:** a rule can count dinners **in the cookbook**, such as at least two from Weeknight. See
  [Plan styles](plan-styles.md#rules).
- **Recipe health:** the report can look at one cookbook. See [Recipe health](#recipe-health).
- **Adding recipes:** links, typed recipes, photos and files can go straight into a cookbook. See
  [Add a recipe](#add-a-recipe).

## On a recipe

- **Start cooking:** large text, one step at a time, with timers, at the servings you chose. See
  [Cooking mode](cooking-mode.md).
- **Add to plan:** put it on a day of this week or a later one. See [Add a recipe to your plan](#add-a-recipe-to-your-plan).
- **Favourite** (the heart): plan styles can prefer favourites. See [Plan styles](plan-styles.md#favourites).
- **Use the trimmings:** under the ingredients, when the recipe has tops, stems or peels worth keeping. See
  [Wasting less food](wasting-less-food.md).
- **Reviews:** give it 1 to 5 stars and a note each time it's cooked. The average shows next to its name.
- The **⋯** menu has **Edit recipe**, **Photos**, **Add to cookbook** (see [Cookbooks](#cookbooks)), **Improve with
  AI** (when an AI model is set up), **Import again** (for a recipe from a web page), **Share recipe** (or **Copy as
  text**), **Print recipe**, the downloads, and **Archive recipe**.
- **Photos:** JPEG, PNG, WebP or GIF, up to 5 MB, at most 10 per recipe. The first photo is the one shown in the
  recipe list. A recipe without a photo shows **Add a photo** where the photo goes.
- **Import again:** reads the recipe's web page again and replaces what came from it with what is there now: the
  name, servings and ingredients, and any description, steps, times, yield, author and tags the page gives. Use it when
  the first import missed something or the page has been fixed since. A detail the page doesn't give is kept, as are
  the course, slow cooker, notes, cookbooks, favourites, reviews, history and photos. A recipe with no notes gets the
  page's, and one with no photo to show gets the page's photo. Edits you made to what is replaced are lost, so ChefBot
  asks first. It only shows for a recipe whose source is a web address.
- **Archive recipe:** takes it out of the library and future plans. Its history is kept.

## Make a recipe more complete

An AI model can suggest what a recipe is missing. An admin sets one up under
[Settings → AI assistants](../admin/ai-assistants.md#ai-models-chefbot-uses). With **AI tools** off under
[Settings → Features](../admin/settings.md#features), none of this shows.

1. On the recipe, open the **⋯** menu and choose **Improve with AI**.
2. Press **Ask for suggestions**. It can take up to a minute.
3. Each suggestion shows what the recipe has **Now** next to what is **Suggested**. Untick any you don't want.
4. Press **Apply**, or **Keep the recipe as it is** to set them all aside.

The model only fills gaps. It never replaces something the recipe already has, with one exception: steps that are
short or missing can be replaced with clearer ones, if you tick that. It can suggest:

- a description, prep, cook and total times, what the recipe makes, and tags, when the recipe has none
- clearer steps, when they are short or missing
- an amount for an ingredient line that has none, such as `salt` becoming `1 tsp salt`
- ingredients the steps use that the list leaves out
- tips, added to the end of the notes

When suggestions are waiting, **Suggestions are ready to review** shows under the recipe's name. An admin can ask for
suggestions on every recipe at once: see
[Complete sparse recipes](../admin/ai-assistants.md#complete-sparse-recipes). If the recipe is edited before the
suggestions are applied, they no longer fit; ask again.

## Recipe health

**Settings → Recipe health** shows how complete the library is, for everyone signed in. It counts the recipes that
have everything, then lists each check that some recipes fail. Open a check to see those recipes and go to one.

| Check | Why it matters |
|---|---|
| **No photo** | Photos make the recipe list easier to browse |
| **No description** | A sentence or two helps choose between recipes |
| **No times** | A recipe without a time is left out of the **Ready within** filter |
| **No tags** | Tags make recipes easier to find and filter |
| **Short or missing steps** | [Cooking mode](cooking-mode.md) needs steps to walk through |
| **Ingredients without amounts** | Lines without an amount can't be added up on the shopping list. Lines such as `salt, to taste` or `parsley, to garnish` don't count |

A recipe whose photo never finished downloading counts as having **No photo**. When some of those recipes came from
a web page, **No photo** also offers **Look for photos on … recipe pages**. ChefBot reads each page again in the
background and downloads its photo; nothing else on the recipe changes. Each recipe leaves the list once its photo is
in. A recipe that stays on the list has a page that is gone or has no photo: add one yourself, or see
[Photos are missing after importing from a link](../troubleshooting/recipe-imports.md#photos-are-missing-after-importing-from-a-link).

Checks every recipe passes share one line at the end. Under **Tidy up**, the report also lists **Recipes with the same
name** (ignoring case and punctuation) and **Tags only one recipe uses**, which are often a near copy of another tag.
Open either to see them. **Remove** next to a rare tag takes it off its recipe; the recipe's other tags stay. To keep
it under another name, edit the recipe instead.

Once the household has [cookbooks](#cookbooks), **Look at** chooses between **The whole library** and one cookbook.
For a cookbook, every count, check, shared name and rare tag is worked out from its recipes alone. Being in a cookbook,
or in none, is never counted against a recipe.

A recipe's own page says what it is missing under its buttons, such as "Missing a description and times", with a
link to **Edit** it and, when an AI model is set up, to **Improve with AI** (see
[Make a recipe more complete](#make-a-recipe-more-complete)). A missing photo isn't repeated there, since the photo
space already offers **Add a photo**. Switching off **Recipe health** under
[Settings → Features](../admin/settings.md#features) hides both the report and this line.

## Recipe feeds

For admins: **Settings → Recipe feeds** lists the feeds ChefBot reads every day for new recipes.

1. Find a recipe site's feed. Many have one at `/feed` or `/rss.xml`; look for an RSS link at the foot of their pages.
2. Paste its address into **Feed address** and press **Add feed**. ChefBot reads it once straight away and refuses an
   address that isn't an RSS or Atom feed.
3. ChefBot then opens the pages the feed links to and offers the recipes it finds on the **Recipes** tab. Pages that
   aren't recipes, such as news posts, are passed over, and so are recipes your library already has by page or name.

Each feed shows when it was last checked and what that check found: how many pages had no recipe, how many recipes
have the same name as one you already have, and how many pages ChefBot couldn't read, naming the first with what went
wrong. **Check now** checks every feed straight away instead of waiting for the next daily check. **Remove** takes a
feed away with any of its recipes still waiting; recipes already added stay. One check reads at most 20 new pages; the
rest wait for the next check.

To stop checking every feed without removing any, switch off **Recipe feeds** under
[Settings → Features](../admin/settings.md#features).

Backups keep the list of feeds but not the recipes waiting: after a restore, the next check finds them again.

## Make it for more or fewer people

The ingredients are shown for the servings the recipe makes. To change that:

1. Above the ingredients, press **−** or **+**, or type a number into **Servings**. **½×**, **1×**, **2×** and
   **3×** jump straight to half, as written, double and triple.
2. Every amount changes to match. Cups, spoons and whole items show as kitchen fractions such as 1½ or ¾; grams and
   millilitres are rounded to easy amounts.
3. Press **Back to 4** (or whatever the recipe makes) to see it as written again.

The choice stays in the page's address, so a reload, a bookmark or a shared link keeps it, and **Start cooking**
uses it too. A line ChefBot couldn't read an amount from, such as "salt to taste", stays as written and is marked
with **\***. Check those yourself. Scaling only changes what the page shows; the recipe itself isn't changed.

## Add a recipe to your plan

1. On the recipe, press **Add to plan**.
2. Choose the **Week**: **This week**, **Next week**, or a later week that already has a plan.
3. Choose the **Meal**. It starts on the one that suits the recipe: dinner for a main, breakfast for a breakfast,
   and so on.
4. Choose the **Day**. Days that already have that meal are marked with a dot. Snacks, sweets and drinks can also go
   on **Any day**.
5. Under **How many**, keep **For the household** to cook for the number of people your plans are for, or pick
   **Choose servings** and set a number. If you scaled the recipe on its page, that number is already chosen.
6. Press **Add to** (the button names the day and meal).

If the day already has that meal, ChefBot says what is there and asks whether to **Replace it** or **Add alongside
it**. A meal already marked cooked or skipped can't be replaced, so the recipe goes alongside it.

If the week has no plan yet, ChefBot starts a draft with just this meal. You can add more by hand, or plan the rest
of the week on the **Plan** tab. See [The weekly routine](weekly-routine.md).

The meal shows on the **Plan** tab straight away. The shopping list catches up a moment later, in the background: it
adds what the recipe needs at that size and leaves out what your pantry already has. Open pages update by
themselves. See [The shopping list](shopping-list.md#whats-on-it).

A meal with chosen servings keeps them: changing how many people your plans are for, or leftover lunches, don't
resize it.

## Download recipes

Download one recipe from the **⋯** menu on its page, every recipe from the **⋯** menu beside **Add recipe** on the
**Recipes** tab, or a [cookbook](#see-one-cookbook) with its **Download** button. Recipes download as:

| Format | Good for |
|---|---|
| JSON (schema.org) | Importing into Mealie, Tandoor, another ChefBot, or most recipe apps |
| PDF | Printing or keeping. Text only, on US Letter pages |
| Markdown | Notes apps such as Obsidian |
| Plain text | Anywhere |

## Change the ingredient list

ChefBot knows ingredients from its catalog: each one's group, shelf life and season. See
[Customising the catalogs](../admin/customising-catalogs.md).
