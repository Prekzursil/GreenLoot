// GreenLoot, teste automate pentru scorul și rangurile coordonatorului (raport, 3.5.9):
// caseta din W07, rangul din listă și din detalii, ordonarea listei
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-scor-coordonator.mjs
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

// orașul Anei în datele demo (București)
const ORAS_ANA = { lat: 44.4268, lng: 26.1025 };

const RANGURI = ['NOU', 'GRADINAR', 'SILVICULTOR', 'PAZITOR'];
const TOLERANTA = 1e-6;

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
  if (r.status !== 200 || !r.json?.token) throw new Error(`Nu mă pot autentifica cu ${email}: ${detalii(r)}`);
  return r.json.token;
}

// toate acțiunile din listă, în ordinea serverului, parcurgând paginile
async function lista(ordonare, tok) {
  const toate = [];
  for (let pagina = 1; pagina < 100; pagina++) {
    const q = new URLSearchParams({ pagina, dimensiunePagina: 5 });
    if (ordonare) q.set('ordonare', ordonare);
    const r = await cerere('GET', `/api/actiuni?${q}`, { token: tok });
    if (r.status !== 200) throw new Error(`Lista (${ordonare ?? 'implicit'}): ${detalii(r)}`);
    toate.push(...r.json.elemente);
    if (toate.length >= r.json.total || r.json.elemente.length === 0) break;
  }
  return toate;
}

function distantaKm(lat1, lng1, lat2, lng2) {
  const rad = (g) => (g * Math.PI) / 180;
  const a = Math.sin(rad(lat2 - lat1) / 2) ** 2
    + Math.cos(rad(lat1)) * Math.cos(rad(lat2)) * Math.sin(rad(lng2 - lng1) / 2) ** 2;
  return 2 * 6371 * Math.asin(Math.min(1, Math.sqrt(a)));
}

// ca pe server: momentul de referință e începutul orei curente (UTC)
const REFERINTA = (() => { const d = new Date(); d.setUTCMinutes(0, 0, 0); return d.getTime(); })();

// raport, 3.5.9: relevanță = 0,5·Apr + 0,3·Dată + 0,2·SC/100
function relevanta(actiune, coordonate, cuOras) {
  const zile = Math.max(0, (new Date(actiune.inceput).getTime() - REFERINTA) / 86400000);
  const data = 1 - Math.min(zile / 30, 1);
  let apropiere = 0;
  if (cuOras) {
    const c = coordonate.get(actiune.id);
    apropiere = 1 - Math.min(distantaKm(ORAS_ANA.lat, ORAS_ANA.lng, c.lat, c.lng) / 50, 1);
  }
  return 0.5 * apropiere + 0.3 * data + 0.2 * actiune.scorCoordonator.scor / 100;
}

const necrescator = (valori) => valori.every((v, i) => i === 0 || valori[i - 1] >= v - TOLERANTA);
const nedescrescator = (valori) => valori.every((v, i) => i === 0 || valori[i - 1] <= v + TOLERANTA);
const iduri = (l) => l.map(a => a.id);
const aceleasi = (a, b) => JSON.stringify([...iduri(a)].sort()) === JSON.stringify([...iduri(b)].sort());

