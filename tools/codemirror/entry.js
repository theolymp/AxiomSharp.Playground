// The parts of CodeMirror 6 the playground's editor (wwwroot/js/editor.js) uses, exposed as window.CM.
export { EditorState, StateField, StateEffect, Prec, Compartment, Transaction } from '@codemirror/state';
export { EditorView, Decoration, keymap, showTooltip, hoverTooltip, drawSelection, placeholder } from '@codemirror/view';
export { history, historyKeymap, defaultKeymap, indentMore, indentLess, insertNewlineAndIndent, isolateHistory } from '@codemirror/commands';
export { StreamLanguage, syntaxHighlighting, HighlightStyle, bracketMatching, indentUnit, indentOnInput } from '@codemirror/language';
export { csharp } from '@codemirror/legacy-modes/mode/clike';
export { autocompletion, completionKeymap, completionStatus, acceptCompletion, closeCompletion, startCompletion, setSelectedCompletion } from '@codemirror/autocomplete';
export { tags } from '@lezer/highlight';
