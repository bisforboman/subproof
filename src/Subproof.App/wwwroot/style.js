// The page's style, chosen in its header and kept in this browser. A script of its own, not a module, so that the page
// is never shown in another style first.
try {
  const kept = localStorage.getItem('subproof.style');
  if (['cinema', 'proof', 'shots'].includes(kept)) document.documentElement.dataset.style = kept;
} catch { /* the plain one, then */ }
