// the two panels that keys open: the command search (Ctrl+K) and the keys and names (?)
window.axiomDialogs = {
  open(id) { const d = document.getElementById(id); if (d && !d.open) d.showModal(); },
  close(id) { document.getElementById(id)?.close(); },
  reveal(id) { document.getElementById(id)?.scrollIntoView({ block: 'nearest' }); }
};
document.addEventListener('keydown', e => {
  if ((e.ctrlKey || e.metaKey) && !e.altKey && e.key.toLowerCase() === 'k') {
    e.preventDefault();
    window.axiomDialogs.open('command-search');
  } else if (e.key === '?' && !e.ctrlKey && !e.metaKey && !e.target.closest?.('input, textarea, select, [contenteditable="true"]')) {
    e.preventDefault();
    window.axiomDialogs.open('keys-panel');
  }
}, true);
