import * as monaco from 'monaco-editor/editor/editor.api.js';
import 'monaco-editor/basic-languages/monaco.contribution.js';
import { patchLines } from './patch.mjs';
import { viewerLabels } from './labels.mjs';
const workerUrl = URL.createObjectURL(new Blob([WORKER_SOURCE], { type: 'text/javascript' }));
globalThis.MonacoEnvironment = { getWorker: () => new Worker(workerUrl) };
monaco.editor.defineTheme('companion', { base:'vs-dark', inherit:true, rules:[], colors:{'editor.background':'#17191d','editorLineNumber.foreground':'#8b90a2','editor.selectionBackground':'#454b7a','editorGutter.background':'#17191d','diffEditor.insertedLineBackground':'#163c2b88','diffEditor.removedLineBackground':'#56273088','diffEditor.insertedTextBackground':'#29865877','diffEditor.removedTextBackground':'#b3405077'} });
const options = {
  theme:'companion', readOnly:true, domReadOnly:true, automaticLayout:true, fontSize:13,
  fontFamily:'Consolas, monospace', minimap:{enabled:false}, contextmenu:false, links:false,
  lineNumbers:'on', glyphMargin:false, scrollBeyondLastLine:false, renderLineHighlight:'none',
  folding:false, occurrencesHighlight:'off', selectionHighlight:false, accessibilitySupport:'on'
};
let editor = monaco.editor.create(document.getElementById('editor'), options), isDiff = false;
const resize = new ResizeObserver(() => { if(isDiff) editor.updateOptions({renderSideBySide:document.getElementById('editor').clientWidth >= 700, compactMode:document.getElementById('editor').clientWidth < 700}); });
resize.observe(document.getElementById('editor'));
let original, model, decorations = editor.createDecorationsCollection(), hunks = [];
window.companion = {
  setLabels: ({labels, language}) => {
    const localized = viewerLabels(labels);
    document.documentElement.lang = language === 'ar' ? 'ar' : 'en';
    document.getElementById('editor').setAttribute('aria-label', localized.viewer);
    editor.updateOptions(isDiff ? {originalAriaLabel: localized.before, modifiedAriaLabel: localized.after} : {ariaLabel: localized.viewer});
  },
  setDocument: ({text, name, patch, diff = false, before, after, labels, language: uiLanguage}) => {
    const localized = viewerLabels(labels);
    document.documentElement.lang = uiLanguage === 'ar' ? 'ar' : 'en';
    document.documentElement.dir = 'ltr';
    document.getElementById('editor').setAttribute('aria-label', localized.viewer);
    editor.setModel(null); model?.dispose(); original?.dispose(); model = original = undefined;
    if (diff !== isDiff) {
      editor.dispose(); isDiff = diff;
      editor = diff ? monaco.editor.createDiffEditor(document.getElementById('editor'), {
        ...options, originalEditable:false, compactMode:document.getElementById('editor').clientWidth < 700, renderSideBySide:document.getElementById('editor').clientWidth >= 700, useInlineViewWhenSpaceIsLimited:false,
        renderSideBySideInlineBreakpoint:700, renderMarginRevertIcon:false, renderGutterMenu:false,
        renderIndicators:true, ignoreTrimWhitespace:false, enableSplitViewResizing:true, maxComputationTime:3000,
        originalAriaLabel:localized.before, modifiedAriaLabel:localized.after
      }) : monaco.editor.create(document.getElementById('editor'), options);
      decorations = diff ? null : editor.createDecorationsCollection();
    }
    editor.updateOptions(diff ? { originalAriaLabel:localized.before, modifiedAriaLabel:localized.after } : { ariaLabel:localized.viewer });
    const language = patch ? 'plaintext' : /\.(csproj|props|targets|axaml|xaml)$/i.test(name) ? 'xml' : (monaco.languages.getLanguages().find(l => l.extensions?.some(e => name.toLowerCase().endsWith(e)))?.id ?? 'plaintext');
    if (diff) {
      original = monaco.editor.createModel(before, language);
      model = monaco.editor.createModel(after, language);
      editor.setModel({original, modified:model}); return;
    }
    model = monaco.editor.createModel(text, language);
    editor.setModel(model);
    const lines = patch ? patchLines(text) : [];
    hunks = lines.filter(l => l.kind === 'hunk').map(l => l.line);
    decorations.set(lines.map(l => ({ range:new monaco.Range(l.line,1,l.line,1), options:{isWholeLine:true,className:l.kind+'-line',linesDecorationsClassName:l.kind+'-bar',overviewRuler:l.kind==='added'||l.kind==='removed'?{color:l.kind==='added'?'#71dfb0':'#ff909b',position:monaco.editor.OverviewRulerLane.Full}:undefined} })));
  },
  move: direction => {
    if(isDiff){editor.goToDiff(direction > 0 ? 'next' : 'previous');return;}
    const current = editor.getPosition()?.lineNumber ?? 0;
    const line = direction > 0 ? hunks.find(l=>l>current) ?? hunks[0] : hunks.findLast(l=>l<current) ?? hunks.at(-1);
    if(line){ editor.setPosition({lineNumber:line,column:1}); editor.revealLineInCenter(line); editor.focus(); }
  }
};
window.addEventListener('pagehide',()=>{resize.disconnect();original?.dispose();model?.dispose();editor.dispose();URL.revokeObjectURL(workerUrl);});
window.invokeCSharpAction?.('ready');
