window.axiomMath = {
  render(element, latex, display) {
    if (!element) return;
    try {
      window.katex.render(latex, element, { displayMode: display, throwOnError: false, output: "htmlAndMathml" });
    } catch (e) {
      element.textContent = latex;
    }
  },
};

window.axiomShare = {
  async copy(url) {
    history.replaceState(null, "", url);
    try {
      await navigator.clipboard.writeText(url);
    } catch (e) {
      // clipboard may be unavailable (insecure context); the address bar now holds the link
    }
  },
};

window.axiomClipboard = {
  async copy(text) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch (e) {
      // clipboard may be unavailable (insecure context); the source stays selectable
      return false;
    }
  },
};

window.axiomAudio = {
  // a Blob URL for a native player; the caller releases it when the player goes away
  attach(element, base64, link) {
    if (!element) return null;
    const bytes = Uint8Array.from(atob(base64), c => c.charCodeAt(0));
    const url = URL.createObjectURL(new Blob([bytes], { type: "audio/wav" }));
    element.volume = 0.3;
    element.src = url;
    if (link) link.href = url;
    return url;
  },
  release(url) {
    URL.revokeObjectURL(url);
  },
};

// the gallery keeps its place while an example is open
window.axiomScroll = {
  get: () => window.scrollY,
  set: (y) => requestAnimationFrame(() => window.scrollTo({ top: y, behavior: "instant" })),
};
