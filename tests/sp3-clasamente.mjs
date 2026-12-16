// GreenLoot, teste automate pentru clasamente (raport, 3.5.8): liga nivelului (GET /api/clasamente/liga)
// și coloanele clasamentului pe regiuni (GET /api/clasamente/regiuni)
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-clasamente.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul doar citește datele, deci se poate rula oricând, fără reset.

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

const NIVELURI = ['Sămânță', 'Răsad', 'Puiet', 'Copac tânăr', 'Copac falnic'];
// numele complete din datele demo, care nu au voie să apară în ligă (doar inițiale)
const NUME_DEMO = ['Popescu', 'Ionescu', 'Neagu', 'Tudor', 'Matei', 'Lupu', 'Iliescu', 'Rusu', 'Vlad', 'Irina', 'Paul', 'Sorina', 'Bianca'];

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

async function cerere(metoda, cale, { body, token } = {}) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;
  const res = await fetch(BASE + cale, { method: metoda, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* răspunsul nu e JSON */ }
  return { status: res.status, json, text };
}

const detalii = (r) => `status ${r.status}${r.text ? `: ${r.text.slice(0, 250)}` : ''}`;

async function token(email) {
  const r = await cerere('POST', '/api/auth/autentificare', { body: { email, parola: PAROLA_DEMO } });
  return r.status === 200 ? r.json?.token ?? null : null;
}

// fără câmpul esteEu, ca ligile văzute de doi voluntari să poată fi comparate
const faraEu = (liga) => JSON.stringify(liga.primii.map(({ pozitie, initiale, xp }) => ({ pozitie, initiale, xp })));

async function main() {
  console.log(`Server: ${BASE}`);

  const ping = await cerere('GET', '/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (ping.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l și reîncearcă.${RESET}`);
    process.exit(1);
  }

  const ana = await token('voluntar@greenloot.test');
  const coordonator = await token('coordonator@greenloot.test');
  const admin = await token('admin@greenloot.test');
  if (!ana) {
    console.log(`${ROSU}Nu mă pot autentifica cu voluntar@greenloot.test.${RESET}`);
    process.exit(1);
  }

  // ---------- accesul ----------
  sectiune('Accesul la GET /api/clasamente/liga');
  verifica('Fără cont: 401', (await cerere('GET', '/api/clasamente/liga')).status === 401);
  verifica('Coordonator: 403', (await cerere('GET', '/api/clasamente/liga', { token: coordonator })).status === 403);
  verifica('Administrator: 403', (await cerere('GET', '/api/clasamente/liga', { token: admin })).status === 403);

  // ---------- liga Anei ----------
  sectiune('Liga nivelului (Ana)');
  const r = await cerere('GET', '/api/clasamente/liga', { token: ana });
  if (!verifica('Voluntar: 200', r.status === 200, detalii(r))) return rezumat();
  const liga = r.json;

  verifica('Nivelul e unul dintre cele 5', NIVELURI.includes(liga.nivel), liga.nivel);
  const acum = new Date();
  verifica('Luna e cea curentă (de la 1 ale lunii, UTC)',
    new Date(liga.inceputLuna).getTime() === Date.UTC(acum.getUTCFullYear(), acum.getUTCMonth(), 1), liga.inceputLuna);
  verifica('Cel mult primii 10 voluntari', liga.primii.length === Math.min(10, liga.nrVoluntari),
    `${liga.primii.length} afișați din ${liga.nrVoluntari}`);
  verifica('XP-ul lunii descrește în clasament', liga.primii.every((l, i) => i === 0 || liga.primii[i - 1].xp >= l.xp));
  verifica('La XP egal, aceeași poziție (1, 2, 2, 4)', liga.primii.every((l, i) =>
    l.pozitie === (i > 0 && l.xp === liga.primii[i - 1].xp ? liga.primii[i - 1].pozitie : i + 1)));

  const euInPrimii = liga.primii.filter(l => l.esteEu);
  const ultimul = liga.primii[liga.primii.length - 1];
  verifica('Voluntarul logat apare o singură dată, cu poziția lui',
    liga.eu?.esteEu === true && euInPrimii.length <= 1 &&
    (euInPrimii.length === 1
      ? JSON.stringify(euInPrimii[0]) === JSON.stringify(liga.eu)
      : liga.nrVoluntari > 10 && liga.eu.xp <= ultimul.xp && liga.eu.pozitie >= ultimul.pozitie));

  verifica('Doar inițiale („A. P.”), fără nume complete',
    [...liga.primii, liga.eu].every(l => /^(\p{Lu}\.|\?) (\p{Lu}\.|\?)$/u.test(l.initiale)) &&
    !NUME_DEMO.some(n => r.text.includes(n)), r.text.slice(0, 200));
  verifica('Inițialele Anei sunt „A. P.”', liga.eu.initiale === 'A. P.', liga.eu.initiale);

  const progres = await cerere('GET', '/api/eu/progres', { token: ana });
  if (progres.status === 200) {
    verifica('Nivelul ligii e același ca în pagina de progres', progres.json.numeNivel === liga.nivel,
      `progres: ${progres.json.numeNivel}, ligă: ${liga.nivel}`);
    verifica('XP-ul lunii nu depășește XP-ul total', liga.eu.xp <= progres.json.xp, `${liga.eu.xp} față de ${progres.json.xp}`);
  } else {
    sari('Nivelul ligii e același ca în pagina de progres', `GET /api/eu/progres: ${detalii(progres)}`);
  }

  // ---------- alți voluntari ----------
  sectiune('Liga văzută de alți voluntari (voluntar4–9)');
  let comparati = 0;
  for (let i = 4; i <= 9; i++) {
    const tok = await token(`voluntar${i}@greenloot.test`);
    if (!tok) continue;
    const alta = (await cerere('GET', '/api/clasamente/liga', { token: tok })).json;
    if (!alta) continue;
    comparati++;
    if (alta.nivel === liga.nivel) {
      verifica(`voluntar${i} (${alta.nivel}): aceeași ligă ca Ana`, faraEu(alta) === faraEu(liga) && alta.nrVoluntari === liga.nrVoluntari);
    } else {
      verifica(`voluntar${i} (${alta.nivel}): altă ligă decât Ana, pe nivelul lui`, NIVELURI.includes(alta.nivel) && alta.eu.esteEu);
    }
  }
  if (comparati === 0) sari('Liga văzută de alți voluntari', 'conturile voluntar4–9 nu există; baza nu are datele demo din Sprint 3');

  // ---------- regiunile ----------
  sectiune('Coloanele clasamentului pe regiuni');
  const regiuni = await cerere('GET', '/api/clasamente/regiuni', { token: ana });
  if (verifica('GET /api/clasamente/regiuni: 200', regiuni.status === 200, detalii(regiuni))) {
    verifica('Fiecare regiune are scorul (XP la 100.000 loc.) și acțiunile validate pe 30 de zile',
      regiuni.json.every(x => typeof x.scor === 'number' && x.scor >= 0 && Number.isInteger(x.actiuni30Zile) && x.actiuni30Zile >= 0));
    verifica('Doar regiunea Anei e marcată „regiunea ta”', regiuni.json.filter(x => x.esteRegiuneaMea).length === 1);
  }

  rezumat();
}

main().catch(e => {
  console.log(`${ROSU}Eroare: ${e.message}${RESET}`);
  process.exit(1);
});
