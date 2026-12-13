<!-- The version of ChefBot that is running and, for admins, a check for a newer release on GitHub. Nothing is sent to
     GitHub until the button is pressed. -->
<script>
  import { run, isAdmin } from '../lib/app.svelte.js';
  import { api } from '../lib/api.js';
  import { pendingClick } from '../lib/pending.js';
  import Chip from '../components/Chip.svelte';
  import HelpLink from '../components/HelpLink.svelte';

  let version = $state(null);
  let check = $state(null);

  run(async () => { version = (await api('GET', '/api/system/version')).running; });

  const checkForUpdate = () => run(async () => { check = await api('GET', '/api/system/updates'); });
  const published = (at) => new Date(at).toLocaleDateString(undefined, { year: 'numeric', month: 'long', day: 'numeric' });
</script>

<div class="card">
  <p>ChefBot <strong>{version ?? '…'}</strong></p>
  {#if version?.endsWith('-dev')}
    <p class="muted">This is a development build, made outside a release.</p>
  {/if}
  <p class="muted"><a href="https://github.com/FreeReins/chef-bot/releases" target="_blank" rel="noopener">Release notes for every version</a></p>
</div>

{#if isAdmin()}
  <div class="card">
    <h3>Updates</h3>
    <p class="muted">Asks GitHub which version of ChefBot was released last. Nothing is sent until you press the button.</p>
    <div class="row-actions"><button type="button" onclick={pendingClick(checkForUpdate)}>Check for updates</button></div>
    {#if check}
      <div class="result" role="status">
        {#if check.status === 'UpdateAvailable'}
          <p><Chip tone="warn">Update available</Chip> ChefBot {check.latest} came out on {published(check.publishedAt)}.</p>
          <p>
            <a href={check.releasePage} target="_blank" rel="noopener">What's new in {check.latest}, and its downloads</a>.
            Back up first, then follow <HelpLink page="admin/upgrading">Upgrading</HelpLink> for how you installed ChefBot.
          </p>
        {:else if check.status === 'UpToDate'}
          <p><Chip tone="good">Up to date</Chip> {check.latest} is the latest release.</p>
        {:else if check.status === 'DevelopmentBuild'}
          <p>The latest release is <a href={check.releasePage} target="_blank" rel="noopener">{check.latest}</a>. A development build can't be compared with it.</p>
        {:else}
          <p><Chip tone="bad">Couldn't check</Chip> {check.problem}</p>
        {/if}
      </div>
    {/if}
  </div>
{/if}

<style>
  .card + .card { margin-top: 1rem; }
  h3 { margin: 0 0 .25rem; }
  .result { margin-top: .75rem; }
</style>
