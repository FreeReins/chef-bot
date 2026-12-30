<!-- Recipe health: how complete the library is. Checks with recipes to fix open to list them; passing checks share one line.
     Once the household has cookbooks, the report can look at one cookbook's recipes instead of the whole library. -->
<script>
  import { onMount } from 'svelte';
  import { app, featureOn, run, live, isAdmin, onLive, loadRecipeHealth, loadCookbooks, removeRecipeTag, fetchMissingPhotos } from '../lib/app.svelte.js';
  import { pendingClick } from '../lib/pending.js';
  import { RECIPE_ISSUES, listWords, plural } from '../lib/format.js';
  import ChevronRight from '@lucide/svelte/icons/chevron-right';
  import CircleCheck from '@lucide/svelte/icons/circle-check';
  import ImageDown from '@lucide/svelte/icons/image-down';
  import Sparkles from '@lucide/svelte/icons/sparkles';
  import X from '@lucide/svelte/icons/x';

  /** How many recipes a check lists before "Show all". */
  const FIRST = 20;
  /** Issues an AI model can suggest a fix for. */
  const AI_FIXES = ['NoDescription', 'NoTimes', 'NoTags', 'ThinSteps', 'MissingAmounts'];

  let health = $state(null);
  let showAll = $state({});
  let cookbooks = $state([]);  // CookbookResponse[]; the cookbook choice shows only when there are some
  let cookbookId = $state(''); // '' for the whole library

  const fetchAll = async () => { [health, cookbooks] = await Promise.all([loadRecipeHealth(cookbookId || null), featureOn('cookbooks') ? loadCookbooks() : []]); };
  const load = () => run(fetchAll);
  onMount(() => {
    load();
    // A recipe was changed here or on another device: the report follows.
    return onLive('recipes', async () => { try { await fetchAll(); } catch { /* keep what is shown */ } });
  });

  let removed = $state(''); // what the last Remove did, read out to screen readers

  /**
   * Takes a rare tag off its recipe and drops its row. The rest of the report (a recipe left with no tags fails a check)
   * follows from the live update; without one, it is loaded again here.
   */
  const removeTag = (rare) => run(async () => {
    await removeRecipeTag(rare.recipe, rare.tag);
    removed = `#${rare.tag} was taken off ${rare.recipe.name}.`;
    health.rareTags = health.rareTags.filter((other) => other !== rare);
    if (!live.connected) { try { await fetchAll(); } catch { /* keep what is shown */ } }
  });

  let fetching = $state(''); // what the last "Look for photos" did, read out to screen readers

  /**
   * Asks ChefBot to read each photo-less recipe's page again. Each recipe leaves the No photo list as its photo comes
   * in, through the live update; without one, the report is loaded again here.
   */
  const fetchPhotos = () => run(async () => {
    const { queued } = await fetchMissingPhotos(cookbookId || null);
    fetching = queued
      ? `ChefBot is reading ${plural(queued, 'recipe page')} for ${queued === 1 ? 'its photo' : 'their photos'}. Each recipe leaves this list once its photo is in.`
      : 'Every recipe with a web page already has a photo.';
    if (!live.connected) { try { await fetchAll(); } catch { /* keep what is shown */ } }
  });

  const known = $derived(health?.checks.filter((check) => RECIPE_ISSUES[check.issue]) ?? []);
  const failing = $derived(known.filter((check) => check.recipes.length));
  const passing = $derived(known.filter((check) => !check.recipes.length));
  const share = $derived(health?.recipes ? health.complete / health.recipes : 0);
  const aiCanHelp = $derived(app.aiFeatures?.recipeDetails && failing.some((check) => AI_FIXES.includes(check.issue)));
</script>

<h2>Recipe health</h2>

