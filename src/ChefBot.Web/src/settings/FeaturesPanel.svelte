<!-- Settings, Features: one switch for each optional part of ChefBot, for the whole household. Anyone signed in can
     change them, and changes save by themselves. Only whole features belong here: how a feature works is set in its own
     section, which its row can link to.

     To add one: a field on FeatureSettings, FeaturesRequest and FeaturesResponse, a migration whose column starts as true, and a row in
     GROUPS. Then hide everything it shows with featureOn(key), and stop its background work in the managers. -->
<script>
  import { featureOn, isAdmin, saveFeatures } from '../lib/app.svelte.js';
  import { autosave } from '../lib/autosave.svelte.js';
  import SaveStatus from '../components/SaveStatus.svelte';
  import HelpLink from '../components/HelpLink.svelte';
  import Refrigerator from '@lucide/svelte/icons/refrigerator';
  import CalendarDays from '@lucide/svelte/icons/calendar-days';
  import BookOpenText from '@lucide/svelte/icons/book-open-text';
  import Award from '@lucide/svelte/icons/award';
  import Plug from '@lucide/svelte/icons/plug';

  /**
   * The features by the part of ChefBot they belong to. key is the field in FeaturesResponse; guide is a page of the
   * documentation and what its link says; settings, if any, is the section where the feature is set up and its link's
   * words, shown while the feature is on, and only to admins when adminOnly is true.
   */
  const GROUPS = [
    {
      name: 'Planning', icon: CalendarDays, area: 'plan',
      features: [
        {
          key: 'calendarFeed', title: 'Calendar feed',
          detail: 'The meal plan in your calendar app. While this is off, subscribed calendars stop updating.',
          settings: ['calendar', 'Calendar settings'],
        },
      ],
    },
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
    {
      name: 'Recipes', icon: BookOpenText, area: 'recipes',
      features: [
        {
          key: 'recipeFeeds', title: 'Recipe feeds',
          detail: 'New recipes from sites you follow. While this is off, ChefBot doesn\'t check them.',
          settings: ['recipe-feeds', 'Recipe feed settings'], adminOnly: true,
        },
        {
          key: 'reviewAfterCooking', title: 'Review after cooking',
          detail: 'Asks how a meal was when you finish cooking mode or mark it cooked. You can always review a recipe on its own page.',
        },
        {
          key: 'cookbooks', title: 'Cookbooks',
          detail: 'Named groups of recipes, such as weeknight dinners. Plan style rules that name a cookbook keep working.',
          guide: ['using/recipes#cookbooks', 'About cookbooks'],
        },
        {
          key: 'recipeHealth', title: 'Recipe health',
          detail: 'Shows what recipes are missing, such as photos or times, and helps tidy names and tags.',
          settings: ['recipe-health', 'Open Recipe health'],
        },
      ],
    },
    {
      name: 'Motivation', icon: Award, area: 'achievements',
      features: [
        {
          key: 'achievements', title: 'Achievements and chef ranks',
          detail: 'Badges, XP and the award at the top of the page. What you earn while this is off still counts, without being announced.',
        },
      ],
    },
    {
      name: 'Connections', icon: Plug, area: 'settings',
      features: [
        {
          key: 'aiTools', title: 'AI tools',
          detail: 'Recipes from photos, suggested details, and assistants such as Claude. While this is off, ChefBot asks no AI model and assistants can\'t connect.',
          settings: ['assistants', 'AI assistant settings'],
        },
        {
          key: 'toDoApps', title: 'To-do apps',
          detail: 'Sends the shopping list to a to-do app.',
          settings: ['todo-apps', 'To-do app settings'], adminOnly: true,
        },
        {
          key: 'notifications', title: 'Notifications',
          detail: 'Reminders sent to a webhook, such as Home Assistant. The bell at the top of the page stays.',
          settings: ['notifications', 'Notification settings'], adminOnly: true,
        },
      ],
    },
  ];
  const FEATURES = GROUPS.flatMap((group) => group.features);
  const showsSettings = (feature) => feature.settings && featureOn(feature.key) && (!feature.adminOnly || isAdmin());

  let form;

  const saver = autosave(async () => {
    const data = new FormData(form);
    // Only what was switched here is sent, so a page left open can't undo what someone else changed meanwhile.
    const changed = FEATURES.map(({ key }) => [key, data.get(key) === 'on']).filter(([key, on]) => on !== featureOn(key));
    if (changed.length) await saveFeatures(Object.fromEntries(changed));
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
            <input id="feature-{feature.key}" name={feature.key} type="checkbox" class="switch" checked={featureOn(feature.key)}>
            <span>{feature.title}<span class="muted detail">{feature.detail}</span></span>
          </label>
          {#if feature.guide || showsSettings(feature)}
            <p class="links">
              {#if showsSettings(feature)}<a href="/settings/{feature.settings[0]}">{feature.settings[1]}</a>{/if}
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
