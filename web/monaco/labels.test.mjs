import test from 'node:test';
import assert from 'node:assert/strict';
import { viewerLabels } from './labels.mjs';

test('Arabic labels pass through unchanged without modifying document content', () => {
  const input = { viewer: 'عارض المصدر للقراءة فقط', before: 'قبل · ملف للقراءة فقط', after: 'بعد · ملف للقراءة فقط' };
  assert.deepEqual(viewerLabels(input), input);
});
test('Missing, blank, oversized and non-string labels fall back independently', () => {
  const defaults = viewerLabels();
  assert.deepEqual(viewerLabels({ viewer: ' ', before: {}, after: 'x'.repeat(1001) }), defaults);
  assert.deepEqual(viewerLabels({ before: 'قبل' }), { ...defaults, before: 'قبل' });
});
