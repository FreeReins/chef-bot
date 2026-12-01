# Session 5: Accounts and Operations projects

Goal: `ChefBot.Accounts` (AccountManager) and `ChefBot.Operations` (NotificationManager, MaintenanceManager) exist,
with no partials. MAP.md §6 rows 1–2.

## Steps

1. Add `INotificationManager` to `ChefBot.Contracts/Services` (XML summaries copied from the methods it takes). Remove
   those methods from `IAccountManager` and `IMaintenanceManager`.
2. Create `src/ChefBot.Operations`. Move `Core/Operations/**` (engines, validation, mapping) into it. Write
   `NotificationManager` from `AccountManager.Inbox.cs` + the notification/reminder parts of
   `MaintenanceManager.cs`. Fold `MaintenanceManager.Ai.cs` into `MaintenanceManager` if it fits under 400 lines;
   otherwise split by responsibility (AI admin is its own volatility, so an `AiManager` is acceptable: record it in
   STATUS). Add `AddOperations()`.
3. Create `src/ChefBot.Accounts`. Move `Core/Accounts/**` and `AccountManager` (without the inbox). Fold
   `AccountManager.ApiTokens.cs` in, or split by responsibility if it goes over 400 lines. Add `AddAccounts()`.
4. Core references both with `PrivateAssets="all"`, and `CoreRegistration` calls `AddAccounts()`/`AddOperations()`.
5. Rewire Api: InboxEndpoints, NotificationEndpoints, PlanStagedInboxHandler, PlanStagedNotificationHandler,
   SendReminderHandler, AchievementsUnlockedNotificationHandler, SendDueRemindersHandler → `INotificationManager`.
   Keep the routes, queues and handler names.
6. `TestCore`: add `NotificationManager()`. Fix InboxTests, NotificationDeliveryTests, ScheduledJobTests and
   ReminderAndBackupTests.
7. ArchitectureTests: the manager rules now scan every subsystem assembly. Add Accounts/Operations to the reference
   table. `Every_manager_interface_has_one_implementation` looks across assemblies.
8. Dockerfile: COPY the two new csproj files. `docs/reference/api.md` doesn't change (the routes are the same).

Done when: `scripts/check.sh` is clean and there's no `partial` in the two new projects.
