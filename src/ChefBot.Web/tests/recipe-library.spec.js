// What the Recipes tab does that axe can't see: paging the recipes from the feeds, and what shows while it loads.
import { test, expect, open, library } from './fixtures.js';
import * as data from './data.js';

const search = 'GET /api/recipes/search';

test('recipes from the feeds show five at a time, and the next one moves up as one is dismissed', async ({ page, api }) => {
  api.set({ 'GET /api/recipes/staged': data.stagedRecipes(), 'DELETE /api/recipes/staged/*': null });
  await open(page, '/recipes');
  await page.getByRole('button', { name: /From your feeds.*7 waiting/ }).click();
  const dialog = page.getByRole('dialog', { name: 'New from your feeds' });
  const rows = dialog.getByRole('listitem');
  await expect(rows).toHaveCount(5);

  await dialog.getByRole('button', { name: 'Dismiss Roast Tomato Soup' }).click();
  await expect(rows).toHaveCount(5);
  await expect(rows.last()).toContainText('Black Bean Chili');

  await dialog.getByRole('button', { name: 'Next' }).click();
  await expect(rows).toHaveCount(1);
  // Deciding the only one on the last page steps back, and with one page left there is nothing to turn.
  await dialog.getByRole('button', { name: 'Dismiss Apple Galette' }).click();
  await expect(rows).toHaveCount(5);
  await expect(dialog.getByRole('button', { name: 'Next' })).toHaveCount(0);
});

test('a long dialog scrolls only its body, to the end of what it holds and no further', async ({ page, api }) => {
  await page.setViewportSize({ width: page.viewportSize().width, height: 360 });
  api.set({ 'GET /api/recipes/staged': data.stagedRecipes() });
  await open(page, '/recipes');
  await page.getByRole('button', { name: /From your feeds/ }).click();
  const spare = await page.getByRole('dialog').evaluate((dialog) => {
    const body = dialog.querySelector('.body');
    body.scrollTop = body.scrollHeight;
    return {
      dialog: dialog.scrollHeight - dialog.clientHeight,
      scrolls: body.scrollHeight > body.clientHeight,
      belowPager: Math.round(body.getBoundingClientRect().bottom - body.querySelector('nav').getBoundingClientRect().bottom),
    };
  });
  expect(spare.dialog).toBe(0);
  expect(spare.scrolls).toBe(true);
  expect(spare.belowPager).toBeLessThan(30);
});

test('empty tiles stand in for a new search, but not when the same page is fetched again', async ({ page, api }) => {
  const answer = library(data.recipes())[search];
  let release = () => {};
  const slow = async (request) => {
    await new Promise((resolve) => { release = resolve; });
    return answer(request);
  };
  await open(page, '/recipes');
  const tacos = page.getByRole('link', { name: /^Slaw Fish Tacos/ });
  const ghosts = page.getByRole('status', { name: 'Loading recipes' });
  await tacos.waitFor();

  api.set({ [search]: slow });
  await page.getByRole('searchbox', { name: 'Search' }).fill('tacos');
  await expect(ghosts).toBeVisible();
  await expect(tacos).toHaveCount(0);
  release();
  await expect(tacos).toBeVisible();
  await expect(ghosts).toHaveCount(0);

  // Opening a recipe and coming back asks for the same page: the recipes stay while it is fetched.
  await tacos.click();
  const asked = page.waitForRequest(/\/api\/recipes\/search/);
  await page.getByRole('link', { name: 'Back to recipes' }).click();
  await asked;
  await page.waitForTimeout(400); // longer than the pause before empty tiles show
  await expect(ghosts).toHaveCount(0);
  await expect(tacos).toBeVisible();
  release();
});
