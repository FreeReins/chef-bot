# Backups and restore

ChefBot backs itself up every night. This page explains what's in a backup, how to keep copies safe, and how to
restore one.

## What ChefBot does by itself

- Writes a backup every day at **03:00** and keeps the newest **14**.
- An admin changes the time, how many to keep, and a maximum age under **Settings → Backups**.
- Backups are compressed JSON files with all of ChefBot's own data: recipes and their photos, plans, the pantry,
  accounts, settings, recipe feeds and to-do app tokens. API tokens for AI assistants aren't included, nor are the
  recipes the feeds found that are still waiting: the next check finds them again.
- Each backup is one consistent moment: changes saved while it is being written go in the next one. A backup that
  fails part way leaves no file behind, and the failure shows under **Settings → Backups**.
- AI API keys are stored encrypted, with the keys in ChefBot's keys folder (`Data:SessionKeys`), which isn't in the
  backup. A backup restored on another install, without that folder, has the models but not their API keys.
- On Linux and macOS, backup files can only be read by the user ChefBot runs as.

## Make, download and delete backups

Under **Settings → Backups**:

- **Back up now** starts one straight away. It is made in the background, so you can leave the page. While it runs the
  button reads **Backing up…**; the backup appears in the list when it is done, and the result shows above the button. Do this before upgrading. Only one backup is made
  at a time: pressing it again, or the nightly backup coming due, while one is running waits for that one and makes
  no second copy.
- **Import a backup** adds a backup file from elsewhere to the list: one you downloaded, or one from another ChefBot.
  Choose the `chefbot-backup-….json.gz` file, or the `.json` inside it if you unpacked it. ChefBot checks that it can
  be restored before keeping it, and lists it under the date it was made.
- Each backup in the list can be opened to see what it holds, **downloaded**, **restored** or **deleted**.

An imported backup follows the same keep rules as the others, by the date it was made. An old one may be removed by
the next nightly backup if it is past **Delete backups older than this many days**, so restore it soon or raise that
limit first.

## Keep a copy somewhere else

A backup on the same disk doesn't help if that disk fails. Either:

- download a backup now and then, and keep it somewhere safe; or
- keep the backups in a folder that is itself backed up, as below.

Backups contain password hashes and to-do app tokens, so keep downloaded copies private.

### Keep backups in a folder

Backups are kept in `backups` in ChefBot's data folder. To keep them somewhere else, mount a folder over it.

**Podman:** create the folder and give it to ChefBot's user, then add a line after the `/data` one in
`~/.config/containers/systemd/chefbot/chefbot.container` (running `install.sh` again writes that file afresh, so add
it again after):

```sh
mkdir ~/chefbot-backups
podman unshare chown 1654 ~/chefbot-backups
```

```ini
Volume=%h/chefbot-backups:/data/backups:Z
```

Then run `systemctl --user daemon-reload && systemctl --user restart chefbot`.

**Docker Compose:** add `- ./backups:/data/backups` under `volumes:`, after the `/data` line, with the folder made
as in [Use a host folder instead of a volume](../getting-started/install-docker-compose.md#use-a-host-folder-instead-of-a-volume).

**Windows:** set `Data:Backups` to the folder in `settings.json` (see the
[settings reference](settings.md#settings-in-the-environment)). The ChefBot service must be able to write to it.

## Restore a backup

> [!WARNING]
> Restoring replaces **everything** in ChefBot with what the backup holds. Make a fresh backup first if you might
> want today's data back.

1. Open **Settings → Backups**.
2. To restore a backup you downloaded, press **Import a backup** and choose the file first.
3. Open the backup in the list to check what it holds, then press restore next to it and confirm.
4. Sign in again.

If the backup file turns out to be damaged part way through, the restore stops, says so, and nothing is changed.

After a restore:

- **Everyone signs in again,** the admin who restored included.
- **Passwords go back** to what they were when the backup was made. Sessions from before the restore stop working.
- **AI assistants need new tokens.**
- **AI models need their API keys entered again** if the backup came from another install whose keys folder wasn't
  copied across. The log says which models.

## Move ChefBot to another machine

1. On the old machine, **Back up now** and download the backup.
2. Install ChefBot on the new machine and create a temporary account in the setup wizard.
3. Under **Settings → Backups**, press **Import a backup**, choose the file, and restore it.
4. Sign in with your old account.

Devices that trusted the old certificate need the new one. Or copy the keys folder across too, to keep it: that
also keeps the AI models' API keys readable and everyone's known devices.

## If something goes wrong

See [Backup problems](../troubleshooting/backups.md).
