export interface StoreLink {
  name: string;
  url: string;
}

export interface GameOverview {
  id: string;
  title: string;
  thumbnailUrl: string;
  releaseYear: number | null;
  criticScore: number | null;
  communityScore: number | null;
  completionStatus: string | null;
  sourceLibraries: string[];
  isExample: boolean;
}

export interface GameDetail extends GameOverview {
  description: string;
  dateAdded: string | null;
  storeLinks: StoreLink[];
  categories: string[];
}

export interface GameListResponse {
  items: GameOverview[];
  total: number;
  page: number;
  pageSize: number;
  hasMore: boolean;
  isExampleLibrary: boolean;
}

export interface FacetsResponse {
  sources: string[];
  categories: string[];
  statuses: string[];
  releaseYearMin: number | null;
  releaseYearMax: number | null;
  criticScoreMin: number | null;
  criticScoreMax: number | null;
  communityScoreMin: number | null;
  communityScoreMax: number | null;
  dateAddedMin: string | null;
  dateAddedMax: string | null;
}

export interface AppInfo {
  version: string;
  protocolVersion: number;
}

export type SortField = 'dateAdded' | 'title' | 'releaseYear' | 'criticScore' | 'communityScore';
export type SortOrder = 'asc' | 'desc';

export interface FilterState {
  sources: string[];
  categories: string[];
  statuses: string[];
  yearFrom: string;
  yearTo: string;
  scoreFrom: string;
  scoreTo: string;
  communityScoreFrom: string;
  communityScoreTo: string;
  addedFrom: string;
  addedTo: string;
}

export const EMPTY_FILTERS: FilterState = {
  sources: [],
  categories: [],
  statuses: [],
  yearFrom: '',
  yearTo: '',
  scoreFrom: '',
  scoreTo: '',
  communityScoreFrom: '',
  communityScoreTo: '',
  addedFrom: '',
  addedTo: ''
};

export interface QueryState {
  search: string;
  sort: SortField;
  order: SortOrder;
  filters: FilterState;
}

export interface GamesQueryParams extends QueryState {
  page: number;
  pageSize: number;
}

export function buildGamesQuery(params: GamesQueryParams): string {
  const query = new URLSearchParams();
  if (params.search.trim()) {
    query.set('q', params.search);
  }
  query.set('sort', params.sort);
  query.set('order', params.order);
  query.set('page', String(params.page));
  query.set('pageSize', String(params.pageSize));

  for (const value of params.filters.sources) {
    query.append('source', value);
  }
  for (const value of params.filters.categories) {
    query.append('category', value);
  }
  for (const value of params.filters.statuses) {
    query.append('status', value);
  }
  if (params.filters.yearFrom.trim()) {
    query.set('yearFrom', params.filters.yearFrom.trim());
  }
  if (params.filters.yearTo.trim()) {
    query.set('yearTo', params.filters.yearTo.trim());
  }
  if (params.filters.scoreFrom.trim()) {
    query.set('scoreFrom', params.filters.scoreFrom.trim());
  }
  if (params.filters.scoreTo.trim()) {
    query.set('scoreTo', params.filters.scoreTo.trim());
  }
  if (params.filters.communityScoreFrom.trim()) {
    query.set('communityScoreFrom', params.filters.communityScoreFrom.trim());
  }
  if (params.filters.communityScoreTo.trim()) {
    query.set('communityScoreTo', params.filters.communityScoreTo.trim());
  }
  if (params.filters.addedFrom.trim()) {
    query.set('addedFrom', params.filters.addedFrom.trim());
  }
  if (params.filters.addedTo.trim()) {
    query.set('addedTo', params.filters.addedTo.trim());
  }
  return query.toString();
}

async function parseJson<T>(response: Response): Promise<T> {
  if (!response.ok) {
    let message = `Request failed (${response.status})`;
    try {
      const body = (await response.json()) as { error?: string };
      if (body.error) {
        message = body.error;
      }
    } catch {
      // Keep the generic message.
    }
    throw new Error(message);
  }
  return (await response.json()) as T;
}

export async function fetchGames(params: GamesQueryParams, signal?: AbortSignal): Promise<GameListResponse> {
  const response = await fetch(`/api/games?${buildGamesQuery(params)}`, { signal });
  return parseJson<GameListResponse>(response);
}

export async function fetchFacets(signal?: AbortSignal): Promise<FacetsResponse> {
  const response = await fetch('/api/facets', { signal });
  return parseJson<FacetsResponse>(response);
}

export async function fetchGame(id: string, signal?: AbortSignal): Promise<GameDetail> {
  const response = await fetch(`/api/games/${encodeURIComponent(id)}`, { signal });
  return parseJson<GameDetail>(response);
}

export async function fetchInfo(signal?: AbortSignal): Promise<AppInfo> {
  const response = await fetch('/api/info', { signal });
  return parseJson<AppInfo>(response);
}

export function countActiveFilters(filters: FilterState): number {
  let count =
    filters.sources.length +
    filters.categories.length +
    filters.statuses.length;
  if (filters.yearFrom.trim() || filters.yearTo.trim()) count += 1;
  if (filters.scoreFrom.trim() || filters.scoreTo.trim()) count += 1;
  if (filters.communityScoreFrom.trim() || filters.communityScoreTo.trim()) count += 1;
  if (filters.addedFrom.trim() || filters.addedTo.trim()) count += 1;
  return count;
}

export function hasActiveFilters(filters: FilterState): boolean {
  return countActiveFilters(filters) > 0;
}

export function defaultOrderForSort(sort: SortField): SortOrder {
  return sort === 'title' ? 'asc' : 'desc';
}

export function formatScore(score: number | null): string {
  return score === null ? '—' : String(score);
}

export function formatYear(year: number | null): string {
  return year === null ? '—' : String(year);
}

export function formatDateAdded(value: string | null): string {
  if (!value) {
    return '—';
  }
  const match = /^(\d{4}-\d{2}-\d{2})/.exec(value);
  return match ? match[1] : value;
}
