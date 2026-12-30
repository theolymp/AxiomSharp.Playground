// Shows what an abbreviation stands for on hover, keyboard focus or tap.
// The words come from abbreviations.json. Prose gets <abbr> elements; links, inline code and headings with type names
// (SvdResult, FirstOrderODE) are looked up when the pointer or the focus reaches them.

const skipped = 'pre, code, script, style, svg, abbr, textarea, button, .math, .mermaid, mjx-container'
const named = 'a, code, h1, h2, h3, h4'
// Two-letter parts of type names are usually words or symbols (Si, Ma); only these are abbreviations.
const shortParts = new Set(['LU', 'QR', 'LP', 'AC', 'DC'])

/** The meaning of one word such as "ODE" or "ODEs", or undefined. */
export function meaning(word, list) {
  if (Object.hasOwn(list, word)) return list[word]
  const single = word.endsWith('s') ? word.slice(0, -1) : word
  return Object.hasOwn(list, single) ? list[single] : undefined
}

/** The abbreviations in a short text or type name, as "SVD: singular value decomposition" lines. */
export function explain(text, list) {
  const found = new Map()
  for (const word of text.match(/[A-Za-z][A-Za-z0-9]*/g) ?? []) {
    const whole = meaning(word, list)
    if (whole) {
      found.set(word, whole)
      continue
    }
    const parts = word.match(/[A-Z]+(?![a-z])[0-9]*|[A-Z][a-z]+[0-9]*/g) ?? []
    if (parts.length < 2 && !/^[A-Z][a-z]{2,}$/.test(word)) continue
    for (const part of parts) {
      const key = part.toUpperCase()
      if ((key.length > 2 || shortParts.has(key)) && Object.hasOwn(list, key)) found.set(key, list[key])
    }
  }
  return [...found].map(([key, value]) => `${key}: ${value}`).join('\n')
}

/** Wraps the abbreviations in the prose below root. Formulas between dollar signs stay in one piece for MathJax. */
export function mark(root, list) {
  const pattern = /\$\$[^]*?\$\$|\$[^$]*\$|\\\([^]*?\\\)|\\\[[^]*?\\\]|(?<![\w\\])[A-Z][A-Z0-9]+s?(?!\w)/g
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT)
  const nodes = []
  while (walker.nextNode()) {
    if (!walker.currentNode.parentElement.closest(skipped)) nodes.push(walker.currentNode)
  }
  const seen = new Set()
  for (const node of nodes) {
    const text = node.data
    const pieces = []
    let end = 0
    for (const match of text.matchAll(pattern)) {
      const full = meaning(match[0], list)
      if (!full) continue
      const abbr = document.createElement('abbr')
      abbr.textContent = match[0]
      abbr.dataset.full = full
      // One tab stop per abbreviation and page is enough; inside a link the link itself has the focus.
      if (!seen.has(full) && !node.parentElement.closest('a')) {
        abbr.tabIndex = 0
        seen.add(full)
      }
      pieces.push(text.slice(end, match.index), abbr)
      end = match.index + match[0].length
    }
    if (end > 0) node.replaceWith(...pieces, text.slice(end))
  }
}

/** Installs the one tooltip of the page. */
export function install(list) {
  const tip = document.createElement('div')
  tip.id = 'abbreviation-tip'
  tip.role = 'tooltip'
  tip.hidden = true
  document.body.append(tip)
  let owner = null

  const hide = () => {
    owner?.removeAttribute('aria-describedby')
    owner = null
    tip.hidden = true
  }
  const show = target => {
    const element = target instanceof Element ? target.closest(`abbr[data-full], ${named}`) : null
    if (element && element === owner) return
    hide()
    if (!element || element.closest('pre')) return
    const text = element.dataset.full ?? (element.textContent.length <= 120 ? explain(element.textContent, list) : '')
    if (!text) return
    owner = element
    tip.textContent = text
    tip.hidden = false
    element.setAttribute('aria-describedby', tip.id)
    const box = element.getClientRects()[0] ?? element.getBoundingClientRect()
    const left = Math.min(box.left, document.documentElement.clientWidth - tip.offsetWidth - 8)
    const above = box.top - tip.offsetHeight - 6
    tip.style.left = `${Math.max(8, left)}px`
    tip.style.top = `${above >= 8 ? above : box.bottom + 6}px`
  }

  document.addEventListener('pointerover', event => show(event.target))
  document.addEventListener('focusin', event => show(event.target))
  document.addEventListener('focusout', hide)
  document.addEventListener('click', event => show(event.target))
  document.addEventListener('scroll', hide, { capture: true, passive: true })
  document.addEventListener('keydown', event => { if (event.key === 'Escape') hide() })
}
