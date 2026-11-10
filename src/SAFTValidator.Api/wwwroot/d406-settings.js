// Setari: grid font and colours, kept in the browser and applied as CSS variables on every page load.
window.d406Settings = {
  key: 'd406-settings',
  apply(v) {
    if (!v || v.length !== 5) return;
    const s = document.documentElement.style;
    s.setProperty('--d406-font', `'${v[0]}', Arial, sans-serif`);
    s.setProperty('--d406-size', `${v[1]}px`);
    s.setProperty('--d406-diff', v[2]); s.setProperty('--d406-err', v[3]); s.setProperty('--d406-anaf', v[4]);
  },
  get() { try { return JSON.parse(localStorage.getItem(this.key)); } catch { return null; } },
  set(v) { localStorage.setItem(this.key, JSON.stringify(v)); this.apply(v); }
};
window.d406Settings.apply(window.d406Settings.get());
