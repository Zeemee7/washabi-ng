import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import {
  EMPTY_FILTERS,
  countActiveFilters,
  defaultOrderForSort,
  fetchFacets,
  fetchGame,
  fetchGames,
  fetchInfo,
  hasActiveFilters,
  type FacetsResponse,
  type FilterState,
  type GameDetail,
  type GameOverview,
  type QueryState,
  type SortField
} from './api';
import { FilterPanel } from './components/FilterPanel';
import { GameCard } from './components/GameCard';
import { GameDetailDialog } from './components/GameDetailDialog';
import { Header } from './components/Header';

const PAGE_SIZE = 60;

export function App() {
  const [version, setVersion] = useState<string | null>(null);
  const [facets, setFacets] = useState<FacetsResponse | null>(null);
  const [query, setQuery] = useState<QueryState>({
    search: '',
    sort: 'dateAdded',
    order: 'desc',
    filters: EMPTY_FILTERS
  });
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [filtersOpen, setFiltersOpen] = useState(false);

  const [games, setGames] = useState<GameOverview[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [hasMore, setHasMore] = useState(false);
  const [isExampleLibrary, setIsExampleLibrary] = useState(false);
  const [loading, setLoading] = useState(true);
  const [loadingMore, setLoadingMore] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [reloadKey, setReloadKey] = useState(0);

  const [selectedGame, setSelectedGame] = useState<GameDetail | null>(null);
  const loadMoreRef = useRef<HTMLDivElement | null>(null);

  useEffect(() => {
    const timer = window.setTimeout(() => setDebouncedSearch(query.search), 200);
    return () => window.clearTimeout(timer);
  }, [query.search]);

  useEffect(() => {
    const controller = new AbortController();
    fetchInfo(controller.signal)
      .then((info) => setVersion(info.version))
      .catch(() => {
        if (!controller.signal.aborted) {
          setVersion('dev');
        }
      });
    return () => controller.abort();
  }, []);

  useEffect(() => {
    const controller = new AbortController();
    fetchFacets(controller.signal)
      .then((result) => setFacets(result))
      .catch(() => undefined);
    return () => controller.abort();
  }, [reloadKey]);

  const effectiveQuery = useMemo<QueryState>(
    () => ({ ...query, search: debouncedSearch }),
    [query, debouncedSearch]
  );

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);
    fetchGames({ ...effectiveQuery, page: 1, pageSize: PAGE_SIZE }, controller.signal)
      .then((response) => {
        setGames(response.items);
        setTotal(response.total);
        setPage(response.page);
        setHasMore(response.hasMore);
        setIsExampleLibrary(response.isExampleLibrary);
        setLoading(false);
      })
      .catch((fetchError: unknown) => {
        if (controller.signal.aborted) {
          return;
        }
        setError(fetchError instanceof Error ? fetchError.message : 'Failed to load games.');
        setGames([]);
        setTotal(0);
        setHasMore(false);
        setLoading(false);
      });
    return () => controller.abort();
  }, [effectiveQuery, reloadKey]);

  const loadMore = useCallback(async () => {
    if (loadingMore || loading || !hasMore) {
      return;
    }
    setLoadingMore(true);
    try {
      const nextPage = page + 1;
      const response = await fetchGames({ ...effectiveQuery, page: nextPage, pageSize: PAGE_SIZE });
      setGames((current) => {
        const existing = new Set(current.map((game) => game.id));
        return [...current, ...response.items.filter((game) => !existing.has(game.id))];
      });
      setPage(response.page);
      setHasMore(response.hasMore);
      setTotal(response.total);
    } catch (fetchError) {
      setError(fetchError instanceof Error ? fetchError.message : 'Failed to load more games.');
    } finally {
      setLoadingMore(false);
    }
  }, [effectiveQuery, hasMore, loading, loadingMore, page]);

  useEffect(() => {
    const sentinel = loadMoreRef.current;
    if (!sentinel || !hasMore || typeof IntersectionObserver === 'undefined') {
      return;
    }
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((entry) => entry.isIntersecting)) {
        void loadMore();
      }
    }, { rootMargin: '400px' });
    observer.observe(sentinel);
    return () => observer.disconnect();
  }, [hasMore, loadMore]);

  const openGame = useCallback(async (id: string) => {
    try {
      const detail = await fetchGame(id);
      setSelectedGame(detail);
    } catch (fetchError) {
      setError(fetchError instanceof Error ? fetchError.message : 'Failed to load game details.');
    }
  }, []);

  const handleSortChange = (sort: SortField) => {
    setQuery((current) => ({ ...current, sort, order: defaultOrderForSort(sort) }));
  };

  const handleFiltersChange = (filters: FilterState) => {
    setQuery((current) => ({ ...current, filters }));
  };

  const handleClearFilters = () => {
    setQuery((current) => ({ ...current, filters: EMPTY_FILTERS }));
  };

  const handleClearEverything = () => {
    setQuery((current) => ({ ...current, search: '', filters: EMPTY_FILTERS }));
  };

  const activeFilterCount = countActiveFilters(query.filters);
  const hasAnyRefinement = query.search.trim().length > 0 || hasActiveFilters(query.filters);

  return (
    <div className="app-shell">
      <Header
        version={version}
        query={query}
        onSearchChange={(search) => setQuery((current) => ({ ...current, search }))}
        onSortChange={handleSortChange}
        onToggleOrder={() =>
          setQuery((current) => ({ ...current, order: current.order === 'desc' ? 'asc' : 'desc' }))
        }
        onToggleFilters={() => setFiltersOpen((open) => !open)}
        filtersOpen={filtersOpen}
      />

      <FilterPanel
        open={filtersOpen}
        facets={facets}
        filters={query.filters}
        onChange={handleFiltersChange}
        onClear={handleClearFilters}
        onClose={() => setFiltersOpen(false)}
      />

      <main className="library-main">
        {isExampleLibrary && !loading && (
          <div className="example-banner" role="status">
            <span className="example-banner-dot" aria-hidden="true" />
            <span>
              Example library — these three games are shown until your Playnite library is synchronized.
            </span>
          </div>
        )}

        <div className="library-summary" aria-live="polite">
          <span data-testid="result-count">
            {loading ? 'Loading library…' : `${total} ${total === 1 ? 'game' : 'games'}`}
          </span>
          {!loading && hasAnyRefinement && (
            <button type="button" className="text-button" onClick={handleClearEverything}>
              Reset search &amp; filters
            </button>
          )}
          {activeFilterCount > 0 && (
            <span className="summary-filters">{activeFilterCount} filters active</span>
          )}
        </div>

        {error && (
          <div className="error-banner" role="alert">
            <span>{error}</span>
            <button type="button" className="text-button" onClick={() => setReloadKey((key) => key + 1)}>
              Retry
            </button>
          </div>
        )}

        {loading && games.length === 0 ? (
          <div className="grid-skeleton" aria-hidden="true">
            {Array.from({ length: 12 }).map((_, index) => (
              <div className="skeleton-card" key={index} />
            ))}
          </div>
        ) : games.length === 0 && !error ? (
          <div className="empty-state">
            <img src="/logo.svg" alt="" width={72} height={72} />
            <h2>No games match your search or filters</h2>
            <p>Try a different search term or clear the active filters.</p>
            <button type="button" className="primary-button" onClick={handleClearEverything}>
              Clear search &amp; filters
            </button>
          </div>
        ) : (
          <div className="game-grid" data-testid="game-grid">
            {games.map((game) => (
              <GameCard key={game.id} game={game} onOpen={openGame} />
            ))}
          </div>
        )}

        {hasMore && (
          <div className="load-more-row" ref={loadMoreRef}>
            <button type="button" className="primary-button" onClick={() => void loadMore()} disabled={loadingMore}>
              {loadingMore ? 'Loading…' : 'Load more games'}
            </button>
          </div>
        )}
      </main>

      {selectedGame && <GameDetailDialog game={selectedGame} onClose={() => setSelectedGame(null)} />}
    </div>
  );
}
