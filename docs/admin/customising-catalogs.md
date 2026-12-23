# Customising the catalogs

ChefBot ships with four files that it reads at startup. Edit your own copies to suit where you live and shop, then
mount them over the built-in ones.

| File | Holds |
|---|---|
| `config/ingredients.json` | Every ingredient ChefBot knows: its shared name, other names, food group, area of the store, shelf life and season |
| `config/stores.json` | The stores offered as starting points under **Settings → Stores** |
| `config/plan-styles.json` | The starter plan styles. The first is the default for a new household |
| `config/sample-recipes.json` | The sample recipes offered in setup and under **Browse sample recipes** |

## The ingredient catalog

This is what makes planning work: shelf lives decide expiry dates, seasons decide what's in season, groups decide
which simple plates ChefBot can invent, and the area of the store decides where it sits on the shopping list.

```json
{"name": "cabbage", "group": "Vegetable", "shelfLifeDays": 14, "seasonMonths": [6, 7, 9, 10, 11, 12, 1, 2]}
```

`area` is optional: `Produce`, `Bakery`, `MeatAndSeafood`, `DairyAndChilled`, `GrainsAndPasta`, `CannedAndDry`,
`SaucesAndOils`, `International`, `SpicesAndBaking`, `Frozen`, `Drinks` or `Other`. Leave it out and it follows the
group: vegetables, fruit and herbs are `Produce`, proteins `MeatAndSeafood`, dairy `DairyAndChilled`, whole grains
`GrainsAndPasta`, staples `SpicesAndBaking`, and the rest `Other`. Give one when that's wrong, as
`{"name": "canned tomatoes", "group": "Other", "area": "CannedAndDry", ...}` does.

Two optional flags change how an ingredient is shopped for:

- `"pantryStaple": true` for things bought by the jar or bottle and kept in, such as salt or oil. When the pantry is
  short of one, it goes on the shopping list without an amount. Leave it off what recipes use by the cup and you buy
  to match, such as rice or butter.
- `"neverBought": true` for what never goes on a shopping list, such as water. If your copy names water differently,
  such as "tap water", give that entry the flag. A copy with no `neverBought` entry at all still leaves `water` off.

The seasons shipped are a starting point for the Kansas City area, and the shelf lives are rough estimates. Edit both
to match what you see. The file is large, so search it rather than reading it from the top.

## Known stores

```json
{"name": "Costco", "kind": "WarehouseClub", "description": "Bulk meat, eggs and dairy", "items": ["chicken", "egg"]}
```

The file holds national and regional supermarkets, warehouse clubs, specialty markets with the ingredients they're
good for, and a farmers market open May to October. Adding one in ChefBot copies it, so a household can change its
items or months afterwards.

## Starter plan styles

The same shape as a style in the web page: name, description, cooking days, leftover lunches, counts and rules. See
[Plan styles](../using/plan-styles.md). Adding one in ChefBot copies it.

## Sample recipes

A list of recipes, each with a name, course (`Main`, `Breakfast`, `Snack`, `Sweet` or `Drink`), servings,
`ingredients` lines and `instructions` steps, and optionally `isSlowCooker`, `description`, `prepMinutes`,
`cookMinutes`, `totalMinutes`, `yieldText`, `notes` and `tags`:

```json
{"name": "Roasted Chickpeas", "course": "Snack", "servings": 4, "totalMinutes": 50,
 "ingredients": ["2 (15 oz) cans chickpeas, rinsed and drained", "1 1/2 tbsp olive oil", "3/4 tsp kosher salt"],
 "instructions": ["Preheat the oven to 425°F.", "Roast for 25 to 30 minutes, until crunchy."]}
```

Write each ingredient line as an amount, a unit, the food, then any preparation after a comma, so the shopping list
gets the food's name. Give times in the steps ("simmer for 15 minutes", "Preheat the oven") so cooking mode can offer
timers. Keep enough slow cooker, quick and meat-free mains for the plan styles you use.

## Use your own copy

1. Get the file from the repository (for example
   [config/ingredients.json](https://github.com/FreeReins/chef-bot/blob/main/config/ingredients.json))
   and save it as, say, `~/.config/chefbot/ingredients.json`.
2. Edit it. Keep it valid JSON: ChefBot reads the files at startup, and a mistake such as a missing comma is reported
   in its log, with where it is.
3. Mount it over the built-in one.

   **Podman:** add a line to `~/.config/containers/systemd/chefbot/chefbot.container`, and to
   `deploy/podman/chefbot.container` so `install.sh` keeps it. The file already has these lines commented out:

   ```ini
   Volume=%h/.config/chefbot/ingredients.json:/app/config/ingredients.json:ro,Z
   Volume=%h/.config/chefbot/stores.json:/app/config/stores.json:ro,Z
   Volume=%h/.config/chefbot/plan-styles.json:/app/config/plan-styles.json:ro,Z
   ```

   Then run `systemctl --user daemon-reload && systemctl --user restart chefbot`.

   **Docker Compose:**

   ```yaml
       volumes:
         - ./ingredients.json:/app/config/ingredients.json:ro
   ```

   Then run `docker compose up -d`.

Your copy doesn't change when ChefBot is updated. Compare it with the new version now and then to pick up new
ingredients.

Improved the seasons or shelf lives for your area? A pull request is welcome.
