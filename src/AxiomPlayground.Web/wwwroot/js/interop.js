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

window.axiomPage = {
  reload(ownCells) {
    if (!ownCells || confirm("Reload the page? The cells of the notebook are lost. Share gives you a link that keeps them.")) location.reload();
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

// The catalogue has its own addresses behind the #. Every change of address is told to the page, with the place to
// scroll to: the top for a new step, where the reader was for back and forward, nothing while typing replaces the address.
window.axiomScroll = {
  listen: (page) => {
    const places = {};
    let url = location.href;
    addEventListener("scroll", () => { places[location.href] = scrollY; }, { passive: true });
    const moved = (scroll) => {
      if (location.href === url) return;
      url = location.href;
      page.invokeMethodAsync("Moved", url, scroll === "back" ? places[url] ?? 0 : scroll);
    };
    for (const [name, scroll] of [["pushState", 0], ["replaceState", null]]) {
      const original = history[name].bind(history);
      history[name] = (...args) => { original(...args); moved(scroll); };
    }
    addEventListener("popstate", () => moved("back"));
    addEventListener("hashchange", () => moved("back"));
  },
  set: (y) => requestAnimationFrame(() => window.scrollTo({ top: y, behavior: "instant" })),
};
