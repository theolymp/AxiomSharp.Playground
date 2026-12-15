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
