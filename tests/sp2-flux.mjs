// GreenLoot, Sprint 2: testul fluxului complet al unei actiuni, cap-coada
// W08 (propunere, modificare, retrimitere) -> W10 (respingere, aprobare) -> inscriere
// -> actiunea incepe / se desfasoara -> W09 (validare) -> XP (Alexia) -> W06 (etichete)
// plus anularea, triggerele si jurnalul de audit.
//
// Rulare, cu serverul si containerul MySQL pornite, din folderul 'tests':
//   node sp2-flux.mjs
// Scriptul isi creeaza singur actiunile si un voluntar nou; schimba XP-ul lui voluntar@,
// deci sp2-progres.mjs se ruleaza INAINTE de el (sau pe o baza resetata).
// Pentru statusurile care depind de timp scrie direct in MySQL, prin 'docker exec'.

// Verificarea certificatului se oprește (NODE_TLS_REJECT_UNAUTHORIZED=0) numai pentru o adresă de
// loopback (certificatul de dezvoltare, semnat local) sau la cerere explicită, cu API_TLS_INSECUR=1;
// pentru orice altă adresă Node verifică certificatele în mod normal (a se vedea NODE_EXTRA_CA_CERTS).
{
    let gazda = '';
    try { gazda = new URL(process.env.BASE_URL ?? 'https://127.0.0.1').hostname; } catch { /* adresă invalidă: nu e loopback */ }
    if (process.env.API_TLS_INSECUR === '1' || gazda === 'localhost' || gazda === '127.0.0.1' || gazda === '[::1]') {
        process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
    }
}
import { execFileSync } from 'node:child_process';

const BASE = (process.env.BASE_URL ?? 'https://127.0.0.1:7080').replace(/\/$/, '');
// Parola conturilor demo (Demo:Parola) nu are o valoare prestabilită: se dă prin PAROLA_DEMO.
if (!process.env.PAROLA_DEMO) {
  console.error('Lipsește PAROLA_DEMO: parola conturilor demo (Demo:Parola), de ex. $env:PAROLA_DEMO="..."');
  process.exit(2);
}
const PAROLA_DEMO = process.env.PAROLA_DEMO;
const PAROLA_BD = process.env.PAROLA_BD ?? 'greenloot_dev';   // utilizatorul greenloot din containerul MySQL de dezvoltare
const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GALBEN = '\x1b[33m', GRI = '\x1b[90m', RESET = '\x1b[0m';

