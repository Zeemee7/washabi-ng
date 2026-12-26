import { cleanup, fireEvent, render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { GameCard } from './GameCard';

afterEach(cleanup);

describe('GameCard', () => {
  it('shows title, year, critic and community scores, completion status and sources without description', () => {
    const onOpen = vi.fn();
    render(
      <GameCard
        game={{
          id: 'game-1',
          title: 'Command & Conquer',
          thumbnailUrl: '/api/games/game-1/thumbnail',
          releaseYear: 1995,
          criticScore: 90,
          communityScore: 88,
          completionStatus: 'Played',
          sourceLibraries: ['Steam', 'GOG'],
          isExample: false
        }}
        onOpen={onOpen}
      />
    );

    const card = screen.getByRole('button', { name: 'Command & Conquer' });
    expect(card.querySelector('.card-overlay')?.textContent).toContain('Command & Conquer');
    expect(card.textContent).toContain('1995');
    expect(card.querySelector('.score-badge.critic')?.textContent).toContain('90');
    expect(card.querySelector('.score-badge.community')?.textContent).toContain('88');
    expect(card.querySelector('.status-pill')?.textContent).toContain('Played');
    expect(card.textContent).toContain('Steam');
    expect(card.textContent).toContain('GOG');
    expect(card.textContent).not.toContain('description');

    fireEvent.click(card);
    expect(onOpen).toHaveBeenCalledWith('game-1');
  });

  it('marks example games clearly', () => {
    render(
      <GameCard
        game={{
          id: 'example-doom',
          title: 'Doom',
          thumbnailUrl: '/api/games/example-doom/thumbnail',
          releaseYear: 1993,
          criticScore: 87,
          communityScore: 92,
          completionStatus: 'Played',
          sourceLibraries: ['Steam'],
          isExample: true
        }}
        onOpen={() => undefined}
      />
    );

    expect(screen.getByRole('button', { name: 'Doom (example)' })).toBeTruthy();
    expect(screen.getByText('Example')).toBeTruthy();
  });
});
