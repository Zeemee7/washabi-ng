import type { FacetsResponse, FilterState } from '../api';
import { countActiveFilters } from '../api';

interface FilterPanelProps {
  open: boolean;
  facets: FacetsResponse | null;
  filters: FilterState;
  onChange: (filters: FilterState) => void;
  onClear: () => void;
  onClose: () => void;
}

function toggleValue(values: string[], value: string): string[] {
  return values.includes(value) ? values.filter((item) => item !== value) : [...values, value];
}

function FacetList({
  title,
  options,
  selected,
  onToggle
}: {
  title: string;
  options: string[];
  selected: string[];
  onToggle: (value: string) => void;
}) {
  return (
    <fieldset className="filter-section">
      <legend>{title}</legend>
      {options.length === 0 ? (
        <p className="filter-empty">No values available</p>
      ) : (
        <div className="facet-list">
          {options.map((option) => (
            <label className="facet-chip" key={option}>
              <input
                type="checkbox"
                checked={selected.includes(option)}
                onChange={() => onToggle(option)}
              />
              <span>{option}</span>
            </label>
          ))}
        </div>
      )}
    </fieldset>
  );
}

export function FilterPanel({ open, facets, filters, onChange, onClear, onClose }: FilterPanelProps) {
  if (!open) {
    return null;
  }

  const activeCount = countActiveFilters(filters);

  const update = (patch: Partial<FilterState>) => {
    onChange({ ...filters, ...patch });
  };

  return (
    <div className="filter-layer">
      <div className="filter-backdrop" onClick={onClose} aria-hidden="true" />
      <aside className="filter-panel" id="filter-panel" aria-label="Filters">
        <div className="filter-header">
          <div>
            <h2>Filters</h2>
            <p className="filter-subtitle">{activeCount} active</p>
          </div>
          <div className="filter-header-actions">
            <button type="button" className="text-button" onClick={onClear} disabled={activeCount === 0}>
              Clear all
            </button>
            <button type="button" className="icon-button" onClick={onClose} aria-label="Close filters">
              ✕
            </button>
          </div>
        </div>

        <div className="filter-scroll">
          <FacetList
            title="Source libraries"
            options={facets?.sources ?? []}
            selected={filters.sources}
            onToggle={(value) => update({ sources: toggleValue(filters.sources, value) })}
          />
          <FacetList
            title="Completion status"
            options={facets?.statuses ?? []}
            selected={filters.statuses}
            onToggle={(value) => update({ statuses: toggleValue(filters.statuses, value) })}
          />
          <FacetList
            title="Categories"
            options={facets?.categories ?? []}
            selected={filters.categories}
            onToggle={(value) => update({ categories: toggleValue(filters.categories, value) })}
          />
          <fieldset className="filter-section">
            <legend>Release year</legend>
            <div className="range-row">
              <label>
                <span>From</span>
                <input
                  type="number"
                  inputMode="numeric"
                  aria-label="Release year from"
                  placeholder={facets?.releaseYearMin !== null && facets?.releaseYearMin !== undefined ? String(facets.releaseYearMin) : ''}
                  value={filters.yearFrom}
                  onChange={(event) => update({ yearFrom: event.target.value })}
                />
              </label>
              <label>
                <span>To</span>
                <input
                  type="number"
                  inputMode="numeric"
                  aria-label="Release year to"
                  placeholder={facets?.releaseYearMax !== null && facets?.releaseYearMax !== undefined ? String(facets.releaseYearMax) : ''}
                  value={filters.yearTo}
                  onChange={(event) => update({ yearTo: event.target.value })}
                />
              </label>
            </div>
          </fieldset>

          <fieldset className="filter-section">
            <legend>Critic score</legend>
            <div className="range-row">
              <label>
                <span>Min</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={100}
                  aria-label="Critic score min"
                  placeholder={facets?.criticScoreMin !== null && facets?.criticScoreMin !== undefined ? String(facets.criticScoreMin) : ''}
                  value={filters.scoreFrom}
                  onChange={(event) => update({ scoreFrom: event.target.value })}
                />
              </label>
              <label>
                <span>Max</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={100}
                  aria-label="Critic score max"
                  placeholder={facets?.criticScoreMax !== null && facets?.criticScoreMax !== undefined ? String(facets.criticScoreMax) : ''}
                  value={filters.scoreTo}
                  onChange={(event) => update({ scoreTo: event.target.value })}
                />
              </label>
            </div>
          </fieldset>

          <fieldset className="filter-section">
            <legend>Community score</legend>
            <div className="range-row">
              <label>
                <span>Min</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={100}
                  aria-label="Community score min"
                  placeholder={facets?.communityScoreMin !== null && facets?.communityScoreMin !== undefined ? String(facets.communityScoreMin) : ''}
                  value={filters.communityScoreFrom}
                  onChange={(event) => update({ communityScoreFrom: event.target.value })}
                />
              </label>
              <label>
                <span>Max</span>
                <input
                  type="number"
                  inputMode="numeric"
                  min={0}
                  max={100}
                  aria-label="Community score max"
                  placeholder={facets?.communityScoreMax !== null && facets?.communityScoreMax !== undefined ? String(facets.communityScoreMax) : ''}
                  value={filters.communityScoreTo}
                  onChange={(event) => update({ communityScoreTo: event.target.value })}
                />
              </label>
            </div>
          </fieldset>

          <fieldset className="filter-section">
            <legend>Date added</legend>
            <div className="range-row">
              <label>
                <span>From</span>
                <input
                  type="date"
                  aria-label="Date added from"
                  value={filters.addedFrom}
                  onChange={(event) => update({ addedFrom: event.target.value })}
                />
              </label>
              <label>
                <span>To</span>
                <input
                  type="date"
                  aria-label="Date added to"
                  value={filters.addedTo}
                  onChange={(event) => update({ addedTo: event.target.value })}
                />
              </label>
            </div>
          </fieldset>
        </div>
      </aside>
    </div>
  );
}
