import { expect, test } from '@playwright/test';
import { makeGameId, resetLibrary, seedGames } from './helpers';

test.beforeEach(async () => {
  await resetLibrary();
});

const standardGames = [
  {
    id: makeGameId(1),
    title: 'Command & Conquer',
    description: '<p>A classic real-time strategy game.</p>',
    releaseYear: 1995,
    criticScore: 90,
    communityScore: 91,
    dateAdded: '2026-03-01T12:00:00.0000000Z',
    sources: ['Steam', 'GOG'],
    completionStatus: 'Played',
    categories: ['Strategy', 'RTS'],
    links: [
      { name: 'GOG', url: 'https://www.gog.com/game/command_and_conquer' },
      { name: 'Steam', url: 'https://store.steampowered.com/app/2229/' }
    ]
  },
  {
    id: makeGameId(2),
    title: 'The Witcher 3',
    description: '<p>An open-world role-playing game.</p>',
    releaseYear: 2015,
    criticScore: 93,
    communityScore: 96,
    dateAdded: '2026-02-01T12:00:00.0000000Z',
    sources: ['GOG'],
    completionStatus: 'Beaten',
    categories: ['RPG'],
    links: [{ name: 'GOG', url: 'https://www.gog.com/game/the_witcher_3' }]
  },
  {
    id: makeGameId(3),
    title: 'Doom',
    description: '<p>Rip and tear.</p>',
    releaseYear: 1993,
    criticScore: 87,
    communityScore: 90,
    dateAdded: '2026-01-01T12:00:00.0000000Z',
    sources: ['Steam'],
    completionStatus: 'Playing',
    categories: ['Action'],
    links: [{ name: 'Steam', url: 'https://store.steampowered.com/app/2280/' }]
  },
  {
    id: makeGameId(4),
    title: 'Dune 2',
    description: '<p>Desert strategy.</p>',
    releaseYear: 1992,
    criticScore: 92,
    communityScore: 92,
    dateAdded: '2025-12-01T12:00:00.0000000Z',
    sources: ['GOG'],
    completionStatus: 'Beaten',
    categories: ['Strategy'],
    links: [{ name: 'GOG', url: 'https://www.gog.com/game/dune_ii' }]
  },
  {
    id: makeGameId(5),
    title: 'Goblins 3',
    description: '<p>A tricky adventure.</p>',
    releaseYear: 1993,
    criticScore: 84,
    communityScore: 88,
    dateAdded: '2025-11-01T12:00:00.0000000Z',
    sources: ['GOG'],
    completionStatus: 'Plan to Play',
    categories: ['Adventure'],
    links: [{ name: 'GOG', url: 'https://www.gog.com/game/goblins_quest_3' }]
  }
];

test('empty library shows three clearly marked examples and the release version without scrolling', async ({ page }) => {
  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto('/');

  await expect(page.getByRole('status')).toContainText('Example library');
  await expect(page.locator('.game-card')).toHaveCount(3);
  await expect(page.locator('.game-card .card-title')).toHaveText(['Doom', 'Dune 2', 'Goblins 3']);
  await expect(page.locator('.game-card .example-badge')).toHaveCount(3);

  const version = page.getByTestId('app-version');
  await expect(version).toHaveText('v20261218.230055.0.0');
  const box = await version.boundingBox();
  expect(box).not.toBeNull();
  expect(box!.y).toBeGreaterThanOrEqual(0);
  expect(box!.y + box!.height).toBeLessThanOrEqual(1080);

  await expect(page.locator('.brand-logo')).toBeVisible();

  const firstCard = page.locator('.game-card').first();
  await expect(firstCard).toContainText('Doom');
  await expect(firstCard).toContainText('1993');
  await expect(firstCard.locator('.score-badge.critic')).toContainText('87');
  await expect(firstCard.locator('.score-badge.community')).toContainText('92');
  await expect(firstCard.locator('.status-pill')).toContainText('Played');
  await expect(firstCard).toContainText('GOG');
  await expect(firstCard).not.toContainText('Fight your way through');
});

