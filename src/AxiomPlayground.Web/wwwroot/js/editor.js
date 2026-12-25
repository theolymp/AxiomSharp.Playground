// The code editor of the notebook cells and the formula line, on CodeMirror 6 (lib/codemirror, window.CM).
// Completion, signature help and symbol information come from .NET through `Assist(kind, text, position)`, which
// returns JSON; documentation is inserted as text nodes, formulas between dollar signs are typeset with KaTeX.
// Keys: Ctrl+Space completes, Enter or Tab accepts, Esc closes, Esc then Tab leaves the editor, Shift+Enter runs.
window.axiomEditor = (() => {
  const editors = new WeakMap();

  function build(host, dotnet, options) {
    const { EditorState, EditorView, StateField, StateEffect, Prec, keymap, showTooltip, hoverTooltip, drawSelection, placeholder,
      history, historyKeymap, defaultKeymap, indentMore, indentLess, insertNewlineAndIndent, StreamLanguage, syntaxHighlighting,
      HighlightStyle, bracketMatching, indentUnit, indentOnInput, csharp, tags, autocompletion, completionKeymap, completionStatus,
      acceptCompletion, closeCompletion, startCompletion, setSelectedCompletion } = CM;
    const formula = options.formula;

    const ask = async (kind, text, position) => {
      try {
        const json = await dotnet.invokeMethodAsync('Assist', kind, text, position);
        return json ? JSON.parse(json) : null;
      } catch { return null; } // the page went away or the engine restarted
    };

    // ---- documentation as DOM, never as markup ----
    const node = (tag, cls, text) => {
      const e = document.createElement(tag);
      if (cls) e.className = cls;
      if (text !== undefined) e.textContent = text;
      return e;
    };
    function rich(element, text) {
      (text || '').split('$').forEach((piece, i) => {
        if (i % 2 === 0) { element.append(document.createTextNode(piece)); return; }
        const math = node('span');
        try { katex.render(piece, math, { throwOnError: false }); } catch { math.textContent = piece; }
        element.append(math);
      });
      return element;
    }
    const paragraph = (cls, text) => rich(node('p', cls), text);
    function documentation(doc, into, active) {
      if (!doc) return into;
      if (doc.summary) into.append(paragraph('doc-summary', doc.summary));
      const items = (title, list) => {
        if (!list || !list.length) return;
        const table = node('dl');
        for (const item of list) {
          table.append(node('dt', item.name === active ? 'active' : null, item.name), rich(node('dd'), item.text));
        }
        into.append(node('h4', null, title), table);
      };
      items('Parameters', doc.parameters);
      items('Type parameters', doc.typeParameters);
      if (doc.returns) into.append(node('h4', null, 'Returns'), paragraph(null, doc.returns));
      items('Exceptions', doc.exceptions);
      if (doc.remarks) into.append(node('h4', null, 'Remarks'), paragraph('doc-remarks', doc.remarks));
      return into;
    }

    // ---- completion ----
    async function complete(context) {
      const word = context.matchBefore(/[\p{L}\p{N}_]*/u);
      const previous = context.state.sliceDoc(Math.max(0, word.from - 1), word.from);
      if (!context.explicit && word.from === word.to && (formula || previous !== '.')) return null;
      const reply = await ask('complete', context.state.doc.toString(), context.pos);
      const typed = context.state.sliceDoc(reply?.completion?.from ?? context.pos, context.pos);
      if (context.aborted || !reply || !reply.completion || !reply.completion.items.length) return null;
      return {
        from: reply.completion.from,
        // the list holds the names that match the letters typed so far: longer words narrow it, anything else asks again
        validFor: reply.completion.partial ? undefined : text => text.startsWith(typed) && /^[\p{L}\p{N}_]*$/u.test(text),
        options: reply.completion.items.map(item => ({
          label: item.label,
          type: ({ method: 'method', command: 'keyword', constant: 'constant' })[item.kind] || item.kind,
          detail: item.overloads > 1 ? `+${item.overloads - 1}` : undefined,
          boost: [0, -10, -90, -30][item.rank] ?? 0, // own names, AxiomSharp, rest of .NET, keywords
          item,
          info: () => completionInfo(item),
        })),
      };
    }

    async function completionInfo(item) {
      const box = node('div', 'assist-info');
      if (item.detail) box.append(node('code', 'signature', item.detail));
      let doc = null;
      if (item.docId) doc = (await ask('doc', item.docId, 0))?.doc;
      if (doc) documentation(doc, box);
      else if (item.summary) box.append(paragraph('doc-summary', item.summary));
      return box.childNodes.length ? box : null;
    }

    // a button in each entry for phones: it selects the entry, which shows its documentation, without accepting it
    const infoButton = {
      position: 90,
      render(completion, state) {
        const button = node('button', 'assist-about', 'i');
        button.type = 'button';
        button.tabIndex = -1;
        button.setAttribute('aria-label', `About ${completion.label}`);
        button.addEventListener('pointerdown', e => {
          e.preventDefault();
          e.stopPropagation();
          const entry = button.closest('li');
          const index = entry && entry.id ? Number(entry.id.slice(entry.id.lastIndexOf('-') + 1)) : -1;
          if (index >= 0) view.dispatch({ effects: setSelectedCompletion(index) });
        });
        button.addEventListener('mousedown', e => { e.preventDefault(); e.stopPropagation(); });
        return button;
      },
    };

    // ---- signature help ----
    const setSignature = StateEffect.define();
    const signatureField = StateField.define({
      create: () => null,
      update(value, tr) {
        for (const effect of tr.effects) if (effect.is(setSignature)) return effect.value;
        if (value && tr.docChanged) return { ...value, pos: tr.changes.mapPos(value.pos) };
        return value;
      },
      provide: field => showTooltip.from(field, value => value && {
        pos: value.pos, above: true, create: () => ({ dom: signatureDom(value.help) }),
      }),
    });

    function signatureDom(help) {
      const box = node('div', 'assist-signature');
      box.setAttribute('role', 'status');
      const signature = help.signatures[help.activeSignature];
      const parameter = signature.parameters[signature.activeParameter];
      const line = node('code', 'signature');
      const at = parameter ? signature.label.indexOf(parameter.label) : -1;
      if (at < 0) line.textContent = signature.label;
      else line.append(signature.label.slice(0, at), node('strong', null, parameter.label), signature.label.slice(at + parameter.label.length));
      box.append(line);
      if (help.signatures.length > 1) box.append(node('span', 'overloads', ` ${help.activeSignature + 1} of ${help.signatures.length}`));
      const doc = signature.doc;
      const about = parameter && doc?.parameters?.find(p => p.name === parameter.name);
      if (about?.text) box.append(paragraph('doc-summary', about.text));
      else if (doc?.summary) box.append(paragraph('doc-summary', doc.summary));
      return box;
    }

    let timer = 0;
    let wanted = false; // signature help follows the cursor once a call was opened
    function refreshSignature(update) {
      if (!update.docChanged && !update.selectionSet) return;
      const state = update.state;
      const typed = update.docChanged ? state.sliceDoc(Math.max(0, state.selection.main.head - 1), state.selection.main.head) : '';
      const opened = typed === '(' || typed === ',';
      if (opened || (formula && update.docChanged)) wanted = true;
      if (!wanted) return;
      clearTimeout(timer);
      timer = setTimeout(async () => {
        const doc = view.state.doc, position = view.state.selection.main.head;
        const reply = await ask('signature', doc.toString(), position);
        if (view.state.doc !== doc || view.state.selection.main.head !== position) return; // stale
        const help = reply?.signatures;
        if (!help) wanted = false;
        if (help || view.state.field(signatureField))
          view.dispatch({ effects: setSignature.of(help ? { pos: position, help } : null) });
      }, opened ? 0 : 150);
    }

    // ---- symbol information: hover, shift-click and the button below the editor ----
    const setInfo = StateEffect.define();
    const infoDom = info => {
      const box = node('div', 'assist-info');
      box.setAttribute('role', 'status');
      box.append(node('code', 'signature', info.signature));
      if (info.overloads > 1) box.append(node('span', 'overloads', ` +${info.overloads - 1} overloads`));
      documentation(info.doc, box);
      return box;
    };
    async function infoAt(position) {
      const doc = view.state.doc;
      const reply = await ask('info', doc.toString(), position);
      const info = view.state.doc === doc ? reply?.info : null;
      return info && { pos: info.from, end: info.to, above: false, create: () => ({ dom: infoDom(info) }) };
    }
    const infoField = StateField.define({
      create: () => null,
      update(value, tr) {
        for (const effect of tr.effects) if (effect.is(setInfo)) return effect.value;
        return tr.docChanged || tr.selection ? null : value;
      },
      provide: field => showTooltip.from(field),
    });
    async function explain(position) {
      const tooltip = await infoAt(position);
      const nothing = { pos: position, above: false, create: () => ({ dom: node('div', 'assist-info', 'Nothing to explain here.') }) };
      view.dispatch({ effects: setInfo.of(tooltip || nothing) });
    }

    const run = () => { dotnet.invokeMethodAsync('RunFromEditor'); return true; };
    const escape = () => {
      clearTimeout(timer);
      wanted = false;
      const open = view.state.field(signatureField) || view.state.field(infoField);
      if (open) view.dispatch({ effects: [setSignature.of(null), setInfo.of(null)] });
      return closeCompletion(view) || !!open;
    };

    const colours = HighlightStyle.define([
      { tag: tags.keyword, class: 'tk-k' }, { tag: [tags.typeName, tags.className], class: 'tk-t' },
      { tag: tags.string, class: 'tk-s' }, { tag: tags.number, class: 'tk-n' }, { tag: tags.comment, class: 'tk-c' },
    ]);

    const extensions = [
      Prec.highest(keymap.of([
        { key: 'Shift-Enter', run }, { key: 'Mod-Enter', run },
        { key: 'Escape', run: escape },
        { key: 'Ctrl-Space', run: startCompletion },
      ])),
      history(),
      drawSelection(),
      bracketMatching(),
      autocompletion({ override: [complete], activateOnTypingDelay: 150, selectOnOpen: !formula, icons: false,
        defaultKeymap: false, addToOptions: [infoButton], maxRenderedOptions: 200 }),
      Prec.high(keymap.of(completionKeymap)),
      signatureField,
      infoField,
      hoverTooltip((_, position) => infoAt(position), { hoverTime: 500 }),
      EditorView.updateListener.of(update => {
        if (update.docChanged && !options.silent) dotnet.invokeMethodAsync('Changed', update.state.doc.toString());
        refreshSignature(update);
      }),
      EditorView.domEventHandlers({
        mousedown(event) {
          if (!event.shiftKey || event.button !== 0) return false;
          const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
          if (position === null || !view.state.wordAt(position)) return false; // otherwise it extends the selection
          event.preventDefault();
          explain(position);
          return true;
        },
        blur() { clearTimeout(timer); wanted = false; setTimeout(() => editors.has(host) && view.dispatch({ effects: setSignature.of(null) })); },
      }),
      EditorView.contentAttributes.of({ 'aria-label': options.label, spellcheck: 'false', autocapitalize: 'none', autocorrect: 'off' }),
    ];
    if (formula) {
      extensions.push(
        EditorState.transactionFilter.of(tr => tr.newDoc.lines > 1 ? [] : tr),
        keymap.of([{ key: 'Enter', run }, { key: 'Tab', run: acceptCompletion }, ...historyKeymap, ...defaultKeymap]),
        placeholder(options.placeholder || ''),
        EditorView.contentAttributes.of({ enterkeyhint: 'go' }));
    } else {
      extensions.push(
        StreamLanguage.define(csharp),
        syntaxHighlighting(colours),
        indentUnit.of('    '),
        indentOnInput(),
        keymap.of([
          { key: 'Tab', run: v => completionStatus(v.state) === 'active' && acceptCompletion(v) || (v.state.selection.main.empty
              ? (v.dispatch(v.state.replaceSelection('    ')), true) : indentMore(v)), shift: indentLess },
          { key: 'Enter', run: insertNewlineAndIndent },
          ...historyKeymap, ...defaultKeymap,
        ]));
    }

    const view = new EditorView({ parent: host, state: EditorState.create({ doc: options.value, extensions }) });
    return { view, options, explain: () => explain(view.state.selection.main.head) };
  }

  return {
    create(host, dotnet, options) {
      if (host && !editors.has(host)) editors.set(host, build(host, dotnet, { ...options }));
    },
    // a change from the page (an example, a shared link, a symbol name) as a transaction
    set(host, value) {
      const editor = editors.get(host);
      if (!editor || editor.view.state.doc.toString() === value) return;
      editor.options.silent = true;
      editor.view.dispatch({ changes: { from: 0, to: editor.view.state.doc.length, insert: value }, selection: { anchor: value.length } });
      editor.options.silent = false;
    },
    explain(host) {
      const editor = editors.get(host);
      if (!editor) return;
      editor.view.focus();
      editor.explain();
    },
    destroy(host) {
      editors.get(host)?.view.destroy();
      editors.delete(host);
    },
  };
})();
