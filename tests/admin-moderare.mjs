// GreenLoot - retragerea unei acțiuni publicate direct și permisiunea de a publica direct (raport, CF-A02; găsirea R-56)
//
// Rulează contra unei instanțe în Development cu datele demo, pe o bază de date PROASPĂTĂ (grupul ei din
// sp2-toate.ps1): administratorul retrage o acțiune publicată direct de coordonatorul demo, apoi îi dă și îi ia
// permisiunea de a publica fără moderare; o acțiune aprobată apoi prin moderare nu mai e „publicată direct”, iar
// permisiunea i se poate lua și coordonatorului cu contul suspendat. Suita se termină cu permisiunea dată, ca în
// datele demo.
//
//   $env:PAROLA_DEMO="<parola conturilor demo>"; $env:PAROLA_BD="<parola utilizatorului greenloot din MySQL>"
//   node admin-moderare.mjs
//
// PAROLA_BD e opțională: cu ea rulează și verificările din jurnalul de audit și din tabele, fără ea se sar.
// Nicio parolă și niciun token nu apar în ieșire: cele trimise sunt acoperite în text.

import { execFileSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';

// Transport security (SEC-18): the certificate check is relaxed only for the loopback
// address or with an explicit opt-out; any other address is verified normally.
const BASE = (process.env.BASE_URL ?? 'https://127.0.0.1:7080').replace(/\/$/, '');
{
  const host = new URL(BASE).hostname;
  const loopback = host === 'localhost' || host === '127.0.0.1' || host === '[::1]' || host === '::1';
  if (process.env.API_TLS_INSECUR === '1' || (loopback && BASE.startsWith('https:'))) {
    process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';
  }
}
if (!process.env.PAROLA_DEMO) {
  console.error('Lipsește PAROLA_DEMO: parola conturilor demo (Demo:Parola).');
  process.exit(2);
}
const PAROLA_DEMO = process.env.PAROLA_DEMO;
const PAROLA_BD = process.env.PAROLA_BD ?? '';   // utilizatorul greenloot din MySQL (doar pentru verificări directe)
// parola voluntarului nou pe care îl creează suita: alta la fiecare rulare, necunoscută în afara ei
const PAROLA_NOUA = `V${randomBytes(15).toString('base64url')}!a7`;
const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GALBEN = '\x1b[33m', GRI = '\x1b[90m', RESET = '\x1b[0m';

let ok = 0, esuate = 0, sarite = 0;
function verifica(nume, conditie, detalii = '') {
  if (conditie) { ok++; console.log(`  ${VERDE}OK  ${RESET} ${nume}`); }
  else { esuate++; console.log(`  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}${detalii}${RESET}` : ''}`); }
  return !!conditie;
}
function sari(nume, motiv) { sarite++; console.log(`  ${GALBEN}SKIP${RESET} ${nume} ${GRI}(${motiv})${RESET}`); }
function sectiune(titlu) { console.log(`\n${titlu}`); }
function final() {
  console.log(`\n${ok} OK, ${esuate ? ROSU : ''}${esuate} FAIL${RESET}, ${sarite} SARIT`);
  process.exit(esuate ? 1 : 0);
}

async function api(metoda, cale, { token, body, brut = false } = {}) {
  const headers = {};
  if (token) headers.Authorization = `Bearer ${token}`;
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  const r = await fetch(BASE + cale, {
    method: metoda, headers,
    body: body === undefined ? undefined : brut ? body : JSON.stringify(body)
  });
  const octeti = new Uint8Array(await r.clone().arrayBuffer());
  const text = await r.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* nu e JSON */ }
  return { status: r.status, json, text, octeti, retryAfter: r.headers.get('retry-after'), antete: r.headers };
}
// începutul răspunsului pentru un mesaj de eșec, cu tokenele și parolele acoperite: un răspuns poate conține
// un token de sesiune, iar acest text ajunge în consolă și în jurnalul suitei
const acopera = text => String(text ?? '')
  .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
  .replace(new RegExp([PAROLA_DEMO, PAROLA_NOUA].map(p => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|'), 'g'), '<parolă>');
const scurt = r => `${r.status} ${acopera(r.text).slice(0, 300)}`;
// mesajul de validare al unui câmp, indiferent cum e scrisă cheia lui în răspuns
const mesajEroare = (r, camp) => {
  const erori = r.json?.errors ?? {};
  const cheie = Object.keys(erori).find(k => k.toLowerCase() === camp.toLowerCase());
  return Array.isArray(erori[cheie]) ? String(erori[cheie][0] ?? '') : '';
};
// și aici tokenele și parolele sunt acoperite: fără „errors” în răspuns, corpul întreg ajunge în text
const detaliiErori = r => acopera(JSON.stringify(r.json?.errors ?? r.json?.detail ?? r.json ?? r.text?.slice(0, 200)));
function areEroare(r, camp) {
  const erori = r.json?.errors ?? {};
  return Object.keys(erori).some(k => k.toLowerCase() === camp.toLowerCase());
}

async function login(email, parola = PAROLA_DEMO) {
  const r = await api('POST', '/api/auth/autentificare', { body: { email, parola } });
  return r.status === 200 ? r.json?.token ?? null : null;
}
async function inregistreaza(nume) {
  const email = `moderare.${nume.toLowerCase()}.${Date.now()}@greenloot.test`;
  const r = await api('POST', '/api/auth/inregistrare', {
    body: { nume: 'Suită', prenume: nume, email, parola: PAROLA_NOUA, orasId: 1, consimtamantGdpr: true }
  });
  return r.status === 201 && r.json?.token ? { email, token: r.json.token } : { email, token: null, r };
}

// ---------- MySQL prin docker (doar verificări care privesc jurnalul de audit și tabelele) ----------
let container = null;
function gasesteContainer() {
  const out = execFileSync('docker', ['ps', '--format', '{{.Names}}\t{{.Ports}}'], { encoding: 'utf8' });
  const linie = out.split(/\r?\n/).find(l => /:3307->3306/.test(l));
  return linie ? linie.split('\t')[0] : null;
}
function sql(interogare) {
  // parola nu apare pe linia de comandă: docker o ia din mediul procesului și o dă mai departe
  // containerului ca MYSQL_PWD, de unde o citește mysql; o interogare greșită picește verificarea
  // care o folosește, nu tot suite-ul
  try {
    return execFileSync('docker',
      ['exec', '-i', '-e', 'MYSQL_PWD', container, 'mysql', '-ugreenloot', 'greenloot', '-N', '-B', '-e', interogare],
      { encoding: 'utf8', stdio: ['ignore', 'pipe', 'pipe'], env: { ...process.env, MYSQL_PWD: PAROLA_BD } }).trim();
  } catch (e) {
    return `EROARE: ${String(e.stderr ?? e.message).trim().slice(0, 200)}`;
  }
}

// ---------- ajutoarele acestei suite ----------
function zi(zile, ora, minut = 0) {
  const d = new Date(Date.now() + zile * 86_400_000);
  d.setUTCHours(ora, minut, 0, 0);
  return d.toISOString();
}
function cerereActiune(titlu, extra = {}) {
  return {
    titlu, orasId: 1, descriere: 'Creată de admin-moderare.mjs',
    inceput: zi(5, 8), sfarsit: zi(5, 12),
    nrLocuri: 20, materialeIds: [1, 2],
    echipament: 'Saci', tinuta: 'Haine comode', instructiuni: 'Ne vedem la intrare.',
    ...extra
  };
}
async function notificari(token) {
  const r = await api('GET', '/api/eu/notificari?max=50', { token });
  return r.status === 200 ? r.json : null;
}
const tipuriNotificari = n => (n?.elemente ?? []).map(x => x.tip);
const cate = (n, tip) => tipuriNotificari(n).filter(t => t === tip).length;
const progres = async token => (await api('GET', '/api/eu/progres', { token })).json;
const idAdminSql = `(SELECT id FROM utilizator WHERE email = 'admin@greenloot.test')`;

let admin = null;
let coordonator = null;
const GUID_INEXISTENT = '00000000-0000-0000-0000-000000000404';
const APROBATA = 'APROBATA', PROPUSA = 'PROPUSA', RESPINSA = 'RESPINSA';
// lista dintr-un răspuns care ține un vector (panoul coordonatorului, lista administratorului)
const listaDin = r => (Array.isArray(r.json) ? r.json : []);
const coordonatorulDemo = lista => lista.find(c => c.email === 'coordonator3@greenloot.test');
// lista administratorului cu acțiunile publicate direct
async function publicateDirect() {
  const r = await api('GET', '/api/admin/actiuni-publicate-direct', { token: admin });
  return { status: r.status, lista: listaDin(r), r };
}
const iduriListate = lista => lista.map(a => a.id).join(',');
// toate paginile listei publice: acțiunile aprobate care nu au început
async function listaPublica() {
  const elemente = [];
  for (let pagina = 1; pagina <= 20; pagina++) {
    const r = await api('GET', `/api/actiuni?pagina=${pagina}&dimensiunePagina=100`);
    const parte = Array.isArray(r.json?.elemente) ? r.json.elemente : [];
    elemente.push(...parte);
    if (r.status !== 200 || parte.length === 0 || elemente.length >= (r.json?.total ?? 0)) break;
  }
  return elemente;
}
// o acțiune nouă a coordonatorului demo
async function creeazaActiune(titlu) {
  const r = await api('POST', '/api/actiuni', { token: coordonator, body: cerereActiune(titlu) });
  return { r, actiune: r.json?.id ? r.json : null };
}
const retrage = (id, motiv) =>
  api('POST', `/api/admin/actiuni/${id}/retragere`, { token: admin, body: motiv === undefined ? {} : { motiv } });
const permisiunea = (id, permite) =>
  api('POST', `/api/admin/coordonatori/${id}/publicare-directa`, { token: admin, body: permite === undefined ? {} : { permite } });
// câte intrări de schimbare a permisiunii are coordonatorul demo în jurnal
const jurnalPermisiuni = idCoord => Number(sql(
  `SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}'`));
// un text JSON ca obiect, sau null dacă nu e JSON (un rând de jurnal nu e cel așteptat)
const obiect = text => { try { return JSON.parse(text); } catch { return null; } };
// detaliile dintr-un rând de jurnal de forma „id-ul autorului | detalii”
const detaliile = rand => obiect(rand.split('|')[1]);

// ============================================================ main ============================================================
async function main() {
  console.log(`GreenLoot - retragerea unei acțiuni publicate direct și permisiunea de a publica direct (${BASE})`);

  try { container = PAROLA_BD ? gasesteContainer() : null; } catch { container = null; }
  if (!container) sari('Verificările din jurnalul de audit și din tabele', 'fără PAROLA_BD sau fără container MySQL pe 3307');

  // --------------------------------------------------------------- 1. drepturile
  sectiune('1. Drepturile: numai administratorul');
  admin = await login('admin@greenloot.test');
  coordonator = await login('coordonator3@greenloot.test');
  const voluntarDemo = await login('voluntar@greenloot.test');
  if (!verifica('Autentificare: administratorul, coordonatorul demo și un voluntar demo', !!(admin && coordonator && voluntarDemo))) return final();

  const capete = [
    ['lista acțiunilor publicate direct', 'GET', '/api/admin/actiuni-publicate-direct', undefined],
    ['lista coordonatorilor', 'GET', '/api/admin/coordonatori', undefined],
    ['darea permisiunii de a publica direct', 'POST', `/api/admin/coordonatori/${GUID_INEXISTENT}/publicare-directa`, { permite: true }],
    ['retragerea unei acțiuni', 'POST', `/api/admin/actiuni/${GUID_INEXISTENT}/retragere`, { motiv: 'fără drept' }]
  ];
  for (const [ce, metoda, cale, body] of capete) {
    const nume = ce[0].toUpperCase() + ce.slice(1);
    let r = await api(metoda, cale, { body });
    verifica(`${nume} fără token -> 401`, r.status === 401, scurt(r));
    r = await api(metoda, cale, { token: coordonator, body });
    verifica(`${nume} cu token de coordonator -> 403`, r.status === 403, scurt(r));
    r = await api(metoda, cale, { token: voluntarDemo, body });
    verifica(`${nume} cu token de voluntar -> 403`, r.status === 403, scurt(r));
  }

  // --------------------------------------------------------------- 2. listele pe datele demo
  sectiune('2. Listele pe datele demo');
  let r = await api('GET', '/api/admin/coordonatori', { token: admin });
  const coordonatori = listaDin(r);
  verifica('Lista coordonatorilor -> 200, cu cei trei coordonatori demo cu cererea aprobată',
    r.status === 200 && coordonatori.length >= 3
      && ['coordonator@greenloot.test', 'coordonator2@greenloot.test', 'coordonator3@greenloot.test'].every(e => coordonatori.some(c => c.email === e)),
    scurt(r));
  const campuriCoordonator = ['email', 'institutie', 'nume', 'poatePublicaDirect', 'prenume', 'rang', 'utilizatorId'];
  verifica('Un coordonator din listă are exact câmpurile din contract',
    coordonatori.length > 0 && coordonatori.every(c => JSON.stringify(Object.keys(c).sort()) === JSON.stringify(campuriCoordonator)),
    coordonatori[0] ? Object.keys(coordonatori[0]).sort().join(',') : 'listă goală');
  const andrei = coordonatorulDemo(coordonatori);
  verifica('Coordonatorul demo Andrei Stan e în listă, cu permisiunea de a publica direct',
    andrei?.poatePublicaDirect === true && andrei.nume === 'Stan' && andrei.prenume === 'Andrei' && andrei.institutie === 'Sibiu Verde',
    JSON.stringify(andrei));
  verifica('Rangul lui e cel din view-ul de scor: „Păzitor al pădurii” (PAZITOR)', andrei?.rang === 'PAZITOR', andrei?.rang);
  verifica('Doar coordonatorul demo are permisiunea pe datele demo', coordonatori.filter(c => c.poatePublicaDirect).length === 1,
    coordonatori.filter(c => c.poatePublicaDirect).map(c => c.email).join(','));
  const dupaNume = coordonatori.map(c => `${c.nume} ${c.prenume}`.toLowerCase());
  verifica('Coordonatorii sunt ordonați după nume', dupaNume.length > 1 && dupaNume.every((n, i) => i === 0 || dupaNume[i - 1] <= n),
    coordonatori.map(c => `${c.nume} ${c.prenume}`).join(' | '));
  if (!andrei?.utilizatorId) return final();
  const idCoord = andrei.utilizatorId;

  let lista = await publicateDirect();
  verifica('Lista acțiunilor publicate direct -> 200 și nu e goală pe datele demo', lista.status === 200 && lista.lista.length >= 2, scurt(lista.r));
  const campuriActiune = ['coordonatorId', 'coordonatorNume', 'coordonatorPrenume', 'id', 'inceput', 'institutie', 'nrInscrisi', 'publicataLa', 'sfarsit', 'slug', 'titlu'];
  verifica('O acțiune din listă are exact câmpurile din contract',
    lista.lista.length > 0 && lista.lista.every(a => JSON.stringify(Object.keys(a).sort()) === JSON.stringify(campuriActiune)),
    lista.lista[0] ? Object.keys(lista.lista[0]).sort().join(',') : 'listă goală');
  const publice = await listaPublica();
  verifica('Toate acțiunile din listă sunt în lista publică (deci aprobate și care nu au început)',
    lista.lista.length > 0 && lista.lista.every(a => publice.some(p => p.id === a.id)), `în listă: ${iduriListate(lista.lista)}`);
  let cuPagina = true;
  for (const a of lista.lista) {
    const d = await api('GET', `/api/actiuni/${a.slug}`);
    if (d.status !== 200 || d.json?.status !== APROBATA) cuPagina = false;
  }
  verifica('Fiecare acțiune din listă are pagina publică, cu statusul APROBATA', lista.lista.length > 0 && cuPagina);
  verifica('Acțiunile din listă sunt ale coordonatorului demo: numele lui, instituția și data publicării',
    lista.lista.length > 0 && lista.lista.every(a => a.coordonatorId === idCoord && a.coordonatorNume === 'Stan' && a.coordonatorPrenume === 'Andrei'
      && a.institutie === 'Sibiu Verde' && Number.isFinite(Date.parse(a.publicataLa)) && Number.isInteger(a.nrInscrisi)),
    JSON.stringify(lista.lista[0] ? { coordonatorId: lista.lista[0].coordonatorId, coordonatorNume: lista.lista[0].coordonatorNume } : null));
  verifica('Lista e ordonată după început, crescător',
    lista.lista.every((a, i) => i === 0 || Date.parse(lista.lista[i - 1].inceput) <= Date.parse(a.inceput)));
  if (container) {
    const dinBaza = sql(`SELECT COUNT(*) FROM actiune a WHERE a.status = 'APROBATA' AND a.inceput > UTC_TIMESTAMP() AND (SELECT j.operatie FROM jurnal_audit j WHERE j.entitate = 'actiune' AND j.entitate_id = a.id AND j.operatie IN ('PUBLICARE_DIRECTA_ACTIUNE','APROBARE_ACTIUNE') ORDER BY j.la DESC, j.id DESC LIMIT 1) = 'PUBLICARE_DIRECTA_ACTIUNE'`);
    verifica('În listă sunt exact acțiunile aprobate, neîncepute, la care cea mai nouă dintre publicarea directă și aprobarea prin moderare e publicarea directă',
      dinBaza === String(lista.lista.length), `în baza de date: ${dinBaza}, în listă: ${lista.lista.length}`);
    const dinDemo = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'PUBLICARE_DIRECTA_ACTIUNE' AND detalii->>'$.demo' = 'true'`);
    verifica('Datele demo au trei intrări de publicare directă, cu mențiunea „demo”', dinDemo === '3', `găsite: ${dinDemo}`);
  }

  // --------------------------------------------------------------- 3. retragerea
  sectiune('3. Retragerea unei acțiuni publicate direct');
  const marcat = Date.now().toString(36);
  const titluA = `Retragere ${marcat}`;
  const creatA = await creeazaActiune(titluA);
  verifica('Coordonatorul cu permisiunea și cu rangul creează acțiunea direct aprobată (201, APROBATA)',
    creatA.r.status === 201 && creatA.actiune?.status === APROBATA, scurt(creatA.r));
  if (!creatA.actiune?.id) return final();
  const A = creatA.actiune;
  lista = await publicateDirect();
  verifica('Acțiunea nouă e în lista celor publicate direct', lista.status === 200 && lista.lista.some(a => a.id === A.id), iduriListate(lista.lista));

  const voluntarNou = await inregistreaza('Voluntar');
  if (!verifica('Un voluntar nou se înregistrează', !!voluntarNou.token, voluntarNou.r ? scurt(voluntarNou.r) : '')) return final();
  r = await api('POST', `/api/actiuni/${A.id}/inscrieri`, { token: voluntarNou.token });
  verifica('Voluntarul nou se înscrie la acțiune (200, INSCRIS)', r.status === 200 && r.json?.statusInscriere === 'INSCRIS', scurt(r));
  const xpInainte = (await progres(voluntarNou.token))?.xp;
  const puncteleVoluntarului = () => sql(`SELECT COUNT(*) FROM tranzactie_puncte WHERE utilizator_id = (SELECT id FROM utilizator WHERE email = '${voluntarNou.email}')`);
  const puncteInainte = container ? puncteleVoluntarului() : null;
  const revocateInainte = cate(await notificari(coordonator), 'PUBLICARE_DIRECTA_REVOCATA');
  lista = await publicateDirect();
  verifica('Lista arată înscrierea: nrInscrisi e 1 pentru acțiune', lista.lista.find(a => a.id === A.id)?.nrInscrisi === 1);

  const MOTIV = `Titlul nu corespunde locației ${marcat}`;
  r = await retrage(A.id, MOTIV);
  verifica('Administratorul retrage acțiunea, cu un motiv -> 200', r.status === 200, scurt(r));

  r = await api('GET', '/api/coordonator/actiuni', { token: coordonator });
  const dinPanou = listaDin(r).find(a => a.id === A.id);
  verifica('Panoul coordonatorului arată acțiunea ca RESPINSA', r.status === 200 && dinPanou?.status === RESPINSA, String(dinPanou?.status));
  verifica('Panoul arată motivul retragerii ca „Motivul respingerii”', dinPanou?.motivRespingere === MOTIV, String(dinPanou?.motivRespingere));
  verifica('Acțiunea retrasă se poate corecta și trimite din nou, dar nu se poate anula', dinPanou?.poateModifica === true && dinPanou?.poateAnula === false);
  r = await api('GET', `/api/actiuni/${A.id}/formular`, { token: coordonator });
  verifica('Formularul de modificare arată statusul RESPINSA și motivul retragerii',
    r.status === 200 && r.json?.status === RESPINSA && r.json?.motivRespingere === MOTIV, scurt(r));

  r = await api('GET', '/api/eu/inscrieri', { token: voluntarNou.token });
  const inscrierea = [...(r.json?.viitoare ?? []), ...(r.json?.incheiate ?? [])].find(a => a.id === A.id);
  verifica('Înscrierea voluntarului nu mai e activă (ANULAT)', r.status === 200 && inscrierea?.status === 'ANULAT', String(inscrierea?.status));
  const notificileVoluntarului = await notificari(voluntarNou.token);
  const retrasaVoluntarului = (notificileVoluntarului?.elemente ?? []).filter(n => n.tip === 'ACTIUNE_RETRASA');
  verifica('Voluntarul are o notificare ACTIUNE_RETRASA, cu linkul acțiunii, titlul și motivul',
    retrasaVoluntarului.length === 1 && retrasaVoluntarului[0].link === `/a/${A.slug}`
      && retrasaVoluntarului[0].mesaj?.includes(titluA) && retrasaVoluntarului[0].mesaj?.includes(MOTIV),
    JSON.stringify(retrasaVoluntarului.map(n => `${n.tip} ${n.link}`)));
  const notificileCoordonatorului = await notificari(coordonator);
  const retrasaCoordonatorului = (notificileCoordonatorului?.elemente ?? []).filter(n => n.tip === 'ACTIUNE_RETRASA' && n.mesaj?.includes(titluA));
  verifica('Coordonatorul are și el o notificare ACTIUNE_RETRASA, cu linkul panoului și motivul',
    retrasaCoordonatorului.length === 1 && retrasaCoordonatorului[0].link === '/coordonator' && retrasaCoordonatorului[0].mesaj?.includes(MOTIV),
    JSON.stringify(retrasaCoordonatorului.map(n => `${n.tip} ${n.link}`)));
  verifica('Prin retragere coordonatorul primește o notificare PUBLICARE_DIRECTA_REVOCATA',
    cate(notificileCoordonatorului, 'PUBLICARE_DIRECTA_REVOCATA') - revocateInainte === 1);

  const xpDupa = (await progres(voluntarNou.token))?.xp;
  verifica('Punctele voluntarului nu s-au schimbat', typeof xpInainte === 'number' && xpDupa === xpInainte, `înainte: ${xpInainte}, după: ${xpDupa}`);
  if (container) {
    verifica('Registrul de puncte al voluntarului nu are nicio intrare nouă', puncteleVoluntarului() === puncteInainte,
      `înainte: ${puncteInainte}, după: ${puncteleVoluntarului()}`);
    const inscriereBd = sql(`SELECT status FROM inscriere WHERE actiune_id = '${A.id}'`);
    verifica('În baza de date înscrierea e ANULAT (singura înscriere la acțiune)', inscriereBd === 'ANULAT', inscriereBd);
    const statusBd = sql(`SELECT status FROM actiune WHERE id = '${A.id}'`);
    verifica('În baza de date acțiunea e RESPINSA', statusBd === RESPINSA, statusBd);
    const rand = sql(`SELECT CONCAT(actor_id, '|', detalii) FROM jurnal_audit WHERE operatie = 'RETRAGERE_ACTIUNE_ADMIN' AND entitate = 'actiune' AND entitate_id = '${A.id}'`);
    const detalii = detaliile(rand);
    const idAdmin = sql(`SELECT id FROM utilizator WHERE email = 'admin@greenloot.test'`);
    verifica('Jurnalul are exact o intrare RETRAGERE_ACTIUNE_ADMIN, cu motivul, înscrierile anulate și publicarea directă',
      detalii?.motiv === MOTIV && detalii?.inscrieriAnulate === 1 && detalii?.publicareDirecta === true, rand);
    verifica('Autorul intrării din jurnal e administratorul', rand.split('|')[0] === idAdmin, `autor: ${rand.split('|')[0]}, administrator: ${idAdmin}`);
    // retragerea administratorului are operație proprie: a voluntarului (RETRAGERE_ACTIUNE) nu se scrie la acțiune
    const aVoluntarului = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'RETRAGERE_ACTIUNE' AND entitate = 'actiune' AND entitate_id = '${A.id}'`);
    verifica('Jurnalul nu are și operația retragerii voluntarului (RETRAGERE_ACTIUNE) pentru acțiune', aVoluntarului === '0', `găsite: ${aVoluntarului}`);
    const schimbare = sql(`SELECT detalii FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}' AND detalii->>'$.actiuneId' = '${A.id}'`);
    const permisiune = obiect(schimbare);
    verifica('Jurnalul are o intrare SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA cu permite false și id-ul acțiunii',
      permisiune?.permite === false && permisiune?.actiuneId === A.id, schimbare);
  }
  r = await api('GET', `/api/actiuni/${A.slug}`);
  verifica('Acțiunea retrasă a ieșit din lista publică (pagina ei -> 404, ca la una respinsă)', r.status === 404, scurt(r));
  lista = await publicateDirect();
  verifica('Acțiunea retrasă nu mai e în lista celor publicate direct', lista.status === 200 && !lista.lista.some(a => a.id === A.id), iduriListate(lista.lista));
  verifica('Acțiunea retrasă nu mai e în lista publică', !(await listaPublica()).some(a => a.id === A.id));

  // --------------------------------------------------------------- 4. după retragere
  sectiune('4. După retragere: permisiunea e luată');
  const creatB = await creeazaActiune(`Propunere ${marcat}`);
  verifica('A doua acțiune a coordonatorului e PROPUSĂ (permisiunea s-a luat odată cu retragerea)',
    creatB.r.status === 201 && creatB.actiune?.status === PROPUSA, scurt(creatB.r));
  if (!creatB.actiune?.id) return final();
  const B = creatB.actiune;
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Lista coordonatorilor arată poatePublicaDirect false', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === false);
  r = await retrage(A.id, 'a doua retragere');
  verifica('A doua retragere a primei acțiuni -> 409', r.status === 409, scurt(r));
  r = await api('PUT', `/api/actiuni/${A.id}`, { token: coordonator, body: cerereActiune(titluA) });
  verifica('Ca după o respingere, coordonatorul corectează acțiunea și o trimite din nou la moderare (200, PROPUSĂ)',
    r.status === 200 && r.json?.status === PROPUSA, scurt(r));

  // --------------------------------------------------------------- 5. permisiunea
  sectiune('5. Darea și luarea permisiunii de a publica direct');
  const acordateInainte = cate(await notificari(coordonator), 'PUBLICARE_DIRECTA_ACORDATA');
  const permisiuniInainte = container ? jurnalPermisiuni(idCoord) : null;
  r = await permisiunea(idCoord, true);
  verifica('Administratorul dă permisiunea -> 200', r.status === 200, scurt(r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Lista coordonatorilor arată poatePublicaDirect true', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === true);
  const creatC = await creeazaActiune(`Din nou direct ${marcat}`);
  verifica('A treia acțiune e APROBATA (201)', creatC.r.status === 201 && creatC.actiune?.status === APROBATA, scurt(creatC.r));
  if (!creatC.actiune?.id) return final();
  const C = creatC.actiune;
  r = await permisiunea(idCoord, true);
  verifica('Darea încă o dată a permisiunii -> 409', r.status === 409, scurt(r));
  r = await permisiunea(idCoord, false);
  verifica('Administratorul ia permisiunea -> 200', r.status === 200, scurt(r));
  const creatD = await creeazaActiune(`Iar propunere ${marcat}`);
  verifica('A patra acțiune e PROPUSĂ', creatD.r.status === 201 && creatD.actiune?.status === PROPUSA, scurt(creatD.r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Lista coordonatorilor arată poatePublicaDirect false', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === false);
  const dupaNotificari = await notificari(coordonator);
  const desprePermisiune = (dupaNotificari?.elemente ?? []).filter(n => n.tip.startsWith('PUBLICARE_DIRECTA_'));
  verifica('Coordonatorul primește o notificare PUBLICARE_DIRECTA_ACORDATA și încă una PUBLICARE_DIRECTA_REVOCATA, cu linkul panoului',
    cate(dupaNotificari, 'PUBLICARE_DIRECTA_ACORDATA') - acordateInainte === 1
      && cate(dupaNotificari, 'PUBLICARE_DIRECTA_REVOCATA') - revocateInainte === 2
      && desprePermisiune.every(n => n.link === '/coordonator'),
    JSON.stringify(desprePermisiune.map(n => `${n.tip} ${n.link}`)));
  // luarea permisiunii nu atinge acțiunile publicate deja direct
  r = await api('GET', `/api/actiuni/${C.slug}`);
  lista = await publicateDirect();
  verifica('Luarea permisiunii lasă aprobată acțiunea publicată deja direct', r.status === 200 && r.json?.status === APROBATA && lista.lista.some(a => a.id === C.id));
  if (container) {
    const schimbari = sql(`SELECT GROUP_CONCAT(detalii->>'$.permite' ORDER BY id) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}'`);
    verifica('Jurnalul are, în ordine, schimbările permisiunii: luată prin retragere, dată, luată (false, true, false)', schimbari === 'false,true,false', schimbari);
    const altAutor = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}' AND actor_id <> ${idAdminSql}`);
    verifica('Toate schimbările permisiunii au administratorul ca autor', altAutor === '0', `cu alt autor: ${altAutor}`);
    verifica('Două schimbări noi în jurnal (darea refuzată cu 409 nu lasă nimic)', jurnalPermisiuni(idCoord) === permisiuniInainte + 2,
      `înainte: ${permisiuniInainte}, după: ${jurnalPermisiuni(idCoord)}`);
  }

  // --------------------------------------------------------------- 6. refuzurile
  sectiune('6. Refuzurile');
  r = await permisiunea(GUID_INEXISTENT, true);
  verifica('Permisiunea pentru un coordonator care nu există -> 404', r.status === 404, scurt(r));
  r = await permisiunea(idCoord, undefined);
  verifica('Cererea de permisiune fără „permite” -> 400 pe câmpul lui (nu înseamnă „false”)', r.status === 400 && areEroare(r, 'permite'), detaliiErori(r));
  r = await retrage(B.id, 'o acțiune propusă');
  verifica('Retragerea unei acțiuni propuse -> 409', r.status === 409, scurt(r));
  r = await retrage(GUID_INEXISTENT, 'o acțiune care nu există');
  verifica('Retragerea unei acțiuni care nu există -> 404', r.status === 404, scurt(r));
  r = await retrage(C.id, '   ');
  verifica('Retragerea cu un motiv din spații -> 400, cu eroarea pe „motiv”',
    r.status === 400 && areEroare(r, 'motiv') && mesajEroare(r, 'motiv').includes('obligatoriu'), detaliiErori(r));
  r = await retrage(C.id, undefined);
  verifica('Retragerea fără motiv -> 400', r.status === 400 && areEroare(r, 'motiv'), detaliiErori(r));
  r = await api('POST', `/api/admin/actiuni/${C.id}/retragere`, { token: admin, body: { motiv: null } });
  verifica('Retragerea cu motivul null -> 400, cu eroarea în română pe „motiv” (nu mesajul frameworkului)',
    r.status === 400 && areEroare(r, 'motiv') && mesajEroare(r, 'motiv').includes('obligatoriu'), detaliiErori(r));
  r = await retrage(C.id, 'x'.repeat(501));
  verifica('Retragerea cu un motiv de 501 de caractere -> 400', r.status === 400 && areEroare(r, 'motiv'), detaliiErori(r));
  r = await api('GET', `/api/actiuni/${C.slug}`);
  verifica('Refuzurile nu au atins acțiunea a treia (încă APROBATĂ în lista publică)', r.status === 200 && r.json?.status === APROBATA, scurt(r));
  const motivLung = 'm'.repeat(500);
  r = await retrage(C.id, motivLung);
  verifica('Retragerea cu un motiv de 500 de caractere -> 200', r.status === 200, scurt(r));
  r = await api('GET', `/api/actiuni/${C.id}/formular`, { token: coordonator });
  verifica('Formularul arată motivul de 500 de caractere', r.status === 200 && r.json?.motivRespingere === motivLung, String(r.json?.motivRespingere?.length));
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'RETRAGERE_ACTIUNE_ADMIN' AND entitate = 'actiune' AND entitate_id = '${C.id}' AND detalii->>'$.motiv' = '${motivLung}'`);
    verifica('Jurnalul ține motivul de 500 de caractere al celei de-a doua retrageri', jurnal === '1', `găsite: ${jurnal}`);
    const publicareDirecta = sql(`SELECT detalii->>'$.publicareDirecta' FROM jurnal_audit WHERE operatie = 'RETRAGERE_ACTIUNE_ADMIN' AND entitate = 'actiune' AND entitate_id = '${C.id}'`);
    verifica('A doua retragere e a unei acțiuni publicate direct, dar permisiunea era deja luată: jurnalul nu ține o schimbare care nu a avut loc',
      publicareDirecta === 'true' && jurnalPermisiuni(idCoord) === permisiuniInainte + 2,
      `publicareDirecta: ${publicareDirecta}, schimbări: ${jurnalPermisiuni(idCoord)}, înainte: ${permisiuniInainte}`);
  }

  // --------------------------------------------------------------- 7. la final
  sectiune('7. La final: permisiunea e dată, ca în datele demo');
  r = await permisiunea(idCoord, true);
  verifica('Administratorul dă iar permisiunea -> 200', r.status === 200, scurt(r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Lista coordonatorilor arată poatePublicaDirect true', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === true);

  // --------------------------------------------------------------- 8. aprobată prin moderare
  sectiune('8. Aprobată prin moderare după o retragere: nu mai e „publicată direct”');
  r = await api('POST', `/api/admin/actiuni/${A.id}/aprobare`, { token: admin });
  verifica('Administratorul aprobă prin moderare acțiunea retrasă și corectată -> 200', r.status === 200, scurt(r));
  r = await api('GET', `/api/actiuni/${A.slug}`);
  verifica('Acțiunea e iar aprobată și în lista publică', r.status === 200 && r.json?.status === APROBATA, scurt(r));
  lista = await publicateDirect();
  verifica('Nu e în lista celor publicate direct: aprobarea prin moderare e mai nouă decât publicarea',
    lista.status === 200 && !lista.lista.some(a => a.id === A.id), iduruListate(lista.lista));
  if (container) {
    const publicarea = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'PUBLICARE_DIRECTA_ACTIUNE' AND entitate = 'actiune' AND entitate_id = '${A.id}'`);
    const ceaMaiNoua = sql(`SELECT operatie FROM jurnal_audit WHERE entitate = 'actiune' AND entitate_id = '${A.id}' AND operatie IN ('PUBLICARE_DIRECTA_ACTIUNE','APROBARE_ACTIUNE') ORDER BY la DESC, id DESC LIMIT 1`);
    verifica('În jurnal i-a rămas intrarea de publicare directă, dar cea mai nouă dintre ea și aprobare e aprobarea',
      publicarea === '1' && ceaMaiNoua === 'APROBARE_ACTIUNE', `publicări: ${publicarea}, cea mai nouă: ${ceaMaiNoua}`);
  }
  r = await retrage(A.id, `Retrasă din nou, după aprobarea prin moderare ${marcat}`);
  verifica('A doua retragere reușește, dar fără a lua permisiunea (mesajul scurt)', r.status === 200 && r.json?.mesaj === 'Acțiunea a fost retrasă.', scurt(r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Lista coordonatorilor arată în continuare poatePublicaDirect true', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === true);
  r = await api('GET', `/api/actiuni/${A.slug}`);
  verifica('Acțiunea a ieșit iar din lista publică (404)', r.status === 404, scurt(r));
  if (container) {
    const retrageri = sql(`SELECT GROUP_CONCAT(detalii->>'$.publicareDirecta' ORDER BY id) FROM jurnal_audit WHERE operatie = 'RETRAGERE_ACTIUNE_ADMIN' AND entitate = 'actiune' AND entitate_id = '${A.id}'`);
    verifica('Jurnalul ține ambele retrageri ale acțiunii: prima a unei acțiuni publicate direct, a doua nu (true, false)',
      retrageri === 'true,false', retrageri);
    const schimbari = sql(`SELECT GROUP_CONCAT(detalii->>'$.permite' ORDER BY id) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}'`);
    verifica('A doua retragere nu a atins permisiunea: jurnalul ei are, în ordine, false, true, false, true', schimbari === 'false,true,false,true', schimbari);
  }

  // --------------------------------------------------------------- 9. coordonatorul suspendat
  sectiune('9. Coordonatorul cu contul suspendat: permisiunea i se ia, dar nu i se dă');
  r = await api('POST', `/api/admin/utilizatori/${idCoord}/suspendare`, { token: admin, body: { motiv: `Verificarea suitei admin-moderare ${marcat}` } });
  verifica('Administratorul suspendă contul coordonatorului demo, cu un motiv -> 200',
    r.status === 200 && r.json?.mesaj === 'Contul a fost suspendat.', scurt(r));
  r = await api('GET', '/api/coordonator/actiuni', { token: coordonator });
  verifica('Tokenul coordonatorului, de dinaintea suspendării, e refuzat din prima cerere (401)', r.status === 401, scurt(r));
  r = await permisiunea(idCoord, false);
  verifica('Cu contul suspendat permisiunea i se ia totuși -> 200', r.status === 200, scurt(r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('Rămâne în lista coordonatorilor, cu poatePublicaDirect false', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === false);
  r = await permisiunea(idCoord, true);
  verifica('Cu contul suspendat permisiunea nu i se dă -> 409', r.status === 409 && /suspendat/i.test(r.json?.detail ?? ''), scurt(r));
  r = await api('POST', `/api/admin/utilizatori/${idCoord}/reactivare`, { token: admin });
  verifica('Administratorul reactivează contul -> 200', r.status === 200 && r.json?.mesaj === 'Contul a fost reactivat.', scurt(r));
  // după o suspendare tokenul de dinainte nu mai e de încredere: coordonatorul se autentifică din nou
  coordonator = await login('coordonator3@greenloot.test');
  verifica('După reactivare coordonatorul se autentifică din nou', !!coordonator);
  r = await permisiunea(idCoord, true);
  verifica('Cu contul reactivat permisiunea i se dă -> 200', r.status === 200, scurt(r));
  r = await api('GET', '/api/admin/coordonatori', { token: admin });
  verifica('La final lista arată poatePublicaDirect true, ca în datele demo', coordonatorulDemo(listaDin(r))?.poatePublicaDirect === true);
  const creatE = await creeazaActiune(`Din nou direct, după reactivare ${marcat}`);
  verifica('Coordonatorul reactivat, autentificat din nou și cu permisiunea dată, publicează direct (201, APROBATA)',
    creatE.r.status === 201 && creatE.actiune?.status === APROBATA, scurt(creatE.r));
  if (container) {
    const schimbari = sql(`SELECT GROUP_CONCAT(detalii->>'$.permite' ORDER BY id) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PERMISIUNE_PUBLICARE_DIRECTA' AND entitate = 'profil_coordonator' AND entitate_id = '${idCoord}'`);
    verifica('Jurnalul permisiunii la final: false, true, false, true, false, true', schimbari === 'false,true,false,true,false,true', schimbari);
    const contul = sql(`SELECT status FROM utilizator WHERE id = '${idCoord}'`);
    verifica('Contul coordonatorului a rămas activ', contul === 'ACTIV', contul);
  }

  final();
}

main().catch(e => { console.log(`${ROSU}Eroare: ${acopera(e.message)}${RESET}${e.stderr ? `
${GRI}${acopera(String(e.stderr).slice(0, 400))}${RESET}` : ''}`); process.exit(1); });
