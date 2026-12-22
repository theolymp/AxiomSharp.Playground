// Small code editor for the notebook cells: a transparent textarea over a highlighted copy of its text.
// C# tokens (keywords, types, strings, comments, numbers) and bracket matching; Tab / Shift+Tab indent, Enter keeps the indentation,
// Shift+Enter / Ctrl+Enter run the cell. No dependencies, a few KB, cached by the service worker like any asset.
window.axiomEditor = (() => {
  const keywords = new Set(("abstract as base bool break byte case catch char checked class const continue decimal default delegate do " +
    "double else enum event explicit extern false finally fixed float for foreach goto if implicit in int interface internal is lock long " +
    "namespace new null object operator out override params private protected public readonly ref return sbyte sealed short sizeof " +
    "stackalloc static string struct switch this throw true try typeof uint ulong unchecked unsafe ushort using var virtual void volatile " +
    "while record init required with when where yield async await let from select orderby group by into join on equals and or not").split(" "));
  const token = /(\/\/[^\n]*|\/\*[\s\S]*?(?:\*\/|$))|(\$?@"(?:[^"]|"")*(?:"|$)|@\$"(?:[^"]|"")*(?:"|$)|\$?"(?:\\.|[^"\\\n])*(?:"|$)|'(?:\\.|[^'\\\n])*(?:'|$))|(\b\d[\d_]*(?:\.\d+)?(?:[eE][+-]?\d+)?[a-zA-Z]*)|([A-Za-z_]\w*)|([()[\]{}])/g;
  const open = "([{", close = ")]}";
  const esc = s => s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");

  // Pairs of matching brackets by index; brackets inside strings and comments do not count.
  function pairs(text) {
    const map = new Map(), stack = [];
    token.lastIndex = 0;
    for (let m; (m = token.exec(text));) {
      if (m[5] === undefined) continue;
      const i = m.index, k = open.indexOf(m[5]);
      if (k >= 0) stack.push([i, k]);
      else {
        const top = stack[stack.length - 1];
        if (top && top[1] === close.indexOf(m[5])) { stack.pop(); map.set(i, top[0]); map.set(top[0], i); }
        else map.set(i, -1);
      }
    }
    for (const [i] of stack) map.set(i, -1);
    return map;
  }

  function html(text, caret) {
    const map = pairs(text);
    let marked = new Set(), bad = new Set();
    for (const p of [caret - 1, caret]) {
      if (!map.has(p)) continue;
      if (map.get(p) < 0) { bad.add(p); break; }
      marked.add(p); marked.add(map.get(p)); break;
    }
    let out = "", last = 0;
    token.lastIndex = 0;
    for (let m; (m = token.exec(text));) {
      out += esc(text.slice(last, m.index));
      last = m.index + m[0].length;
      let cls = null;
      if (m[1] !== undefined) cls = "tk-c";
      else if (m[2] !== undefined) cls = "tk-s";
      else if (m[3] !== undefined) cls = "tk-n";
      else if (m[4] !== undefined) cls = keywords.has(m[4]) ? "tk-k" : /^[A-Z]/.test(m[4]) ? "tk-t" : null;
      else if (m[5] !== undefined) cls = marked.has(m.index) ? "tk-b" : bad.has(m.index) ? "tk-x" : null;
      out += cls ? `<span class="${cls}">${esc(m[0])}</span>` : esc(m[0]);
    }
    return out + esc(text.slice(last)) + "\n";
  }

  function refresh(ta) {
    const layer = ta.previousElementSibling;
    if (!layer) return;
    layer.firstElementChild.innerHTML = html(ta.value, ta.selectionStart === ta.selectionEnd ? ta.selectionStart : -9);
    layer.scrollTop = ta.scrollTop;
    layer.scrollLeft = ta.scrollLeft;
  }

  // The edit a key makes: replace [from, to) by text, then select [start, end). Enter keeps the indentation (one level
  // more after an opening bracket), Tab indents the caret or the selected lines, Shift+Tab removes one level.
  function edit(value, a, b, key, shift) {
    const lineStart = i => value.lastIndexOf("\n", i - 1) + 1;
    if (key === "Enter") {
      const before = value.slice(lineStart(a), a);
      let indent = /^ */.exec(before)[0];
      if (/[([{]\s*$/.test(before)) indent += "    ";
      const text = "\n" + indent;
      return { from: a, to: b, text, start: a + text.length, end: a + text.length };
    }
    if (!shift && !value.slice(a, b).includes("\n"))
      return { from: a, to: b, text: "    ", start: a + 4, end: a + 4 };
    const from = a === 0 ? 0 : lineStart(a);
    let to = value.indexOf("\n", b > a && value[b - 1] === "\n" ? b - 1 : b);
    if (to < 0) to = value.length;
    const lines = value.slice(from, to).split("\n");
    const changed = lines.map(l => shift ? l.replace(/^ {1,4}/, "") : l && "    " + l);
    const text = changed.join("\n");
    const first = changed[0].length - lines[0].length;
    if (a === b) {
      const at = Math.max(from, a + first);
      return { from, to, text, start: at, end: at };
    }
    return { from, to, text, start: from, end: from + text.length };
  }

  function apply(ta, r) {
    if (ta.value.slice(r.from, r.to) !== r.text) {
      // insertText keeps the undo stack and raises the input event Blazor listens to
      ta.setSelectionRange(r.from, r.to);
      if (!(r.text ? document.execCommand("insertText", false, r.text) : document.execCommand("delete"))) {
        ta.setRangeText(r.text, r.from, r.to, "end");
        ta.dispatchEvent(new Event("input", { bubbles: true }));
      }
    }
    ta.setSelectionRange(r.start, r.end);
    refresh(ta);
  }

  return {
    edit,
    refresh,
    attach(ta, dotnet) {
      if (!ta || ta.__axiom) return;
      ta.__axiom = true;
      const update = () => refresh(ta);
      ta.addEventListener("input", update);
      ta.addEventListener("scroll", update);
      ta.addEventListener("keyup", update);
      ta.addEventListener("click", update);
      ta.addEventListener("focus", update);
      ta.addEventListener("keydown", e => {
        const plain = !e.ctrlKey && !e.altKey && !e.metaKey;
        if (plain && !e.isComposing && (e.key === "Tab" || (e.key === "Enter" && !e.shiftKey))) {
          e.preventDefault();
          apply(ta, edit(ta.value, ta.selectionStart, ta.selectionEnd, e.key, e.shiftKey));
        } else if (e.key === "Enter" && (e.shiftKey || e.ctrlKey)) {
          e.preventDefault();
          dotnet?.invokeMethodAsync("RunFromEditor");
        }
      });
      update();
    },
  };
})();
