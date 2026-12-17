// GreenLoot - administrarea conturilor de către administrator (raport, W15; găsirea R-55: al doilea administrator)
//
// Rulează contra unei instanțe în Development cu datele demo, pe o bază de date PROASPĂTĂ (grupul ei din
// sp2-toate.ps1): suspendă, reactivează, deblochează și îi resetează parola unui voluntar nou și creează un
// administrator nou.
//
//   $env:PAROLA_DEMO="<parola conturilor demo>"; $env:PAROLA_BD="<parola utilizatorului greenloot din MySQL>"
//   node admin-conturi.mjs
//
// PAROLA_BD e opțională: cu ea rulează și verificările din jurnalul de audit și din conturi, fără ea se sar.
// Nicio parolă și niciun token nu apar în ieșire: cele trimise sunt acoperite în text, iar fiecare parolă
// temporară primită de la API e acoperită și ea, din clipa în care sosește.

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
  console.error('Lipseste PAROLA_DEMO: parola conturilor demo (Demo:Parola), fara de care administratorul nu se poate autentifica.');
  process.exit(2);
}
const PAROLA_DEMO = process.env.PAROLA_DEMO;
const PAROLA_BD = process.env.PAROLA_BD ?? '';   // utilizatorul greenloot din MySQL (doar pentru verificări directe)
// parola voluntarului nou pe care îl creează suita: alta la fiecare rulare, necunoscută în afara ei
const PAROLA_NOUA = `GreenLoot-${randomBytes(12).toString('base64url')}!7a`;
// parola cu care un cont cu parolă temporară (parola resetată sau administratorul creat) își schimbă parola în
// această suită: tot alta la fiecare rulare, necunoscută în afara ei
const PAROLA_SCHIMBATA = `${PAROLA_NOUA}-schimbata`;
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
// un token de sesiune ori o parolă temporară, iar acest text ajunge în consolă și în jurnalul suitei.
// SECRETE primește fiecare parolă temporară îndată ce sosește, înainte de orice verificare a răspunsului ei
const SECRETE = [PAROLA_DEMO, PAROLA_SCHIMBATA, PAROLA_NOUA];
const acopera = text => SECRETE.reduce((acoperit, secret) => acoperit.split(secret).join('<parola>'), String(text ?? ''))
  .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>');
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
const nrErori = r => Object.keys(r.json?.errors ?? {}).length;

const autentifica = (email, parola) => api('POST', '/api/auth/autentificare', { body: { email, parola } });
async function login(email, parola = PAROLA_DEMO) {
  const r = await autentifica(email, parola);
  return r.status === 200 ? r.json?.token ?? null : null;
}
async function inregistreaza(nume) {
  const email = `cont.${nume}.${Date.now()}@greenloot.test`;
  const r = await api('POST', '/api/auth/inregistrare', {
    body: { nume: 'Cont', prenume: nume, email, parola: PAROLA_NOUA, orasId: 1, consimtamantGdpr: true }
  });
  return r.status === 201 && r.json?.token ? { email, token: r.json.token } : { email, token: null, r };
}

// ---------- MySQL prin docker (doar verificări care privesc jurnalul de audit și conturile) ----------
let container = null;
function gasesteContainer() {
  const out = execFileSync('docker', ['ps', '--format', '{{.Names}}\t{{.Ports}}'], { encoding: 'utf8' });
  const linie = out.split(/\r?\n/).find(l => /:3307->3306/.test(l));
  return linie ? linie.split('\t')[0] : null;
}
function sql(interogare) {
  // nicio valoare secretă nu merge ca argument al docker-ului, unde ar sta scrisă în linia de comandă a
  // procesului, la îndemâna oricărui proces al mașinii: parola bazei de date vine prin mediul acelei comenzi
  // (docker o dă mai departe containerului ca MYSQL_PWD, de unde o citește mysql), iar textul interogării, care
  // poate ține o parolă temporară, vine prin intrarea standard a lui mysql. O interogare greșită picește
  // verificarea care o folosește, nu tot suite-ul
  try {
    return execFileSync('docker',
      ['exec', '-i', '-e', 'MYSQL_PWD', container, 'mysql', '-ugreenloot', 'greenloot', '-N', '-B'],
      { encoding: 'utf8', stdio: ['pipe', 'pipe', 'pipe'], env: { ...process.env, MYSQL_PWD: PAROLA_BD },
        input: `${interogare.replace(/;\s*$/, '')};\n` }).trim();
  } catch (e) {
    return `EROARE: ${String(e.stderr ?? e.message).trim().slice(0, 200)}`;
  }
}

// ---------- ajutoarele acestei suite ----------
// forma parolei temporare (ParolaTemporara.cs): patru grupe de câte cinci semne dintr-un alfabet fără 0 O 1 l I,
// despărțite prin cratimă, cu o literă mare, una mică și o cifră. Valoarea nu se tipărește niciodată
const FORMA_PAROLA = /^[A-HJ-NP-Za-km-z2-9]{5}(-[A-HJ-NP-Za-km-z2-9]{5}){3}$/;
const areFormaParolei = parola => typeof parola === 'string' && FORMA_PAROLA.test(parola)
  && /[A-Z]/.test(parola) && /[a-z]/.test(parola) && /[2-9]/.test(parola);
// parola temporară dintr-un răspuns (200 la resetare, 201 la creare): întâi e acoperită, apoi întoarsă
function parolaTemporaraDin(r) {
  const parola = typeof r.json?.parolaTemporara === 'string' ? r.json.parolaTemporara : null;
  if (parola) SECRETE.push(parola);
  return parola;
}
// 423 e statusul cu care HandlerContBlocat răspunde pentru un cont blocat după parole greșite (HandlereErori.cs)
const STATUS_BLOCAT = 423;
async function notificari(token) {
  const r = await api('GET', '/api/eu/notificari', { token });
  return r.status === 200 ? r.json : null;
}
const tipuriNotificari = n => (n?.elemente ?? []).map(x => x.tip);
const sleep = ms => new Promise(res => setTimeout(res, ms));

