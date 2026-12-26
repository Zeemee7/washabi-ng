import { useState } from 'react';
import type { GameOverview } from '../api';
import { formatScore, formatYear } from '../api';

interface GameCardProps {
  game: GameOverview;
  onOpen: (id: string) => void;
}

export function GameCard({ game, onOpen }: GameCardProps) {
  const [imageFailed, setImageFailed] = useState(false);

  return (
    <button
      type="button"
      className="game-card"
      onClick={() => onOpen(game.id)}
      aria-label={`${game.title}${game.isExample ? ' (example)' : ''}`}
      data-game-id={game.id}
    >
      {imageFailed ? (
        <div className="cover-fallback" aria-hidden="true">
          <img src="/logo.svg" alt="" />
        </div>
      ) : (
        <img
          className="card-cover"
          src={game.thumbnailUrl}
          alt=""
          loading="lazy"
          onError={() => setImageFailed(true)}
        />
      )}

      {game.isExample && <span className="example-badge">Example</span>}

      <div className="card-overlay">
        <span className="card-title">{game.title}</span>
        <span className="card-meta">
          <span className="card-year">{formatYear(game.releaseYear)}</span>
          <span className="score-group">
            <span className="score-badge critic" title="Critic score">
              ★ {formatScore(game.criticScore)}
            </span>
            <span className="score-badge community" title="Community score">
              ◉ {formatScore(game.communityScore)}
            </span>
          </span>
        </span>
        {game.completionStatus && (
          <span className="card-status">
            <span className="status-pill" title="Completion status">
              {game.completionStatus}
            </span>
          </span>
        )}
        {game.sourceLibraries.length > 0 && (
          <span className="card-sources">
            {game.sourceLibraries.map((source) => (
              <span className="source-pill" key={source}>
                {source}
              </span>
            ))}
          </span>
        )}
      </div>
    </button>
  );
}
