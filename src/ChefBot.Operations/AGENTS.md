# Operations

Owns running ChefBot: the inbox, reminders and webhook notifications, backups, AI models and their routes, and the
advanced settings.

Managers: `NotificationManager` (inbox and reminders), `MaintenanceManager` (advanced settings, backups, AI models,
the running version, the update check and the Windows one-click update). Engines: `NotificationEngine`,
`OperationsValidationEngine` (also the AI connection check), `ReleaseEngine` (compares versions, and whether an
update may be installed). Which model does a task is `AiSettingsExtensions.ModelFor` (`ChefBot.ResourceAccess`).

- The Windows update: `InstallUpdate` backs up, then asks the updater (`IUpdaterAccess`), a SYSTEM scheduled task
  the installer adds (`deploy/windows/update.ps1`), which restarts ChefBot. `docs/developers/security.md` says why
  the updater trusts nothing ChefBot writes; keep it that way.

- Backups and other files go under `Data:Root`; a new stored entity must be in `BackupTables.All`
  (`ChefBot.ResourceAccess`).
- Saving the advanced settings publishes `PlanningSettingsChanged`, so Planning refreshes open plans.
- Publishes: `InboxChanged`, `BackupFinished`, `PlanningSettingsChanged`, `UpdateInstallChanged`, and the jobs
  `RunBackup`, `RunDueBackup`, `InstallUpdate`, `SendReminder`, `SendDueReminders`.
- Handles: those jobs except `SendReminder`, which Planning answers with `PlanNeedsWorkedOut` (what the plan still
  needs; Operations delivers the reminder then), Planning's `PlanStaged` (inbox and notification) and Recipes'
  `AchievementsUnlocked`.

Tests: `tests/ChefBot.Core.Tests/Operations/`, run with `scripts/check.sh Operations`.
