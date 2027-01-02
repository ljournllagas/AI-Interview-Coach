import assert from 'node:assert/strict';
import test from 'node:test';

import { hasQuote, htmlToText, nearest } from './knowledge-check-quotes.mjs';

test('a quote is found across inline markup, line breaks and typographic marks', () => {
  const text = htmlToText('<p>Exceptions thrown in an <code>async void</code>\n method can&#8217;t be <b>caught</b> outside</p>');

  assert.ok(hasQuote(text, "Exceptions thrown in an async void method can't be caught outside"));
});

test('a changed word, a missing quote and an empty quote are not found', () => {
  const text = htmlToText('<p>Cookies are sent with every request.</p>');

  assert.ok(!hasQuote(text, 'Cookies are sent with some requests.'));
  assert.ok(!hasQuote(text, 'Tokens are sent'));
  assert.ok(!hasQuote(text, '...'));
});

test('text in a script, a style or a comment does not count as page text', () => {
  const text = htmlToText('<script>var a = "hidden words";</script><style>.hidden-words{}</style><!-- hidden words --><p>Shown</p>');

  assert.ok(!hasQuote(text, 'hidden words'));
  assert.ok(hasQuote(text, 'Shown'));
});

test('the nearest sentence shows what the page says now', () => {
  assert.equal(nearest('First one. Bicep syntax is declarative now. Last one.', 'Bicep syntax is declarative and short'), 'Bicep syntax is declarative now.');
});
