<!-- Settings, Features: one switch for each optional part of ChefBot, for the whole household. Anyone signed in can
     change them, and changes save by themselves. Only whole features belong here: how a feature works is set in its own
     section, which its row can link to.

     To add one: a field on FeatureSettings, FeaturesRequest and FeaturesResponse, a migration, and a row in GROUPS. -->
<script>
  import { app, saveFeatures } from '../lib/app.svelte.js';
  import { autosave } from '../lib/autosave.svelte.js';
  import SaveStatus from '../components/SaveStatus.svelte';
  import HelpLink from '../components/HelpLink.svelte';
  import Refrigerator from '@lucide/svelte/icons/refrigerator';

  /**
   * The features by the part of ChefBot they belong to. key is the field in FeaturesResponse; guide is a page of the
   * documentation and what its link says; settings, if any, is the section where the feature is set up and its link's words.
   */
  const GROUPS = [
    {
      name: 'Kitchen', icon: Refrigerator, area: 'pantry',
      features: [
        {
          key: 'foodWasteTips', title: 'Food waste tips',
          detail: 'Short ideas for using up, storing and composting food, in the pantry, on recipe pages and at the end of cooking mode.',
          guide: ['using/wasting-less-food', 'Where the advice comes from'],
        },
      ],
    },
  ];

  let form;

  const saver = autosave(async () => {
    const data = new FormData(form);
    const keys = GROUPS.flatMap((group) => group.features.map((feature) => feature.key));
    await saveFeatures(Object.fromEntries(keys.map((key) => [key, data.get(key) === 'on'])));
  });

  function submit(event) {
    event.preventDefault();
    saver.retry();
  }
</script>

<h2>Features</h2>
<p class="muted">
  Turn off what you don't use. Changes apply to everyone in the household. Nothing is deleted, so you can turn a feature
  back on at any time.
</p>
<form bind:this={form} onchange={saver.schedule} onsubmit={submit}>
  {#each GROUPS as group (group.name)}
    <section class="card" aria-labelledby="features-{group.area}">
      <h3 id="features-{group.area}" style="--area: var(--area-{group.area})"><group.icon size={18} aria-hidden="true" />{group.name}</h3>
      {#each group.features as feature (feature.key)}
        <div class="feature">
          <label class="check">
            <input id="feature-{feature.key}" name={feature.key} type="checkbox" class="switch" checked={app.features[feature.key]}>
            <span>{feature.title}<span class="muted detail">{feature.detail}</span></span>
          </label>
          {#if feature.guide || feature.settings}
            <p class="links">
              {#if feature.settings}<a href="/settings/{feature.settings[0]}">{feature.settings[1]}</a>{/if}
              {#if feature.guide}<HelpLink page={feature.guide[0]}>{feature.guide[1]}</HelpLink>{/if}
            </p>
          {/if}
        </div>
      {/each}
    </section>
  {/each}
  <SaveStatus {saver} />
</form>

<style>
  form { margin-top: .75rem; }
  h3 { display: flex; align-items: center; gap: .5rem; margin-bottom: .25rem; }
  h3 :global(svg) { flex: none; color: var(--area); }
  .feature + .feature { border-top: 1px solid var(--line); }
  .detail { display: block; }
  /* Under the words, past the switch. */
  .links { display: flex; flex-wrap: wrap; gap: .25rem 1rem; margin: 0 0 .5rem 3.6rem; font-size: .9rem; }
</style>
