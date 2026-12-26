import { countActiveFilters, type FilterState, type QueryState, type SortField } from '../api';

interface HeaderProps {
  version: string | null;
  query: QueryState;
  onSearchChange: (value: string) => void;
  onSortChange: (sort: SortField) => void;
  onToggleOrder: () => void;
  onToggleFilters: () => void;
  filtersOpen: boolean;
}

const sortLabels: Record<SortField, string> = {
  dateAdded: 'Date added',
  title: 'Title',
  releaseYear: 'Release year',
  criticScore: 'Critic score',
  communityScore: 'Community score'
};

export function Header({
  version,
  query,
  onSearchChange,
  onSortChange,
  onToggleOrder,
  onToggleFilters,
  filtersOpen
}: HeaderProps) {
  const activeCount = countActiveFilters(query.filters as FilterState);

  return (
    <header className="app-header">
      <a className="brand" href="/" aria-label="Washabi home">
        <img className="brand-logo" src="/logo.svg" alt="" width={40} height={40} />
        <span className="brand-name">Washabi</span>
      </a>

      <div className="search-box">
        <svg className="search-icon" viewBox="0 0 24 24" aria-hidden="true">
          <circle cx="11" cy="11" r="7" fill="none" stroke="currentColor" strokeWidth="2" />
          <path d="M16.5 16.5L21 21" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
        </svg>
        <input
          type="search"
          aria-label="Search games"
          placeholder='Search games… (use "quotes" for exact phrases)'
          value={query.search}
          onChange={(event) => onSearchChange(event.target.value)}
          autoComplete="off"
          spellCheck={false}
        />
      </div>

      <div className="header-controls">
        <label className="sort-control">
          <span className="sr-only">Sort by</span>
          <select
            aria-label="Sort by"
            value={query.sort}
            onChange={(event) => onSortChange(event.target.value as SortField)}
          >
            {(Object.keys(sortLabels) as SortField[]).map((field) => (
              <option key={field} value={field}>
                {sortLabels[field]}
              </option>
            ))}
          </select>
        </label>
        <button
          type="button"
          className="icon-button order-button"
          onClick={onToggleOrder}
          aria-label={`Sort direction: ${query.order === 'desc' ? 'descending' : 'ascending'}. Click to change.`}
          title={query.order === 'desc' ? 'Descending' : 'Ascending'}
        >
          {query.order === 'desc' ? '↓' : '↑'}
        </button>
        <button
          type="button"
          className={`filter-toggle ${filtersOpen ? 'is-open' : ''}`}
          onClick={onToggleFilters}
          aria-expanded={filtersOpen}
          aria-controls="filter-panel"
          aria-label="Filters"
        >
          <span>Filters</span>
          {activeCount > 0 && <span className="filter-count">{activeCount}</span>}
        </button>
        <span className="version" data-testid="app-version" title="Washabi release version">
          v{version ?? '…'}
        </span>
      </div>
    </header>
  );
}
