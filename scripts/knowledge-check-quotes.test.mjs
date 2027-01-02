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

test('a match starts and ends at a whole word', () => {
  assert.ok(!hasQuote('You are unable to retry.', 'able to retry'));
  assert.ok(!hasQuote('It takes 15 seconds.', '1.5 seconds'));
  assert.ok(!hasQuote('The server retries.', 'the server retrie'));
});

test('text that a reader does not see does not count as page text', () => {
  const text = htmlToText(`<html><head><title>hidden words</title></head><script>var a = "hidden words";</script>
    <style>.hidden-words{}</style><!-- hidden words --><del>hidden words</del><div data-x="a > hidden words">Shown</div><script>hidden words`);

  assert.ok(!hasQuote(text, 'hidden words'));
  assert.ok(hasQuote(text, 'Shown'));
});

test('a stray quote mark in a tag does not hide the rest of the page', () => {
  const text = htmlToText(`<html lang="en""><p class="a">First.</p><a title='b > c' data-d = "e > f" href="g">Second</a> <p class="h">Third.</p></html>`);

  assert.ok(hasQuote(text, 'First. Second Third.'));
});

test('the text for a browser without JavaScript counts as page text', () => {
  const text = htmlToText('<div><script type="text/template"><p>hidden words</p></script><noscript><p>Shown words</p></noscript></div>');

  assert.ok(hasQuote(text, 'Shown words'));
  assert.ok(!hasQuote(text, 'hidden words'));
});

test('the nearest sentence shows what the page says now', () => {
  assert.equal(nearest('First one. Bicep syntax is declarative now. Last one.', 'Bicep syntax is declarative and short'), 'Bicep syntax is declarative now.');
});
