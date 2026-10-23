'use strict';
const q=new URLSearchParams(location.search);
const run=q.get('runId');
if(run&&/^[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(run)){
    q.delete('runId');
    if(q.get('tab')==='invoices')q.set('tab','purchases');
    if(q.get('tab')==='parties')q.set('tab','customers');
    location.replace('/d406/'+run+'?'+q.toString());
}else document.body.textContent='Deschide /d406/ urmat de RunId-ul importului validat.';
