// Classify only lines inside a real hunk. Headers and binary summaries aren't changes.
export function patchLines(text) {
  const result = []; let oldRemaining = 0, newRemaining = 0;
  for (const [index, line] of text.split('\n').entries()) {
    const hunk = /^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@/.exec(line);
    if (hunk) {
      oldRemaining = Number(hunk[2] ?? 1); newRemaining = Number(hunk[4] ?? 1);
      result.push({ line: index + 1, kind: 'hunk' });
    } else if (line.startsWith('diff --git ')) {
      oldRemaining = newRemaining = 0;
      result.push({ line: index + 1, kind: 'file' });
    } else if (line.startsWith('+') && newRemaining > 0) {
      newRemaining--; result.push({ line: index + 1, kind: 'added' });
    } else if (line.startsWith('-') && oldRemaining > 0) {
      oldRemaining--; result.push({ line: index + 1, kind: 'removed' });
    } else if (line.startsWith(' ')) {
      oldRemaining = Math.max(0, oldRemaining - 1); newRemaining = Math.max(0, newRemaining - 1);
    }
  }
  return result;
}
