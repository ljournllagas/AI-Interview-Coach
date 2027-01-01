import assert from 'node:assert/strict';
import test from 'node:test';

import { renderBank } from './knowledge-check-review.mjs';

test('a review file shows each question with the correct option marked and its source', () => {
  const bank = {
    profileKey: 'p',
    reviewStatus: 'draft',
    questions: [
      {
        id: 'p-001',
        competencyKey: 'c1',
        text: 'Which option?',
        options: ['first option', 'second option', 'third option', 'fourth option'],
        correctIndex: 2,
        explanation: 'Because of this.',
        source: { title: 'Source title', publisher: 'Publisher', url: 'https://example.test/doc' },
      },
    ],
  };

  const text = renderBank(bank, new Map([['c1', 'Collections']]));

  assert.match(text, /p-001/);
  assert.match(text, /Collections/);
  assert.match(text, /\[x\] third option/);
  assert.match(text, /\[ \] first option/);
  assert.match(text, /Because of this\./);
  assert.match(text, /\[Source title\]\(https:\/\/example\.test\/doc\)/);
});
