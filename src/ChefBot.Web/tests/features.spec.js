// The optional features (Settings, Features): turning one off hides everything it shows, wherever that is.
import { test, expect, open, reply } from './fixtures.js';
import * as data from './data.js';

const off = (...keys) => ({ 'GET /api/features': data.features(keys) });
const settingsMenu = async (page) => {
  const button = page.getByRole('button', { name: /^Settings sections/ });
  if (await button.isVisible()) await button.click();
  return page.getByRole('navigation', { name: 'Settings' });
};

test('a feature turned off takes its Settings section with it, and only that change is sent', async ({ page, api }) => {
  let sent;
  api.set({ 'PUT /api/features': (request) => { sent = request.postDataJSON(); return { ...data.features(), ...sent }; } });
  await open(page, '/settings/features');
  await expect(page.getByRole('link', { name: 'Calendar settings' })).toBeVisible();
  await page.getByRole('checkbox', { name: /^Calendar feed/ }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(sent).toEqual({ calendarFeed: false });
  await expect(page.getByRole('link', { name: 'Calendar settings' })).toHaveCount(0);

  const menu = await settingsMenu(page);
  await expect(menu.getByRole('link', { name: 'Planning' })).toBeVisible();
  await expect(menu.getByRole('link', { name: 'Calendar' })).toHaveCount(0);
});

test('every section with a feature goes, and its address opens another section', async ({ page, api }) => {
  api.set(off('calendarFeed', 'recipeFeeds', 'recipeHealth', 'aiTools', 'toDoApps', 'notifications'));
  await open(page, '/settings/calendar');
  await expect(page.getByRole('heading', { name: 'Calendar', exact: true })).toHaveCount(0);
  await expect(page.getByText('Also revoke my API tokens')).toHaveCount(0);
  const menu = await settingsMenu(page);
  await expect(menu.getByRole('link', { name: 'Features' })).toBeVisible();
  for (const name of ['Calendar', 'Recipe feeds', 'Recipe health', 'AI assistants', 'To-do apps', 'Notifications']) {
    await expect(menu.getByRole('link', { name, exact: true }), name).toHaveCount(0);
  }
});

test('without achievements there is no award, page or reminder for them', async ({ page, api }) => {
  api.set(off('achievements'));
  await open(page, '/achievements');
  await expect(page).toHaveURL(/\/plan$/);
  await expect(page.locator('header.top').getByRole('link', { name: /Achievements/ })).toHaveCount(0);
  expect(api.requests).not.toContain('GET /api/achievements');
  let sent;
  api.set({ 'PUT /api/system/notifications': (request) => { sent = request.postDataJSON(); return sent; } });
  await open(page, '/settings/notifications');
  await expect(page.getByRole('checkbox', { name: /^New achievements/ })).toHaveCount(0);
  await page.getByRole('checkbox', { name: /^A new plan is ready/ }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(sent.achievements).toBe(data.notifications().achievements); // hidden, not changed
});

test('without AI tools a recipe offers no suggestions and none can be added from a photo', async ({ page, api }) => {
  const recipe = { ...data.recipes().find((other) => other.id === data.ids.stew), hasSuggestion: true };
  api.set({ ...off('aiTools'), [`GET /api/recipes/${data.ids.stew}`]: recipe });
  await open(page, `/recipes/${data.ids.stew}/improve`);
  await expect(page.getByRole('heading', { name: recipe.name })).toBeVisible();
  await expect(page.getByRole('dialog')).toHaveCount(0);
  await expect(page.getByText('Suggestions are ready to review')).toHaveCount(0);
  await page.getByRole('button', { name: /^More actions/ }).click();
  await expect(page.getByRole('link', { name: 'Edit recipe' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'Improve with AI' })).toHaveCount(0);

  await open(page, '/recipes/new/photo');
  await expect(page).toHaveURL(/\/recipes\/new\/link$/);
  await expect(page.getByRole('link', { name: 'Type it in' })).toBeVisible();
  await expect(page.getByRole('link', { name: 'From a photo' })).toHaveCount(0);
});

test('without cookbooks the library and a recipe say nothing about them', async ({ page, api }) => {
  const book = { id: 'book-1', name: 'Weeknights', description: null, recipes: 1 };
  const recipe = { ...data.recipes().find((other) => other.id === data.ids.stew), cookbooks: [{ id: book.id, name: book.name }] };
  api.set({ ...off('cookbooks'), 'GET /api/cookbooks': [book], [`GET /api/recipes/${data.ids.stew}`]: recipe,
    'GET /api/recipes/filters': { tags: [], people: [], cookbooks: [book] } });
  await open(page, `/recipes?cookbook=${book.id}`);
  await page.getByRole('button', { name: /^Filters/ }).click();
  await expect(page.getByLabel('Course')).toBeVisible();
  await expect(page.getByLabel('Cookbook')).toHaveCount(0);
  await expect(page.getByText('Weeknights')).toHaveCount(0);
  await open(page, `/recipes/${data.ids.stew}`);
  await expect(page.getByRole('heading', { name: recipe.name })).toBeVisible();
  await expect(page.getByText('Weeknights')).toHaveCount(0);
  await page.getByRole('button', { name: /^More actions/ }).click();
  await expect(page.getByRole('link', { name: /ookbook/ })).toHaveCount(0);
});

test('recipes waiting from feeds, Send to and the review prompt go with their features', async ({ page, api }) => {
  api.set({ ...off('recipeFeeds', 'toDoApps', 'reviewAfterCooking'), 'GET /api/recipes/staged': data.stagedRecipes(),
    'GET /api/shopping/targets': data.shoppingTargets() });
  await open(page, '/recipes');
  await expect(page.getByRole('link', { name: 'Add recipe' })).toBeVisible();
  await expect(page.getByRole('button', { name: /From your feeds/ })).toHaveCount(0);
  await open(page, '/shopping');
  await expect(page.getByRole('button', { name: 'Print' })).toBeVisible();
  await expect(page.getByRole('button', { name: /^Send to/ })).toHaveCount(0);
  await open(page, `/recipes/${data.ids.stew}/cook`);
  await page.getByRole('combobox', { name: 'Go to' }).selectOption('Done');
  await expect(page.getByRole('heading', { name: "That's every step" })).toBeVisible();
  await expect(page.getByRole('dialog').getByRole('button', { name: /star/ })).toHaveCount(0);
});

test('API tokens paused by turning the AI tools off can still be revoked with the password', async ({ page, api }) => {
  api.set({ ...off('aiTools'), 'GET /api/tokens': data.apiTokens() });
  await open(page, '/settings/login');
  await expect(page.getByRole('checkbox', { name: /^Also revoke my API tokens/ })).toBeVisible();
  await page.getByRole('button', { name: 'Sign out everywhere' }).click();
  await expect(page.getByRole('dialog')).toContainText('Your API tokens are paused');
});

test('turning the AI tools on again tries again when what is ready could not be loaded', async ({ page, api }) => {
  let loads = 0;
  const sent = [];
  api.set(off('aiTools'));
  await open(page, '/settings/features');
  api.set({
    'PUT /api/features': (request) => { sent.push(request.postDataJSON()); return data.features(); },
    'GET /api/ai/features': () => (++loads === 1 ? reply(500, { detail: 'Not now.' }) : data.aiFeatures()),
  });
  await page.getByRole('checkbox', { name: /^AI tools/ }).click();
  await expect(page.getByText('Not now.')).toBeVisible();
  await page.getByRole('button', { name: /again/i }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Saved' })).toBeVisible();
  expect(sent).toEqual([{ aiTools: true }, { aiTools: true }]);
  expect(loads).toBe(2);
});