let ok = 0, esuate = 0, sarite = 0;
function verifica(nume, conditie, detalii = '') {
  if (conditie) { ok++; console.log(`  ${VERDE}OK  ${RESET} ${nume}`); }
  else { esuate++; console.log(`  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}${detalii}${RESET}` : ''}`); }
  return !!conditie;
}
function sari(nume, motiv) { sarite++; console.log(`  ${GALBEN}SKIP${RESET} ${nume} ${GRI}(${motiv})${RESET}`); }
function sectiune(titlu) { console.log(`\n${titlu}`); }
const scurt = r => `${r.status} ${acopera(r.text).slice(0, 300)}`;

async function api(metoda, cale, { token, body } = {}) {
  const headers = {};
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const r = await fetch(BASE + cale, { method: metoda, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
  const text = await r.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* nu e JSON */ }
  return { status: r.status, json, text };
}

async function login(email, parola = PAROLA_DEMO) {
  const r = await api('POST', '/api/auth/autentificare', { body: { email, parola } });
  return r.status === 200 ? r.json?.token ?? null : null;
}

// erorile de validare: cheia campului, fara sa conteze litera mare
function areEroare(r, camp) {
  const erori = r.json?.errors ?? {};
  return Object.keys(erori).some(k => k.toLowerCase() === camp.toLowerCase());
}

// ---------- MySQL prin docker ----------
let container = null;
function gasesteContainer() {
  const out = execFileSync('docker', ['ps', '--format', '{{.Names}}\t{{.Ports}}'], { encoding: 'utf8' });
  const linie = out.split(/\r?\n/).find(l => /:3307->3306/.test(l));
  return linie ? linie.split('\t')[0] : null;
}
function sql(interogare) {
  // parola nu apare pe linia de comandă: docker o ia din mediul procesului și o dă mai departe
  // containerului ca MYSQL_PWD, de unde o citește mysql (în locul opțiunii -p)
  return execFileSync('docker',
    ['exec', '-i', '-e', 'MYSQL_PWD', container, 'mysql', '-ugreenloot', 'greenloot', '-N', '-B', '-e', interogare],
    { encoding: 'utf8', stdio: ['pipe', 'pipe', 'pipe'], env: { ...process.env, MYSQL_PWD: PAROLA_BD } }).trim();
}
function sqlEroare(interogare) {
  try { sql(interogare); return null; }
  catch (e) { return String(e.stderr || e.message); }
}

// ---------- ajutoare ----------
function zi(zile, ora) {
  const d = new Date(Date.now() + zile * 86_400_000);
  d.setUTCHours(ora, 0, 0, 0);
  return d.toISOString();
}
function cerereActiune(titlu, zile, extra = {}) {
  return {
    titlu, orasId: 1, descriere: 'Creata de sp2-flux.mjs',
    inceput: zi(zile, 8), sfarsit: zi(zile, 12),
    nrLocuri: 20, materialeIds: [1, 2],
    echipament: 'Saci', tinuta: 'Haine comode', instructiuni: 'Ne vedem la intrare.',
    ...extra
  };
}
// cauta o actiune in "Actiunile mele" (liste viitoare / incheiate)
function inscriereMea(r, id) {
  const toate = [...(r.json?.viitoare ?? []), ...(r.json?.incheiate ?? [])];
  return toate.find(i => i.id === id) ?? null;
}
// XP-ul din /api/eu/progres, oricum s-ar numi campul (xp, xpTotal...)
function xpDin(p) {
  if (!p || typeof p !== 'object') return null;
  for (const [k, v] of Object.entries(p)) if (/^xp(total)?$/i.test(k) && typeof v === 'number') return v;
  for (const [k, v] of Object.entries(p)) if (/xp/i.test(k) && typeof v === 'number') return v;
  return null;
}

async function main() {
  console.log(`GreenLoot - Sprint 2, fluxul complet (${BASE})`);

  // ================= pregatire =================
  sectiune('Pregatire');
  const regiuni = await api('GET', '/api/regiuni').catch(e => ({ status: 0, text: String(e) }));
  if (!verifica('API-ul raspunde (/api/regiuni)', regiuni.status === 200, scurt(regiuni))) return;

  try { container = gasesteContainer(); } catch (e) { container = null; }
  if (!verifica('Containerul MySQL (port 3307) e gasit', !!container, 'porneste Docker / API-ul din Visual Studio')) return;

  const admin = await login('admin@greenloot.test');
  const coord = await login('coordonator@greenloot.test');
  const vol = await login('voluntar@greenloot.test');
  const coord2 = await login('coordonator2@greenloot.test');
  verifica('Login admin, coordonator, voluntar', admin && coord && vol);
  if (!admin || !coord || !vol) return;
  if (!coord2) sari('coordonator2@greenloot.test', 'contul nu exista; testele cu "alt coordonator" se sar');

  const email2 = `flux.${Date.now()}@greenloot.test`;
  const reg = await api('POST', '/api/auth/inregistrare', {
    body: { nume: 'Flux', prenume: 'Absent', email: email2, parola: 'Parola123!', orasId: 1, consimtamantGdpr: true }
  });
  const vol2 = reg.json?.token ?? await login(email2, 'Parola123!');
  if (!verifica('Voluntar nou inregistrat (va fi marcat absent)', reg.status === 201 && vol2, scurt(reg))) return;

  verifica('Exista contul SISTEM (pentru job)',
    Number(sql("SELECT COUNT(*) FROM utilizator WHERE email = 'sistem@greenloot.test'")) === 1);

  // ================= W08: propunere =================
  sectiune('W08 - Propunere');
  const corp = cerereActiune('Flux test - Herastrau', 2);
  let r = await api('POST', '/api/actiuni', { body: corp });
  verifica('Fara token -> 401', r.status === 401, scurt(r));
  r = await api('POST', '/api/actiuni', { token: vol, body: corp });
  verifica('Voluntar -> 403', r.status === 403, scurt(r));

  r = await api('POST', '/api/actiuni', {
    token: coord,
    body: { titlu: '', orasId: 999, inceput: '2020-01-01T08:00:00Z', sfarsit: '2020-01-01T07:00:00Z', nrLocuri: 0, materialeIds: [] }
  });
  verifica('Date gresite -> 400', r.status === 400, scurt(r));
  // de la remedierea auditului (SEC-05) limitele campurilor se verifica pe model inainte sa ruleze
  // serviciul; orasul si programul le verifica serviciul, deci apar dupa ce limitele trec
  verifica('Erori pe campuri la validarea modelului: titlu, nrLocuri, materialeIds',
    ['titlu', 'nrLocuri', 'materialeIds'].every(c => areEroare(r, c)),
    acopera(JSON.stringify(r.json?.errors)));
  r = await api('POST', '/api/actiuni', { token: coord, body: cerereActiune('Flux test - oras inexistent', 2, { orasId: 999 }) });
  verifica('Oras inexistent -> 400 (eroare pe „orasId”)', r.status === 400 && areEroare(r, 'orasId'), scurt(r));
  r = await api('POST', '/api/actiuni', {
    token: coord, body: cerereActiune('Flux test - in trecut', 2, { inceput: '2020-01-01T08:00:00Z', sfarsit: '2020-01-01T12:00:00Z' })
  });
  verifica('Inceput in trecut -> 400 (eroare pe „inceput”)', r.status === 400 && areEroare(r, 'inceput'), scurt(r));
  r = await api('POST', '/api/actiuni', { token: coord, body: cerereActiune('Flux test - sfarsit inainte de inceput', 2, { sfarsit: zi(2, 7) }) });
  verifica('Sfarsit inainte de inceput -> 400 (eroare pe „sfarsit”)', r.status === 400 && areEroare(r, 'sfarsit'), scurt(r));
  r = await api('POST', '/api/actiuni', { token: coord, body: cerereActiune('Flux test - durata prea lunga', 2, { sfarsit: zi(3, 9) }) });
  verifica('Durata de 25 de ore -> 400 (eroare pe „sfarsit”)', r.status === 400 && areEroare(r, 'sfarsit'), scurt(r));

  r = await api('POST', '/api/actiuni', { token: coord, body: corp });
  if (!verifica('Propunere valida -> 201, PROPUSA', r.status === 201 && r.json?.status === 'PROPUSA', scurt(r))) return;
  const A = r.json;

  r = await api('GET', '/api/actiuni');
  verifica('Actiunea PROPUSA nu apare in lista publica', r.status === 200 && !r.text.includes(A.id));

  // ================= W10: respingere, retrimitere, aprobare =================
  sectiune('W10 / W08 - Respingere, modificare, retrimitere, aprobare');
  r = await api('GET', '/api/admin/actiuni-propuse', { token: admin });
  verifica('Adminul vede actiunea la "Actiuni propuse"', r.status === 200 && r.text.includes(A.id), scurt(r));

  r = await api('POST', `/api/admin/actiuni/${A.id}/respingere`, { token: admin, body: { motiv: '' } });
  verifica('Respingere fara motiv -> 400', r.status === 400, scurt(r));
  const motiv = 'Lipseste punctul de intalnire';
  r = await api('POST', `/api/admin/actiuni/${A.id}/respingere`, { token: admin, body: { motiv } });
  verifica('Respingere cu motiv -> 200', r.status === 200, scurt(r));

  r = await api('GET', `/api/actiuni/${A.id}/formular`, { token: coord });
  verifica('Formularul arata RESPINSA si motivul', r.status === 200 && r.json?.status === 'RESPINSA' && r.json?.motivRespingere === motiv, scurt(r));
  if (coord2) {
    r = await api('GET', `/api/actiuni/${A.id}/formular`, { token: coord2 });
    verifica('Alt coordonator nu vede formularul -> 403', r.status === 403, scurt(r));
    r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord2, body: corp });
    verifica('Alt coordonator nu poate modifica -> 403', r.status === 403, scurt(r));
  }

  r = await api('GET', '/api/coordonator/actiuni', { token: coord });
  let din = r.json?.find?.(a => a.id === A.id);
  verifica('Panoul arata RESPINSA cu motivul si "poateModifica"', din?.status === 'RESPINSA' && din?.motivRespingere === motiv && din?.poateModifica === true, JSON.stringify(din));

  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord, body: { ...corp, titlu: 'Flux test - Herastrau (corectat)' } });
  verifica('Modificare dupa respingere -> 200, redevine PROPUSA', r.status === 200 && r.json?.status === 'PROPUSA', scurt(r));
  const operatii = sql(`SELECT operatie FROM jurnal_audit WHERE entitate_id = '${A.id}' ORDER BY id`).split(/\r?\n/);
  verifica('Retrimiterea e in jurnalul de audit', operatii.some(o => /RETRIMITERE/.test(o)), operatii.join(', '));

  r = await api('POST', `/api/admin/actiuni/${A.id}/aprobare`, { token: admin });
  verifica('Aprobare -> 200', r.status === 200, scurt(r));
  r = await api('POST', `/api/admin/actiuni/${A.id}/aprobare`, { token: admin });
  verifica('A doua aprobare -> 409', r.status === 409, scurt(r));
  r = await api('GET', '/api/actiuni');
  verifica('Actiunea APROBATA apare in lista publica', r.text.includes(A.id));

  r = await api('GET', '/api/coordonator/actiuni', { token: coord });
  din = r.json?.find?.(a => a.id === A.id);
  verifica('Panoul: APROBATA, se poate modifica si anula, nu valida',
    din?.status === 'APROBATA' && din.poateModifica && din.poateAnula && !din.poateValida, JSON.stringify(din));

  // ================= inscrieri + modificarea unei actiuni aprobate =================
  sectiune('Inscrieri si modificarea unei actiuni aprobate');
  r = await api('POST', `/api/actiuni/${A.id}/inscrieri`, { token: vol });
  verifica('voluntar@ se inscrie -> 200', r.status === 200, scurt(r));
  r = await api('POST', `/api/actiuni/${A.id}/inscrieri`, { token: vol2 });
  verifica('Voluntarul nou se inscrie -> 200', r.status === 200, scurt(r));

  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord, body: { ...corp, nrLocuri: 1 } });
  verifica('Locuri sub numarul de inscrisi -> 400 (nrLocuri)', r.status === 400 && areEroare(r, 'nrLocuri'), scurt(r));
  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord, body: { ...corp, nrLocuri: 30 } });
  verifica('Modificare actiune APROBATA -> 200, ramane APROBATA', r.status === 200 && r.json?.status === 'APROBATA', scurt(r));

  // actiunea a inceput (inca APROBATA, jobul nu o atinge pana la sfarsit)
  sql(`UPDATE actiune SET inceput = UTC_TIMESTAMP() - INTERVAL 140 MINUTE, sfarsit = UTC_TIMESTAMP() + INTERVAL 1 HOUR WHERE id = '${A.id}'`);
  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord, body: corp });
  verifica('Actiune APROBATA inceputa: modificarea -> 409', r.status === 409, scurt(r));
  r = await api('POST', `/api/actiuni/${A.id}/anulare`, { token: coord, body: { motiv: 'METEO' } });
  verifica('Actiune inceputa: anularea -> 409', r.status === 409, scurt(r));
  r = await api('POST', `/api/actiuni/${A.id}/inscrieri`, { token: vol });
  verifica('Actiune inceputa: inscrierea nu mai merge', r.status >= 400, scurt(r));

  // ================= desfasurata (ce face jobul) =================
  sectiune('Actiunea s-a desfasurat (statusul jobului, pus direct in baza de date)');
  sql(`UPDATE actiune SET inceput = UTC_TIMESTAMP() - INTERVAL 140 MINUTE, sfarsit = UTC_TIMESTAMP(), status = 'DESFASURATA' WHERE id = '${A.id}'`);

  r = await api('GET', '/api/eu/inscrieri', { token: vol });
  let mea = inscriereMea(r, A.id);
  verifica('W06: voluntarul vede "În așteptarea validării"', mea?.eticheta === 'În așteptarea validării', JSON.stringify(mea));

  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coord, body: corp });
  verifica('Actiune DESFASURATA nu se mai modifica -> 409', r.status === 409, scurt(r));

  const eroareTrigger = sqlEroare(`UPDATE actiune SET status = 'VALIDATA' WHERE id = '${A.id}'`);
  verifica('Trigger: nu trece in VALIDATA cu inscrieri nedecise', !!eroareTrigger && /nedecise|45000/i.test(eroareTrigger), eroareTrigger ?? 'UPDATE-ul a trecut!');

  // ================= W09: validare =================
  sectiune('W09 - Validare');
  if (coord2) {
    r = await api('GET', `/api/actiuni/${A.id}/inscrieri`, { token: coord2 });
    verifica('Alt coordonator nu vede inscrisii -> 403', r.status === 403, scurt(r));
  }
  r = await api('GET', `/api/actiuni/${A.id}/inscrieri`, { token: vol });
  verifica('Voluntarul nu vede inscrisii -> 403', r.status === 403, scurt(r));

  r = await api('GET', `/api/actiuni/${A.id}/inscrieri`, { token: coord });
  const lista = r.json;
  verifica('Lista inscrisilor: 2 voluntari, DESFASURATA', r.status === 200 && lista?.inscrisi?.length === 2 && lista?.status === 'DESFASURATA', scurt(r));
  verifica('Durata 2h20 -> 2.33 ore', Number(lista?.durataOre) === 2.33, `durataOre = ${lista?.durataOre}`);
  const iVol = lista?.inscrisi?.find(i => i.email === 'voluntar@greenloot.test')?.inscriereId;
  const iVol2 = lista?.inscrisi?.find(i => i.email === email2)?.inscriereId;
  if (!verifica('Inscrierile celor doi voluntari gasite', iVol && iVol2, JSON.stringify(lista?.inscrisi))) return;

  const xpInainte = xpDin((await api('GET', '/api/eu/progres', { token: vol })).json);
  const xp2Inainte = xpDin((await api('GET', '/api/eu/progres', { token: vol2 })).json);

  const valideaza = body => api('POST', `/api/actiuni/${A.id}/validare`, { token: coord, body });
  const absent2 = { inscriereId: iVol2, prezent: false };
  r = await valideaza({ decizii: [{ inscriereId: iVol, prezent: true, ore: 2 }], cantitati: [] });
  verifica('Lipseste o decizie -> 400', r.status === 400, scurt(r));
  r = await valideaza({ decizii: [{ inscriereId: iVol, prezent: true, ore: 3 }, absent2], cantitati: [] });
  verifica('Ore peste durata -> 400', r.status === 400, scurt(r));
  r = await valideaza({ decizii: [{ inscriereId: iVol, prezent: true, ore: 2.25 }, absent2], cantitati: [] });
  verifica('Ore cu doua zecimale -> 400', r.status === 400, scurt(r));
  r = await valideaza({ decizii: [{ inscriereId: iVol, prezent: true, ore: 2 }, absent2], cantitati: [{ materialId: 999, kg: 1 }] });
  verifica('Cantitate pentru un material al altei actiuni -> 400', r.status === 400, scurt(r));

  // orele implicite din client: Math.floor(2.33 * 10) / 10 = 2.3
  r = await valideaza({ decizii: [{ inscriereId: iVol, prezent: true, ore: 2.3 }, absent2], cantitati: [{ materialId: 1, kg: 12.5 }] });
  verifica('Validare cu orele implicite (2.3) -> 200, VALIDATA, 1 prezent, 1 absent',
    r.status === 200 && r.json?.status === 'VALIDATA' && r.json?.prezenti === 1 && r.json?.absenti === 1, scurt(r));
  r = await valideaza({ decizii: [], cantitati: [] });
  verifica('A doua validare -> 409', r.status === 409, scurt(r));

  const statusuri = sql(`SELECT status FROM inscriere WHERE actiune_id = '${A.id}' ORDER BY status`).split(/\r?\n/);
  verifica('Inscrierile sunt ABSENT si VALIDAT', statusuri.join(',') === 'ABSENT,VALIDAT', statusuri.join(','));
  verifica('Cantitatea e salvata (12.5 kg)', sql(`SELECT kg FROM cantitate WHERE actiune_id = '${A.id}'`) === '12.50');
  verifica('Validarea e in jurnal',
    Number(sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'VALIDARE_ACTIUNE' AND entitate_id = '${A.id}'`)) === 1);

  // ================= XP + W06 =================
  sectiune('XP si "Actiunile mele" dupa validare');
  const progres = (await api('GET', '/api/eu/progres', { token: vol })).json;
  const xpDupa = xpDin(progres);
  const xp2Dupa = xpDin((await api('GET', '/api/eu/progres', { token: vol2 })).json);
  if (xpInainte === null || xpDupa === null) {
    sari('XP-ul voluntarului', `nu gasesc campul de XP in /api/eu/progres: ${JSON.stringify(progres)?.slice(0, 200)}`);
  } else {
    verifica(`Voluntarul prezent a primit XP (${xpInainte} -> ${xpDupa})`, xpDupa > xpInainte);
    verifica(`Voluntarul absent nu a primit XP (${xp2Inainte} -> ${xp2Dupa})`, xp2Dupa === xp2Inainte);
  }

  r = await api('GET', '/api/eu/inscrieri', { token: vol });
  mea = inscriereMea(r, A.id);
  verifica('W06: voluntarul prezent vede "Validat"', mea?.eticheta === 'Validat', JSON.stringify(mea));
  r = await api('GET', '/api/eu/inscrieri', { token: vol2 });
  mea = inscriereMea(r, A.id);
  verifica('W06: voluntarul absent vede "Absent"', mea?.eticheta === 'Absent', JSON.stringify(mea));

  r = await api('GET', '/api/coordonator/actiuni', { token: coord });
  din = r.json?.find?.(a => a.id === A.id);
  verifica('Panoul: VALIDATA, doar vizualizare', din?.status === 'VALIDATA' && !din.poateModifica && !din.poateAnula && !din.poateValida, JSON.stringify(din));

  // ================= anulare =================
  sectiune('Anularea unei actiuni');
  r = await api('POST', '/api/actiuni', { token: coord, body: cerereActiune('Flux test - anulare', 3) });
  const B = r.json;
  if (!verifica('A doua actiune propusa', r.status === 201, scurt(r))) return;
  r = await api('POST', `/api/admin/actiuni/${B.id}/aprobare`, { token: admin });
  verifica('Aprobata', r.status === 200, scurt(r));
  r = await api('POST', `/api/actiuni/${B.id}/inscrieri`, { token: vol });
  verifica('voluntar@ se inscrie', r.status === 200, scurt(r));

  r = await api('POST', `/api/actiuni/${B.id}/anulare`, { token: coord, body: { motiv: 'PLOAIE' } });
  verifica('Motiv invalid -> 400', r.status === 400, scurt(r));
  if (coord2) {
    r = await api('POST', `/api/actiuni/${B.id}/anulare`, { token: coord2, body: { motiv: 'METEO' } });
    verifica('Alt coordonator -> 403', r.status === 403, scurt(r));
  }
  r = await api('POST', `/api/actiuni/${B.id}/anulare`, { token: coord, body: { motiv: 'METEO' } });
  verifica('Anulare cu METEO -> 200', r.status === 200, scurt(r));
  r = await api('POST', `/api/actiuni/${B.id}/anulare`, { token: coord, body: { motiv: 'METEO' } });
  verifica('A doua anulare -> 409', r.status === 409, scurt(r));

  r = await api('GET', '/api/actiuni');
  verifica('Actiunea anulata nu mai apare in lista publica', !r.text.includes(B.id));
  r = await api('GET', '/api/eu/inscrieri', { token: vol });
  mea = inscriereMea(r, B.id);
  verifica('W06: voluntarul vede "Acțiune anulată"', mea?.eticheta === 'Acțiune anulată', JSON.stringify(mea));
  r = await api('PUT', `/api/actiuni/${B.id}`, { token: coord, body: cerereActiune('Flux test - anulare', 3) });
  verifica('Actiunea anulata nu se mai modifica -> 409', r.status === 409, scurt(r));

  // ================= jurnal + job =================
  sectiune('Jurnalul de audit si jobul');
  const nrJob = Number(sql("SELECT COUNT(*) FROM jurnal_audit WHERE operatie IN ('ACTIUNE_DESFASURATA', 'ACTIUNE_NEVALIDATA')"));
  if (nrJob > 0) verifica(`Jobul a scris in jurnal (${nrJob} intrari, autor SISTEM)`, true);
  else sari('Intrarile jobului in jurnal', 'nicio actiune demo nu a trebuit mutata de job la pornire');

  let e = sqlEroare('UPDATE jurnal_audit SET detalii = detalii ORDER BY id DESC LIMIT 1');
  verifica('Jurnalul nu poate fi modificat (trigger)', !!e && /modificat|45000/i.test(e), e ?? 'UPDATE-ul a trecut!');
  e = sqlEroare('DELETE FROM jurnal_audit ORDER BY id DESC LIMIT 1');
  verifica('Jurnalul nu poate fi sters (trigger)', !!e && /modificat|45000/i.test(e), e ?? 'DELETE-ul a trecut!');
}

try {
  await main();
} catch (e) {
  esuate++;
  console.log(`\n${ROSU}Eroare neasteptata:${RESET} ${e.stack ?? e}`);
}
console.log(`\nRezultat: ${VERDE}${ok} OK${RESET}, ${esuate ? ROSU : ''}${esuate} FAIL${RESET}, ${GALBEN}${sarite} SKIP${RESET}`);
process.exitCode = esuate > 0 ? 1 : 0;

// What is printed on a failure goes to the console and to the suite's log: a session token and the
// value of a password field are covered, as in audit-remediere.mjs
function acopera(text) {
  return String(text ?? '')
    .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
    .replace(/"parola(?:Curenta|Noua)?"\s*:\s*"[^"]*"/gi, m => m.replace(/:\s*"[^"]*"$/, ':"<parolă>"'));
}
