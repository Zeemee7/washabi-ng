import { useEffect, useRef, useState } from 'react';
import DOMPurify from 'dompurify';
import type { GameDetail } from '../api';
import { formatDateAdded, formatScore, formatYear } from '../api';

interface GameDetailDialogProps {
  game: GameDetail;
  onClose: () => void;
}

export function sanitizeDescription(html: string): string {
  return DOMPurify.sanitize(html, {
    USE_PROFILES: { html: true },
    FORBID_TAGS: ['style', 'form', 'input', 'button'],
    FORBID_ATTR: ['style']
  });
}

export function GameDetailDialog({ game, onClose }: GameDetailDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [imageFailed, setImageFailed] = useState(false);

  useEffect(() => {
    const dialog = dialogRef.current;
    if (dialog && !dialog.open) {
      dialog.showModal();
    }
  }, []);

  return (
    <dialog
      ref={dialogRef}
      className="game-dialog"
      aria-labelledby="game-dialog-title"
      onCancel={(event) => {
        event.preventDefault();
        onClose();
      }}
      onClick={(event) => {
        if (event.target === dialogRef.current) {
          onClose();
        }
      }}
    >
      <div className="game-dialog-surface">
        <button type="button" className="dialog-close" onClick={onClose} aria-label="Close details">
          ✕
        </button>

        <div className="detail-layout">
          <div className="detail-cover-wrap">
            {imageFailed ? (
              <div className="cover-fallback" aria-hidden="true">
                <img src="/logo.svg" alt="" />
              </div>
            ) : (
              <img
                className="detail-cover"
                src={game.thumbnailUrl}
                alt={`${game.title} cover`}
                onError={() => setImageFailed(true)}
              />
            )}
          </div>

          <div className="detail-content">
            <div className="detail-heading">
              <h2 id="game-dialog-title">{game.title}</h2>
              {game.isExample && <span className="example-badge inline">Example</span>}
            </div>

            <dl className="detail-meta">
              <div>
                <dt>Release year</dt>
                <dd>{formatYear(game.releaseYear)}</dd>
              </div>
              <div>
                <dt>Critic score</dt>
                <dd>{formatScore(game.criticScore)}</dd>
              </div>
              <div>
                <dt>Community score</dt>
                <dd>{formatScore(game.communityScore)}</dd>
              </div>
              <div>
                <dt>Date added</dt>
                <dd>{formatDateAdded(game.dateAdded)}</dd>
              </div>
              <div>
                <dt>Completion status</dt>
                <dd>{game.completionStatus || '—'}</dd>
              </div>
              <div className="detail-meta-wide">
                <dt>Source libraries</dt>
                <dd>
                  {game.sourceLibraries.length > 0
                    ? game.sourceLibraries.map((source) => (
                        <span className="chip" key={source}>
                          {source}
                        </span>
                      ))
                    : '—'}
                </dd>
              </div>
              <div className="detail-meta-wide">
                <dt>Categories</dt>
                <dd>
                  {game.categories.length > 0
                    ? game.categories.map((category) => (
                        <span className="chip" key={category}>
                          {category}
                        </span>
                      ))
                    : '—'}
                </dd>
              </div>
              <div className="detail-meta-wide">
                <dt>Store links</dt>
                <dd>
                  {game.storeLinks.length > 0 ? (
                    <ul className="store-links">
                      {game.storeLinks.map((link, index) => (
                        <li key={`${link.url}-${index}`}>
                          <a href={link.url} target="_blank" rel="noopener noreferrer">
                            {link.name || link.url}
                          </a>
                        </li>
                      ))}
                    </ul>
                  ) : (
                    '—'
                  )}
                </dd>
              </div>
            </dl>

            <section className="detail-description" aria-label="Description">
              <h3>Description</h3>
              {game.description ? (
                <div
                  className="description-html"
                  dangerouslySetInnerHTML={{ __html: sanitizeDescription(game.description) }}
                />
              ) : (
                <p>No description available.</p>
              )}
            </section>
          </div>
        </div>
      </div>
    </dialog>
  );
}
