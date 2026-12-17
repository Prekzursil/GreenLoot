// GreenLoot - verificarea remedierii auditului din 16 decembrie 2026 (docs/security.md)
//
// Rulează contra unei instanțe în Development cu datele demo, pe o bază de date PROASPĂTĂ
// (reset înainte), ca ULTIMUL suite dintr-un grup:
//   - schimbă datele demo (rulează scenariile 7-10 din documentul de scenarii);
//   - consumă la final limitele pe minut ale adresei de proveniență.
//
//   $env:PAROLA_DEMO="<parola conturilor demo>"; $env:PAROLA_BD="<parola utilizatorului greenloot>"
//   node audit-remediere.mjs               # totul, afară de reamintire
//   node audit-remediere.mjs reamintire    # după o repornire a API-ului: reamintirea cu 24 h înainte
//
// Opțional (valorile nu apar niciodată în ieșire):
//   $env:CHEIE_API="<cheia Jwt a instanței>", $env:CHEIE_VECHE="<cheia care a fost cândva în repository>"
//   => un token semnat cu cheia instanței e acceptat (martor pozitiv), unul semnat cu cheia veche e refuzat.
//   $env:STARE="<fișier>"  unde se ține id-ul acțiunii pentru pasul „reamintire”
//     (implicit: greenloot-audit-remediere.json în directorul temporar)

import { execFileSync } from 'node:child_process';
import { createHmac } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import os from 'node:os';
import path from 'node:path';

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
  console.error('Lipsește PAROLA_DEMO: parola conturilor demo (Demo:Parola), de ex. $env:PAROLA_DEMO="..."');
  process.exit(2);
}
const PAROLA_DEMO = process.env.PAROLA_DEMO;
const PAROLA_BD = process.env.PAROLA_BD ?? '';            // utilizatorul greenloot din MySQL (doar pentru verificări directe)
const PAROLA_NOUA = 'Noua-Parola-12345!';
// parola cu care contul din verificarea schimbării parolei (R-67) își schimbă parola: alta decât cea cu care
// s-a înregistrat, tot necunoscută în afara suitei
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
// un token de sesiune, iar acest text ajunge în consolă și în jurnalul suitei
const acopera = text => String(text ?? '')
  .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
  .replace(new RegExp([PAROLA_DEMO, PAROLA_SCHIMBATA, PAROLA_NOUA].map(p => p.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')).join('|'), 'g'), '<parolă>');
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
  const email = `audit.${nume}.${Date.now()}@greenloot.test`;
  const r = await api('POST', '/api/auth/inregistrare', {
    body: { nume: 'Audit', prenume: nume, email, parola: PAROLA_NOUA, orasId: 1, consimtamantGdpr: true }
  });
  return r.status === 201 && r.json?.token ? { email, token: r.json.token } : { email, token: null, r };
}

// ---------- MySQL prin docker (doar verificări care privesc schema și jurnalul) ----------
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
      { encoding: 'utf8', stdio: ['pipe', 'pipe', 'pipe'], env: { ...process.env, MYSQL_PWD: PAROLA_BD } }).trim();
  } catch (e) {
    return `EROARE: ${String(e.stderr ?? e.message).trim().slice(0, 200)}`;
  }
}

// ---------- ajutoare ----------
function zi(zile, ora, minut = 0) {
  const d = new Date(Date.now() + zile * 86_400_000);
  d.setUTCHours(ora, minut, 0, 0);
  return d.toISOString();
}
function pesteOre(ore, durata) {
  const d = new Date(Date.now() + ore * 3_600_000);
  d.setUTCSeconds(0, 0);
  return [d.toISOString(), new Date(d.getTime() + durata * 3_600_000).toISOString()];
}
function cerereActiune(titlu, extra = {}) {
  return {
    titlu, orasId: 1, descriere: 'Creată de audit-remediere.mjs',
    inceput: zi(5, 8), sfarsit: zi(5, 12),
    nrLocuri: 20, materialeIds: [1, 2],
    echipament: 'Saci', tinuta: 'Haine comode', instructiuni: 'Ne vedem la intrare.',
    ...extra
  };
}
const tipuri = r => (r.json?.elemente ?? []).map(n => n.tip);
const sleep = ms => new Promise(res => setTimeout(res, ms));