async function main() {
  console.log(`Server: ${BASE}`);

  const ping = await cerere('GET', '/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (ping.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l și reîncearcă.${RESET}`);
    process.exit(1);
  }

  const mihai = await token('coordonator@greenloot.test');
  const elena = await token('coordonator2@greenloot.test');
  const andrei = await token('coordonator3@greenloot.test');
  const ana = await token('voluntar@greenloot.test');
  const admin = await token('admin@greenloot.test');

  // ---------- W07 ----------
  sectiune('Scorul din W07 (GET /api/coordonator/scor)');
  verifica('Fără cont: 401', (await cerere('GET', '/api/coordonator/scor')).status === 401);
  verifica('Voluntar: 403', (await cerere('GET', '/api/coordonator/scor', { token: ana })).status === 403);
  verifica('Administrator: 403', (await cerere('GET', '/api/coordonator/scor', { token: admin })).status === 403);

  const scoruri = {};
  for (const [nume, tok, asteptat] of [['Mihai', mihai, 'NOU'], ['Andrei', andrei, 'PAZITOR'], ['Elena', elena, 'NOU']]) {
    const r = await cerere('GET', '/api/coordonator/scor', { token: tok });
    if (!verifica(`${nume}: 200`, r.status === 200, detalii(r))) continue;
    const s = r.json;
    scoruri[nume] = s;
    verifica(`${nume}: rangul din datele demo, ${asteptat}`, s.rang === asteptat, `rang ${s.rang}, scor ${s.scor}`);

    const pragCorect =
      (s.rang === 'NOU' && s.nrActiuniValidate < 2 && s.scor === 50) ||
      (s.rang === 'GRADINAR' && s.nrActiuniValidate >= 2 && s.scor < 60) ||
      (s.rang === 'SILVICULTOR' && s.nrActiuniValidate >= 2 && s.scor >= 60 && s.scor < 80) ||
      (s.rang === 'PAZITOR' && s.nrActiuniValidate >= 2 && s.scor >= 80);
    verifica(`${nume}: rangul respectă pragurile (Nou < 2 acțiuni; 60; 80)`, pragCorect, `rang ${s.rang}, scor ${s.scor}, acțiuni ${s.nrActiuniValidate}`);

    const urmator = { GRADINAR: ['SILVICULTOR', 60], SILVICULTOR: ['PAZITOR', 80] }[s.rang];
    verifica(`${nume}: rangul următor și punctele lipsă`,
      urmator ? s.rangUrmator === urmator[0] && s.puncteLipsa === urmator[1] - s.scor : s.rangUrmator === null && s.puncteLipsa === null,
      `rangUrmator ${s.rangUrmator}, puncteLipsa ${s.puncteLipsa}`);
    verifica(`${nume}: acțiunile lipsă doar la „Nou”`,
      s.rang === 'NOU' ? s.actiuniLipsa === 2 - s.nrActiuniValidate : s.actiuniLipsa === null);
    verifica(`${nume}: componentele sunt între 0 și 1`,
      Object.values(s.componente ?? {}).length === 5 && Object.values(s.componente).every(v => v >= 0 && v <= 1));
    verifica(`${nume}: nota medie există doar când are evaluări, între 1 și 5`,
      s.nrNote === 0 ? s.notaMedie === null : s.notaMedie >= 1 && s.notaMedie <= 5);
  }

  // ---------- lista și detaliile ----------
  sectiune('Rangul în lista de acțiuni și în detalii');
  const dupaData = await lista('data');
  if (dupaData.length === 0) {
    sari('Rangul în listă și detalii', 'nu există acțiuni viitoare aprobate');
  } else {
    verifica('Fiecare acțiune are rangul și scorul coordonatorului',
      dupaData.every(a => RANGURI.includes(a.scorCoordonator?.rang) && typeof a.scorCoordonator.scor === 'number'));
    verifica('La „Nou”, scorul e cel neutru, 50', dupaData.filter(a => a.scorCoordonator.rang === 'NOU').every(a => a.scorCoordonator.scor === 50));
    verifica('Id-ul coordonatorului nu e trimis în listă', dupaData.every(a => !('coordonatorId' in a)));

    const r = await cerere('GET', `/api/actiuni/${encodeURIComponent(dupaData[0].slug)}`);
    verifica('Detaliile au același rang și scor ca lista',
      r.status === 200 && JSON.stringify(r.json.scorCoordonator) === JSON.stringify(dupaData[0].scorCoordonator), detalii(r));

    const aleLuiMihai = await cerere('GET', '/api/coordonator/actiuni', { token: mihai });
    const sluguri = new Set((aleLuiMihai.json ?? []).map(a => a.slug));
    const inLista = dupaData.filter(a => sluguri.has(a.slug));
    if (inLista.length && scoruri.Mihai) {
      verifica(`Acțiunile lui Mihai din listă au rangul și scorul din W07 (${inLista.length})`,
        inLista.every(a => a.scorCoordonator.rang === scoruri.Mihai.rang && a.scorCoordonator.scor === scoruri.Mihai.scor));
    } else {
      sari('Acțiunile lui Mihai din listă au rangul din W07', 'Mihai nu are acțiuni viitoare în listă');
    }
  }

  // ---------- ordonarea ----------
  sectiune('Ordonarea listei');
  verifica('Ordonare necunoscută: 400', (await cerere('GET', '/api/actiuni?ordonare=alfabetic')).status === 400);
  verifica('Ordonarea nu ține cont de majuscule („SCOR”)', (await cerere('GET', '/api/actiuni?ordonare=SCOR')).status === 200);

  const [implicit, rel, dupaScor, apropiereAnonim] = await Promise.all([lista(), lista('relevanta'), lista('scor'), lista('apropiere')]);
  const [relAna, apropiereAna] = await Promise.all([lista('relevanta', ana), lista('apropiere', ana)]);

  for (const [nume, l] of [['relevanță', rel], ['scor', dupaScor], ['apropiere', apropiereAna]]) {
    verifica(`„${nume}”: aceleași acțiuni ca după dată, fără dubluri între pagini`,
      aceleasi(l, dupaData) && new Set(iduri(l)).size === l.length, `${l.length} față de ${dupaData.length}`);
  }
  verifica('Implicit e „relevanță”', JSON.stringify(iduri(implicit)) === JSON.stringify(iduri(rel)));
  verifica('„dată”: în ordinea datei de început', nedescrescator(dupaData.map(a => new Date(a.inceput).getTime())));
  verifica('„scor”: scorul coordonatorului descrește', necrescator(dupaScor.map(a => a.scorCoordonator.scor)));
  verifica('„apropiere” fără cont: în ordinea datei', JSON.stringify(iduri(apropiereAnonim)) === JSON.stringify(iduri(dupaData)));

  const harta = await cerere('GET', '/api/harta/actiuni');
  const coordonate = new Map((harta.json?.elemente ?? []).map(a => [a.id, a]));
  if (dupaData.every(a => coordonate.has(a.id))) {
    verifica('„apropiere” pentru Ana: distanța față de București crește',
      nedescrescator(apropiereAna.map(a => { const c = coordonate.get(a.id); return distantaKm(ORAS_ANA.lat, ORAS_ANA.lng, c.lat, c.lng); })));
    verifica('„relevanță” fără cont: relevanța (dată și scor) descrește', necrescator(rel.map(a => relevanta(a, coordonate, false))));
    verifica('„relevanță” pentru Ana: relevanța (apropiere, dată și scor) descrește', necrescator(relAna.map(a => relevanta(a, coordonate, true))));
  } else {
    sari('Distanța și relevanța', 'coordonatele acțiunilor nu au putut fi citite de pe hartă');
  }

  rezumat();
}

main().catch(e => {
  console.log(`${ROSU}Eroare: ${e.message}${RESET}`);
  process.exit(1);
});
