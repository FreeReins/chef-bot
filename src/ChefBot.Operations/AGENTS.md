# Operations

Owns running ChefBot: the inbox, reminders and webhook notifications, backups, AI models and their routes, and the
advanced settings.

Managers: `NotificationManager` (inbox and reminders), `MaintenanceManager` (advanced settings, backups, AI models,
the running version and the update check). Engines: `NotificationEngine`, `OperationsValidationEngine` (also the AI
connection check), `ReleaseEngine` (compares versions). Which model does a task is
`AiSettingsExtensions.ModelFor` (`ChefBot.ResourceAccess`).

- Backups and other files go under `Data:Root`; a new stored entity must be in `BackupTables.All`
  (`ChefBot.ResourceAccess`).
- Saving the advanced settings publishes `PlanningSettingsChanged`, so Planning refreshes open plans.
- Publishes: `InboxChanged`, `BackupFinished`, `PlanningSettingsChanged`, and the jobs `RunBackup`, `RunDueBackup`,
  `SendReminder`, `SendDueReminders`.
- Handles: those jobs except `SendReminder`, which Planning answers with `PlanNeedsWorkedOut` (what the plan still
  needs; Operations delivers the reminder then), Planning's `PlanStaged` (inbox and notification) and Recipes'
  `AchievementsUnlocked`.

Tests: `tests/ChefBot.Core.Tests/Operations/`, run with `scripts/check.sh Operations`.
