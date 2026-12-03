import { test } from 'node:test';
import assert from 'node:assert/strict';
import { patchLines } from './patch.mjs';
test('headers, real additions and deletions, and no-newline marker', () => {
  const lines = patchLines('diff --git a/a b/a\n--- a/a\n+++ b/a\n@@ -1,2 +1,2 @@\n same\n-old\n+new\n\\ No newline at end of file');
  assert.deepEqual(lines, [{line:1,kind:'file'},{line:4,kind:'hunk'},{line:6,kind:'removed'},{line:7,kind:'added'}]);
});
test('added/deleted files and content resembling file headers', () => {
  assert.deepEqual(patchLines('@@ -0,0 +1 @@\n+++content\n+++ outside'), [{line:1,kind:'hunk'},{line:2,kind:'added'}]);
  assert.deepEqual(patchLines('@@ -1 +0,0 @@\n---content'), [{line:1,kind:'hunk'},{line:2,kind:'removed'}]);
});
test('binary summary and arbitrary text are not decorated as changes', () => {
  assert.deepEqual(patchLines('Binary files differ\n+not a hunk\n-not a hunk'), []);
});
