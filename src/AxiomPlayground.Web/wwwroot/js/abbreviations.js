// Says what an abbreviation stands for on hover, keyboard focus or tap. The words and the lookup are those of the
// documentation (lib/abbreviations, copied from docs/template/public of AxiomSharp).
// Blazor owns the elements of the page, so nothing is inserted into them: the words are underlined through the
// highlights of the browser, and the pointer finds them by its position in the text.
(async () => {
  const [{ meaning, explain }, list] = await Promise.all([
    import(new URL(axiomUrl('lib/abbreviations/abbreviations.js'), document.baseURI).href),
    fetch(axiomUrl('lib/abbreviations/abbreviations.json')).then(reply => reply.ok ? reply.json() : Promise.reject(new Error(`abbreviations: ${reply.status}`)))
  ]);
  window.axiomAbbreviations = { explain: text => explain(text, list) };

  const skipped = 'pre, code, script, style, svg, textarea, input, select, .cm-editor, .katex, #abbreviation-tip';
  const named = 'code, h1, h2, h3, h4, .title';
  const pattern = /(?<![\w\\])[A-Z][A-Z0-9]+s?(?!\w)/g;
  let words = new WeakMap(); // text node -> its abbreviations as { from, to, full }

  function scan() {
    words = new WeakMap();
    const ranges = [];
    const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
    while (walker.nextNode()) {
      const text = walker.currentNode;
      const found = [];
      for (const match of text.data.matchAll(pattern)) {
        const full = meaning(match[0], list);
        if (full) found.push({ from: match.index, to: match.index + match[0].length, full });
      }
      if (!found.length || text.parentElement.closest(skipped)) continue;
      words.set(text, found);
      for (const { from, to } of found) ranges.push(new StaticRange({ startContainer: text, startOffset: from, endContainer: text, endOffset: to }));
    }
    if (window.Highlight && CSS.highlights) CSS.highlights.set('abbreviation', new Highlight(...ranges));
  }
  let waiting = 0;
  new MutationObserver(changes => {
    if (waiting || changes.every(change => (change.target.parentElement ?? change.target).closest?.(skipped))) return;
    waiting = setTimeout(() => { waiting = 0; scan(); }, 300);
  }).observe(document.body, { childList: true, characterData: true, subtree: true });

  const tip = document.createElement('div');
  tip.id = 'abbreviation-tip';
  tip.setAttribute('role', 'tooltip');
  tip.hidden = true;
  document.body.append(tip);
  let described = null;

  function hide() {
    tip.hidden = true;
    described?.removeAttribute('aria-describedby');
    described = null;
  }
  function show(text, box) {
    if (tip.hidden || tip.textContent !== text) {
      tip.textContent = text;
      tip.hidden = false;
    }
    // an open dialog lies above everything else, so the tip has to be inside it
    const home = document.querySelector('dialog[open]') ?? document.body;
    if (tip.parentElement !== home) home.append(tip);
    const above = box.top - tip.offsetHeight - 6;
    tip.style.left = `${Math.max(8, Math.min(box.left, document.documentElement.clientWidth - tip.offsetWidth - 8))}px`;
    tip.style.top = `${above >= 8 ? above : box.bottom + 6}px`;
  }
  const inside = (box, x, y) => x >= box.left && x <= box.right && y >= box.top && y <= box.bottom;

  function at(target, x, y) {
    if (!(target instanceof Element) || target.closest('.cm-content')) return hide();
    const caret = document.caretPositionFromPoint?.(x, y);
    const range = caret ? null : document.caretRangeFromPoint?.(x, y);
    const node = caret?.offsetNode ?? range?.startContainer;
    const offset = caret?.offset ?? range?.startOffset;
    const word = words.get(node)?.find(entry => offset >= entry.from && offset <= entry.to);
    if (word && word.to <= node.data.length) {
      const place = document.createRange();
      place.setStart(node, word.from);
      place.setEnd(node, word.to);
      const box = [...place.getClientRects()].find(part => inside(part, x, y));
      if (box) return show(word.full, box);
    }
    const name = target.closest(named);
    const text = name && !name.closest('pre') && name.textContent.length <= 120 ? explain(name.textContent, list) : '';
    if (text) show(text, name.getClientRects()[0] ?? name.getBoundingClientRect());
    else hide();
  }

  const placeOf = target => (target.querySelector('.title') ?? target).getBoundingClientRect();
  let frame = 0;
  document.addEventListener('pointermove', event => {
    if (event.pointerType !== 'mouse' || event.buttons || frame) return;
    frame = requestAnimationFrame(() => { frame = 0; at(event.target, event.clientX, event.clientY); });
  }, { passive: true });
  // a tap explains a word, unless it presses something
  document.addEventListener('click', event => {
    if (event.target.closest?.('button, a, summary, input, label')) hide();
    else if (event.detail) at(event.target, event.clientX, event.clientY);
  });
  document.addEventListener('focusin', event => {
    hide();
    const target = event.target;
    if (!target.matches?.('button, a, summary') || !target.matches(':focus-visible')) return;
    const text = target.textContent.length <= 400 ? explain(target.innerText, list) : '';
    if (!text) return;
    described = target;
    show(text, placeOf(target));
    target.setAttribute('aria-describedby', tip.id);
  });
  document.addEventListener('focusout', hide);
  // the focus itself may scroll its element into view, so a tip of the keyboard moves along
  document.addEventListener('scroll', () => described ? show(tip.textContent, placeOf(described)) : hide(), { capture: true, passive: true });
  document.addEventListener('keydown', event => { if (event.key === 'Escape') hide(); });
  scan();
})().catch(error => console.warn('Abbreviations are not explained:', error));