// token JWT HS256, exact cum îl face serverul (sub, email, role; issuer și audience „GreenLoot”)
function tokenSemnat(cheie, claims) {
  const b64 = s => Buffer.from(s, 'utf8').toString('base64url');
  const cap = b64(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const corp = b64(JSON.stringify({ iss: 'GreenLoot', aud: 'GreenLoot', exp: Math.floor(Date.now() / 1000) + 600, ...claims }));
  const semn = createHmac('sha256', cheie).update(`${cap}.${corp}`).digest('base64url');
  return `${cap}.${corp}.${semn}`;
}

async function notificari(token) {
  const r = await api('GET', '/api/eu/notificari', { token });
  return r.status === 200 ? r.json : null;
}
const progres = async token => (await api('GET', '/api/eu/progres', { token })).json;
const scor = async token => (await api('GET', '/api/coordonator/scor', { token })).json;

// ============================================================ „reamintire” ============================================================
async function reamintire() {
  sectiune('Reamintirea cu 24 h înainte (după repornirea API-ului)');
  const stare = JSON.parse(readFileSync(process.env.STARE ?? path.join(os.tmpdir(), 'greenloot-audit-remediere.json'), 'utf8'));
  const token = await login(stare.email, PAROLA_NOUA);
  if (!verifica('Voluntarul din pasul de pregătire se autentifică', !!token)) return final();
  const n = await notificari(token);
  const deLaActiune = (n?.elemente ?? []).filter(x => x.tip === 'REAMINTIRE_ACTIUNE' && x.link === `/a/${stare.slug}`);
  verifica('Exact o notificare REAMINTIRE_ACTIUNE pentru acțiune, cu linkul acțiunii', deLaActiune.length === 1,
    JSON.stringify((n?.elemente ?? []).map(x => `${x.tip} ${x.link}`)));
  verifica('Textul reamintirii conține titlul acțiunii', !!deLaActiune[0]?.mesaj?.includes('Audit - reamintire'), deLaActiune[0]?.mesaj);
  if (container) {
    const jurnal = Number(sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'REAMINTIRE_ACTIUNE' AND entitate_id = '${stare.actiuneId}'`));
    verifica('Un singur marcaj REAMINTIRE_ACTIUNE în jurnal pentru acțiune', jurnal === 1, `găsite: ${jurnal}`);
  }
  return final();
}

// ============================================================ main ============================================================
async function main() {
  if (process.argv[2] === 'reamintire') return reamintire();
  console.log(`GreenLoot - verificarea remedierii auditului (${BASE})`);
  const marca = Date.now();

  // --------------------------------------------------------------- 1. sănătate
  sectiune('1. Sănătate (endpoint nou)');
  let r = await api('GET', '/api/health').catch(e => ({ status: 0, text: String(e) }));
  if (!verifica('GET /api/health -> 200 {"status":"ok"}', r.status === 200 && r.json?.status === 'ok', scurt(r))) return final();
  r = await api('GET', '/api/health?complet=true');
  if (!verifica('GET /api/health?complet=true -> 200 (baza de date răspunde)', r.status === 200 && r.json?.status === 'ok', scurt(r))) return final();
  r = await api('GET', '/api/health');
  {
    // în antete, nu în corp: „Server: nginx” (fără versiune) e în regulă, o versiune de server sau de cadru nu e
    const antete = [...r.antete.entries()].map(([k, v]) => `${k}: ${v}`);
    // „Server: Kestrel” (API-ul adresat direct) și „Server: nginx” (în spatele front end-ului) sunt doar
    // numele produsului; o versiune (nginx/1.28) sau un antet al cadrului (X-Powered-By, X-AspNet-Version) nu
    const dezvaluie = antete.filter(h => /^server\s*:\s*\S+\//i.test(h) || /^x-(powered-by|aspnet[a-z-]*|[a-z-]*version)\s*:/i.test(h));
    verifica('Răspunsul de sănătate nu dezvăluie versiunea serverului și niciun antet de cadru', dezvaluie.length === 0,
      antete.filter(h => /^(server|x-)/i.test(h)).join(' | ').slice(0, 160));
  }

  try { container = PAROLA_BD ? gasesteContainer() : null; } catch { container = null; }
  if (!container) sari('Verificările directe în MySQL', 'PAROLA_BD lipsește sau containerul MySQL (port 3307) nu e găsit');

  // --------------------------------------------------------------- 1b. filtrele din listă (CF-V02)
  // trebuie să ruleze înainte de a crea orice acțiune: totalurile sunt cele ale datelor demo proaspete
  sectiune('1b. Filtrele după material și după locuri libere (CF-V02)');
  const listaFiltrata = async qs => (await api('GET', `/api/actiuni?dimensiunePagina=100${qs}`)).json;
  const total = async qs => (await listaFiltrata(qs))?.total;
  verifica('Lista fără filtre: 8 acțiuni aprobate care nu au început', await total('') === 8, `total: ${await total('')}`);
  verifica('Filtrul „material” (Plastic): 6 acțiuni', await total('&material=1') === 6, `total: ${await total('&material=1')}`);
  verifica('Filtrul „material” (Hârtie și carton): 2 acțiuni', await total('&material=2') === 2, `total: ${await total('&material=2')}`);
  verifica('Filtrul „material” (Sticlă): 2 acțiuni', await total('&material=3') === 2, `total: ${await total('&material=3')}`);
  verifica('Material necunoscut: listă goală, fără eroare', await total('&material=999') === 0, `total: ${await total('&material=999')}`);
  r = await api('GET', '/api/actiuni?material=0');
  verifica('material=0 -> 400 (eroare pe „Material”)', r.status === 400 && areEroare(r, 'Material'), detaliiErori(r));
  r = await api('GET', '/api/actiuni?material=-3');
  verifica('material=-3 -> 400', r.status === 400, scurt(r));
  r = await api('GET', '/api/actiuni?material=abc');
  verifica('material=abc -> 400, cu mesajul de legare în română', r.status === 400 && /Valoarea „abc” nu este validă/.test(mesajEroare(r, 'Material')), detaliiErori(r));
  r = await api('GET', '/api/actiuni?regiuneId=0');
  verifica('regiuneId=0 -> 400 (același tratament ca material)', r.status === 400 && areEroare(r, 'RegiuneId'), detaliiErori(r));
  r = await api('GET', '/api/actiuni?orasId=-1');
  verifica('orasId=-1 -> 400', r.status === 400 && areEroare(r, 'OrasId'), detaliiErori(r));
  r = await api('GET', '/api/actiuni?doarLocuriLibere=da');
  verifica('doarLocuriLibere=da -> 400', r.status === 400, scurt(r));
  const libere = await listaFiltrata('&doarLocuriLibere=true');
  verifica('„Doar cu locuri libere”: 7 acțiuni (lipsește cea fără locuri), toate cu loc liber',
    libere?.total === 7 && libere.elemente.length === 7 && libere.elemente.every(a => a.locuriLibere > 0),
    `total: ${libere?.total}, locuri libere: ${(libere?.elemente ?? []).map(a => a.locuriLibere).join(',')}`);
  const bucuresti = await listaFiltrata('&orasId=1');
  verifica('București: 3 acțiuni, dintre care una fără locuri libere', bucuresti?.total === 3 && bucuresti.elemente.some(a => a.locuriLibere === 0),
    JSON.stringify((bucuresti?.elemente ?? []).map(a => `${a.titlu}:${a.locuriLibere}`)));
  verifica('București + doar cu locuri libere: 2 (filtrele se combină)', await total('&orasId=1&doarLocuriLibere=true') === 2, `total: ${await total('&orasId=1&doarLocuriLibere=true')}`);
  verifica('București + Plastic + locuri libere: 2', await total('&orasId=1&material=1&doarLocuriLibere=true') === 2, `total: ${await total('&orasId=1&material=1&doarLocuriLibere=true')}`);
  verifica('Hârtie și carton + doarLocuriLibere=false: 2', await total('&material=2&doarLocuriLibere=false') === 2, `total: ${await total('&material=2&doarLocuriLibere=false')}`);
  const harta = async qs => (await api('GET', `/api/harta/actiuni${qs}`)).json;
  verifica('Hartă, București: 3', (await harta('?orasId=1'))?.total === 3, `total: ${(await harta('?orasId=1'))?.total}`);
  verifica('Hartă, București + doar cu locuri libere: 2', (await harta('?orasId=1&doarLocuriLibere=true'))?.total === 2);
  verifica('Hartă, material=5: 2', (await harta('?material=5'))?.total === 2, `total: ${(await harta('?material=5'))?.total}`);
  r = await api('GET', '/api/harta/actiuni?material=0');
  verifica('Hartă, material=0 -> 400', r.status === 400, scurt(r));

  // --------------------------------------------------------------- 2. migrația pe o bază reală
  sectiune('2. Migrația Audit_LimiteSiReguli, pe baza de date reală');
  if (container) {
    const migratii = Number(sql("SELECT COUNT(*) FROM __EFMigrationsHistory WHERE migration_id = '20261216002822_Audit_LimiteSiReguli'"));
    verifica('Migrația e în istoricul EF', migratii === 1, `găsite: ${migratii}`);
    const titlu = sql("SELECT character_maximum_length FROM information_schema.columns WHERE table_schema = DATABASE() AND table_name = 'actiune' AND column_name = 'titlu'");
    verifica('actiune.titlu are 200 de caractere (era 120)', titlu === '200', `lungime: ${titlu}`);
    const unice = Number(sql("SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND table_name = 'tranzactie_puncte' AND index_name = 'ix_tranzactie_puncte_inscriere_id_moneda_motiv' AND non_unique = 0"));
    verifica('Cheia unică a registrului de puncte există (o singură acordare de un fel pe înscriere)', unice >= 3, `coloane în index: ${unice}`);
    const parametri = Object.fromEntries(sql("SELECT CONCAT(cheie, '=', valoare) FROM parametru_gamificare WHERE cheie IN ('MAX_RECUNOASTERI_ACTIUNE','ACTIUNI_MINIME_SCOR','PRAG_SILVICULTOR','PRAG_PAZITOR')")
      .split(/\r?\n/).filter(Boolean).map(l => l.split('=')));
    verifica('Cei patru parametri noi sunt în baza (3 / 2 / 60 / 80)',
      Number(parametri.MAX_RECUNOASTERI_ACTIUNE) === 3 && Number(parametri.ACTIUNI_MINIME_SCOR) === 2
      && Number(parametri.PRAG_SILVICULTOR) === 60 && Number(parametri.PRAG_PAZITOR) === 80, JSON.stringify(parametri));
    const trigger = sql("SELECT ACTION_STATEMENT FROM information_schema.triggers WHERE trigger_schema = DATABASE() AND trigger_name = 't_recunoastere_bi'");
    verifica('Trigger-ul de recunoașteri citește limita din parametri (nu mai e 3 hardcodat)', /MAX_RECUNOASTERI_ACTIUNE/i.test(trigger));
    const coloane = sql("SELECT GROUP_CONCAT(CONCAT(table_name, '.', column_name, '=', character_maximum_length) ORDER BY table_name, column_name) FROM information_schema.columns WHERE table_schema = DATABASE() AND ((table_name = 'actiune' AND column_name IN ('descriere', 'instructiuni', 'echipament', 'tinuta', 'slug')) OR (table_name = 'notificare' AND column_name = 'mesaj') OR (table_name = 'feedback' AND column_name = 'comentariu'))");
    verifica('Restul limitelor din migrație (2000 / 220 / 1000)',
      /actiune\.descriere=2000/.test(coloane) && /actiune\.slug=220/.test(coloane) && /notificare\.mesaj=1000/.test(coloane) && /feedback\.comentariu=1000/.test(coloane), coloane);
  }

  // --------------------------------------------------------------- conturi
  sectiune('Conturile pentru verificări');
  const admin = await login('admin@greenloot.test');
  const mihai = await login('coordonator@greenloot.test');
  const andrei = await login('coordonator3@greenloot.test');
  const ana = await login('voluntar@greenloot.test');
  const radu = await login('voluntar2@greenloot.test');
  const maria = await login('voluntar3@greenloot.test');
  if (!verifica('Autentificare: admin, Mihai, Andrei, Ana, Radu, Maria', !!(admin && mihai && andrei && ana && radu && maria))) return final();

  // --------------------------------------------------------------- 3. limite de intrare
  sectiune('3. Limite de intrare (SEC-05, SEC-19, corpul cererii)');
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - corp prea mare', { descriere: 'x'.repeat(1_100_000) }) });
  verifica('Cerere de peste 1 MB -> 413, fără să fie citită', r.status === 413, scurt(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('A'.repeat(201)) });
  verifica('Titlu de 201 caractere -> 400 (eroare pe „titlu”)', r.status === 400 && areEroare(r, 'titlu'), detaliiErori(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - descriere lungă', { descriere: 'x'.repeat(2001) }) });
  verifica('Descriere de 2001 caractere -> 400', r.status === 400 && areEroare(r, 'descriere'), detaliiErori(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - fără material', { materialeIds: [] }) });
  verifica('Niciun material ales -> 400 (eroare pe „materialeIds”)', r.status === 400 && areEroare(r, 'materialeIds'), detaliiErori(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - locuri', { nrLocuri: 10001 }) });
  verifica('nrLocuri peste 10000 -> 400', r.status === 400, detaliiErori(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - durată', { sfarsit: zi(5, 8 + 25) }) });
  verifica('Durată de 25 de ore -> 400', r.status === 400, detaliiErori(r));
  for (const [cale, nume] of [['?pagina=0', 'pagina 0'], ['?pagina=100001', 'pagina 100001'], ['?dimensiunePagina=101', 'dimensiunePagina 101'], ['?pagina=abc', 'pagina care nu e număr']]) {
    r = await api('GET', `/api/actiuni${cale}`);
    verifica(`${nume} -> 400`, r.status === 400, scurt(r));
  }
  r = await api('GET', '/api/actiuni?pagina=100000&dimensiunePagina=100');
  verifica('pagina 100000 cu dimensiunePagina 100 -> 200 (fără depășire aritmetică)', r.status === 200, scurt(r));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('T'.repeat(200)) });
  verifica('Titlu de exact 200 caractere -> 201 (limita e inclusivă)', r.status === 201, scurt(r));

  // --------------------------------------------------------------- 4. cont: blocare, token, rol
  sectiune('4. Cont: blocare, schimbarea parolei, token-uri (SEC-01, SEC-03, SEC-11, SEC-14)');
  // înregistrarea are limita de 10 cereri pe minut și adresă, iar de aici și până la cei patru
  // voluntari noi din secțiunea 5 această suită trimite douăsprezece: fereastra care începe acum
  // trebuie să se închidă înainte de ultimele patru
  const fereastraInregistrari = Date.now();
  r = await api('POST', '/api/auth/inregistrare', {
    body: { nume: 'Audit', prenume: 'ParolaLunga', email: `audit.lung.${marca}@greenloot.test`, parola: 'A1a-'.repeat(33), orasId: 1, consimtamantGdpr: true }
  });
  verifica('Parolă de 132 de caractere la înregistrare -> 400, pe câmpul parolă', r.status === 400 && areEroare(r, 'Parola'), detaliiErori(r));

  const blocat = await inregistreaza('blocat');
  if (!verifica('Cont nou pentru testul de blocare', !!blocat.token, scurt(blocat.r ?? {}))) return final();
  const gresite = [];
  for (let i = 0; i < 5; i++) gresite.push((await api('POST', '/api/auth/autentificare', { body: { email: blocat.email, parola: 'Gresita-12345a!' } })).status);
  verifica('Cinci parole greșite -> câte un 401', gresite.every(s => s === 401), gresite.join(','));
  r = await api('POST', '/api/auth/autentificare', { body: { email: blocat.email, parola: PAROLA_NOUA } });
  verifica('Al șaselea încerc, chiar cu parola bună -> 423 (cont blocat)', r.status === 423, scurt(r));
  verifica('Mesajul de blocare spune că e vorba de prea multe încercări', /blocat|încercări/i.test(r.json?.detail ?? r.json?.title ?? ''), scurt(r));

  // cererile trimise odată: încercarea se rezervă înainte de verificarea parolei, deci din zece parole greșite
  // ajung la verificare cel mult cinci, iar restul primesc refuzul de blocare fără nicio verificare
  {
    const concurent = await inregistreaza('concurent');
    const trimise = await Promise.all(Array.from({ length: 10 }, () =>
      api('POST', '/api/auth/autentificare', { body: { email: concurent.email, parola: 'Gresita-12345a!' } })));
    const verificate = trimise.filter(x => x.status === 401).length;
    const blocate = trimise.filter(x => x.status === 423).length;
    const limitate = trimise.filter(x => x.status === 429).length;
    verifica('Zece parole greșite trimise odată: cel mult cinci ajung la verificare, restul primesc 423',
      verificate >= 1 && verificate <= 5 && blocate === 10 - verificate - limitate,
      `${verificate} verificate (401), ${blocate} blocate (423), ${limitate} limitate de 429 pe minut, alte răspunsuri: ${trimise.filter(x => ![401, 423, 429].includes(x.status)).map(x => x.status).join(',') || 'none'}`);
    r = await api('POST', '/api/auth/autentificare', { body: { email: concurent.email, parola: PAROLA_NOUA } });
    verifica('După rafală, contul e blocat: parola bună -> 423', r.status === 423, scurt(r));
  }

  // (un cont blocat răspunde 423, prin construcție: clientul arată mesajul de blocare)
  const existent = await inregistreaza('existent');
  const r1 = await api('POST', '/api/auth/autentificare', { body: { email: existent.email, parola: 'Gresita-12345a!' } });
  const r2 = await api('POST', '/api/auth/autentificare', { body: { email: `nimeni.${marca}@greenloot.test`, parola: 'Gresita-12345a!' } });
  verifica('Parolă greșită pe un cont existent și pe o adresă fără cont: răspuns identic (fără enumerare)',
    r1.status === r2.status && r1.json?.title === r2.json?.title && r1.json?.detail === r2.json?.detail,
    `${r1.status} / ${r2.status}: ${r1.json?.detail} | ${r2.json?.detail}`);

  const parola = await inregistreaza('parola');
  if (!verifica('Cont nou pentru testul de schimbare a parolei', !!parola.token, scurt(parola.r ?? {}))) return final();
  const schimba = curenta => api('PUT', '/api/cont/parola', { token: parola.token, body: { parolaCurenta: curenta, parolaNoua: PAROLA_NOUA } });
  const incercari = [];
  for (let i = 0; i < 5; i++) incercari.push((await schimba('Gresita-12345a!')).status);
  verifica('Cinci parole curente greșite -> respinse, dar fără 429', incercari.every(s => s >= 400 && s < 500 && s !== 429), incercari.join(','));
  r = await schimba('Gresita-12345a!');
  verifica('A șasecea încercare greșită -> 429 (limita pe cont)', r.status === 429, scurt(r));
  verifica('429 limitii pe cont vine cu Retry-After: un număr de secunde între 1 și 600 (fereastra de 10 minute)',
    r.status === 429 && /^\d+$/.test(r.retryAfter ?? '') && Number(r.retryAfter) >= 1 && Number(r.retryAfter) <= 600,
    `Retry-After: ${r.retryAfter}`);
  r = await api('PUT', '/api/cont/parola', { token: parola.token, body: { parolaCurenta: PAROLA_NOUA, parolaNoua: 'Alta-Parola-12345!' } });
  verifica('Cât fereastra e activă, și parola bună e refuzată cu 429', r.status === 429, scurt(r));
  r = await api('PUT', '/api/cont/parola', { token: parola.token, body: { parolaCurenta: 'A1a-'.repeat(33), parolaNoua: PAROLA_NOUA } });
  verifica('Parolă de 132 de caractere la schimbare -> 400, pe câmpul parolaCurenta (nu pe parolaNoua)',
    r.status === 400 && areEroare(r, 'parolaCurenta') && !areEroare(r, 'parolaNoua'), detaliiErori(r));

  // și aici locul se ia înainte de verificare: din zece parole curente greșite trimise odată, cel mult cinci
  // ajung la verificare, restul primesc 429
  {
    const concurent = await inregistreaza('parolaConcurent');
    const trimise = await Promise.all(Array.from({ length: 10 }, () =>
      api('PUT', '/api/cont/parola', { token: concurent.token, body: { parolaCurenta: 'Gresita-12345a!', parolaNoua: PAROLA_NOUA } })));
    const verificate = trimise.filter(x => x.status >= 400 && x.status < 500 && x.status !== 429).length;
    const limitate = trimise.filter(x => x.status === 429).length;
    const altele = trimise.filter(x => !(x.status >= 400 && x.status < 500)).map(x => x.status).join(',');
    verifica('Zece parole curente greșite trimise odată: cel mult cinci ajung la verificare, restul primesc 429',
      verificate >= 1 && verificate <= 5 && limitate === 10 - verificate && !altele,
      `${verificate} verificate, ${limitate} limitate (429), alte răspunsuri: ${altele || 'none'}`);
  }

  // o parolă nouă refuzată de reguli, cu parola curentă corectă, nu e o încercare de ghicire a parolei
  // curente: locul se eliberează, deci nici după șase astfel de cereri contul nu e limitat (același cont ca
  // la verificarea enumerării, care nu a folosit până acum schimbarea parolei)
  {
    const respinse = [];
    for (let i = 0; i < 6; i++) {
      respinse.push(await api('PUT', '/api/cont/parola', {
        token: existent.token, body: { parolaCurenta: PAROLA_NOUA, parolaNoua: 'FaraCifra-!' }
      }));
    }
    verifica('Șase parole noi refuzate de reguli, cu parola curentă corectă -> câte un 400 pe „parolaNoua”, niciodată 429',
      respinse.every(x => x.status === 400 && areEroare(x, 'parolaNoua') && !areEroare(x, 'parolaCurenta')),
      respinse.map(x => x.status).join(','));
    r = await api('PUT', '/api/cont/parola', {
      token: existent.token, body: { parolaCurenta: 'Gresita-12345a!', parolaNoua: PAROLA_NOUA }
    });
    verifica('După ele o parolă curentă greșită mai trece de limită (400 pe „parolaCurenta”, nu 429)',
      r.status === 400 && areEroare(r, 'parolaCurenta'), scurt(r));
  }

  // schimbarea parolei reușită (R-67): răspunsul e 200 cu { token, expiraLa }, nu 204. Parola nouă aduce o ștampă
  // nouă a contului, pe care o poartă numai tokenul din răspuns; tokenurile deținute înainte de schimbare, ale
  // tuturor sesiunilor contului, sunt refuzate din prima cerere de după, fără așteptare
  {
    const schimbata = await inregistreaza('schimbata');
    const altaSesiune = schimbata.token ? await login(schimbata.email, PAROLA_NOUA) : null;
    if (!verifica('Cont nou cu două sesiuni pentru verificarea schimbării parolei',
      !!schimbata.token && !!altaSesiune && altaSesiune !== schimbata.token, schimbata.token ? '' : scurt(schimbata.r ?? {}))) {
      sari('Schimbarea parolei și tokenurile de dinainte de ea', 'contul nou nu s-a putut crea sau autentifica');
    } else {
      r = await api('PUT', '/api/cont/parola', { token: schimbata.token, body: { parolaCurenta: PAROLA_NOUA, parolaNoua: PAROLA_SCHIMBATA } });
      const proaspat = r.status === 200 ? r.json?.token : null;
      verifica('Schimbarea parolei -> 200 cu { token, expiraLa } (nu 204), cu un token nou și termenul lui',
        r.status === 200 && typeof proaspat === 'string' && proaspat.length > 20 && !Number.isNaN(Date.parse(r.json?.expiraLa)),
        r.status === 200 ? `câmpuri: ${Object.keys(r.json ?? {}).join(',')}` : scurt(r));
      r = await api('GET', '/api/cont', { token: schimbata.token });
      verifica('Token-ul deținut înainte de schimbare e refuzat din prima cerere de după (401, fără așteptare)', r.status === 401, scurt(r));
      r = await api('GET', '/api/cont', { token: altaSesiune });
      verifica('Token-ul celeilalte sesiuni a contului, deschisă înainte de schimbare, e refuzat și el (401)', r.status === 401, scurt(r));
      r = await api('GET', '/api/cont', { token: proaspat });
      verifica('Token-ul din răspuns merge (200 la /api/cont)', r.status === 200, scurt(r));
      r = await api('POST', '/api/auth/autentificare', { body: { email: schimbata.email, parola: PAROLA_NOUA } });
      verifica('Cu parola veche nu se mai poate autentifica (401)', r.status === 401, scurt(r));
      r = await api('POST', '/api/auth/autentificare', { body: { email: schimbata.email, parola: PAROLA_SCHIMBATA } });
      verifica('Cu parola nouă autentificarea reușește și nu cere schimbarea parolei',
        r.status === 200 && !!r.json?.token && r.json?.trebuieSchimbataParola === false,
        r.status === 200 ? `trebuieSchimbataParola: ${JSON.stringify(r.json?.trebuieSchimbataParola)}` : scurt(r));
      if (container) {
        const idSchimbata = sql(`SELECT id FROM utilizator WHERE email = '${schimbata.email}'`);
        const jurnal = sql(`SELECT COUNT(*) FROM jurnal_audit WHERE operatie = 'SCHIMBARE_PAROLA' AND entitate_id = '${idSchimbata}'`);
        verifica('Jurnalul are exact o intrare SCHIMBARE_PAROLA pentru cont', jurnal === '1', `găsite: ${acopera(jurnal)}`);
      }
    }
  }

  if (process.env.CHEIE_API && process.env.CHEIE_VECHE) {
    // tokenul poartă și ștampa contului (R-67): un token fără ea, cum erau cele emise înainte de această
    // verificare, e refuzat pentru un cont care are ștampă. Ștampa se citește din baza de date și nu se tipărește
    const idAdmin = container ? sql("SELECT id FROM utilizator WHERE email = 'admin@greenloot.test'") : null;
    const stampaAdmin = container ? sql("SELECT security_stamp FROM utilizator WHERE email = 'admin@greenloot.test'") : '';
    const claims = { sub: idAdmin, email: 'admin@greenloot.test', role: 'ADMIN' };
    if (idAdmin && /^[A-Za-z0-9-]{8,}$/.test(stampaAdmin)) {
      r = await api('GET', '/api/admin/actiuni-propuse', { token: tokenSemnat(process.env.CHEIE_API, { ...claims, stamp: stampaAdmin }) });
      verifica('Martor pozitiv: token semnat cu cheia instanței -> acceptat (200)', r.status === 200, scurt(r));
      r = await api('GET', '/api/admin/actiuni-propuse', { token: tokenSemnat(process.env.CHEIE_API, claims) });
      verifica('Același token, dar fără ștampa contului (cum erau cele emise înainte de verificarea ștampii) -> 401', r.status === 401, scurt(r));
      r = await api('GET', '/api/admin/actiuni-propuse', { token: tokenSemnat(process.env.CHEIE_API, { ...claims, stamp: `${stampaAdmin}x` }) });
      verifica('Token semnat cu cheia instanței, dar cu altă ștampă -> 401', r.status === 401, scurt(r));
      r = await api('GET', '/api/admin/actiuni-propuse', { token: tokenSemnat(process.env.CHEIE_VECHE, { ...claims, stamp: stampaAdmin }) });
      verifica('Token de administrator semnat cu vechea cheie din repository -> 401', r.status === 401, scurt(r));
    } else sari('Token-ul semnat cu vechea cheie', 'fără acces la baza de date (id-ul sau ștampa administratorului)');
  } else sari('Token-ul semnat cu vechea cheie', 'CHEIE_API și CHEIE_VECHE nu sunt setate');

  if (container) {
    const suspendat = await inregistreaza('suspendat');
    if (suspendat.token) {
      r = await api('GET', '/api/cont', { token: suspendat.token });
      verifica('Cont nou: /api/cont -> 200', r.status === 200, scurt(r));
      sql(`UPDATE utilizator SET status = 'SUSPENDAT' WHERE email = '${suspendat.email}'`);
      r = await api('GET', '/api/cont', { token: suspendat.token });
      const imediat = r.status;
      await sleep(31_000);                       // starea contului se ține în cache 30 de secunde
      r = await api('GET', '/api/cont', { token: suspendat.token });
      verifica('Cont suspendat: token-ul vechi nu mai e acceptat (401) în maximum 30 de secunde', r.status === 401, `imediat: ${imediat}, după 31 s: ${r.status}`);
      r = await api('POST', '/api/auth/autentificare', { body: { email: suspendat.email, parola: PAROLA_NOUA } });
      verifica('Cont suspendat nu se poate autentifica', r.status >= 400, scurt(r));
    }
  } else sari('Cont suspendat', 'fără acces la baza de date');

  // --------------------------------------------------------------- 5. fluxuri
  sectiune('5. Fluxuri: publicare directă, anunțuri, înscrieri, anulare (EPIC 1, CR-1.1, CR-1.5, SEC-15)');
  let s = await scor(andrei);
  if (!verifica('Andrei are rangul „Păzitor al pădurii” (88)', s?.rang === 'PAZITOR' && s.scor === 88, JSON.stringify(s))) { /* continuă: pașii lui Andrei sar */ }
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - publicare directă') });
  const direct = r.json ?? {};
  if (verifica('Andrei propune -> 201, APROBATĂ (fără moderare)', r.status === 201 && direct.status === 'APROBATA', scurt(r))) {
    r = await api('GET', `/api/actiuni/${direct.slug}`);
    verifica('Acțiunea publicată direct e în lista publică (detaliile răspund)', r.status === 200, scurt(r));
    if (container) {
      const jurnal = sql(`SELECT operatie FROM jurnal_audit WHERE entitate_id = '${direct.id}' ORDER BY id`).split(/\r?\n/);
      verifica('Jurnalul are PROPUNERE_ACTIUNE și PUBLICARE_DIRECTA_ACTIUNE', jurnal.includes('PROPUNERE_ACTIUNE') && jurnal.includes('PUBLICARE_DIRECTA_ACTIUNE'), jurnal.join(','));
    }
  }
  s = await scor(mihai);
  verifica('Mihai are rangul „Nou” (scor 50)', s?.rang === 'NOU' && s.scor === 50, JSON.stringify(s));
  r = await api('POST', '/api/actiuni', { token: mihai, body: cerereActiune('Audit - propunere Mihai') });
  const propunere = r.json ?? {};
  if (verifica('Mihai propune -> 201, PROPUSĂ', r.status === 201 && propunere.status === 'PROPUSA', scurt(r)) && container) {
    const jurnal = sql(`SELECT operatie FROM jurnal_audit WHERE entitate_id = '${propunere.id}' ORDER BY id`).split(/\r?\n/);
    verifica('Jurnalul lui Mihai nu are PUBLICARE_DIRECTA_ACTIUNE', !jurnal.includes('PUBLICARE_DIRECTA_ACTIUNE'), jurnal.join(','));
  }
  r = await api('POST', `/api/actiuni/${propunere.id}/anunt`, { token: mihai, body: { mesaj: 'Se anulează?' } });
  verifica('Anunț la o acțiune care nu e APROBATĂ -> 409', r.status === 409, scurt(r));

  await sleep(Math.max(0, 61_000 - (Date.now() - fereastraInregistrari)));   // vezi „fereastraInregistrari”
  const v1 = await inregistreaza('v1'), v2 = await inregistreaza('v2'), v3 = await inregistreaza('v3'), v4 = await inregistreaza('v4');
  if (!verifica('Patru voluntari noi', !!(v1.token && v2.token && v3.token && v4.token))) return final();

  r = await api('POST', `/api/admin/actiuni/${propunere.id}/aprobare`, { token: admin });
  verifica('Administratorul aprobă propunerea lui Mihai -> 200', r.status === 200, scurt(r));
  const nm = await notificari(mihai);
  verifica('Mihai a primit ACTIUNE_APROBATA', tipuri({ json: nm }).includes('ACTIUNE_APROBATA'), JSON.stringify(nm?.elemente?.slice(0, 3).map(x => x.tip)));

  r = await api('POST', `/api/actiuni/${propunere.id}/inscrieri`, { token: v1.token });
  verifica('Înscriere -> 200, cu statusul înscrierii în răspuns', r.status === 200 && r.json?.statusInscriere === 'INSCRIS', scurt(r));
  const nv1 = await notificari(v1.token);
  const confirmare = (nv1?.elemente ?? []).find(x => x.tip === 'INSCRIERE_CONFIRMATA');
  verifica('Voluntarul a primit INSCRIERE_CONFIRMATA cu linkul acțiunii', !!confirmare && confirmare.link === `/a/${propunere.slug}`, JSON.stringify(nv1?.elemente?.map(x => `${x.tip} ${x.link}`)));

  r = await api('POST', `/api/actiuni/${propunere.id}/anunt`, { token: mihai, body: { mesaj: '   ' } });
  verifica('Anunț fără text -> 400', r.status === 400, scurt(r));
  r = await api('POST', `/api/actiuni/${propunere.id}/anunt`, { token: andrei, body: { mesaj: 'Nu e acțiunea mea.' } });
  verifica('Anunț de la alt coordonator -> 403', r.status === 403, scurt(r));
  r = await api('POST', `/api/actiuni/${propunere.id}/anunt`, { token: mihai, body: { mesaj: 'Ne vedem la ora 8, la intrarea principală.' } });
  verifica('Anunț -> 200, un voluntar notificat', r.status === 200 && r.json?.notificari === 1, scurt(r));
  const anunț = (await notificari(v1.token))?.elemente?.find(x => x.tip === 'ANUNT');
  verifica('Voluntarul a primit ANUNT cu textul anunțului', !!anunț && anunț.mesaj.includes('la intrarea principală') && anunț.link === `/a/${propunere.slug}`, anunț?.mesaj);

  // limita de cereri pe calea anunțurilor: 10 pe minut și adresă. Rulează după verificările funcționale
  // și într-o fereastră nouă de un minut, ca niciun apel anterior (409/400/403/200) să nu fi consumat
  // din cele 10 permise și niciun apel următor din secțiunea 5 să nu mai atingă /anunt. Se folosește
  // acțiunea publicată direct, fără voluntari înscriși.
  {
    await sleep(61_000);
    let trecute = 0, limitate = 0;
    for (let i = 0; i < 15; i++) {
      const x = await api('POST', `/api/actiuni/${direct.id}/anunt`, { token: andrei, body: { mesaj: `Anunț de verificare ${i}.` } });
      if (x.status === 200) trecute++;
      else if (x.status === 429 && /Prea multe cereri/i.test(x.json?.detail ?? '')) limitate++;
    }
    verifica('Anunțurile peste 10 pe minut și adresă -> 429 de la limita de cereri', trecute === 10 && limitate === 5, `${trecute} trecute, ${limitate} limitate`);
  }

  // reprograharea unei acțiuni aprobate (CR-1.5)
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - acțiune suprapusă', { inceput: zi(5, 13), sfarsit: zi(5, 17) }) });
  const suprapusa = r.json ?? {};
  r = await api('POST', `/api/actiuni/${suprapusa.id}/inscrieri`, { token: v1.token });
  verifica('Voluntarul se înscrie și la acțiunea de după-amiază -> 200', r.status === 200, scurt(r));
  const nInainte = tipuri({ json: await notificari(v1.token) }).filter(t => t === 'ACTIUNE_MODIFICATA').length;
  r = await api('PUT', `/api/actiuni/${propunere.id}`, { token: mihai, body: cerereActiune('Audit - propunere Mihai', { inceput: zi(5, 14), sfarsit: zi(5, 18) }) });
  verifica('Reprogramare peste o înscriere existentă a unui voluntar -> 409', r.status === 409, scurt(r));
  r = await api('PUT', `/api/actiuni/${propunere.id}`, { token: mihai, body: cerereActiune('Audit - propunere Mihai', { instructiuni: 'Aducți mănuși.' }) });
  verifica('Modificarea doar a instrucțiunilor -> 200', r.status === 200, scurt(r));
  const nDupa = tipuri({ json: await notificari(v1.token) }).filter(t => t === 'ACTIUNE_MODIFICATA').length;
  verifica('O modificare fără schimbarea programului nu notifică voluntarii', nDupa === nInainte, `${nInainte} -> ${nDupa}`);
  r = await api('PUT', `/api/actiuni/${propunere.id}`, { token: mihai, body: cerereActiune('Audit - propunere Mihai', { instructiuni: 'Aducți mănuși.', inceput: zi(5, 7), sfarsit: zi(5, 11) }) });
  const nProgram = tipuri({ json: await notificari(v1.token) }).filter(t => t === 'ACTIUNE_MODIFICATA').length;
  verifica('Reprogramare fără conflict -> 200 și voluntarii primesc ACTIUNE_MODIFICATA', r.status === 200 && nProgram === nInainte + 1, `${r.status}, ${nInainte} -> ${nProgram}`);
  if (container) {
    const jurnal = sql(`SELECT operatie FROM jurnal_audit WHERE entitate_id = '${propunere.id}' ORDER BY id`).split(/\r?\n/);
    verifica('Fiecare modificare e în jurnal (MODIFICARE_ACTIUNE de două ori)', jurnal.filter(o => o === 'MODIFICARE_ACTIUNE').length === 2, jurnal.join(','));
  }

  // retragerea târzie rămâne consemnată (SEC-15)
  const [inceputL, sfarsitL] = pesteOre(10, 4);
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - retragere târzie', { inceput: inceputL, sfarsit: sfarsitL }) });
  const tarzie = r.json ?? {};
  r = await api('POST', `/api/actiuni/${tarzie.id}/inscrieri`, { token: v2.token });
  verifica('Înscriere la o acțiune care începe în 10 ore -> 200', r.status === 200, scurt(r));
  r = await api('DELETE', `/api/actiuni/${tarzie.id}/inscrieri`, { token: v2.token });
  verifica('Retragere cu mai puțin de 24 h înainte -> 200, retragereTarzie = true', r.status === 200 && r.json?.retragereTarzie === true, scurt(r));
  r = await api('POST', `/api/actiuni/${tarzie.id}/inscrieri`, { token: v2.token });
  verifica('Reînscriere -> 200', r.status === 200, scurt(r));
  if (container) {
    const consemnata = sql(`SELECT retras_la IS NOT NULL FROM inscriere i JOIN utilizator u ON u.id = i.voluntar_id WHERE i.actiune_id = '${tarzie.id}' AND u.email = '${v2.email}'`);
    verifica('Retragerea târzie rămâne consemnată și după reînscriere', consemnata === '1', `retras_la consemnat: ${consemnata}`);
    const jurnal = sql(`SELECT operatie, COUNT(*) FROM jurnal_audit WHERE actor_id = (SELECT id FROM utilizator WHERE email = '${v2.email}') AND operatie IN ('INSCRIERE_ACTIUNE','RETRAGERE_ACTIUNE') GROUP BY operatie`).split(/\r?\n/).join('; ');
    verifica('Înscrierea și retragerea sunt în jurnal', /INSCRIERE_ACTIUNE\s+2/.test(jurnal) && /RETRAGERE_ACTIUNE\s+1/.test(jurnal), jurnal);
  }
  r = await api('DELETE', `/api/actiuni/${tarzie.id}/inscrieri`, { token: v2.token });
  verifica('A doua retragere -> 200, tot târzie', r.status === 200 && r.json?.retragereTarzie === true, scurt(r));

  // pregătirea reamintirii: verificată după o repornire a API-ului („node audit-remediere.mjs reamintire”)
  const [inceputR, sfarsitR] = pesteOre(2, 4);
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - reamintire', { inceput: inceputR, sfarsit: sfarsitR }) });
  const actReamintire = r.json ?? {};
  r = await api('POST', `/api/actiuni/${actReamintire.id}/inscrieri`, { token: v3.token });
  if (verifica('Acțiune aprobată care începe în 2 ore, cu un voluntar înscris', r.status === 200 && !!actReamintire.id, scurt(r))) {
    writeFileSync(process.env.STARE ?? path.join(os.tmpdir(), 'greenloot-audit-remediere.json'), JSON.stringify({ actiuneId: actReamintire.id, slug: actReamintire.slug, email: v3.email }));
    console.log(`  ${GRI}(id-ul acțiunii e păstrat pentru pasul „reamintire”, după repornirea API-ului)${RESET}`);
  }
  const tipuriV3 = tipuri({ json: await notificari(v3.token) });
  verifica('Încă nu s-a trimis nicio reamintire (jobul rulează la pornire și la fiecare 5 minute)', !tipuriV3.includes('REAMINTIRE_ACTIUNE'), tipuriV3.join(','));

  // anularea unei acțiuni cu înscriși (CR-1.1)
  r = await api('POST', `/api/actiuni/${propunere.id}/anulare`, { token: mihai, body: { motiv: 'METEO' } });
  verifica('Anularea acțiunii lui Mihai -> 200', r.status === 200, scurt(r));
  verifica('Voluntarul înscris a primit ACTIUNE_ANULATA', tipuri({ json: await notificari(v1.token) }).includes('ACTIUNE_ANULATA'));
  if (container) {
    const status = sql(`SELECT i.status FROM inscriere i JOIN utilizator u ON u.id = i.voluntar_id WHERE i.actiune_id = '${propunere.id}' AND u.email = '${v1.email}'`);
    verifica('Înscrierea voluntarului a devenit ANULAT (nu mai blochează intervalul)', status === 'ANULAT', status);
  }
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - același interval', { inceput: zi(5, 7), sfarsit: zi(5, 11) }) });
  const acelasiInterval = r.json ?? {};
  r = await api('POST', `/api/actiuni/${acelasiInterval.id}/inscrieri`, { token: v1.token });
  verifica('Voluntarul se poate înscrie la o acțiune cu intervalul celei anulate -> 200', r.status === 200, scurt(r));
  r = await api('POST', `/api/actiuni/${acelasiInterval.id}/inscrieri`, { token: v1.token });
  verifica('Înscriere dublă -> 409', r.status === 409, scurt(r));

  // „Coordonatori apreciați în regiunea ta” (W02) pe datele demo proaspete, ÎNAINTE de secțiunea 6:
  // Andrei are 3 acțiuni validate în Sudul Transilvaniei și 3 în Muntenia; egalitatea merge spre id-ul
  // mai mare (regiunea 3), deci Dan (Sibiu) îl vede pe Andrei, iar Ana (Muntenia) primește listă goală.
  // Secțiunea 6 validează încă o acțiune a lui Andrei în București (Muntenia), ceea ce îl mută acolo —
  // verificat imediat după secțiunea 6.
  const dan = await login('voluntar8@greenloot.test');
  const verificaApreciati = async (etapa, asteptatDan, asteptatAna) => {
    const andreiScor = (await scor(andrei))?.scor;
    const rDan = await api('GET', '/api/coordonatori-apreciati', { token: dan });
    const listaDan = Array.isArray(rDan.json) ? rDan.json : null;
    const okDan = asteptatDan
      ? (rDan.status === 200 && listaDan?.length === 1 && listaDan[0].nume === 'Stan' && listaDan[0].prenume === 'Andrei'
         && listaDan[0].institutie === 'Sibiu Verde' && listaDan[0].rang === 'PAZITOR' && listaDan[0].oras === 'Sibiu'
         && listaDan[0].scor === andreiScor && !('coordonatorId' in listaDan[0]))
      : (rDan.status === 200 && listaDan?.length === 0);
    verifica(`Coordonatori apreciați (${etapa}): Dan (Sibiu) ${asteptatDan ? 'îl vede pe Andrei Stan (Sibiu Verde, fără coordonatorId)' : 'primește listă goală'}`, okDan, scurt(rDan));
    const rAna = await api('GET', '/api/coordonatori-apreciati', { token: ana });
    const listaAna = Array.isArray(rAna.json) ? rAna.json : null;
    const okAna = asteptatAna
      ? (rAna.status === 200 && listaAna?.length === 1 && listaAna[0].nume === 'Stan' && listaAna[0].prenume === 'Andrei'
         && listaAna[0].institutie === 'Sibiu Verde' && listaAna[0].rang === 'PAZITOR' && listaAna[0].oras === 'Sibiu')
      : (rAna.status === 200 && listaAna?.length === 0);
    verifica(`Coordonatori apreciați (${etapa}): Ana (Muntenia) ${asteptatAna ? 'îl vede pe Andrei după mutarea în Muntenia' : 'primește listă goală'}`, okAna, scurt(rAna));
  };
  await verificaApreciati('date demo proaspete', true, false);
  r = await api('GET', '/api/coordonatori-apreciati');
  verifica('Lista coordonatorilor apreciați fără token -> 401', r.status === 401, scurt(r));
  r = await api('GET', '/api/coordonatori-apreciati', { token: mihai });
  verifica('Ca coordonator -> 403', r.status === 403, scurt(r));

  // --------------------------------------------------------------- 6. validare
  sectiune('6. Validare: liste nule, maximum de recunoașteri (CR-1.4, SEC-16)');
  r = await api('POST', '/api/actiuni', { token: andrei, body: cerereActiune('Audit - validare', { inceput: zi(6, 8), sfarsit: zi(6, 12) }) });
  const deValidat = r.json ?? {};
  for (const v of [v1, v2, v3, v4]) await api('POST', `/api/actiuni/${deValidat.id}/inscrieri`, { token: v.token });
  if (container && deValidat.id) {
    sql(`UPDATE actiune SET inceput = UTC_TIMESTAMP() - INTERVAL 140 MINUTE, sfarsit = UTC_TIMESTAMP(), status = 'DESFASURATA' WHERE id = '${deValidat.id}'`);
  }
  r = await api('GET', `/api/actiuni/${deValidat.id}/inscrieri`, { token: andrei });
  const lista = r.json ?? {};
  const ids = (lista.inscrisi ?? []).map(i => i.inscriereId);
  if (!verifica('Patru înscriși, acțiunea e DESFĂȘURATĂ, maximum 3 recunoașteri', r.status === 200 && ids.length === 4 && lista.status === 'DESFASURATA' && lista.maxRecunoasteri === 3,
      `${r.status} ${JSON.stringify({ inscrisi: ids.length, status: lista.status, maxRecunoasteri: lista.maxRecunoasteri })}`)) {
    sari('Validarea', 'lista pentru validare nu e cea așteptată (acțiunea nu a trecut în DESFĂȘURATĂ fără acces la baza de date)');
  } else {
    const valideaza = body => api('POST', `/api/actiuni/${deValidat.id}/validare`, { token: andrei, body });
    for (const camp of ['decizii', 'cantitati', 'recunoasteri']) {
      const corp = { decizii: ids.map(id => ({ inscriereId: id, prezent: true })), cantitati: [] };
      corp[camp] = null;
      r = await valideaza(corp);
      verifica(`„${camp}”: null -> 400 (nu mai dă 500)`, r.status === 400 && areEroare(r, camp), detaliiErori(r));
    }
    r = await valideaza({
      decizii: ids.map(id => ({ inscriereId: id, prezent: true, ore: 2 })),
      cantitati: [],
      recunoasteri: ids.map(id => ({ inscriereId: id, mesaj: 'Mulțumim!' }))
    });
    verifica('Patru recunoașteri la aceeași acțiune -> 400', r.status === 400, scurt(r));
    r = await valideaza({
      decizii: ids.map(id => ({ inscriereId: id, prezent: true, ore: 2 })),
      cantitati: [],
      recunoasteri: ids.slice(0, 3).map(id => ({ inscriereId: id, mesaj: 'Mulțumim!' }))
    });
    verifica('Validare cu trei recunoașteri -> 200, VALIDATĂ, 3 recunoașteri', r.status === 200 && r.json?.status === 'VALIDATA' && r.json?.recunoasteri === 3, scurt(r));
    r = await valideaza({ decizii: [], cantitati: [] });
    verifica('A doua validare -> 409', r.status === 409, scurt(r));
    if (container) {
      const dublu = Number(sql(`SELECT COUNT(*) FROM (SELECT inscriere_id, moneda, motiv FROM tranzactie_puncte GROUP BY inscriere_id, moneda, motiv HAVING COUNT(*) > 1) d`));
      verifica('Registrul de puncte nu are două acordări de același fel pentru o înscriere', dublu === 0, `duble: ${dublu}`);
    }
  }

  // --------------------------------------------------------------- 6b. export CSV și schimbarea regiunii lui Andrei
  sectiune('6b. Exportul CSV al istoricului și „Coordonatori apreciați” după mutarea regiunii');
  r = await api('GET', '/api/eu/istoric', { token: ana });
  const istoric = r.json ?? {};
  r = await api('GET', '/api/eu/istoric/export', { token: ana });
  const csv = r.text ?? '';
  const randuri = csv.replace(/^\uFEFF/, '').split('\r\n').filter(Boolean);
  verifica('Exportul CSV al istoricului -> 200', r.status === 200 && !!dan, scurt(r));
  {
    const ziua = new Date().toLocaleDateString('sv-SE', { timeZone: 'Europe/Bucharest' });
    verifica('Antetele exportului: text/csv cu UTF-8 și atașamentul cu numele greenloot-istoric-<zi>.csv',
      r.antete?.get('content-type') === 'text/csv; charset=utf-8' &&
        r.antete?.get('content-disposition') === `attachment; filename="greenloot-istoric-${ziua}.csv"`,
      `${r.antete?.get('content-type')} | ${r.antete?.get('content-disposition')}`);
  }
  // Response.text() din standardul Fetch elimină automat BOM-ul UTF-8 la decodare; octeții brăți din
  // răspuns (r.octeti) dovedesc că cei trei octeți EF BB BF chiar ajung pe fir
  const areBom = r.octeti && r.octeti.length >= 3 && r.octeti[0] === 0xEF && r.octeti[1] === 0xBB && r.octeti[2] === 0xBF;
  verifica('Fișierul începe cu BOM (EF BB BF pe fir) și are antetul cu numele coloanelor',
    areBom && randuri[0] === 'Acțiune;Oraș;Organizație;Data acțiunii;Ore validate;XP;Detalii XP;Frunze;Nota ta', randuri[0]);
  verifica('Un rând pentru fiecare participare din istoric (același număr)', randuri.length - 1 === istoric.nrParticipari, `${randuri.length - 1} rânduri, istoricul are ${istoric.nrParticipari}`);
  const xpIstoric = (istoric.participari ?? []).map(x => String(x.xp));
  const xpCsv = randuri.slice(1).map(l => l.split(';')[5]);
  verifica('XP-ul din fișier este, în același rând cu istoricul, XP-ul paginii', JSON.stringify(xpCsv) === JSON.stringify(xpIstoric), `${xpCsv.join(',')} | ${xpIstoric.join(',')}`);
  verifica('Fiecare rând se termină cu CRLF (și ultimul)', csv.endsWith('\r\n') && !/[^\r]\n/.test(csv));
  if (istoric.nrParticipari === 2) {
    const acum = new Date();
    const lunaTrecuta = new Date(Date.UTC(acum.getUTCFullYear(), acum.getUTCMonth() - 1, 10));
    const acumPatru = new Date(Date.UTC(acum.getUTCFullYear(), acum.getUTCMonth() - 4, 10));
    const ziua = d => d.toISOString().slice(0, 10);
    const asteptat = [
      `Ecologizare în Parcul Titulescu;Brașov;Sibiu Verde;${ziua(lunaTrecuta)};"5,7";102;Participare 77, Explorator 15, Impact 10;10;`,
      `Ecologizare în Parcul Carol;București;Asociația Verde Urban;${ziua(acumPatru)};"4,0";100;Participare 60, Primul pas 30, Impact 10;10;`
    ].join('\r\n') + '\r\n';
    verifica('Pe datele demo proaspete, fișierul are exact cele două participări ale Anei', randuri.slice(1).join('\r\n') + '\r\n' === asteptat, randuri.slice(1).join(' | '));
  } else {
    sari('Conținutul exact al fișierului pe datele demo', 'istoricul Anei a fost deja schimbat de alte verificări');
  }
  r = await api('GET', '/api/eu/istoric/export');
  verifica('Export fără token -> 401', r.status === 401, scurt(r));
  r = await api('GET', '/api/eu/istoric/export', { token: mihai });
  verifica('Export ca coordonator -> 403', r.status === 403, scurt(r));

  // după secțiunea 6 (încă o acțiune validată a lui Andrei în București), el are 4 în Muntenia vs 3 în
  // Sudul Transilvaniei: Ana primește acum lista cu Andrei (cu numele instituției), iar Dan listă goală
  if (container) await verificaApreciati('după mutarea în Muntenia', false, true);
  else sari('Coordonatori apreciați după mutarea în Muntenia', 'fără acces la baza de date secțiunea 6 nu mută acțiunea');

  // --------------------------------------------------------------- 7. scenariile 7-10
  sectiune('7. Datele demo și scenariile 7-10 din documentul de scenarii');
  let a = null, b = null;
  if (container) {
    const idA = sql("SELECT id FROM actiune WHERE slug LIKE '%malul-cibinului%' LIMIT 1");
    const idB = sql("SELECT id FROM actiune WHERE slug LIKE '%valea-cascadelor%' LIMIT 1");
    const stA = idA ? sql(`SELECT status FROM actiune WHERE id = '${idA}'`) : '';
    const slugA = idA ? sql(`SELECT slug FROM actiune WHERE id = '${idA}'`) : '';
    const stB = idB ? sql(`SELECT status FROM actiune WHERE id = '${idB}'`) : '';
    if (stA === 'DESFASURATA' && stB === 'DESFASURATA') { a = { id: idA, slug: slugA }; b = { id: idB }; }
  }
  if (!a) {
    sari('Scenariile 7-10', 'acțiunile A și B din datele demo nu mai sunt în așteptarea validării (bază deja folosită) sau nu există acces la baza de date');
  } else {
    let p = await progres(ana);
    verifica('La început: Ana are 202 XP, 20 de sticle, nivelul 2 (Răsad), seria 1, fiabilitatea 1',
      p?.xp === 202 && p.sticleTotal === 20 && p.nivel === 2 && p.numeNivel === 'Răsad' && p.serieLuni === 1 && Number(p.fiabilitate) === 1, JSON.stringify(p).slice(0, 300));
    s = await scor(mihai);
    verifica('La început: Mihai e „Nou” (50)', s?.rang === 'NOU' && s.scor === 50, JSON.stringify(s));

    r = await api('GET', `/api/actiuni/${a.id}/inscrieri`, { token: mihai });
    const listaA = r.json ?? {};
    const idInscriere = email => listaA.inscrisi?.find(i => i.email === email)?.inscriereId;
    const iAna = idInscriere('voluntar@greenloot.test'), iRadu = idInscriere('voluntar2@greenloot.test'), iMaria = idInscriere('voluntar3@greenloot.test');
    if (verifica('Acțiunea A: trei înscriși (Ana, Radu, Maria), durata 4 h', r.status === 200 && listaA.durataOre === 4 && !!(iAna && iRadu && iMaria), scurt(r))) {
      const raduInainte = (await progres(radu)).xp, mariaInainte = (await progres(maria)).xp;
      r = await api('POST', `/api/actiuni/${a.id}/validare`, {
        token: mihai,
        body: {
          decizii: [iAna, iRadu, iMaria].map(id => ({ inscriereId: id, prezent: true, ore: 4 })),
          cantitati: [{ materialId: listaA.materiale?.[0]?.id, kg: 30 }],
          recunoasteri: [{ inscriereId: iAna, mesaj: 'A lucrat exemplar!' }]
        }
      });
      verifica('Scenariul 7: validarea lui A cu toți trei prezenți, 30 kg și o recunoaștere -> 200', r.status === 200 && r.json?.status === 'VALIDATA' && r.json?.recunoasteri === 1, scurt(r));
      p = await progres(ana);
      verifica('Ana: 202 + 91 = 293 XP, 29 de sticle, seria 2, insigna „Explorator”',
        p?.xp === 293 && p.sticleTotal === 29 && p.serieLuni === 2 && p.insigne?.some(i => /explorator/i.test(i)), JSON.stringify(p).slice(0, 300));
      verifica('Radu +97 (380) și Maria +85 (310)', (await progres(radu)).xp === raduInainte + 97 && (await progres(maria)).xp === mariaInainte + 85,
        `Radu ${raduInainte} -> ${(await progres(radu)).xp}, Maria ${mariaInainte} -> ${(await progres(maria)).xp}`);
      const nAna = await notificari(ana);
      {
        // cele dinaintea suitei sunt despre validări vechi: citite și cu data validării, nu data creării bazei
        const validateVechi = (nAna?.elemente ?? []).filter(x => x.tip === 'PARTICIPARE_VALIDATA' && new Date(x.creataLa).getTime() < marca);
        verifica('Notificările demo despre validările vechi sunt citite și datate la validare', validateVechi.length > 0 && validateVechi.every(x => x.citita === true),
          validateVechi.map(x => `${x.citita}/${x.creataLa}`).join(' | ').slice(0, 200));
      }
      const participare = (nAna?.elemente ?? []).find(x => x.tip === 'PARTICIPARE_VALIDATA');
      verifica('Ana a primit PARTICIPARE_VALIDATA cu „91 XP”', !!participare && /91 XP/.test(participare.mesaj), participare?.mesaj);
      const tipuriAna = tipuri({ json: nAna });
      verifica('Ana a primit RECUNOASTERE_PRIMITA și INSIGNA_OBTINUTA', tipuriAna.includes('RECUNOASTERE_PRIMITA') && tipuriAna.includes('INSIGNA_OBTINUTA'), tipuriAna.slice(0, 6).join(','));
      r = await api('GET', '/api/eu/boost', { token: ana });
      const boost = Array.isArray(r.json) ? r.json[0] : null;
      verifica('Ana are un boost de 10 %, valabil 30 de zile, primit la acțiunea A', r.status === 200 && boost?.procent === 10 && boost?.slug === a.slug &&
        Math.round((new Date(boost.expiraLa) - new Date(boost.acordataLa)) / 86_400_000) === 30, scurt(r));
      s = await scor(mihai);
      verifica('Scenariul 7: Mihai a devenit „Silvicultor” (scor 66-67)', s?.rang === 'SILVICULTOR' && s.scor >= 60 && s.scor <= 79, JSON.stringify(s));
      const scor7 = s.scor;

      r = await api('GET', `/api/actiuni/${b.id}/inscrieri`, { token: mihai });
      const listaB = r.json ?? {};
      const idsB = (listaB.inscrisi ?? []).map(i => i.inscriereId);
      r = await api('POST', `/api/actiuni/${b.id}/validare`, { token: mihai, body: { decizii: idsB.map(id => ({ inscriereId: id, prezent: true, ore: 3 })), cantitati: [] } });
      verifica('Scenariul 9: validarea lui B (Ana și Radu, 3 h) -> 200', r.status === 200 && r.json?.status === 'VALIDATA', scurt(r));
      p = await progres(ana);
      verifica('Ana: +60 (cu boost-ul) = 353 XP, nivelul 3 (Puiet), 35 de sticle', p?.xp === 353 && p.nivel === 3 && p.numeNivel === 'Puiet' && p.sticleTotal === 35, JSON.stringify(p).slice(0, 300));
      r = await api('GET', '/api/eu/boost', { token: ana });
      verifica('Boost-ul Anei a fost folosit la B (nu mai are niciunul)', r.status === 200 && Array.isArray(r.json) && r.json.length === 0, scurt(r));
      s = await scor(mihai);
      verifica('După B: scorul lui Mihai e 69', s?.scor === 69, JSON.stringify(s));

      r = await api('POST', `/api/actiuni/${a.id}/feedback`, { token: ana, body: { nota: 5, comentariu: 'A fost o acțiune foarte bine organizată.' } });
      verifica('Scenariul 10: feedback-ul Anei pentru A -> 201, +5 XP', r.status === 201 && r.json?.xp === 5, scurt(r));
      p = await progres(ana);
      verifica('Ana: 358 XP', p?.xp === 358, `xp = ${p?.xp}`);
      r = await api('POST', `/api/actiuni/${a.id}/feedback`, { token: ana, body: { nota: 4, comentariu: 'A doua încercare.' } });
      verifica('Al doilea feedback pentru aceeași acțiune -> 409', r.status === 409, scurt(r));
      s = await scor(mihai);
      verifica('După feedback: scorul lui Mihai e 70 (a crescut de la ' + scor7 + ')', s?.scor === 70, JSON.stringify(s));
    }
  }

  // --------------------------------------------------------------- 8. limite pe minut (ULTIMELE: consumă bugetul adresei)
  sectiune('8. Limite pe minut și pe adresă (SEC-03) - rulează ultimele');
  let primul429 = null, create = 0;
  for (let i = 0; i < 25 && !primul429; i++) {
    r = await api('POST', '/api/auth/inregistrare', {
      body: { nume: 'Audit', prenume: `Limita ${i}`, email: `audit.limita.${marca}.${i}@greenloot.test`, parola: PAROLA_NOUA, orasId: 1, consimtamantGdpr: true }
    });
    if (r.status === 429) primul429 = r; else if (r.status === 201) create++;
  }
  verifica('Înregistrările peste 10 pe minut, de la aceeași adresă -> 429', !!primul429, `acceptate: ${create}, niciun 429`);
  verifica('429 vine cu Retry-After: 60 și un mesaj', primul429?.retryAfter === '60' && /Prea multe cereri/i.test(primul429?.json?.detail ?? ''), `${primul429?.retryAfter}, ${primul429?.text?.slice(0, 160)}`);
  let login429 = null;
  for (let i = 0; i < 45 && !login429; i++) {
    r = await api('POST', '/api/auth/autentificare', { body: { email: `nimeni2.${marca}@greenloot.test`, parola: 'Gresita-12345a!' } });
    if (r.status === 429) login429 = r;
  }
  verifica('Autentificările peste 30 pe minut, de la aceeași adresă -> 429 cu Retry-After: 60', login429?.retryAfter === '60', login429 ? `${login429.status}` : 'niciun 429 după 45 de încercări');
  r = await api('GET', '/api/health');
  verifica('Celelalte căi nu sunt limitate: /api/health răspunde în continuare cu 200', r.status === 200, scurt(r));

  final();
}

main().catch(e => { console.log(`${ROSU}Eroare: ${e.message}${RESET}${e.stderr ? `
${GRI}${String(e.stderr).slice(0, 400)}${RESET}` : ''}`); process.exit(1); });
