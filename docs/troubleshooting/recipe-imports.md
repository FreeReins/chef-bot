# Recipe import problems

## A link won't import

ChefBot reads the recipe description most recipe sites include for search engines (schema.org). What its message
means:

| Message | What to do |
|---|---|
| "ChefBot couldn't find a recipe on that page" | Use the link to one recipe, not a list or a search page. Some sites have no description to read: type the recipe in |
| "ChefBot couldn't reach …" | Check the link opens in your browser and that ChefBot's machine can reach the internet |
| "Check the link works in your browser; if it does, the site may not let ChefBot in" | The site turns away programs, or needs a sign-in. Type the recipe in |
| "ChefBot can't read recipes from …" | That site isn't supported. Type the recipe in |
| "… is on a private network, and ChefBot only downloads from the public internet" | ChefBot never downloads from addresses on your own network, for safety. Use a public website's link |
| "That link is a … file, not a web page" | Use the link to the recipe's page, not to a photo or PDF |
| "That page is already in your recipes" | It was imported before. Nothing was added |

A site that doesn't work but should? A reader can be added for it: see
[Adding a recipe site](../developers/adding-a-recipe-site.md), or
[open an issue](https://github.com/FreeReins/chef-bot/issues/new/choose) with the link.

## A recipe imported wrongly

An ingredient or step went missing, or the page was fixed after you imported it? Open the recipe, open the **⋯** menu
and choose **Import again**. ChefBot reads the page again and replaces what came from it. It keeps details the page
doesn't give, the course, slow cooker, notes, cookbooks, favourites, reviews, history and photos. The messages above
for a link that won't import apply here too, and also:

| Message | What to do |
|---|---|
| "… has no web page to import it again from" | The recipe has no source link. Choose **Edit recipe**, put the page's address in **Source link**, save, then import it again |
| "The page now calls this recipe …, which another of your recipes is called" | Nothing changed. Rename or archive that other recipe first, then import this one again |

If the page splits its ingredients into parts but the recipe shows one list, the site writes the parts only in the
page, not in the data ChefBot reads. Choose **Edit recipe** and put a heading such as `Glaze:` on its own line before
each part, or [ask for the site](https://github.com/FreeReins/chef-bot/issues/new/choose) with a link to the recipe.

## A photo won't read

Reading photos uses the AI model set up under
[Settings → AI assistants](../admin/ai-assistants.md#ai-models-chefbot-uses). What its message means:

| Message | What to do |
|---|---|
| "The AI tools are turned off" | Turn on **AI tools** under [Settings → Features](../admin/settings.md#features) |
| "This needs an AI model" | An admin sets one up under **Settings → AI assistants** |
| "ChefBot couldn't find a recipe in that photo" | Take a sharper photo with the whole recipe in view and good light, or type it in |
| "Choose up to 4 photos" | Read one recipe at a time, at most four pages |
| "That file isn't a photo ChefBot can show" | Use a JPEG, PNG, WebP or GIF image. Your browser may not be able to shrink some formats, such as HEIC, first |
| "… didn't accept the API key" | An admin enters a new key under **Settings → AI assistants**, then presses **Test** |
| "… doesn't know the model …" | Check the model's name, and for an OpenAI-compatible service that its address ends in `/v1` |
| "ChefBot couldn't reach …" | The service is down or the address is wrong. For Ollama, check it's running and listening on your network, not only on its own machine |
| "… is busy or out of credit" | Try again later, or check the account with the provider |
| "… refused the question" | The model may not accept images or JSON answers. Choose a vision model for **Reading recipe photos** |
| "… didn't answer in a form ChefBot can read" | Try again, or choose a more capable model |

Whatever was read, check it before saving: models can misread handwriting and amounts.

## No suggestions came back

- **"… had nothing to add":** the model found nothing missing. The recipe is kept as it is.
- **The suggestions no longer fit:** the recipe was edited after they were made. Press **Ask for suggestions** again.
- **The library sweep skipped some recipes:** it only asks about recipes missing a description, times, tags,
  ingredient amounts or clear steps, and not again until a recipe changes. A model that refuses or isn't set up is
  noted in **Settings → Logs**; one that is busy or unreachable is tried again later by itself.

## Photos are missing after importing from a link

Photos download in the background, after the recipe is added. Give it a minute and reload. If they still don't
appear, the site refused them, or the photo addresses the page listed were over 5 MB or in a format ChefBot can't
show, and **Settings → Logs** says so. ChefBot tries up to three of the page's photo addresses, moving on only when
one is too large or in the wrong format; a photo that fails to download stops the search. Add your own with **Add a photo**.

To try again later for every recipe still missing its photo, open **Settings → Recipe health**, open **No photo** and
press **Look for photos on … recipe pages**. ChefBot reads each page again for its current photo. A recipe that still
has no photo afterwards has a line in **Settings → Logs** saying why, such as the page being gone or having no photo.

## A file import skipped recipes

Recipes whose names are already in your library are skipped, so nothing is duplicated. Rename the one in ChefBot first
to import the other as well.

A skipped recipe isn't put in the cookbook chosen under **Add to cookbook** either, since it wasn't added. Open it and
use **Add to cookbook** in its **⋯** menu. See [Cookbooks](../using/recipes.md#cookbooks).

## A Mealie backup won't import

- Import the `.zip` exactly as Mealie made it, from the **Recipes** tab.
- The file can be up to 200 MB. Behind a reverse proxy, allow uploads that large (nginx: `client_max_body_size 200m;`).
- Mealie's cookbooks don't come across. In Mealie a cookbook is a saved search rather than a list of recipes, so there
  is nothing to copy. Make the [cookbooks](../using/recipes.md#cookbooks) again in ChefBot, or choose one under **Add
  to cookbook** before importing to put every recipe from the backup in it.

## "There's already a cookbook called …"

Cookbook names must differ, ignoring case. Pick another name, or add the recipe to the cookbook that already has
that name by ticking it. See [Cookbooks](../using/recipes.md#cookbooks).

## "That cookbook no longer exists"

Someone deleted the cookbook while you had it open, perhaps on another device. Reload the page and choose another.
Its recipes are still in the library.

## Recipes went into the wrong course

Change the course on the recipe. To sort future imports differently, an admin changes the words under
[Settings → Advanced](../admin/settings.md#advanced).

## Amounts look wrong on the shopping list

Each ingredient line is read as an amount, a unit and a food. A line like "salt to taste" has no amount. Edit the
recipe so each line starts with its amount, such as `2 cups kale`.
