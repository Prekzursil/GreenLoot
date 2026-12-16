// GreenLoot, teste automate pentru harta regiunilor: endpointul butoaielor și fișierul cu contururile regiunilor
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-harta-regiuni.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul doar citește datele, deci se poate rula oricând, fără reset.

import { readFile } from 'node:fs/promises';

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

const BASE = (process.env.BASE_URL ?? 'https://127.0.0.1:7080').replace(/\/$/, '');
// Parola conturilor demo (Demo:Parola) nu are o valoare prestabilită: se dă prin PAROLA_DEMO.
if (!process.env.PAROLA_DEMO) {
  console.error('Lipsește PAROLA_DEMO: parola conturilor demo (Demo:Parola), de ex. $env:PAROLA_DEMO="..."');
  process.exit(2);
}
const PAROLA_DEMO = process.env.PAROLA_DEMO;
const FISIER_CONTURURI = new URL('../client/public/harta/regiuni.geojson', import.meta.url);

const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GALBEN = '\x1b[33m', GRI = '\x1b[90m', RESET = '\x1b[0m';
const rezultate = [];

function verifica(nume, conditie, detalii = '') {
  rezultate.push(conditie ? 'ok' : 'fail');
  if (conditie) console.log(`  ${VERDE}OK  ${RESET} ${nume}`);
  else console.log(`  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}${detalii}${RESET}` : ''}`);
  return !!conditie;
}

function sari(nume, motiv) {
  rezultate.push('skip');
  console.log(`  ${GALBEN}SKIP${RESET} ${nume} ${GRI}(${motiv})${RESET}`);
}

const sectiune = (titlu) => console.log(`\n${titlu}`);

async function cerere(metoda, cale, { body, token } = {}) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;

  const res = await fetch(BASE + cale, {
    method: metoda,
    headers,
    body: body !== undefined ? JSON.stringify(body) : undefined
  });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* răspunsul nu e JSON */ }
  return { status: res.status, json, text };
}

const detalii = (r) => `status ${r.status}${r.text ? `: ${r.text.slice(0, 250)}` : ''}`;

async function token(email, parola) {
  const r = await cerere('POST', '/api/auth/autentificare', { body: { email, parola } });
  if (r.status !== 200 || !r.json?.token) {
    throw new Error(`Nu mă pot autentifica cu ${email}: ${detalii(r)}`);
  }
  return r.json.token;
}

// punct în poligon (ray casting), cu găurile poligonului
function inInel(x, y, inel) {
  let inauntru = false;
  for (let i = 0, j = inel.length - 1; i < inel.length; j = i++) {
    const [xi, yi] = inel[i];
    const [xj, yj] = inel[j];
    if ((yi > y) !== (yj > y) && x < ((xj - xi) * (y - yi)) / (yj - yi) + xi) inauntru = !inauntru;
  }
  return inauntru;
}

function inGeometrie(lat, lng, geometrie) {
  const poligoane = geometrie.type === 'MultiPolygon' ? geometrie.coordinates : [geometrie.coordinates];
  return poligoane.some(p => inInel(lng, lat, p[0]) && !p.slice(1).some(gaura => inInel(lng, lat, gaura)));
}

const regiunileMele = (lista) => lista.filter(r => r.esteRegiuneaMea).map(r => r.regiuneId);

function rezumat() {
  const ok = rezultate.filter(x => x === 'ok').length;
  const esec = rezultate.filter(x => x === 'fail').length;
  const sarite = rezultate.filter(x => x === 'skip').length;
  console.log(`\n${ok} OK, ${esec ? ROSU : ''}${esec} FAIL${RESET}, ${sarite} SKIP`);
  process.exitCode = esec ? 1 : 0;
}

async function main() {
  console.log(`Server: ${BASE}`);

  const publice = await cerere('GET', '/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (publice.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l și reîncearcă.${RESET}`);
    console.log(`${GRI}${detalii(publice)}${RESET}`);
    process.exit(1);
  }
  const regiuniActive = publice.json ?? [];

  const voluntar = await token('voluntar@greenloot.test', PAROLA_DEMO);
  const coordonator = await token('coordonator@greenloot.test', PAROLA_DEMO);
  const admin = await token('admin@greenloot.test', PAROLA_DEMO);

  // ---------- accesul ----------
  sectiune('Accesul la GET /api/clasamente/regiuni');
  const anonim = await cerere('GET', '/api/clasamente/regiuni');
  verifica('Fără cont: 401', anonim.status === 401, detalii(anonim));
  const caCoordonator = await cerere('GET', '/api/clasamente/regiuni', { token: coordonator });
  verifica('Coordonator: 403', caCoordonator.status === 403, detalii(caCoordonator));
  const caAdmin = await cerere('GET', '/api/clasamente/regiuni', { token: admin });
  verifica('Administrator: 403', caAdmin.status === 403, detalii(caAdmin));

  // ---------- datele ----------
  sectiune('Datele butoaielor');
  const r = await cerere('GET', '/api/clasamente/regiuni', { token: voluntar });
  if (!verifica('Voluntar: 200 și o listă', r.status === 200 && Array.isArray(r.json), detalii(r))) {
    return rezumat();
  }
  const regiuni = r.json;

  const iduriApi = regiuni.map(x => x.regiuneId).sort((a, b) => a - b);
  const iduriActive = regiuniActive.map(x => x.id).sort((a, b) => a - b);
  verifica('Exact regiunile active din baza de date (aceleași ca în /api/regiuni)',
    JSON.stringify(iduriApi) === JSON.stringify(iduriActive), `${iduriApi} față de ${iduriActive}`);
  verifica('Numele regiunilor sunt cele din baza de date',
    regiuni.every(x => regiuniActive.find(a => a.id === x.regiuneId)?.nume === x.nume));

  const campuri = ['regiuneId', 'nume', 'esteRegiuneaMea', 'kg12Luni', 'actiuni12Luni', 'voluntari12Luni',
    'obiectivKgAnual', 'procent', 'scor', 'xp30Zile', 'voluntari30Zile', 'actiuni30Zile'];
  verifica('Toate câmpurile sunt prezente', regiuni.every(x => campuri.every(c => c in x)));

  verifica('Procentul e null doar când regiunea nu are obiectiv',
    regiuni.every(x => (x.procent === null) === (x.obiectivKgAnual === null)));
  verifica('Procentul e între 0 și 100',
    regiuni.every(x => x.procent === null || (x.procent >= 0 && x.procent <= 100)));
  const gresite = regiuni.filter(x => x.obiectivKgAnual !== null &&
    Math.abs(x.procent - Math.min(100, (x.kg12Luni / x.obiectivKgAnual) * 100)) > 0.06);
  verifica('Procent = kg validate în 12 luni / obiectivul anual, cel mult 100%', gresite.length === 0,
    gresite.map(x => `${x.nume}: ${x.procent} față de ${x.kg12Luni}/${x.obiectivKgAnual}`).join('; '));
  verifica('Valorile nu sunt negative',
    regiuni.every(x => x.kg12Luni >= 0 && x.actiuni12Luni >= 0 && x.voluntari12Luni >= 0 && x.actiuni30Zile >= 0));
  verifica('Kg validate doar unde există acțiuni validate',
    regiuni.every(x => x.kg12Luni === 0 || x.actiuni12Luni > 0));

  verifica('Ana (București) are o singură regiune marcată, Muntenia',
    JSON.stringify(regiunileMele(regiuni)) === '[1]', `marcate: ${regiunileMele(regiuni)}`);
  try {
    const vlad = await token('voluntar4@greenloot.test', PAROLA_DEMO);
    const rv = await cerere('GET', '/api/clasamente/regiuni', { token: vlad });
    verifica('Alt voluntar vede aceleași procente', JSON.stringify(rv.json?.map(x => x.procent)) === JSON.stringify(regiuni.map(x => x.procent)));
  } catch {
    sari('Alt voluntar vede aceleași procente', 'voluntar4@greenloot.test nu există; baza nu are datele demo din Sprint 3');
  }

  console.log(`${GRI}  Procentele de acum: ${regiuni.map(x => `${x.nume} ${x.procent ?? '-'}%`).join(', ')}${RESET}`);

  // ---------- fișierul cu contururi ----------
  sectiune('Fișierul cu contururile regiunilor (client/public/harta/regiuni.geojson)');
  let contururi;
  try {
    contururi = JSON.parse(await readFile(FISIER_CONTURURI, 'utf8'));
  } catch (e) {
    verifica('Fișierul există și e JSON valid', false, e.message);
    return rezumat();
  }
  const features = contururi.features ?? [];
  const acoperite = features.filter(f => f.properties?.regiuneId !== null && f.properties?.regiuneId !== undefined);
  const iduriFisier = acoperite.map(f => f.properties.regiuneId).sort((a, b) => a - b);
  verifica('Regiunile acoperite din fișier sunt exact cele din baza de date',
    JSON.stringify(iduriFisier) === JSON.stringify(iduriActive), `${iduriFisier} față de ${iduriActive}`);
  verifica('Regiunile „În curând” au nume și nu au id',
    features.filter(f => !acoperite.includes(f)).every(f => typeof f.properties?.nume === 'string' && f.properties.nume.length > 0));
  verifica('Nicio regiune „În curând” nu are numele unei regiuni din baza de date',
    features.filter(f => !acoperite.includes(f))
      .every(f => !regiuniActive.some(a => a.nume.toLowerCase() === f.properties.nume.toLowerCase())));
  const judete = Object.values(contururi.judete ?? {}).flat();
  verifica('Lista de județe acoperă toate cele 42 de județe, fiecare o singură dată',
    judete.length === 42 && new Set(judete).size === 42, `${judete.length} intrări, ${new Set(judete).size} distincte`);
  verifica('Fiecare regiune din baza de date are lista ei de județe',
    regiuniActive.every(a => (contururi.judete?.[a.nume] ?? []).length > 0));
  verifica('Butoiul fiecărei regiuni stă în interiorul ei',
    features.every(f => Array.isArray(f.properties?.centru) && inGeometrie(f.properties.centru[0], f.properties.centru[1], f.geometry)));

  rezumat();
}

main().catch(e => {
  console.log(`${ROSU}Eroare: ${e.message}${RESET}`);
  process.exit(1);
});
