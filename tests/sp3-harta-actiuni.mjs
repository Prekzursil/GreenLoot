// GreenLoot, teste automate pentru harta acțiunilor din pagina Acțiuni (GET /api/harta/actiuni)
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-harta-actiuni.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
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

function rezumat() {
  const ok = rezultate.filter(x => x === 'ok').length;
  const esec = rezultate.filter(x => x === 'fail').length;
  const sarite = rezultate.filter(x => x === 'skip').length;
  console.log(`\n${ok} OK, ${esec ? ROSU : ''}${esec} FAIL${RESET}, ${sarite} SKIP`);
  process.exitCode = esec ? 1 : 0;
}

async function cerere(cale) {
  const res = await fetch(BASE + cale, { headers: { Accept: 'application/json' } });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* răspunsul nu e JSON */ }
  return { status: res.status, json, text };
}

const detalii = (r) => `status ${r.status}${r.text ? `: ${acopera(r.text).slice(0, 250)}` : ''}`;

const interogare = (filtre) => {
  const p = new URLSearchParams(Object.entries(filtre).filter(([, v]) => v !== undefined && v !== null).map(([k, v]) => [k, String(v)]));
  return p.size ? `?${p}` : '';
};

// toate acțiunile din listă, parcurgând paginile
async function lista(filtre) {
  const toate = [];
  for (let pagina = 1; pagina < 100; pagina++) {
    const r = await cerere(`/api/actiuni${interogare({ ...filtre, pagina, dimensiunePagina: 50 })}`);
    if (r.status !== 200) throw new Error(`Lista: ${detalii(r)}`);
    toate.push(...r.json.elemente);
    if (toate.length >= r.json.total || r.json.elemente.length === 0) break;
  }
  return toate;
}

const iduri = (lista) => lista.map(a => a.id).sort();
const egale = (a, b) => JSON.stringify(a) === JSON.stringify(b);

async function comparaCuLista(nume, filtre) {
  const [dinLista, peHarta] = await Promise.all([lista(filtre), cerere(`/api/harta/actiuni${interogare(filtre)}`)]);
  if (!verifica(`${nume}: 200`, peHarta.status === 200, detalii(peHarta))) return null;
  verifica(`${nume}: aceleași acțiuni ca în listă (${dinLista.length})`,
    egale(iduri(dinLista), iduri(peHarta.json.elemente)) && peHarta.json.total === dinLista.length,
    `listă ${dinLista.length}, hartă ${peHarta.json.elemente.length} (total ${peHarta.json.total})`);
  return peHarta.json.elemente;
}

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

const dataIso = (d) => d.toISOString().slice(0, 10);

async function main() {
  console.log(`Server: ${BASE}`);

  const regiuni = await cerere('/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (regiuni.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l și reîncearcă.${RESET}`);
    console.log(`${GRI}${detalii(regiuni)}${RESET}`);
    process.exit(1);
  }

  // ---------- fără filtre ----------
  sectiune('Fără filtre (fără cont, ca lista)');
  const toate = await comparaCuLista('Toate acțiunile', {});
  if (!toate) return rezumat();

  const acum = Date.now();
  verifica('Doar acțiuni care n-au început încă', toate.every(a => new Date(a.inceput).getTime() > acum));
  verifica('Ordonate după data de început', toate.every((a, i) => i === 0 || toate[i - 1].inceput <= a.inceput));
  verifica('Fiecare are titlu, slug, oraș și coordonate',
    toate.every(a => a.titlu && a.slug && a.oras && a.regiune && typeof a.orasId === 'number' && typeof a.lat === 'number' && typeof a.lng === 'number'));
  verifica('Sfârșitul e după început', toate.every(a => new Date(a.sfarsit) > new Date(a.inceput)));

  // ---------- filtrele ----------
  sectiune('Aceleași filtre ca lista');
  for (const r of regiuni.json) {
    const peRegiune = await comparaCuLista(`Regiunea ${r.nume}`, { regiuneId: r.id });
    if (peRegiune) {
      verifica(`Regiunea ${r.nume}: toate acțiunile sunt din regiune`, peRegiune.every(a => a.regiuneId === r.id));
    }
  }

  const oras = toate[0];
  if (oras) {
    await comparaCuLista(`Orașul ${oras.oras}`, { orasId: oras.orasId });
  } else {
    sari('Filtrul pe oraș', 'nu există acțiuni viitoare aprobate');
  }

  const azi = new Date();
  await comparaCuLista('Perioada: următoarele 30 de zile',
    { dataDe: dataIso(azi), dataPana: dataIso(new Date(azi.getTime() + 30 * 86400000)) });

  const gresit = await cerere('/api/harta/actiuni?dataDe=2026-12-20&dataPana=2026-12-10');
  verifica('Perioadă inversată: 400', gresit.status === 400, detalii(gresit));

  // ---------- locul pe hartă ----------
  sectiune('Locul fiecărei acțiuni');
  try {
    const contururi = JSON.parse(await readFile(FISIER_CONTURURI, 'utf8'));
    const gresite = toate.filter(a => {
      const contur = contururi.features.find(f => f.properties?.regiuneId === a.regiuneId);
      return !contur || !inGeometrie(a.lat, a.lng, contur.geometry);
    });
    verifica('Punctul fiecărei acțiuni cade în regiunea ei pe hartă', gresite.length === 0,
      gresite.map(a => `${a.titlu} (${a.oras}): ${a.lat}, ${a.lng}`).join('; '));
  } catch (e) {
    sari('Punctul fiecărei acțiuni cade în regiunea ei pe hartă', `fișierul cu contururi nu poate fi citit: ${e.message}`);
  }

  // ---------- linkul „Detalii” ----------
  sectiune('Linkul „Detalii →”');
  const verificate = toate.slice(0, 10);
  const stari = await Promise.all(verificate.map(a => cerere(`/api/actiuni/${encodeURIComponent(a.slug)}`)));
  verifica(`Pagina de detalii există pentru fiecare acțiune (${verificate.length} verificate)`,
    stari.every(r => r.status === 200), stari.filter(r => r.status !== 200).map(detalii).join('; '));

  rezumat();
}

main().catch(e => {
  console.log(`${ROSU}Eroare: ${e.message}${RESET}`);
  process.exit(1);
});

// What is printed on a failure goes to the console and to the suite's log: a session token and the
// value of a password field are covered, as in audit-remediere.mjs
function acopera(text) {
  return String(text ?? '')
    .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
    .replace(/"parola(?:Curenta|Noua)?"\s*:\s*"[^"]*"/gi, m => m.replace(/:\s*"[^"]*"$/, ':"<parolă>"'));
}
