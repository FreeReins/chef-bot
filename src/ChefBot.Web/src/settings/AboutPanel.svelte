<!-- The version of ChefBot that is running and, for admins, a check for a newer release on GitHub. Nothing is sent to
     GitHub until the button is pressed. ChefBot installed with the Windows installer can also update itself: it backs
     up, its updater installs the release, and ChefBot restarts; the live stream reconnecting (or the updater writing
     down a failure) loads the version again. -->
<script>
  import { run, isAdmin, onLive } from '../lib/app.svelte.js';
  import { api } from '../lib/api.js';
  import { pendingClick } from '../lib/pending.js';
  import Chip from '../components/Chip.svelte';
  import HelpLink from '../components/HelpLink.svelte';

  let version = $state(null);
  let check = $state(null);
  let confirming = $state(false);
  /** The release asked for in this visit, until it is running or the updater says it failed. */
  let requested = $state(null);

  const loadVersion = async () => {
    version = await api('GET', '/api/system/version');
    if (requested && (version.running === requested.version || (version.lastInstall?.state === 'Failed' && new Date(version.lastInstall.at) >= requested.at))) {
      requested = null;
      check = null;
    }
  };
  run(loadVersion);
  $effect(() => onLive('version', loadVersion));

  const checkForUpdate = () => run(async () => {
    confirming = false;
    check = await api('GET', '/api/system/updates');
  });
  const installUpdate = () => run(async () => {
    const at = new Date();
    const started = await api('POST', '/api/system/updates/install');
    requested = { version: started.latest, at };
    confirming = false;
  });

  const date = (at) => new Date(at).toLocaleDateString(undefined, { year: 'numeric', month: 'long', day: 'numeric' });
  const last = $derived(version?.lastInstall);
  const canInstall = $derived(Boolean(version?.canInstallUpdates && check?.status === 'UpdateAvailable'));
</script>

<div class="card">
  <p>ChefBot <strong>{version?.running ?? '…'}</strong></p>
  {#if version?.running?.endsWith('-dev')}
    <p class="muted">This is a development build, made outside a release.</p>
  {/if}
  <p class="muted"><a href="https://github.com/FreeReins/chef-bot/releases" target="_blank" rel="noopener">Release notes for every version</a></p>
</div>

{#if isAdmin()}
  <div class="card">
    <h3>Updates</h3>
    <p class="muted">Asks GitHub which version of ChefBot was released last. Nothing is sent until you press the button.</p>
    <div class="row-actions"><button type="button" onclick={pendingClick(checkForUpdate)} disabled={Boolean(requested)}>Check for updates</button></div>

    <div class="result" role="status">
      {#if requested}
        <p><Chip tone="warn">Updating</Chip> Backing up, then installing ChefBot {requested.version}.</p>
        <p class="muted">
          ChefBot stops while it is installed and is back in a minute or two. This page notices when it is; you can
          leave it open.
        </p>
      {:else if check}
        {#if check.status === 'UpdateAvailable'}
          <p><Chip tone="warn">Update available</Chip> ChefBot {check.latest} came out on {date(check.publishedAt)}.</p>
          <p><a href={check.releasePage} target="_blank" rel="noopener">What's new in {check.latest}, and its downloads</a></p>
          {#if canInstall}
            {#if confirming}
              <p>
                ChefBot backs up first, then installs {check.latest} and restarts. Nobody can use it for a minute or
                two, and anything open in another tab reloads when it is back.
              </p>
              <div class="row-actions">
                <button type="button" class="primary" onclick={pendingClick(installUpdate)}>Back up and update now</button>
                <button type="button" onclick={() => { confirming = false; }}>Cancel</button>
              </div>
            {:else}
              <div class="row-actions"><button type="button" class="primary" onclick={() => { confirming = true; }}>Update to {check.latest}</button></div>
            {/if}
          {:else}
            <p>Back up first, then follow <HelpLink page="admin/upgrading">Upgrading</HelpLink> for how you installed ChefBot.</p>
          {/if}
        {:else if check.status === 'UpToDate'}
          <p><Chip tone="good">Up to date</Chip> {check.latest} is the latest release.</p>
        {:else if check.status === 'DevelopmentBuild'}
          <p>The latest release is <a href={check.releasePage} target="_blank" rel="noopener">{check.latest}</a>. A development build can't be compared with it.</p>
        {:else}
          <p><Chip tone="bad">Couldn't check</Chip> {check.problem}</p>
        {/if}
      {/if}

      {#if !requested && last}
        {#if last.state === 'Failed'}
          <p><Chip tone="bad">Last update failed</Chip> {last.message} ({date(last.at)})</p>
        {:else if last.state === 'Installed' && last.version === version.running}
          <p class="muted">Updated to {last.version} on {date(last.at)}.</p>
        {:else if last.state === 'Installing'}
          <p class="muted">The updater started installing {last.version} on {date(last.at)} and hasn't said it finished. If ChefBot is still {version.running}, press Check for updates and try again.</p>
        {/if}
      {/if}
    </div>
  </div>
{/if}

<style>
  .card + .card { margin-top: 1rem; }
  h3 { margin: 0 0 .25rem; }
  .result { margin-top: .75rem; }
  .result:empty { display: none; }
</style>