// ---------- parola generată de administrator: trebuie schimbată la prima autentificare ----------
// marcajul (câmpul și valoarea) răspunsului 403 pentru un cont a cărui parolă a fost generată (StampaCont.cs):
// după el recunoaște clientul refuzul și duce persoana la pagina contului
const CAMP_MARCAJ = 'cod', MARCAJ_PAROLA_DE_SCHIMBAT = 'parola_de_schimbat';
// un 403 al parolei generate: cu marcajul și cu un mesaj, ca răspunsul pentru un cont blocat (mesajul și în
// title, și în detail), nu 403-ul gol al autorizării pe rol
const eRefuzCuParolaDeSchimbat = r => r.status === 403 && r.json?.[CAMP_MARCAJ] === MARCAJ_PAROLA_DE_SCHIMBAT
  && typeof r.json?.detail === 'string' && r.json.detail.length > 0 && r.json.detail === r.json.title;

// pasul 1, cu parola temporară: autentificarea reușește și anunță trebuieSchimbataParola; tokenul ei citește
// pagina contului și notificările, dar pe o altă cale autorizată primește 403 cu marcajul, iar tokenurile de
// dinainte sunt refuzate din prima cerere. Întoarce tokenul temporar, sau null dacă autentificarea nu mai merge
async function parolaGenerataRefuza(cine, email, parolaTemporara, cale, tokenuriVechi) {
  const r = await autentifica(email, parolaTemporara);
  const token = r.status === 200 ? r.json?.token ?? null : null;
  if (!verifica(`${cine}: autentificarea cu parola temporară reușește și anunță trebuieSchimbataParola`,
    r.status === 200 && !!token && r.json?.trebuieSchimbataParola === true,
    r.status === 200 ? `are token: ${!!token}, trebuieSchimbataParola: ${JSON.stringify(r.json?.trebuieSchimbataParola)}` : scurt(r))) return null;

  let x = await api('GET', '/api/cont', { token });
  verifica(`${cine}: cu parola temporară pagina contului se citește (200)`, x.status === 200, scurt(x));
  x = await api('GET', '/api/eu/notificari', { token });
  verifica(`${cine}: cu parola temporară notificările se citesc (200)`, x.status === 200, scurt(x));
  x = await api('GET', cale, { token });
  verifica(`${cine}: cu parola temporară o altă cale autorizată e refuzată (403) cu marcajul parolei de schimbat`,
    eRefuzCuParolaDeSchimbat(x), scurt(x));
  for (const [i, vechi] of tokenuriVechi.entries()) {
    x = await api('GET', '/api/cont', { token: vechi });
    verifica(`${cine}: tokenul ${i + 1} de dinainte e refuzat din prima cerere (401, fără așteptare)`, x.status === 401, scurt(x));
  }
  return token;
}

// pasul 2: schimbarea parolei, cu parola temporară drept parolă curentă, răspunde 200 cu { token, expiraLa };
// tokenul din răspuns merge pe calea refuzată înainte, cel temporar nu mai e primit, iar o autentificare nouă nu
// mai cere schimbarea parolei. Întoarce tokenul din răspuns, sau null dacă schimbarea parolei a eșuat
async function schimbaParolaGenerata(cine, email, parolaTemporara, tokenTemporar, cale) {
  let x = await api('PUT', '/api/cont/parola', { token: tokenTemporar, body: { parolaCurenta: parolaTemporara, parolaNoua: PAROLA_SCHIMBATA } });
  const proaspat = x.status === 200 ? x.json?.token : null;
  if (!verifica(`${cine}: schimbarea parolei -> 200 cu { token, expiraLa }`,
    x.status === 200 && typeof proaspat === 'string' && proaspat.length > 20 && !Number.isNaN(Date.parse(x.json?.expiraLa)),
    x.status === 200 ? `câmpuri: ${Object.keys(x.json ?? {}).join(',')}` : scurt(x))) return null;
  x = await api('GET', cale, { token: proaspat });
  verifica(`${cine}: calea refuzată cu parola temporară răspunde (200) cu tokenul din răspuns`, x.status === 200, scurt(x));
  x = await api('GET', '/api/cont', { token: tokenTemporar });
  verifica(`${cine}: tokenul temporar e refuzat după schimbarea parolei (401)`, x.status === 401, scurt(x));
  const r = await autentifica(email, PAROLA_SCHIMBATA);
  verifica(`${cine}: cu parola nouă autentificarea reușește și nu mai cere schimbarea parolei`,
    r.status === 200 && !!r.json?.token && r.json?.trebuieSchimbataParola === false,
    r.status === 200 ? `trebuieSchimbataParola: ${JSON.stringify(r.json?.trebuieSchimbataParola)}` : scurt(r));
  return proaspat;
}

let admin = null;
const GUID_INEXISTENT = '00000000-0000-0000-0000-000000000001';
// o decizie asupra unui cont: POST api/admin/utilizatori/{id}/{operatie}, cu un corp JSON (implicit gol)
const decizie = (id, operatie, body = {}, token = admin) =>
  api('POST', `/api/admin/utilizatori/${id}/${operatie}`, { token, body });