test('synchronized games replace examples; search, detail view and HTML sanitization work', async ({ page }) => {
  await seedGames([
    ...standardGames,
    {
      id: makeGameId(6),
      title: 'Sanitizer Test',
      description:
        '<p>Safe description text</p><script>window.__washabiXss = 2</script><img src="x" onerror="window.__washabiXss = 1"><form><input value="bad"></form>',
      releaseYear: 2020,
      criticScore: 70,
      communityScore: 75,
      dateAdded: '2025-10-01T12:00:00.0000000Z',
      sources: ['Steam'],
      completionStatus: 'Played',
      categories: ['Test']
    },
    {
      id: makeGameId(7),
      title: 'Caravan SandWitch',
      description: '<p>Explore with a van.</p>',
      releaseYear: 2024,
      criticScore: 78,
      communityScore: 82,
      dateAdded: '2025-09-01T12:00:00.0000000Z',
      sources: ['Steam'],
      completionStatus: 'Plan to Play',
      categories: ['Adventure']
    }
  ]);

  await page.goto('/');
  await expect(page.locator('.game-card')).toHaveCount(7);
  await expect(page.getByRole('status')).toHaveCount(0);

  const search = page.getByLabel('Search games');
  await search.fill('command and CONQUER');
  await expect(page.locator('.game-card')).toHaveCount(1);
  await expect(page.locator('.game-card .card-title')).toHaveText(['Command & Conquer']);

  await search.fill('"the witcher"');
  await expect(page.locator('.game-card .card-title')).toHaveText(['The Witcher 3']);

  await search.fill('the witcher');
  await expect(page.locator('.game-card .card-title')).toHaveText(['The Witcher 3']);

  await search.fill('witch');
  await expect(page.locator('.game-card .card-title')).toHaveText(['The Witcher 3', 'Caravan SandWitch']);

  await search.fill('"command and conquer"');
  await expect(page.locator('.game-card')).toHaveCount(0);

  await search.fill('');
  await expect(page.locator('.game-card')).toHaveCount(7);

  await page.locator('.game-card[data-game-id="10000000-0000-0000-0000-000000000001"]').click();
  const dialog = page.getByRole('dialog');
  await expect(dialog).toBeVisible();
  await expect(dialog.locator('#game-dialog-title')).toHaveText('Command & Conquer');
  await expect(dialog).toContainText('1995');
  await expect(dialog).toContainText('90');
  await expect(dialog).toContainText('Community score');
  await expect(dialog).toContainText('91');
  await expect(dialog).toContainText('2026-03-01');
  await expect(dialog).toContainText('Played');
  await expect(dialog).toContainText('Strategy');
  await expect(dialog).toContainText('RTS');
  await expect(dialog).toContainText('A classic real-time strategy game.');
  await expect(dialog.getByRole('link', { name: 'GOG' })).toHaveAttribute('href', 'https://www.gog.com/game/command_and_conquer');
  await expect(dialog.getByRole('link', { name: 'Steam' })).toHaveAttribute('href', 'https://store.steampowered.com/app/2229/');
  await dialog.getByRole('button', { name: 'Close details' }).click();
  await expect(dialog).toHaveCount(0);

  await page.locator('.game-card[data-game-id="10000000-0000-0000-0000-000000000006"]').click();
  const xssDialog = page.getByRole('dialog');
  await expect(xssDialog).toContainText('Safe description text');
  const xssValue = await page.evaluate(() => (window as unknown as { __washabiXss?: number }).__washabiXss);
  expect(xssValue).toBeUndefined();
  await expect(xssDialog.locator('script')).toHaveCount(0);
  await expect(xssDialog.locator('[onerror]')).toHaveCount(0);
});

test('sorting and filters cover all supported fields', async ({ page }) => {
  await seedGames(standardGames);
  await page.goto('/');
  await expect(page.locator('.game-card')).toHaveCount(5);

  const titles = page.locator('.game-card .card-title');
  await expect(titles).toHaveText(['Command & Conquer', 'The Witcher 3', 'Doom', 'Dune 2', 'Goblins 3']);

  await page.getByLabel('Sort by').selectOption('title');
  await expect(titles).toHaveText(['Command & Conquer', 'Doom', 'Dune 2', 'Goblins 3', 'The Witcher 3']);
  await page.getByRole('button', { name: /Sort direction/ }).click();
  await expect(titles).toHaveText(['The Witcher 3', 'Goblins 3', 'Dune 2', 'Doom', 'Command & Conquer']);

  await page.getByLabel('Sort by').selectOption('criticScore');
  await expect(titles).toHaveText(['The Witcher 3', 'Dune 2', 'Command & Conquer', 'Doom', 'Goblins 3']);
  await page.getByRole('button', { name: /Sort direction/ }).click();
  await expect(titles).toHaveText(['Goblins 3', 'Doom', 'Command & Conquer', 'Dune 2', 'The Witcher 3']);

  await page.getByLabel('Sort by').selectOption('communityScore');
  await expect(titles).toHaveText(['The Witcher 3', 'Dune 2', 'Command & Conquer', 'Doom', 'Goblins 3']);
  await page.getByRole('button', { name: /Sort direction/ }).click();
  await expect(titles).toHaveText(['Goblins 3', 'Doom', 'Command & Conquer', 'Dune 2', 'The Witcher 3']);

  await page.getByRole('button', { name: 'Filters' }).click();
  const panel = page.getByRole('complementary', { name: 'Filters' });
  await expect(panel).toBeVisible();

  const sourceGroup = panel.getByRole('group', { name: 'Source libraries' });
  const statusGroup = panel.getByRole('group', { name: 'Completion status' });
  const categoryGroup = panel.getByRole('group', { name: 'Categories' });
  await expect(panel.getByRole('group')).toHaveCount(7);
  await expect(panel.getByRole('group', { name: 'Store links' })).toHaveCount(0);

  await sourceGroup.getByLabel('GOG').check();
  await expect(page.locator('.game-card')).toHaveCount(4);
  await categoryGroup.getByLabel('RPG').check();
  await expect(page.locator('.game-card .card-title')).toHaveText(['The Witcher 3']);
  await panel.getByRole('button', { name: 'Clear all' }).click();
  await expect(page.locator('.game-card')).toHaveCount(5);

  await statusGroup.getByLabel('Beaten').check();
  await expect(page.locator('.game-card')).toHaveCount(2);
  await panel.getByRole('button', { name: 'Clear all' }).click();

  await categoryGroup.getByLabel('Strategy', { exact: true }).check();
  await expect(page.locator('.game-card')).toHaveCount(2);
  await panel.getByRole('button', { name: 'Clear all' }).click();

  await panel.getByLabel('Release year from').fill('1993');
  await panel.getByLabel('Release year to').fill('1995');
  await expect(page.locator('.game-card')).toHaveCount(3);
  await panel.getByRole('button', { name: 'Clear all' }).click();

  await panel.getByLabel('Critic score min').fill('90');
  await expect(page.locator('.game-card')).toHaveCount(3);
  await panel.getByRole('button', { name: 'Clear all' }).click();

  await panel.getByLabel('Community score min').fill('92');
  await expect(page.locator('.game-card')).toHaveCount(2);
  await panel.getByLabel('Community score max').fill('92');
  await expect(page.locator('.game-card')).toHaveCount(1);
  await expect(titles).toHaveText(['Dune 2']);
  await panel.getByRole('button', { name: 'Clear all' }).click();

  await panel.getByLabel('Date added from').fill('2026-01-15');
  await panel.getByLabel('Date added to').fill('2026-02-15');
  await expect(page.locator('.game-card')).toHaveCount(1);
  await expect(titles).toHaveText(['The Witcher 3']);
  await panel.getByRole('button', { name: 'Clear all' }).click();
  await expect(page.locator('.game-card')).toHaveCount(5);
});

