import { describe, expect, it } from 'vitest';
import { sanitizeDescription } from './GameDetailDialog';

describe('sanitizeDescription', () => {
  it('removes scripts, event handlers and styles while keeping safe markup', () => {
    const result = sanitizeDescription(
      '<p onclick="evil()">Safe <strong>text</strong></p><script>alert(1)</script><img src="x" onerror="alert(2)" style="color:red"><a href="javascript:alert(3)">link</a>'
    );
    expect(result).toContain('<p>Safe <strong>text</strong></p>');
    expect(result).not.toContain('<script');
    expect(result).not.toContain('onclick');
    expect(result).not.toContain('onerror');
    expect(result).not.toContain('javascript:');
    expect(result).not.toContain('style=');
  });
});
