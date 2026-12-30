# Messaging and scheduling

Areas of ChefBot react to each other through messages, never direct calls. This keeps managers independent, and it
means slow or failing outside services (a webhook, a photo site) never hold up a request.

## Events and commands

- **Events** say something already happened: `MealCooked`, `RecipesAdded`, `PantryChanged`, `PlanStaged`. Each
  subscriber handles an event on its own, so one event with three handlers is handled three times.
- **Commands** ask for one thing to be done: `FetchRecipeImages`, `CheckWeeklySchedule`, `SuggestRecipeDetails`.

Records live in `ChefBot.Contracts/Messages/`, each with `[MessageIdentity("chefbot.<name>.v1")]` and a line in
`ContractJsonContext`. They're stored, so their shapes are a contract: they only gain fields, and a breaking change
gets a `.v2` identity.

## Who listens

| Handler | Reacts to | Does |
|---|---|---|
| `PantryChangedHandler` | `PantryChanged` | Rebuilds the open plans' shopping lists after a hand edit to the pantry |
| `MealAddedHandler` | `MealAdded` | Brings a plan's leftover lunches and shopping list in line after a recipe is added from its page (`IPlanManager.CatchUpAsync`) |
| `PlanningSettingsChangedHandler` | `PlanningSettingsChanged` | Resizes staged weeks for a new number of people and rebuilds open plans' leftovers and shopping lists after the planning or advanced settings change (`IPlanManager.RefreshOpenPlansAsync`) |
| `ScheduledWeekDueHandler` | `ScheduledWeekDue` | Stages the week the weekly schedule is due for, unless it already has a plan (`IPlanManager.StageScheduledWeekAsync`) |
| `SecuritySettingsChangedHandler` | `SecuritySettingsChanged` | Applies a changed "Always use HTTPS" to the running server |
| `RefreshIngredientNamesHandler` | `RefreshIngredientNames`, at startup | Files saved recipes' ingredients under the ingredient catalog's current names (`IRecipeManager.RefreshIngredientNamesAsync`); a second run changes nothing |
| `IngredientNamesChangedHandler` | `IngredientNamesChanged` | Rebuilds the open plans' shopping lists after recipes' ingredients were filed under new names |
| `RefreshOpenPlansHandler` | `RefreshOpenPlans`, at startup | Rebuilds the open plans' leftovers and shopping lists with the current rules and catalog (`IPlanManager.RefreshOpenPlansAsync`); items still to buy keep their ids |
| `GroceryStoresChangedHandler` | `GroceryStoresChanged` | Re-splits open shopping lists between stores |
| `CookbookRemovedHandler` | `CookbookRemoved` | Takes a deleted cookbook out of the plan styles' cookbook rules, dropping a rule left with none (`IPlanSettingsManager.ForgetCookbookAsync`) |
| `HistoryProjectionHandler` | kitchen events | Writes the food history |
| `AchievementProgressHandler` | kitchen events | Works out newly earned achievements |
| `AchievementsUnlockedNotificationHandler` | `AchievementsUnlocked` | Sends the achievement notification |
| `PlanStagedNotificationHandler` | `PlanStaged` | Sends "a new plan is ready" |
| `PlanStagedInboxHandler` | `PlanStaged` | Tells everyone in their inbox when the weekly schedule staged a plan (`INotificationManager.AnnouncePlanStagedAsync`). Plans staged by a person are left out |
| `FetchRecipeImagesHandler` | `FetchRecipeImages` | Downloads imported photos, trying the alternate addresses the message carries for one over 5 MB or in a format ChefBot can't show |
| `FetchRecipePhotoHandler` | `FetchRecipePhoto` | Reads the page of a recipe with no photo again and queues its photo as `FetchRecipeImages` (`IRecipeImportManager.FetchPhotoAsync`). Does nothing once the recipe has a photo; logs a page that is gone or has no photo |
| `SuggestRecipeDetailsHandler` | `SuggestRecipeDetails` | Asks the AI model what one recipe is missing, for the library sweep (`IRecipeSuggestionManager.SuggestDetailsForSweepAsync`). Skips a recipe that already has suggestions for how it is now |
| `LiveTopicsHandler` | most events | Tells open pages what changed, through `/api/live` |
| `CheckWeeklyScheduleHandler`, `SendDueRemindersHandler`, `RunDueBackupHandler` | scheduled commands | The timed jobs. The weekly check (`IPlanSettingsManager.CheckWeeklyScheduleAsync`) only publishes `ScheduledWeekDue`; PlanManager stages the week |
| `CheckRecipeFeedHandler`, `CheckRecipeFeedsHandler` | `CheckRecipeFeed`, and `CheckRecipeFeeds` at startup and when recipe feeds are turned back on | Read a recipe feed, stage the recipes on the pages it links to, and schedule its next check a day later (`IRecipeFeedManager`). Each feed keeps its own due time |
| `SendReminderHandler` | one reminder, on the `notifications` queue | Planning works out what the plan still needs and publishes `PlanNeedsWorkedOut` (`IPlanViewManager.PublishNeedsForReminderAsync`) |
| `PlanNeedsWorkedOutHandler` | `PlanNeedsWorkedOut` | Words the reminder and delivers it to the webhook, retried by the bus while the webhook is down |

## Queues

Each handler runs on a named queue (`MessageQueues`, set with `[StickyHandler]`):

| Queue | Runs |
|---|---|
| `plans` | One at a time, next to plan writes from requests |
| `history`, `achievements`, `maintenance`, `inbox` | One at a time |
| `ai` | One at a time, to stay within the AI provider's rate limits |
| `feeds` | One at a time, to be gentle on the recipe sites |
| `images`, `notifications` | A couple at a time |
| `live` | In memory only: a page that misses a nudge reloads everything when it reconnects |

## Safe to repeat

A message can arrive twice, so every handler must be safe to run again: work things out again from what is saved, or
check a marker. Handlers log expected problems instead of throwing. Retries are never written by hand:
`CoreRegistration` retries database hiccups and unreachable outside services (thrown as `TransientDeliveryException`)
over about half an hour, and so is an AI model that is busy or unreachable (`AiUnavailableException` with
`IsTransient`). Anything else goes to `wolverine.wolverine_dead_letters`.

## Scheduled jobs

Next week's plan, the daily reminders, the daily backup and each recipe feed's daily check are **scheduled messages**
in the database:

```mermaid
flowchart LR
  start["Startup: StartupJobs"] -->|"look now (DueAt = null)"| job
  job["Job handler"] -->|"due? do the work"| work["Plan / remind / back up"]
  job -->|"save next due time, schedule next message"| db[("wolverine schema")]
  db -->|"at due time"| job
```

- Each run schedules the next one, and saves when it's due.
- A scheduled message due at another time than the saved one is stale and does nothing, so changing a setting or
  restarting never leaves two waiting.
- At startup each job looks once, so a run missed while ChefBot was off happens straight away.

The rules are in [CONTRIBUTING.md](https://github.com/FreeReins/chef-bot/blob/main/.github/CONTRIBUTING.md#where-things-go), under "Rules of thumb".