test('desktop and smartphone viewports show roughly 30 and 4 games at once', async ({ page }) => {
  const games = Array.from({ length: 40 }, (_, index) => ({
    id: makeGameId(index + 10),
    title: `Library Game ${index + 1}`,
    releaseYear: 2000 + (index % 20),
    criticScore: 60 + (index % 40),
    communityScore: 55 + (index % 45),
    dateAdded: new Date(Date.UTC(2025, 0, 1, 0, index)).toISOString(),
    sources: ['Steam'],
    completionStatus: 'Played',
    categories: ['Action']
  }));
  await seedGames(games);

  await page.setViewportSize({ width: 1920, height: 1080 });
  await page.goto('/');
  await expect(page.locator('.game-card')).toHaveCount(40);

  const desktopCounts = await page.evaluate(() => {
    const cards = Array.from(document.querySelectorAll<HTMLElement>('.game-card'));
    const rects = cards.map((card) => card.getBoundingClientRect());
    return {
      fullyVisible: rects.filter((rect) => rect.top >= 0 && rect.bottom <= window.innerHeight).length,
      intersecting: rects.filter((rect) => rect.top < window.innerHeight && rect.bottom > 0).length
    };
  });
  expect(desktopCounts.fullyVisible).toBeGreaterThanOrEqual(24);
  expect(desktopCounts.fullyVisible).toBeLessThanOrEqual(36);
  expect(desktopCounts.intersecting).toBeGreaterThanOrEqual(24);
  expect(desktopCounts.intersecting).toBeLessThanOrEqual(42);

  await page.setViewportSize({ width: 390, height: 844 });
  await page.reload();
  await expect(page.locator('.game-card')).toHaveCount(40);
  const mobileVersion = page.getByTestId('app-version');
  await expect(mobileVersion).toBeVisible();
  const mobileVersionBox = await mobileVersion.boundingBox();
  expect(mobileVersionBox).not.toBeNull();
  expect(mobileVersionBox!.y + mobileVersionBox!.height).toBeLessThanOrEqual(844);
  const mobileCounts = await page.evaluate(() => {
    const cards = Array.from(document.querySelectorAll<HTMLElement>('.game-card'));
    const rects = cards.map((card) => card.getBoundingClientRect());
    return {
      fullyVisible: rects.filter((rect) => rect.top >= 0 && rect.bottom <= window.innerHeight).length,
      intersecting: rects.filter((rect) => rect.top < window.innerHeight && rect.bottom > 0).length
    };
  });
  expect(mobileCounts.fullyVisible).toBeGreaterThanOrEqual(4);
  expect(mobileCounts.fullyVisible).toBeLessThanOrEqual(5);
  expect(mobileCounts.intersecting).toBeGreaterThanOrEqual(4);
  expect(mobileCounts.intersecting).toBeLessThanOrEqual(8);
});
