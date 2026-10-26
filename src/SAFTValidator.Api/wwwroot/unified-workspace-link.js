(() => {
  'use strict';
  const q = new URLSearchParams(location.search);
  const run = q.get('runId') || '';
  if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(run)) return;
  const tabs = ['accounts','customers','suppliers','taxes','uoms','products','ledger','sales','purchases','payments'];
  const tab = tabs.includes(q.get('tab')) ? q.get('tab') : 'accounts';
  const target = new URL('/d406/' + run + '/workspace', location.origin);
  target.searchParams.set('tab', tab);
  if (q.get('search')) target.searchParams.set('search', q.get('search'));
  // Legacy parent is a business key, never treat it as SOURCE_ORDINAL.
  const box = document.createElement('div');
  box.id = 'unified-workspace-entry';
  const link = document.createElement('a');
  link.href = target.pathname + target.search;
  link.textContent = 'Deschide workspace-ul MudBlazor unificat (candidat)';
  box.append(link);
  const note = document.createElement('p');
  note.textContent = 'Se pastreaza rularea si tabul. Selectia documentului se reface pe ordinalul sursa. Pagina actuala ramane disponibila.';
  box.append(note);
  document.body.prepend(box);
})();