// lista administratorului, toate paginile, cu un adaos la query string (începe cu „&” sau e vid)
async function lista(adaos = '') {
  const elemente = [];
  let total = 0, reusit = true;
  for (let pag = 1; ; pag++) {
    const x = await api('GET', `/api/admin/utilizatori?pePagina=100&pag=${pag}${adaos}`, { token: admin });
    const pagina = x.json?.elemente ?? [];
    total = x.json?.total ?? 0;
    elemente.push(...pagina);
    if (x.status !== 200) reusit = false;
    if (!reusit || pagina.length === 0 || elemente.length >= total) break;
  }
  return { reusit, total, elemente };
}
const dupaEmail = (elemente, email) => elemente.find(e => e.email === email);
const cautaCont = email => lista(`&cautare=${encodeURIComponent(email)}`);

// ============================================================ main ============================================================
async function main() {
  console.log(`GreenLoot - administrarea conturilor de către administrator (${BASE})`);

  try { container = PAROLA_BD ? gasesteContainer() : null; } catch { container = null; }
  if (!container) sari('Verificările din jurnalul de audit și din conturi', 'fără PAROLA_BD sau fără container MySQL pe portul 3307');

  // --------------------------------------------------------------- 1. drepturile
  sectiune('1. Drepturile: numai administratorul');
  admin = await login('admin@greenloot.test');
  const voluntar = await login('voluntar@greenloot.test');
  if (!verifica('Autentificare: administratorul și un voluntar demo', !!(admin && voluntar))) return final();

  let r = await api('GET', '/api/admin/utilizatori');
  verifica('Lista fără token -> 401', r.status === 401, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'suspendare', { motiv: 'fara token' }, null);
  verifica('O decizie fără token -> 401', r.status === 401, scurt(r));
  r = await api('GET', '/api/admin/utilizatori', { token: voluntar });
  verifica('Lista cu token de voluntar -> 403', r.status === 403, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'suspendare', { motiv: 'nu contul lui' }, voluntar);
  verifica('Suspendarea cu token de voluntar -> 403 (nu se ajunge la contul inexistent)', r.status === 403, scurt(r));
  r = await api('POST', '/api/admin/utilizatori', {
    token: voluntar, body: { nume: 'X', prenume: 'Y', email: 'x.y@greenloot.test', orasId: 1 }
  });
  verifica('Crearea unui administrator cu token de voluntar -> 403', r.status === 403, scurt(r));

  // --------------------------------------------------------------- 2. lista
  sectiune('2. Lista: limitele paginării, căutarea, fără SISTEM');
  r = await api('GET', '/api/admin/utilizatori?pePagina=1000', { token: admin });
  verifica('pePagina=1000 -> 400 (eroare pe „pePagina”)', r.status === 400 && areEroare(r, 'pePagina'), detaliiErori(r));
  r = await api('GET', '/api/admin/utilizatori?pag=0', { token: admin });
  verifica('pag=0 -> 400 (eroare pe „pag”)', r.status === 400 && areEroare(r, 'pag'), detaliiErori(r));
  r = await api('GET', '/api/admin/utilizatori?pag=abc', { token: admin });
  verifica('pag=abc -> 400 (eroare pe „pag”)', r.status === 400 && areEroare(r, 'pag'), detaliiErori(r));
  r = await api('GET', '/api/admin/utilizatori?pePagina=0', { token: admin });
  verifica('pePagina=0 -> 400 (eroare pe „pePagina”)', r.status === 400 && areEroare(r, 'pePagina'), detaliiErori(r));
  r = await api('GET', `/api/admin/utilizatori?cautare=${'a'.repeat(101)}`, { token: admin });
  verifica('O căutare de 101 caractere -> 400 (eroare pe „cautare”)', r.status === 400 && areEroare(r, 'cautare'), detaliiErori(r));
  r = await api('GET', '/api/admin/utilizatori?rol=X', { token: admin });
  verifica('Un rol care nu există -> 400 (eroare pe „rol”)', r.status === 400 && areEroare(r, 'rol'), detaliiErori(r));
  r = await api('GET', '/api/admin/utilizatori?status=Y', { token: admin });
  verifica('O stare care nu există -> 400 (eroare pe „status”)', r.status === 400 && areEroare(r, 'status'), detaliiErori(r));
  r = await api('GET', `/api/admin/utilizatori?cautare=${'a'.repeat(100)}&pePagina=1&pag=1`, { token: admin });
  verifica('La limite (căutare de 100 de caractere, pePagina 1, pagina 1) -> 200',
    r.status === 200 && (r.json?.elemente ?? []).length <= 1, scurt(r));

  r = await api('GET', '/api/admin/utilizatori', { token: admin });
  verifica('Fără parametri -> 200: pagina 1 cu 20 pe pagină',
    r.status === 200 && r.json?.pag === 1 && r.json?.pePagina === 20 && (r.json?.elemente ?? []).length <= 20, scurt(r));
  const toate = await lista();
  const elemente = toate.elemente;
  const campuri = elemente[0] ? Object.keys(elemente[0]).sort() : [];
  verifica('Lista completă -> 200, cu totalul egal cu numărul conturilor listate',
    toate.reusit && elemente.length > 1 && toate.total === elemente.length, `total: ${toate.total}, listate: ${elemente.length}`);
  verifica('Un cont din listă are exact câmpurile din contract',
    JSON.stringify(campuri) === JSON.stringify(['areParola', 'blocatPanaLa', 'creatLa', 'email', 'id', 'motivSuspendare', 'nume', 'prenume', 'rol', 'status']),
    campuri.join(','));
  verifica('Contul SISTEM nu apare niciodată în listă',
    elemente.length > 0 && elemente.every(e => e.rol !== 'SISTEM' && e.email !== 'sistem@greenloot.test'),
    elemente.filter(e => e.rol === 'SISTEM').map(e => e.email).join(','));
  r = await api('GET', '/api/admin/utilizatori?rol=SISTEM', { token: admin });
  verifica('Filtrul rol=SISTEM -> 200 cu o listă goală',
    r.status === 200 && r.json?.total === 0 && (r.json?.elemente ?? []).length === 0, scurt(r));
  verifica('Lista e ordonată după e-mail',
    elemente.every((e, i) => i === 0 || String(elemente[i - 1].email).toLowerCase() <= String(e.email).toLowerCase()),
    elemente.map(e => e.email).slice(0, 5).join(', '));
  verifica('Pe baza proaspătă niciun cont nu e blocat, suspendat sau șters și niciunul nu are motiv de suspendare',
    elemente.length > 0 && elemente.every(e => e.blocatPanaLa === null && e.motivSuspendare === null && e.status === 'ACTIV'),
    JSON.stringify(elemente.filter(e => e.blocatPanaLa !== null || e.motivSuspendare !== null || e.status !== 'ACTIV').map(e => `${e.email} (${e.status})`)));

  const dupaNume = await lista('&cautare=popescu');
  const ana = dupaEmail(dupaNume.elemente, 'voluntar@greenloot.test');
  verifica('Căutarea după nume („popescu”) găsește contul demo Ana Popescu, numai pe el',
    dupaNume.reusit && dupaNume.total === 1 && ana?.nume === 'Popescu' && ana?.prenume === 'Ana',
    JSON.stringify(dupaNume.elemente.map(e => `${e.nume} ${e.prenume} <${e.email}>`)));
  const dupaAdresa = await lista('&cautare=VOLUNTAR@GREENLOOT.TEST');
  verifica('Căutarea după e-mail, scris cu majuscule, găsește contul fără să țină seama de majuscule',
    dupaAdresa.reusit && dupaAdresa.total === 1 && dupaEmail(dupaAdresa.elemente, 'voluntar@greenloot.test')?.id === ana?.id,
    `total: ${dupaAdresa.total}`);
  const dupaPrenume = await lista('&cautare=ANA');
  verifica('Căutarea după prenume („ANA”) găsește tot ce conține textul, printre care pe Ana Popescu',
    dupaPrenume.reusit && dupaEmail(dupaPrenume.elemente, 'voluntar@greenloot.test')?.id === ana?.id
    && dupaPrenume.elemente.every(e => `${e.email} ${e.nume} ${e.prenume}`.toLowerCase().includes('ana')),
    JSON.stringify(dupaPrenume.elemente.map(e => `${e.prenume} <${e.email}>`)));
  const administratorii = await lista('&rol=ADMIN');
  verifica('Filtrul rol=ADMIN -> numai administratori, printre care administratorul demo',
    administratorii.reusit && administratorii.elemente.length >= 1 && administratorii.elemente.every(e => e.rol === 'ADMIN')
    && !!dupaEmail(administratorii.elemente, 'admin@greenloot.test'), administratorii.elemente.map(e => e.email).join(','));
  const filtruCombinat = await lista('&rol=VOLUNTAR&status=ACTIV&cautare=popescu');
  verifica('Filtrele se combină (rol, stare, căutare) -> același cont', filtruCombinat.reusit && filtruCombinat.total === 1
    && filtruCombinat.elemente[0]?.id === ana?.id, `total: ${filtruCombinat.total}`);

  // --------------------------------------------------------------- 3. suspendarea
  sectiune('3. Suspendarea');
  const cont = await inregistreaza('suspendat');
  if (!verifica('Voluntar nou, înregistrat pentru suspendare', !!cont.token, cont.r ? scurt(cont.r) : '')) return final();
  const randCont = dupaEmail((await cautaCont(cont.email)).elemente, cont.email);
  const idCont = randCont?.id;
  if (!verifica('Contul nou apare în lista administratorului, căutat după e-mailul lui', !!idCont, JSON.stringify(randCont))) return final();
  const idAdmin = dupaEmail(elemente, 'admin@greenloot.test')?.id;
  if (!verifica('Id-ul administratorului demo e în listă', !!idAdmin)) return final();
  const ID_ADMIN_SQL = `(SELECT id FROM utilizator WHERE email = 'admin@greenloot.test')`;

  r = await api('GET', '/api/cont', { token: cont.token });
  verifica('Înainte de suspendare token-ul voluntarului e acceptat (200)', r.status === 200, scurt(r));

  // motivul merge cu spații de la capete: în jurnal și în listă apare curățat de ele
  const MOTIV = 'Cont suspendat de verificarea automata admin-conturi';
  r = await decizie(idCont, 'suspendare', { motiv: `  ${MOTIV}  ` });
  verifica('Suspendarea cu un motiv -> 200, cu un mesaj',
    r.status === 200 && typeof r.json?.mesaj === 'string' && r.json.mesaj.length > 0, scurt(r));
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'SUSPENDARE_UTILIZATOR' AND entitate = 'utilizator' AND entitate_id = '${idCont}' AND actor_id = ${ID_ADMIN_SQL}`);
    verifica('Jurnalul are exact o intrare SUSPENDARE_UTILIZATOR pentru cont, cu administratorul ca autor', jurnal === '1', `găsite: ${jurnal}`);
    const detalii = sql(`SELECT detalii FROM jurnal_audit WHERE operatie = 'SUSPENDARE_UTILIZATOR' AND entitate_id = '${idCont}' ORDER BY id DESC LIMIT 1`);
    verifica('Motivul suspendării, curățat de spațiile de la capete, e în intrarea din jurnal',
      detalii.includes('"motiv"') && detalii.includes(MOTIV) && !detalii.includes(`  ${MOTIV}`), acopera(detalii));
  }

  // starea contului iese din cache la suspendare, deci prima cerere de după suspendare primește deja 401, fără
  // nicio așteptare
  r = await api('GET', '/api/cont', { token: cont.token });
  verifica('După suspendare token-ul vechi e refuzat din prima cerere (401, fără nicio așteptare)', r.status === 401, scurt(r));

  // starea contului se ține în cache 30 de secunde; după suspendare ea trebuie să iasă din cache, deci token-ul
  // e refuzat din prima cerere, iar cel târziu în maximum 30 de secunde
  const inceput = Date.now();
  let refuzatDupa = null;
  for (let i = 0; i < 32 && refuzatDupa === null; i++) {
    const x = await api('GET', '/api/cont', { token: cont.token });
    if (x.status === 401) refuzatDupa = Date.now() - inceput;
    else await sleep(1000);
  }
  verifica('Token-ul voluntarului suspendat e refuzat (401) în maximum 30 de secunde',
    refuzatDupa !== null && refuzatDupa <= 30_000,
    refuzatDupa === null ? 'după 32 de secunde încă acceptat' : `refuzat după ${refuzatDupa} ms`);

  r = await autentifica(cont.email, PAROLA_NOUA);
  verifica('Un cont suspendat nu se poate autentifica (403, cu mesajul despre suspendare)',
    r.status === 403 && /suspendat/i.test(r.json?.detail ?? ''), scurt(r));

  const suspendatul = dupaEmail((await cautaCont(cont.email)).elemente, cont.email);
  verifica('În listă contul apare SUSPENDAT, cu motivul suspendării, curățat de spații',
    suspendatul?.status === 'SUSPENDAT' && suspendatul?.motivSuspendare === MOTIV
    && suspendatul?.rol === 'VOLUNTAR' && suspendatul?.blocatPanaLa === null, JSON.stringify(suspendatul));
  const doarSuspendate = await lista('&status=SUSPENDAT');
  verifica('Filtrul status=SUSPENDAT -> acum exact contul suspendat',
    doarSuspendate.reusit && doarSuspendate.total === 1 && doarSuspendate.elemente[0]?.id === idCont, `total: ${doarSuspendate.total}`);

  r = await decizie(idCont, 'suspendare', { motiv: 'a doua oara' });
  verifica('A doua suspendare -> 409', r.status === 409, scurt(r));
  r = await decizie(idCont, 'suspendare', { motiv: '   ' });
  verifica('Un motiv doar din spații -> 400 (eroare pe „motiv”)', r.status === 400 && areEroare(r, 'motiv'), detaliiErori(r));
  r = await decizie(idCont, 'suspendare', { motiv: 'm'.repeat(501) });
  verifica('Un motiv de 501 caractere -> 400 (eroare pe „motiv”)', r.status === 400 && areEroare(r, 'motiv'), detaliiErori(r));
  r = await decizie(idAdmin, 'suspendare', { motiv: 'propriul cont' });
  verifica('Suspendarea contului propriu al administratorului -> 409', r.status === 409, scurt(r));
  r = await api('GET', '/api/admin/utilizatori?pePagina=1', { token: admin });
  verifica('Administratorul își folosește în continuare token-ul: propria suspendare nu s-a aplicat', r.status === 200, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'suspendare', { motiv: 'cont inexistent' });
  verifica('Suspendarea unui cont inexistent -> 404', r.status === 404, scurt(r));

  if (container) {
    const idSistem = sql("SELECT id FROM utilizator WHERE rol = 'SISTEM'");
    if (/^[0-9a-f-]{36}$/.test(idSistem)) {
      r = await decizie(idSistem, 'suspendare', { motiv: 'contul tehnic' });
      verifica('Suspendarea contului SISTEM (id-ul lui din baza de date) -> 409', r.status === 409, scurt(r));
      verifica('Contul SISTEM a rămas activ', sql("SELECT status FROM utilizator WHERE rol = 'SISTEM'") === 'ACTIV');
    } else sari('Suspendarea contului SISTEM', `id-ul contului SISTEM nu s-a putut citi din baza de date (${acopera(idSistem).slice(0, 80)})`);
    const intrari = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'SUSPENDARE_UTILIZATOR'`);
    verifica('Toate celelalte încercări de suspendare au fost refuzate: în jurnal e o singură intrare de suspendare', intrari === '1', `intrări: ${intrari}`);
  }

  // --------------------------------------------------------------- 4. reactivarea
  sectiune('4. Reactivarea');
  r = await decizie(idCont, 'reactivare');
  verifica('Reactivarea contului suspendat -> 200', r.status === 200, scurt(r));
  const tokenReactivat = await login(cont.email, PAROLA_NOUA);
  verifica('După reactivare contul se autentifică din nou', !!tokenReactivat);
  r = await api('GET', '/api/cont', { token: cont.token });
  verifica('Token-ul de dinaintea suspendării e acceptat din nou (starea contului a ieșit din cache la reactivare)', r.status === 200, scurt(r));
  r = await decizie(idCont, 'reactivare');
  verifica('Reactivarea unui cont care nu e suspendat -> 409', r.status === 409, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'reactivare');
  verifica('Reactivarea unui cont inexistent -> 404', r.status === 404, scurt(r));
  const reactivatul = dupaEmail((await cautaCont(cont.email)).elemente, cont.email);
  verifica('În listă contul e din nou ACTIV, fără motiv de suspendare',
    reactivatul?.status === 'ACTIV' && reactivatul?.motivSuspendare === null, JSON.stringify(reactivatul));
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'REACTIVARE_UTILIZATOR' AND entitate = 'utilizator' AND entitate_id = '${idCont}' AND actor_id = ${ID_ADMIN_SQL}`);
    verifica('Jurnalul are exact o intrare REACTIVARE_UTILIZATOR, cu administratorul ca autor', jurnal === '1', `găsite: ${jurnal}`);
  }

  const n = await notificari(tokenReactivat);
  const tipurile = tipuriNotificari(n);
  const notificareSuspendare = (n?.elemente ?? []).find(x => x.tip === 'CONT_SUSPENDAT');
  const notificareReactivare = (n?.elemente ?? []).find(x => x.tip === 'CONT_REACTIVAT');
  verifica('Contul a primit notificările CONT_SUSPENDAT și CONT_REACTIVAT',
    tipurile.includes('CONT_SUSPENDAT') && tipurile.includes('CONT_REACTIVAT'), JSON.stringify(tipurile));
  verifica('Notificarea de suspendare are motivul și duce la pagina contului',
    !!notificareSuspendare && notificareSuspendare.mesaj.includes(MOTIV) && notificareSuspendare.link === '/cont', acopera(notificareSuspendare?.mesaj));
  verifica('Notificarea de reactivare duce la pagina contului', !!notificareReactivare && notificareReactivare.link === '/cont',
    notificareReactivare ? `${notificareReactivare.tip} ${notificareReactivare.link}` : 'lipsește');

  // --------------------------------------------------------------- 5. deblocarea
  sectiune('5. Deblocarea');
  r = await decizie(idCont, 'deblocare');
  verifica('Deblocarea unui cont care nu e blocat -> 409', r.status === 409, scurt(r));

  // contul se blochează singur, cu parole greșite la autentificare, până când răspunsul e cel de blocare
  // (423). Pragul de parole greșite vine din configurația API-ului (Auth:BlocajIncercari), deci nu e scris aici:
  // suita trimite parole greșite una câte una, cel mult 20, până la răspunsul de blocare
  const stari = [];
  for (let i = 0; i < 20; i++) {
    const x = await autentifica(cont.email, `Gresita-${i}-parola1!`);
    stari.push(x.status);
    if (x.status === STATUS_BLOCAT) break;
  }
  verifica('Parole greșite la autentificare: câte un 401, până când contul se blochează (423)',
    stari[stari.length - 1] === STATUS_BLOCAT && stari.length >= 2 && stari.slice(0, -1).every(s => s === 401), stari.join(','));
  r = await autentifica(cont.email, PAROLA_NOUA);
  verifica('Cont blocat: parola bună e refuzată (423, cu mesajul de blocare)',
    r.status === STATUS_BLOCAT && /blocat/i.test(r.json?.detail ?? ''), scurt(r));
  const blocatul = dupaEmail((await cautaCont(cont.email)).elemente, cont.email);
  verifica('În listă contul blocat arată un termen de blocare în viitor',
    typeof blocatul?.blocatPanaLa === 'string' && new Date(blocatul.blocatPanaLa).getTime() > Date.now(), `blocatPanaLa: ${blocatul?.blocatPanaLa}`);
  r = await decizie(idCont, 'reactivare');
  verifica('Reactivarea nu deblochează un cont blocat care nu e suspendat -> 409', r.status === 409, scurt(r));
  const notificariInainteDeDeblocare = (await notificari(tokenReactivat))?.elemente?.length ?? -1;

  r = await decizie(idCont, 'deblocare');
  verifica('Deblocarea contului blocat -> 200', r.status === 200, scurt(r));
  const tokenDeblocat = await login(cont.email, PAROLA_NOUA);
  verifica('După deblocare contul se autentifică din nou, din prima încercare', !!tokenDeblocat);
  const deblocatul = dupaEmail((await cautaCont(cont.email)).elemente, cont.email);
  verifica('În listă contul deblocat nu mai are termen de blocare', deblocatul?.blocatPanaLa === null, `blocatPanaLa: ${deblocatul?.blocatPanaLa}`);
  r = await decizie(idCont, 'deblocare');
  verifica('Deblocarea din nou, a unui cont deblocat -> 409', r.status === 409, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'deblocare');
  verifica('Deblocarea unui cont inexistent -> 404', r.status === 404, scurt(r));
  const notificariDupaDeblocare = (await notificari(tokenDeblocat))?.elemente?.length ?? -2;
  verifica('Deblocarea nu a trimis nicio notificare: tot atâtea ca înainte',
    notificariDupaDeblocare >= 0 && notificariDupaDeblocare === notificariInainteDeDeblocare, `${notificariInainteDeDeblocare} -> ${notificariDupaDeblocare}`);
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'DEBLOCARE_UTILIZATOR' AND entitate = 'utilizator' AND entitate_id = '${idCont}' AND actor_id = ${ID_ADMIN_SQL}`);
    verifica('Jurnalul are exact o intrare DEBLOCARE_UTILIZATOR, cu administratorul ca autor', jurnal === '1', `găsite: ${jurnal}`);
    const detalii = sql(`SELECT detalii FROM jurnal_audit WHERE operatie = 'DEBLOCARE_UTILIZATOR' AND entitate_id = '${idCont}' ORDER BY id DESC LIMIT 1`);
    verifica('Intrarea DEBLOCARE_UTILIZATOR ține minte până când fusese blocat contul', /"blocatPanaLa"\s*:\s*"\d{4}-\d{2}-\d{2}T/.test(detalii), acopera(detalii));
    const coloane = sql(`SELECT CONCAT(access_failed_count, '/', lockout_end IS NULL) FROM utilizator WHERE id = '${idCont}'`);
    verifica('Numărătoarea parolelor greșite a fost ștersă (0) și termenul de blocare e null', coloane === '0/1', coloane);
  }

  // --------------------------------------------------------------- 6. resetarea parolei
  sectiune('6. Resetarea parolei');
  r = await decizie(idAdmin, 'resetare-parola');
  verifica('Resetarea parolei contului propriu al administratorului -> 409', r.status === 409, scurt(r));
  r = await decizie(GUID_INEXISTENT, 'resetare-parola');
  verifica('Resetarea parolei unui cont inexistent -> 404', r.status === 404, scurt(r));
  r = await decizie(idCont, 'resetare-parola');
  const parolaTemporara = parolaTemporaraDin(r);
  if (!verifica('Resetarea parolei -> 200 cu o parolă temporară de forma așteptată (verificată, netipărită)',
    r.status === 200 && areFormaParolei(parolaTemporara), `status: ${r.status}, forma așteptată: ${areFormaParolei(parolaTemporara)}`)) return final();
  r = await autentifica(cont.email, PAROLA_NOUA);
  verifica('Parola veche nu mai merge (401)', r.status === 401, scurt(r));
  // tokenurile de dinainte de resetare (cel din înregistrare și cel de după deblocare): parola resetată a
  // schimbat ștampa contului, deci sunt refuzate din prima cerere
  const tokenResetat = await parolaGenerataRefuza('Contul cu parola resetată', cont.email, parolaTemporara,
    '/api/eu/progres', [cont.token, tokenDeblocat]);
  if (!verifica('Parola temporară merge la autentificare', !!tokenResetat)) return final();
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'RESETARE_PAROLA_ADMIN' AND entitate = 'utilizator' AND entitate_id = '${idCont}' AND actor_id = ${ID_ADMIN_SQL}`);
    verifica('Jurnalul are exact o intrare RESETARE_PAROLA_ADMIN, cu administratorul ca autor', jurnal === '1', `găsite: ${jurnal}`);
    // detaliile acestei intrări nu se tipăresc: dacă ar conține parola, ar ajunge în ieșire
    const detalii = sql(`SELECT detalii FROM jurnal_audit WHERE operatie = 'RESETARE_PAROLA_ADMIN' AND entitate_id = '${idCont}' ORDER BY id DESC LIMIT 1`);
    verifica('Intrarea din jurnal are e-mailul contului și niciun cuvânt sau valoare de parolă',
      detalii.includes('"email"') && detalii.includes(cont.email) && !detalii.includes(parolaTemporara) && !/parola|password/i.test(detalii),
      `lungime: ${detalii.length}`);
    const cuParola = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE CAST(detalii AS CHAR) LIKE '%${parolaTemporara}%'`);
    verifica('Nicio intrare din jurnal nu conține parola temporară', cuParola === '0', acopera(`intrări: ${cuParola}`));
    const notificariCuParola = sql(`SELECT COUNT(*) FROM notificare WHERE mesaj LIKE '%${parolaTemporara}%'`);
    verifica('Nicio notificare nu conține parola temporară', notificariCuParola === '0', acopera(`notificări: ${notificariCuParola}`));
  }
  const resetarea = (await notificari(tokenResetat))?.elemente?.find(x => x.tip === 'PAROLA_RESETATA');
  verifica('Contul a primit notificarea PAROLA_RESETATA, fără parolă în mesaj și cu drum spre pagina contului',
    !!resetarea && !resetarea.mesaj.includes(parolaTemporara) && resetarea.link === '/cont', acopera(resetarea?.mesaj));

  // cu parola temporară drept parolă curentă: după schimbare tokenul din răspuns merge și pe calea refuzată
  await schimbaParolaGenerata('Contul cu parola resetată', cont.email, parolaTemporara, tokenResetat, '/api/eu/progres');

  // --------------------------------------------------------------- 7. al doilea administrator
  sectiune('7. Al doilea administrator');
  const marca = Date.now();
  const adresaNoua = litera => `admin.nou.${litera}.${marca}@greenloot.test`;
  const cerereAdmin = (adresa, extra = {}) => ({ nume: 'Dumitrescu', prenume: 'Dana', email: adresa, orasId: 1, ...extra });
  const creare = body => api('POST', '/api/admin/utilizatori', { token: admin, body });

  r = await creare(cerereAdmin(adresaNoua('a')));
  const parolaAdminului = parolaTemporaraDin(r);
  const idAdminNou = typeof r.json?.id === 'string' ? r.json.id : null;
  if (!verifica('Crearea unui administrator -> 201, cu id, e-mailul dat și o parolă temporară de forma așteptată (netipărită)',
    r.status === 201 && !!idAdminNou && r.json?.email === adresaNoua('a') && areFormaParolei(parolaAdminului),
    `status: ${r.status}, are id: ${!!idAdminNou}, e-mailul dat: ${r.json?.email === adresaNoua('a')}, forma așteptată: ${areFormaParolei(parolaAdminului)}`)) return final();
  // parola administratorului nou e generată, deci trebuie schimbată: cu ea se autentifică și își citește
  // pagina contului, dar nu poate lua nicio decizie până nu își schimbă parola
  const tokenTemporarAdmin = await parolaGenerataRefuza('Administratorul nou', adresaNoua('a'), parolaAdminului,
    '/api/admin/utilizatori?pePagina=1', []);
  if (!verifica('Administratorul nou se autentifică cu parola temporară', !!tokenTemporarAdmin)) return final();
  r = await decizie(idAdminNou, 'suspendare', { motiv: 'propriul cont' }, tokenTemporarAdmin);
  verifica('Administratorul nou cu parola temporară nu poate suspenda niciun cont (403, cu marcajul parolei de schimbat)',
    eRefuzCuParolaDeSchimbat(r), scurt(r));

  const tokenAdminNou = await schimbaParolaGenerata('Administratorul nou', adresaNoua('a'), parolaAdminului,
    tokenTemporarAdmin, '/api/admin/utilizatori?pePagina=1');
  if (!verifica('Administratorul nou și-a schimbat parola temporară', !!tokenAdminNou)) return final();
  r = await api('GET', '/api/admin/utilizatori?pePagina=1', { token: tokenAdminNou });
  verifica('Administratorul nou poate lista conturile (200)', r.status === 200 && Array.isArray(r.json?.elemente), scurt(r));
  r = await decizie(idAdminNou, 'suspendare', { motiv: 'propriul cont' }, tokenAdminNou);
  verifica('Nici administratorul nou nu își poate suspenda propriul cont (409)', r.status === 409, scurt(r));
  const adminulNou = dupaEmail((await cautaCont(adresaNoua('a'))).elemente, adresaNoua('a'));
  verifica('Administratorul nou apare în listă cu rolul ADMIN, activ și cu parolă',
    adminulNou?.id === idAdminNou && adminulNou?.rol === 'ADMIN' && adminulNou?.status === 'ACTIV'
    && adminulNou?.areParola === true && adminulNou?.motivSuspendare === null, JSON.stringify(adminulNou));

  r = await creare(cerereAdmin(adresaNoua('b'), { nume: '   ' }));
  verifica('Un nume doar din spații -> 400 (eroare pe „nume” și numai pe el)',
    r.status === 400 && areEroare(r, 'nume') && nrErori(r) === 1, detaliiErori(r));
  r = await creare(cerereAdmin(adresaNoua('c'), { orasId: 999999 }));
  verifica('Un oraș care nu există -> 400 (eroare pe „orasId” și numai pe el)',
    r.status === 400 && areEroare(r, 'orasId') && nrErori(r) === 1, detaliiErori(r));
  r = await creare(cerereAdmin(adresaNoua('a')));
  verifica('Aceeași adresă a doua oară -> 400 (eroare pe „email”, cu mesajul de la înregistrare)',
    r.status === 400 && areEroare(r, 'email') && /deja un cont/i.test(mesajEroare(r, 'email')), detaliiErori(r));
  r = await creare(cerereAdmin(adresaNoua('d'), { prenume: 'p'.repeat(61) }));
  verifica('Un prenume de 61 de caractere -> 400 (eroare pe „prenume”)', r.status === 400 && areEroare(r, 'prenume'), detaliiErori(r));
  r = await creare(cerereAdmin('dana fara adresa'));
  verifica('Un e-mail neformatat -> 400 (eroare pe „email”)', r.status === 400 && areEroare(r, 'email'), detaliiErori(r));
  r = await creare({ nume: 'Dumitrescu', prenume: 'Dana', email: adresaNoua('e') });
  verifica('Fără oraș -> 400 (eroare pe „orasId”)', r.status === 400 && areEroare(r, 'orasId'), detaliiErori(r));

  const contRefuzat = dupaEmail((await cautaCont(adresaNoua('b'))).elemente, adresaNoua('b'));
  verifica('O cerere refuzată de validare nu creează cont', !contRefuzat, JSON.stringify(contRefuzat ?? null));
  if (container) {
    const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'CREARE_ADMINISTRATOR' AND entitate = 'utilizator' AND entitate_id = '${idAdminNou}' AND actor_id = ${ID_ADMIN_SQL}`);
    verifica('Jurnalul are exact o intrare CREARE_ADMINISTRATOR, cu administratorul care a creat-o ca autor', jurnal === '1', `găsite: ${jurnal}`);
    // detaliile acestei intrări nu se tipăresc: dacă ar conține parola, ar ajunge în ieșire
    const detalii = sql(`SELECT detalii FROM jurnal_audit WHERE operatie = 'CREARE_ADMINISTRATOR' AND entitate_id = '${idAdminNou}'`);
    verifica('Intrarea CREARE_ADMINISTRATOR are e-mailul contului și niciun cuvânt sau valoare de parolă',
      detalii.includes('"email"') && detalii.includes(adresaNoua('a')) && !detalii.includes(parolaAdminului) && !/parola|password/i.test(detalii),
      `lungime: ${detalii.length}`);
    const contulNou = sql(`SELECT CONCAT(rol, '/', email_confirmed, '/', consimtamant_la IS NULL, '/', status) FROM utilizator WHERE id = '${idAdminNou}'`);
    verifica('Contul creat are rolul ADMIN, e-mailul confirmat, fără consimțământ și e activ', contulNou === 'ADMIN/1/1/ACTIV', contulNou);
    // administratorul creat la pornirea API-ului (ContInitial) lasă și el o intrare CREARE_ADMINISTRATOR, cu
    // „laPornire” în detalii: aceea nu vine din vreo cerere, deci nu se numără aici
    const create = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'CREARE_ADMINISTRATOR' AND CAST(detalii AS CHAR) NOT LIKE '%"laPornire"%'`);
    verifica('Cererile refuzate de validare nu lasă nicio intrare în jurnal', create === '1', `intrări: ${create}`);
    const cuParola = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE CAST(detalii AS CHAR) LIKE '%${parolaAdminului}%'`);
    verifica('Nicio intrare din jurnal nu conține parola temporară a administratorului nou', cuParola === '0', acopera(`intrări: ${cuParola}`));
  }

  final();
}

main().catch(e => { console.log(`${ROSU}Eroare: ${acopera(e.message)}${RESET}${e.stderr ? `
${GRI}${acopera(String(e.stderr).slice(0, 400))}${RESET}` : ''}`); process.exit(1); });