{#if cookbooks.length || cookbookId}
  <label class="scope">Look at
    <select id="health-cookbook" bind:value={cookbookId} onchange={load}>
      <option value="">The whole library</option>
      {#each cookbooks as cookbook (cookbook.id)}<option value={cookbook.id}>The {cookbook.name} cookbook</option>{/each}
    </select>
  </label>
{/if}

{#if !health}
  <p class="muted" aria-busy="true">Checking the recipes…</p>
{:else if health.recipes === 0 && health.cookbook}
  <p class="muted">The {health.cookbook.name} cookbook has no recipes yet. Add some from a recipe's ⋯ menu.</p>
{:else if health.recipes === 0}
  <p class="muted">No recipes yet. Once there are some, this shows what each one is missing.</p>
{:else}
  <div class="card summary">
    <p><strong>{health.complete} of {plural(health.recipes, 'recipe')}</strong> {health.complete === 1 ? 'has' : 'have'} everything.</p>
    <div class="meter" role="progressbar" aria-label="Complete recipes" aria-valuemin="0" aria-valuemax={health.recipes}
         aria-valuenow={health.complete} aria-valuetext="{health.complete} of {health.recipes}">
      <span style:width="{share * 100}%"></span>
    </div>
  </div>

  {#if failing.length}
    <ul class="plain checks">
      {#each failing as check (check.issue)}
        {@const about = RECIPE_ISSUES[check.issue]}
        {@const shown = showAll[check.issue] ? check.recipes : check.recipes.slice(0, FIRST)}
        <li>
          <details>
            <summary><ChevronRight size={16} class="chevron" aria-hidden="true" /><span class="title">{about.title}</span><span class="count">{check.recipes.length}</span></summary>
            <div class="found">
              <p class="muted">{about.fix}</p>
              {#if check.issue === 'NoPhoto' && health.photosToFetch > 0}
                <p class="muted">{health.photosToFetch} of them came from a web page. ChefBot can read {health.photosToFetch === 1 ? 'it' : 'those pages'} again for a photo.</p>
                <button type="button" class="small with-icon" onclick={pendingClick(fetchPhotos)}><ImageDown size={14} aria-hidden="true" />Look for photos on {plural(health.photosToFetch, 'recipe page')}</button>
              {/if}
              {#if check.issue === 'NoPhoto'}<p class="muted fetching" role="status">{fetching}</p>{/if}
              <ul class="plain names">
                {#each shown as recipe (recipe.id)}<li><a href="/recipes/{recipe.id}">{recipe.name}</a></li>{/each}
              </ul>
              {#if shown.length < check.recipes.length}
                <button type="button" class="small" onclick={() => (showAll[check.issue] = true)}>Show all {check.recipes.length}</button>
              {/if}
            </div>
          </details>
        </li>
      {/each}
    </ul>
  {:else}
    <p class="all-good"><CircleCheck size={18} aria-hidden="true" />Every recipe has a photo, description, times, tags, steps and ingredient amounts.</p>
  {/if}

  {#if failing.length && passing.length}
    <p class="muted passing"><CircleCheck size={16} aria-hidden="true" />No recipe is missing {listWords(passing.map((check) => RECIPE_ISSUES[check.issue].words))}.</p>
  {/if}

  {#if aiCanHelp}
    <p class="muted with-icon ai"><Sparkles size={16} aria-hidden="true" /><span>An AI model can suggest what's missing: open a recipe and choose Improve with AI.
      {#if isAdmin()}Or ask for the whole library in <a href="/settings/assistants">AI assistants</a>.{/if}</span></p>
  {/if}

  {#if health.duplicates.length || health.rareTags.length}
    <h3>Tidy up</h3>
    <ul class="plain checks">
      {#if health.duplicates.length}
        {@const shown = showAll.duplicates ? health.duplicates : health.duplicates.slice(0, FIRST)}
        <li>
          <details>
            <summary><ChevronRight size={16} class="chevron" aria-hidden="true" /><span class="title">Recipes with the same name</span><span class="count">{health.duplicates.length}</span></summary>
            <div class="found">
              <p class="muted">Open each to keep one, and archive the other from its ⋯ menu.</p>
              <ul class="plain names">
                {#each shown as group (group.recipes[0].id)}
                  <li>{#each group.recipes as recipe, index (recipe.id)}{index ? ', ' : ''}<a href="/recipes/{recipe.id}">{recipe.name}</a>{/each}</li>
                {/each}
              </ul>
              {#if shown.length < health.duplicates.length}
                <button type="button" class="small" onclick={() => (showAll.duplicates = true)}>Show all {health.duplicates.length}</button>
              {/if}
            </div>
          </details>
        </li>
      {/if}
      {#if health.rareTags.length}
        {@const shown = showAll.rareTags ? health.rareTags : health.rareTags.slice(0, FIRST)}
        <li>
          <details>
            <summary><ChevronRight size={16} class="chevron" aria-hidden="true" /><span class="title">Tags only one recipe uses</span><span class="count">{health.rareTags.length}</span></summary>
            <div class="found">
              {#if health.cookbook}
                <p class="muted">Often a near copy of another tag, such as "veggie" and "vegetarian". Other recipes outside
                  this cookbook may use them: look at the whole library to remove them.</p>
              {:else}
                <p class="muted">Often a near copy of another tag, such as "veggie" and "vegetarian". Remove the ones you don't need.</p>
              {/if}
              <ul class="plain names">
                {#each shown as rare (rare.tag)}
                  <li class="rare">
                    <span><span class="chip">#{rare.tag}</span> on <a href="/recipes/{rare.recipe.id}">{rare.recipe.name}</a></span>
                    {#if !health.cookbook}
                      <button type="button" class="small" aria-label="Remove #{rare.tag} from {rare.recipe.name}"
                              onclick={pendingClick(() => removeTag(rare))}><X size={14} aria-hidden="true" />Remove</button>
                    {/if}
                  </li>
                {/each}
              </ul>
              {#if shown.length < health.rareTags.length}
                <button type="button" class="small" onclick={() => (showAll.rareTags = true)}>Show all {health.rareTags.length}</button>
              {/if}
            </div>
          </details>
        </li>
      {/if}
    </ul>
  {/if}
  <p class="muted removed" role="status">{removed}</p>
{/if}

<style>
  .scope { display: flex; flex-wrap: wrap; align-items: center; gap: .5rem; margin-bottom: .75rem; }
  h2 { margin-top: 0; }
  h3 { margin: 1.5rem 0 .5rem; font-size: 1.05rem; }
  .summary { display: grid; gap: .5rem; padding: .9rem 1rem; }
  .summary p { margin: 0; }
  .meter { display: block; height: .5rem; border-radius: 1rem; background: var(--line); overflow: hidden; }
  .meter span { display: block; height: 100%; border-radius: inherit; background: var(--good); }
  .checks { margin: 1rem 0 0; border-top: 1px solid var(--line); }
  .checks > li { border-bottom: 1px solid var(--line); }
  summary { display: flex; align-items: center; gap: .5rem; padding: .65rem .25rem; cursor: pointer; list-style: none; }
  summary::-webkit-details-marker { display: none; }
  summary:focus-visible { outline: 2px solid var(--accent); outline-offset: -2px; }
  summary :global(.chevron) { flex: none; color: var(--muted); }
  details[open] summary :global(.chevron) { transform: rotate(90deg); }
  .title { flex: 1; }
  .count { min-width: 1.75rem; padding: .05rem .5rem; border-radius: 1rem; text-align: center; font-size: .85rem; font-weight: 600;
    background: var(--warn-bg); color: var(--ink); }
  .found { padding: 0 .25rem .8rem 1.75rem; display: grid; gap: .5rem; justify-items: start; }
  .found p { margin: 0; }
  .names { display: grid; gap: .25rem; justify-self: stretch; }
  .all-good, .passing { display: flex; align-items: center; gap: .5rem; }
  .all-good { margin: 1rem 0 0; }
  .all-good :global(svg) { flex: none; color: var(--good); }
  .passing { margin: .75rem 0 0; font-size: .9rem; }
  .passing :global(svg) { flex: none; }
  .ai { margin: .75rem 0 0; font-size: .9rem; align-items: flex-start; }
  .rare { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: .25rem .75rem; }
  .removed { margin: .75rem 0 0; font-size: .9rem; }
  .removed:empty { display: none; }
  .fetching:empty { display: none; }
  .with-icon { display: inline-flex; align-items: center; gap: .25rem; }
  .rare button { display: inline-flex; align-items: center; gap: .25rem; }
</style>
