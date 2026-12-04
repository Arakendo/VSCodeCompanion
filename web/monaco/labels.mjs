const defaults = Object.freeze({ viewer: 'Read-only source viewer', before: 'Before · read-only file', after: 'After · read-only file' });

// Host-owned text is used only as text/accessibility options, never interpreted as HTML.
export function viewerLabels(input) {
  return Object.fromEntries(Object.entries(defaults).map(([key, fallback]) => [key,
    typeof input?.[key] === 'string' && input[key].trim() && input[key].length <= 1000 ? input[key] : fallback
  ]));
}
