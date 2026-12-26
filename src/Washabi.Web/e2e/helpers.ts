import { request, type APIRequestContext } from '@playwright/test';

export const API_KEY = 'e2e-api-key';
export const PROTOCOL = '2';

export interface SeedGame {
  id: string;
  title: string;
  description?: string;
  releaseYear?: number | null;
  criticScore?: number | null;
  communityScore?: number | null;
  dateAdded?: string;
  sources?: string[];
  completionStatus?: string | null;
  categories?: string[];
  links?: { name: string; url: string }[];
  withThumbnail?: boolean;
}

const PNG_BASE64 =
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl2ZQAAAABJRU5ErkJggg==';

async function createApiContext(): Promise<APIRequestContext> {
  return request.newContext({
    baseURL: 'http://127.0.0.1:5199',
    extraHTTPHeaders: {
      Authorization: `Bearer ${API_KEY}`,
      'X-Washabi-Protocol-Version': PROTOCOL
    }
  });
}

export async function resetLibrary(): Promise<void> {
  const api = await createApiContext();
  try {
    const manifestResponse = await api.get('/api/sync/manifest');
    const manifest = (await manifestResponse.json()) as { games: { id: string }[] };
    const removedIds = manifest.games.map((game) => game.id);
    const complete = await api.post('/api/sync/complete', { data: { removedIds } });
    if (!complete.ok()) {
      throw new Error(`Resetting library failed: ${complete.status()} ${await complete.text()}`);
    }
  } finally {
    await api.dispose();
  }
}

export async function seedGames(games: SeedGame[]): Promise<void> {
  const api = await createApiContext();
  try {
    for (const game of games) {
      const payload = {
        title: game.title,
        description: game.description ?? '<p>A seeded test game description.</p>',
        releaseYear: game.releaseYear === undefined ? 2000 : game.releaseYear,
        sourceLibraries: game.sources ?? ['Steam'],
        criticScore: game.criticScore === undefined ? 80 : game.criticScore,
        communityScore: game.communityScore === undefined ? 80 : game.communityScore,
        dateAdded: game.dateAdded ?? '2026-01-01T12:00:00.0000000Z',
        storeLinks: game.links ?? [{ name: 'Steam', url: 'https://store.steampowered.com/app/1/' }],
        completionStatus: game.completionStatus === undefined ? 'Played' : game.completionStatus,
        categories: game.categories ?? ['Action'],
        thumbnailVersion: game.withThumbnail === false ? null : 'file:seed.png:1:1',
        thumbnail:
          game.withThumbnail === false
            ? null
            : {
                contentType: 'image/png',
                dataBase64: PNG_BASE64
              }
      };
      const response = await api.put(`/api/sync/games/${game.id}`, { data: payload });
      if (!response.ok()) {
        throw new Error(`Seeding ${game.title} failed: ${response.status()} ${await response.text()}`);
      }
    }
    const complete = await api.post('/api/sync/complete', { data: { removedIds: [] } });
    if (!complete.ok()) {
      throw new Error(`Complete after seed failed: ${complete.status()}`);
    }
  } finally {
    await api.dispose();
  }
}

export function makeGameId(index: number): string {
  return `10000000-0000-0000-0000-${index.toString().padStart(12, '0')}`;
}
