// The code editor of the notebook cells and the formula line, on CodeMirror 6 (lib/codemirror, window.CM).
// Completion, signature help and symbol information come from .NET through `Assist(kind, text, position)`, which
// returns JSON; documentation is inserted as text nodes, formulas between dollar signs are typeset with KaTeX.
// Keys: Ctrl+Space completes, Enter or Tab accepts, Esc closes, Esc then Tab leaves the editor, Shift+Enter runs.
window.axiomEditor = (() => {
  const editors = new WeakMap();
  let preloaded = false; // the documentation is asked for once, when an editor first gets the focus

  function build(host, dotnet, options) {
    const { EditorState, EditorView, StateField, StateEffect, Prec, keymap, showTooltip, hoverTooltip, drawSelection, placeholder,
      history, historyKeymap, defaultKeymap, indentMore, indentLess, insertNewlineAndIndent, StreamLanguage, syntaxHighlighting,
      HighlightStyle, bracketMatching, indentUnit, indentOnInput, csharp, tags, autocompletion, completionKeymap, completionStatus,
      acceptCompletion, closeCompletion, startCompletion, setSelectedCompletion, Compartment, Decoration, Transaction, isolateHistory } = CM;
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
      if (doc.remarks) {
        const more = node('details');
        more.append(node('summary', null, 'More'), paragraph('doc-remarks', doc.remarks));
        into.append(more);
      }
      return into;
    }

    // library code shown in a card, in the colours of the editor
    function coloured(code) {
      const pre = node('pre', 'example-code', code);
      ask('colors', code, 1).then(reply => {
        if (!reply?.colors) return;
        let at = 0;
        pre.textContent = '';
        for (const s of reply.colors) {
          if (!s.class || s.from < at) continue;
          pre.append(code.slice(at, s.from), node('span', 'tk-' + s.class, code.slice(s.from, s.to)));
          at = s.to;
        }
        pre.append(code.slice(at));
      });
      return pre;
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
      if (doc) {
        documentation(doc, box);
        if (doc.example) box.append(node('h4', null, 'Example'), coloured(doc.example));
      } else if (item.summary) box.append(paragraph('doc-summary', item.summary));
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
    const action = (label, run, cls = 'card-button') => {
      const button = node('button', cls, label);
      button.type = 'button';
      button.addEventListener('click', e => { e.preventDefault(); run(button); });
      return button;
    };
    const signatureLine = (parts, text) => {
      const code = node('code', 'signature');
      if (!parts) code.textContent = text;
      else for (const part of parts) code.append(part.style ? node('span', part.style, part.text) : document.createTextNode(part.text));
      return code;
    };
    // code goes on a line of its own below the line it was asked for; the formula line takes it as its new text
    function insert(code, position) {
      const at = formula ? { from: 0, to: view.state.doc.length } : { from: view.state.doc.lineAt(Math.min(position, view.state.doc.length)).to };
      const text = formula ? code : '\n' + code;
      view.dispatch({ changes: { ...at, insert: text }, selection: { anchor: at.from + text.length }, scrollIntoView: true });
      view.focus();
    }
    function tryIt(code) {
      if (!formula) { dotnet.invokeMethodAsync('TryExample', code); return; }
      insert(code, 0);
      run();
    }
    function value(info) {
      const box = node('div', 'card-value');
      box.append(node('h4', null, 'Value of the cells above'));
      const shown = node('div', 'card-math');
      if (info.value.latex) {
        try { katex.render(info.value.latex, shown, { throwOnError: false, displayMode: true }); }
        catch { shown.textContent = info.value.text; }
      } else shown.textContent = info.value.text;
      box.append(shown);
      if (info.value.plot) {
        // as an image: markup from a value never becomes part of the page
        const plot = node('img', 'card-plot');
        plot.alt = `Plot of ${info.name} from -5 to 5`;
        plot.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(info.value.plot);
        box.append(plot);
      }
      return box;
    }
    async function members(info, button, box, position) {
      button.disabled = true;
      const reply = await ask('members', view.state.doc.toString(), position);
      const groups = reply?.members;
      if (!groups?.length) { button.textContent = 'Nothing documented to list'; return; }
      button.remove();
      for (const group of groups) {
        const list = node('dl', 'card-members');
        for (const item of group.items) {
          const name = node('dt');
          name.append(action(item.name, () => insert(item.insert, position), 'card-member'));
          list.append(name, rich(node('dd'), item.summary));
        }
        box.append(node('h4', null, group.title), list);
      }
    }
    function infoDom(info, position) {
      const box = node('div', 'assist-info assist-card');
      box.setAttribute('role', 'status');
      const variants = info.variants?.length ? info.variants : [{ doc: info.doc, example: info.doc?.example }];
      let shown = 0;
      const body = node('div');
      const draw = () => {
        const variant = variants[shown];
        body.replaceChildren(signatureLine(variant.parts, info.signature));
        if (variants.length > 1) {
          const pager = node('div', 'card-pager');
          const step = by => () => { shown = (shown + by + variants.length) % variants.length; draw(); };
          const previous = action('‹', step(-1)), next = action('›', step(1));
          previous.setAttribute('aria-label', 'Previous overload');
          next.setAttribute('aria-label', 'Next overload');
          const count = Math.max(info.overloads, variants.length);
          pager.append(previous, node('span', 'overloads', `overload ${shown + 1} of ${count}`), next);
          body.append(pager);
        }
        const words = window.axiomAbbreviations?.explain(info.signature ?? '');
        if (words) body.append(node('p', 'card-words', words));
        if (shown === 0 && info.value) body.append(value(info));
        documentation(variant.doc, body);
        if (variant.example) {
          const actions = node('div', 'card-actions');
          actions.append(action('Insert', () => insert(variant.example, position)), action('Try it', () => tryIt(variant.example)));
          body.append(node('h4', null, 'Example'), coloured(variant.example), actions);
        }
        if (variant.url) {
          const link = node('a', 'card-link', 'Documentation page');
          link.href = variant.url;
          link.target = '_blank';
          link.rel = 'noreferrer';
          body.append(link);
        }
        if (variant.more) {
          const link = node('a', 'card-link', 'More examples with this function');
          link.href = variant.more;
          body.append(link);
        }
      };
      draw();
      box.append(body);
      if (info.hasMembers) {
        const list = node('div');
        list.append(action('What can I do with this?', button => members(info, button, list, position), 'card-button wide'));
        box.append(list);
      }
      return box;
    }
    let cache = { doc: null, replies: new Map() };
    async function infoAt(position) {
      const doc = view.state.doc;
      if (cache.doc !== doc) cache = { doc, replies: new Map() };
      const key = view.state.wordAt(position)?.from ?? position;
      let info = cache.replies.get(key);
      if (info === undefined) {
        info = (await ask('info', doc.toString(), position))?.info;
        if (view.state.doc !== doc) return null;
        if (info) cache.replies.set(key, info); // an empty answer may only mean the engine was busy
      }
      if (!info) return null;
      // the card keeps off the line with the cursor, but not at the price of lying over the page header
      const above = view.state.doc.lineAt(view.state.selection.main.head).number > view.state.doc.lineAt(info.from).number
        && roomAbove(info.from);
      return { pos: info.from, end: info.to, above, create: () => ({ dom: infoDom(info, position) }) };
    }
    // whether the largest card fits between the page header and the word, or there is even less room below it
    function roomAbove(position) {
      const word = view.coordsAtPos(position);
      if (!word) return true;
      const header = document.querySelector('header.top')?.getBoundingClientRect().bottom ?? 0;
      const over = word.top - Math.max(0, header);
      return over >= Math.min(384, innerHeight / 2) || over > innerHeight - word.bottom;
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

    // ---- colours by meaning ----
    // The tokenizer colours as you type; the engine's answer, asked for after a pause, lies over it. Its marks move with
    // the text until the next answer, so nothing flickers.
    const setColours = StateEffect.define();
    const colourField = StateField.define({
      create: () => Decoration.none,
      update(value, tr) {
        for (const effect of tr.effects) if (effect.is(setColours)) return effect.value;
        return tr.docChanged ? value.map(tr.changes) : value;
      },
      provide: field => EditorView.decorations.from(field),
    });
    let colouring = 0;
    function recolour(delay, tries = 20) {
      clearTimeout(colouring);
      colouring = setTimeout(async () => {
        if (!editors.has(host)) return;
        const doc = view.state.doc;
        const spans = (await ask('colors', doc.toString(), 0))?.colors;
        if (view.state.doc !== doc || !editors.has(host)) return;
        if (!spans) { if (tries > 0) recolour(1500, tries - 1); return; } // the engine was busy
        const marks = spans.filter(s => s.to > s.from && s.to <= doc.length).map(s => Decoration.mark({
          class: [s.class && 'sem tk-' + s.class, s.card && 'tk-card'].filter(Boolean).join(' '),
        }).range(s.from, s.to));
        view.dispatch({ effects: setColours.of(Decoration.set(marks, true)) });
      }, delay);
    }

    // ---- scrubbing: a number is dragged sideways and the cell follows ----
    // The engine says what a number is and what comes a step further (NumberScrub); here are only the gestures. At most one
    // run is under way; what changed meanwhile is run once more, with the latest value.
    let scrubRunning = false, scrubDirty = false;
    async function rerun() {
      scrubDirty = true;
      if (scrubRunning) return;
      scrubRunning = true;
      try {
        while (scrubDirty && editors.has(host)) {
          scrubDirty = false;
          await dotnet.invokeMethodAsync('ScrubRun');
        }
      } finally { scrubRunning = false; }
    }
    const numberAt = position => dotnet.invokeMethod('NumberAt', view.state.doc.toString(), position);
    // the number under a point of the screen, only when the point is on its digits
    function numberUnder(x, y) {
      const position = view.posAtCoords({ x, y });
      if (position === null || !/[0-9.]/.test(view.state.sliceDoc(Math.max(0, position - 1), position + 1))) return null;
      const number = numberAt(position);
      const from = number && view.coordsAtPos(number.from, 1);
      const to = number && view.coordsAtPos(number.to, -1);
      if (!from || y < from.top || y > from.bottom || x < from.left || (to.top === from.top && x > to.right)) return null;
      return { ...number, position };
    }
    // a scrub replaces the same range again and again; all changes of one scrub are one step of undo
    function scrubber(number) {
      const time = Date.now();
      let shown = number.text, steps = 0, changed = false;
      return {
        to(next) {
          if (next === steps || view.state.sliceDoc(number.from, number.from + shown.length) !== shown) return;
          steps = next;
          const text = dotnet.invokeMethod('StepNumber', number.text, steps, number.signed);
          if (text === shown) return;
          const annotations = [Transaction.time.of(time)];
          if (!changed) annotations.push(isolateHistory.of('before'));
          view.dispatch({ changes: { from: number.from, to: number.from + shown.length, insert: text }, annotations });
          shown = text;
          changed = true;
          rerun();
        },
        end() { if (changed) view.dispatch({ annotations: isolateHistory.of('after') }); },
      };
    }
    const pixelsPerStep = 6;
    function mouseScrub(event) {
      if (event.button !== 0 || event.detail !== 1 || event.shiftKey || event.altKey || event.ctrlKey || event.metaKey) return false;
      const number = numberUnder(event.clientX, event.clientY);
      if (!number) return false;
      event.preventDefault();
      view.focus();
      view.dispatch({ selection: { anchor: number.position } }); // a plain click still sets the cursor
      let drag = null;
      const move = e => {
        const dx = e.clientX - event.clientX;
        if (!drag && Math.abs(dx) < 4) return;
        if (!drag) { drag = scrubber(number); document.body.classList.add('scrubbing'); }
        drag.to(Math.round(dx / pixelsPerStep));
      };
      const up = () => {
        removeEventListener('mousemove', move);
        removeEventListener('mouseup', up);
        document.body.classList.remove('scrubbing');
        drag?.end();
      };
      addEventListener('mousemove', move);
      addEventListener('mouseup', up);
      return true;
    }
    // by touch a long press picks the number up; a swipe without it still scrolls
    let touch = null, scrubbed = false;
    function touchStart(event) {
      scrubbed = false;
      if (event.touches.length !== 1) return;
      const { clientX: x, clientY: y } = event.touches[0];
      const number = numberUnder(x, y);
      if (!number) return;
      touch = { x, y, drag: null };
      touch.timer = setTimeout(() => {
        touch.drag = scrubber(number);
        scrubbed = true;
        view.contentDOM.blur(); // no keyboard over the result
        document.body.classList.add('scrubbing');
        navigator.vibrate?.(15);
      }, 450);
    }
    function touchMove(event) {
      if (!touch) return;
      const { clientX: x, clientY: y } = event.touches[0];
      if (touch.drag) {
        event.preventDefault();
        touch.drag.to(Math.round((x - touch.x) / pixelsPerStep));
      } else if (Math.hypot(x - touch.x, y - touch.y) > 8) touchEnd();
    }
    function touchEnd(event) {
      if (!touch) return;
      clearTimeout(touch.timer);
      if (touch.drag) {
        event?.preventDefault(); // no click after it
        touch.drag.end();
        document.body.classList.remove('scrubbing');
      }
      touch = null;
    }
    // Alt with an arrow key steps the number at the cursor
    const nudge = by => () => {
      const number = numberAt(view.state.selection.main.head);
      if (!number) return false;
      const drag = scrubber(number);
      drag.to(by);
      drag.end();
      return true;
    };

    const run = () => { dotnet.invokeMethodAsync('RunFromEditor'); return true; };
    const escape = () => {
      clearTimeout(timer);
      wanted = false;
      const hovering = !!view.dom.querySelector('.assist-card');
      const open = view.state.field(signatureField) || view.state.field(infoField) || hovering;
      if (open) view.dispatch({ effects: [setSignature.of(null), setInfo.of(null)] });
      // a new hover extension starts closed
      if (hovering) view.dispatch({ effects: hover.reconfigure(hovers()) });
      return closeCompletion(view) || !!open;
    };

    const colours = HighlightStyle.define([
      { tag: tags.keyword, class: 'tk-k' }, { tag: [tags.typeName, tags.className], class: 'tk-t' },
      { tag: tags.string, class: 'tk-s' }, { tag: tags.number, class: 'tk-n' }, { tag: tags.comment, class: 'tk-c' },
    ]);

    const hover = new Compartment();
    const hovers = () => hoverTooltip((_, position) => infoAt(position), { hoverTime: 250 });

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
      colourField,
      hover.of(hovers()),
      EditorView.updateListener.of(update => {
        if (update.docChanged && !options.silent) dotnet.invokeMethodAsync('Changed', update.state.doc.toString());
        refreshSignature(update);
        if (update.docChanged) recolour(300);
      }),
      EditorView.domEventHandlers({
        mousedown(event) {
          if (!formula && mouseScrub(event)) return true;
          if (!event.shiftKey || event.button !== 0) return false;
          const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
          if (position === null || !view.state.wordAt(position)) return false; // otherwise it extends the selection
          event.preventDefault();
          explain(position);
          return true;
        },
        focus() {
          recolour(0); // cells above may have run since
          if (formula || preloaded) return false;
          preloaded = true;
          ask('doc', '', 0);
          return false;
        },
        // a tap on a word describes it, as hovering does with a mouse
        pointerup(event) {
          if (event.pointerType !== 'touch' || scrubbed) return false;
          const position = view.posAtCoords({ x: event.clientX, y: event.clientY });
          const word = position === null ? null : view.state.wordAt(position);
          if (word) setTimeout(() => editors.has(host) && explain(position), 350);
          return false;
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
        Prec.highest(keymap.of([{ key: 'Alt-ArrowLeft', run: nudge(-1) }, { key: 'Alt-ArrowRight', run: nudge(1) }])),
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
    recolour(200);
    if (!formula) {
      view.dom.addEventListener('touchstart', touchStart, { passive: true });
      view.dom.addEventListener('touchmove', touchMove, { passive: false });
      view.dom.addEventListener('touchend', touchEnd);
      view.dom.addEventListener('touchcancel', touchEnd);
      view.dom.addEventListener('contextmenu', e => { if (touch) e.preventDefault(); });
    }
    // Escape also closes a card that was opened by hovering while the editor has no focus
    const onKey = e => { if (e.key === 'Escape' && !view.hasFocus && view.dom.querySelector('.assist-card')) escape(); };
    document.addEventListener('keydown', onKey);

    return { view, options, dispose: () => document.removeEventListener('keydown', onKey), explain: () => explain(view.state.selection.main.head) };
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
      editors.get(host)?.dispose();
      editors.get(host)?.view.destroy();
      editors.delete(host);
    },
  };
})();
