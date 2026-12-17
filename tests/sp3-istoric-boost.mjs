// GreenLoot, teste automate pentru istoricul participărilor (CF-V17) și boost-ul voluntarului (CF-C12):
// GET /api/eu/istoric și GET /api/eu/boost
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-istoric-boost.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul doar citește, deci se poate rula de oricâte ori. Boost-ul Anei din datele demo se consumă
// la validarea live a acțiunii „Ecologizare în Parcul Herăstrău”; după aceea, verificarea lui apare ca SKIP.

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
const PAROLA = process.env.PAROLA_DEMO;
const ZI = 24 * 60 * 60 * 1000;
const ORA = 60 * 60 * 1000;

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
const suma = (lista, f) => lista.reduce((s, x) => s + f(x), 0);

async function token(email) {
  const r = await cerere('POST', '/api/auth/autentificare', { body: { email, parola: PAROLA } });
  return r.status === 200 ? r.json.token : null;
}

async function main() {
  console.log(`Server: ${BASE}`);

  const sanatate = await cerere('GET', '/api/regiuni').catch(() => null);
  if (!sanatate || sanatate.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește API-ul (docker compose up -d) și rulează din nou.${RESET}`);
    process.exitCode = 1;
    return;
  }

  const ana = await token('voluntar@greenloot.test');
  const coordonator = await token('coordonator@greenloot.test');
  if (!ana || !coordonator) {
    console.log(`${ROSU}Nu mă pot autentifica cu conturile demo. Verifică parola (PAROLA_DEMO).${RESET}`);
    process.exitCode = 1;
    return;
  }

  sectiune('Accesul');
  for (const cale of ['/api/eu/istoric', '/api/eu/boost']) {
    verifica(`${cale} fără cont: 401`, (await cerere('GET', cale)).status === 401);
    verifica(`${cale} pentru coordonator: 403`, (await cerere('GET', cale, { token: coordonator })).status === 403);
  }

  sectiune('Istoricul Anei (GET /api/eu/istoric)');
  const r = await cerere('GET', '/api/eu/istoric', { token: ana });
  if (!verifica('200, cu participările și totalurile', r.status === 200 && Array.isArray(r.json?.participari), detalii(r))) {
    return;
  }
  const ist = r.json;
  const p = ist.participari;

  verifica('Are cel puțin o participare validată (datele demo)', p.length > 0, `participări: ${p.length}`);
  verifica('Totalurile se potrivesc cu lista',
    ist.nrParticipari === p.length
      && ist.xpTotal === suma(p, x => x.xp)
      && Math.abs(ist.oreTotal - suma(p, x => x.ore)) < 0.001,
    `nr ${ist.nrParticipari}, xp ${ist.xpTotal}, ore ${ist.oreTotal}`);
  verifica('Ordonată de la cea mai nouă',
    p.every((x, i) => i === 0 || new Date(p[i - 1].inceput) >= new Date(x.inceput)));
  verifica('Fiecare participare are titlu, link (slug), oraș și organizație',
    p.every(x => x.titlu && x.slug && x.oras && x.organizatie));
  verifica('XP-ul fiecărei participări e suma detaliilor și include participarea de bază',
    p.every(x => x.xp === suma(x.detalii, d => d.xp) && x.detalii.some(d => d.motiv === 'PARTICIPARE' && d.xp > 0)));
  verifica('Detaliile au etichete în română (nu codurile)',
    p.every(x => x.detalii.every(d => d.eticheta && d.eticheta !== d.motiv)));
  verifica('Orele sunt pozitive și nu depășesc durata acțiunii',
    p.every(x => x.ore > 0 && x.ore <= (new Date(x.sfarsit) - new Date(x.inceput)) / ORA + 0.001),
    p.map(x => `${x.titlu}: ${x.ore} h`).join('; '));
  verifica('Nota, unde există, e între 1 și 5', p.every(x => x.nota == null || (x.nota >= 1 && x.nota <= 5)));

  const progres = await cerere('GET', '/api/eu/progres', { token: ana });
  if (progres.status === 200) {
    verifica('XP-ul din istoric e egal cu XP-ul total din progres', ist.xpTotal === progres.json.xp,
      `istoric ${ist.xpTotal}, progres ${progres.json.xp}`);
    verifica('Frunzele din istoric sunt egale cu Frunzele din progres', suma(p, x => x.frunze) === progres.json.frunze,
      `istoric ${suma(p, x => x.frunze)}, progres ${progres.json.frunze}`);
  } else {
    sari('Comparația cu progresul', `GET /api/eu/progres a dat ${progres.status}`);
  }

  const mele = await cerere('GET', '/api/eu/inscrieri', { token: ana });
  if (mele.status === 200) {
    const validate = [...mele.json.viitoare, ...mele.json.incheiate].filter(i => i.status === 'VALIDAT');
    verifica('Participările din istoric sunt exact cele „Validat” din Acțiunile mele',
      validate.length === p.length && validate.every(i => p.some(x => x.actiuneId === i.id)),
      `Acțiunile mele: ${validate.length}, istoric: ${p.length}`);
  }

  sectiune('Boost-ul (GET /api/eu/boost)');
  const boostAna = await cerere('GET', '/api/eu/boost', { token: ana });
  verifica('200, cu o listă', boostAna.status === 200 && Array.isArray(boostAna.json), detalii(boostAna));

  const voluntari = { 'voluntar@greenloot.test': boostAna.json ?? [] };
  for (const n of [4, 5, 6, 7, 8, 9]) {
    const t = await token(`voluntar${n}@greenloot.test`);
    if (!t) continue;
    const b = await cerere('GET', '/api/eu/boost', { token: t });
    if (b.status === 200) voluntari[`voluntar${n}@greenloot.test`] = b.json;
  }
  const toate = Object.values(voluntari).flat();

  if (toate.length === 0) {
    sari('Conținutul boost-urilor', 'niciun voluntar demo nu mai are boost (au fost folosite la validări)');
  } else {
    const acum = Date.now();
    verifica('Fiecare boost are procentul din parametri (10%), acțiunea și linkul',
      toate.every(b => b.procent === 10 && b.actiune && b.slug), JSON.stringify(toate[0]));
    verifica('Toate sunt încă valabile, cel mult 30 de zile de la acordare',
      toate.every(b => new Date(b.expiraLa).getTime() > acum
        && new Date(b.expiraLa).getTime() - new Date(b.acordataLa).getTime() <= 30 * ZI + 60 * 1000));
    verifica('Ordonate de la cel primit primul (cel care se folosește întâi)',
      Object.values(voluntari).every(l => l.every((b, i) => i === 0 || new Date(l[i - 1].acordataLa) <= new Date(b.acordataLa))));
  }

  if ((boostAna.json ?? []).length > 0) {
    verifica('Ana are boost-ul din datele demo', boostAna.json[0].procent === 10, JSON.stringify(boostAna.json[0]));
  } else {
    sari('Boost-ul Anei', 'a fost folosit deja (validarea live din demo) sau baza nu are datele Sprintului 3');
  }

  const faraBoost = Object.entries(voluntari).find(([, l]) => l.length === 0);
  if (faraBoost) {
    verifica(`Un voluntar fără boost (${faraBoost[0]}) primește o listă goală`, faraBoost[1].length === 0);
  }
}

main()
  .catch(e => {
    console.log(`${ROSU}Eroare neașteptată: ${e.message}${RESET}`);
    rezultate.push('fail');
  })
  .finally(rezumat);
