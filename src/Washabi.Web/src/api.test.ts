import { describe, expect, it } from 'vitest';
import {
  EMPTY_FILTERS,
  buildGamesQuery,
  countActiveFilters,
  defaultOrderForSort,
  formatDateAdded
} from './api';

describe('api helpers', () => {
  it('builds a query string with repeated facet filters and optional ranges', () => {
    const query = buildGamesQuery({
      search: 'command and CONQUER',
      sort: 'criticScore',
      order: 'desc',
      page: 2,
      pageSize: 60,
      filters: {
        ...EMPTY_FILTERS,
        sources: ['Steam', 'GOG'],
        categories: ['Strategy'],
        statuses: ['Played'],
        yearFrom: '1990',
        scoreTo: '95',
        communityScoreFrom: '85',
        communityScoreTo: '98',
        addedFrom: '2026-01-01'
      }
    });
    const params = new URLSearchParams(query);
    expect(params.get('q')).toBe('command and CONQUER');
    expect(params.get('sort')).toBe('criticScore');
    expect(params.get('order')).toBe('desc');
    expect(params.get('page')).toBe('2');
    expect(params.getAll('source')).toEqual(['Steam', 'GOG']);
    expect(params.getAll('category')).toEqual(['Strategy']);
    expect(params.get('status')).toBe('Played');
    expect(params.has('link')).toBe(false);
    expect(params.get('yearFrom')).toBe('1990');
    expect(params.get('scoreTo')).toBe('95');
    expect(params.get('communityScoreFrom')).toBe('85');
    expect(params.get('communityScoreTo')).toBe('98');
    expect(params.get('addedFrom')).toBe('2026-01-01');
    expect(params.has('yearTo')).toBe(false);
  });

  it('omits a blank search term', () => {
    const params = new URLSearchParams(
      buildGamesQuery({ search: '   ', sort: 'dateAdded', order: 'desc', page: 1, pageSize: 60, filters: EMPTY_FILTERS })
    );
    expect(params.has('q')).toBe(false);
  });

  it('counts active filters and chooses sensible sort directions', () => {
    expect(countActiveFilters(EMPTY_FILTERS)).toBe(0);
    expect(
      countActiveFilters({
        ...EMPTY_FILTERS,
        sources: ['Steam', 'GOG'],
        yearFrom: '1990',
        communityScoreTo: '95',
        addedTo: '2026-01-01'
      })
    ).toBe(5);

    expect(defaultOrderForSort('title')).toBe('asc');
    expect(defaultOrderForSort('dateAdded')).toBe('desc');
    expect(defaultOrderForSort('releaseYear')).toBe('desc');
    expect(defaultOrderForSort('criticScore')).toBe('desc');
    expect(defaultOrderForSort('communityScore')).toBe('desc');
    expect(formatDateAdded('2026-03-01T12:00:00.0000000Z')).toBe('2026-03-01');
    expect(formatDateAdded(null)).toBe('—');
  });
});
