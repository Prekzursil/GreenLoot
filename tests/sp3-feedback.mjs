// GreenLoot, teste automate pentru feedback (CF-V21, raport 3.5.9 și E10):
// POST /api/actiuni/{id}/feedback, câmpurile noi din Acțiunile mele, +5 XP și nota în scorul coordonatorului
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp3-feedback.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul o lasă pe Ana să evalueze acțiunea din luna curentă (date demo). La a doua rulare,
// pe aceeași bază, partea pozitivă apare ca SKIP; pentru o rulare completă se resetează baza (down -v).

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
const ID_INEXISTENT = '00000000-0000-0000-0000-000000000001';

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
  const r = await cerere('POST', '/api/auth/autentificare', { body: { email, parola: PAROLA } });
  return r.status === 200 ? r.json.token : null;
}

const evalueaza = (t, actiuneId, body) => cerere('POST', `/api/actiuni/${actiuneId}/feedback`, { token: t, body });
const actiunileMele = async (t) => {
  const r = await cerere('GET', '/api/eu/inscrieri', { token: t });
  return r.status === 200 ? [...r.json.viitoare, ...r.json.incheiate] : null;
};
const xp = async (t) => (await cerere('GET', '/api/eu/progres', { token: t })).json?.xp;

async function scoruri(tokenuri) {
  const rez = {};
  for (const [email, t] of Object.entries(tokenuri)) {
    const r = await cerere('GET', '/api/coordonator/scor', { token: t });
    if (r.status === 404) return null;
    rez[email] = r.json;
  }
  return rez;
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
  verifica('Fără cont: 401', (await evalueaza(null, ID_INEXISTENT, { nota: 5 })).status === 401);
  verifica('Coordonator: 403', (await evalueaza(coordonator, ID_INEXISTENT, { nota: 5 })).status === 403);
  verifica('Acțiune inexistentă: 404', (await evalueaza(ana, ID_INEXISTENT, { nota: 5 })).status === 404);

  sectiune('Acțiunile mele: câmpurile pentru evaluare');
  const mele = await actiunileMele(ana);
  verifica('Fiecare acțiune are notaMea, poateEvalua și evaluarePanaLa',
    !!mele && mele.length > 0 && mele.every(i => 'notaMea' in i && 'poateEvalua' in i && 'evaluarePanaLa' in i));
  verifica('Doar o participare VALIDAT, neevaluată, poate fi evaluată',
    !!mele && mele.every(i => !i.poateEvalua || (i.status === 'VALIDAT' && i.notaMea == null)));
  verifica('Termenul e în cel mult 14 zile și doar unde se poate evalua',
    !!mele && mele.every(i => i.poateEvalua
      ? !!i.evaluarePanaLa && new Date(i.evaluarePanaLa).getTime() > Date.now() && new Date(i.evaluarePanaLa).getTime() <= Date.now() + 14 * ZI
      : i.evaluarePanaLa == null));

  sectiune('Cazurile refuzate');
  const asteptare = mele?.find(i => i.status === 'INSCRIS' || i.status === 'PREZENT_NEVALIDAT');
  if (asteptare) {
    const r = await evalueaza(ana, asteptare.id, { nota: 5 });
    verifica(`Participare încă nevalidată („${asteptare.titlu}”): 409`, r.status === 409, detalii(r));
  } else {
    sari('Participare încă nevalidată', 'Ana nu are nicio înscriere în așteptare');
  }

  const lista = await cerere('GET', '/api/actiuni?pagina=1&dimensiunePagina=50');
  const straina = (lista.json?.elemente ?? []).find(a => !mele?.some(i => i.id === a.id));
  if (straina) {
    const r = await evalueaza(ana, straina.id, { nota: 5 });
    verifica('Acțiune la care nu e înscrisă: 409', r.status === 409, detalii(r));
  } else {
    sari('Acțiune la care nu e înscrisă', 'nu am găsit o acțiune publică fără Ana');
  }

  // absențe, evaluări date și termene trecute, căutate la voluntarii demo
  let absent = null, evaluata = null, expirata = null;
  for (const email of ['voluntar@greenloot.test', ...[4, 5, 6, 7, 8, 9].map(n => `voluntar${n}@greenloot.test`)]) {
    const t = await token(email);
    if (!t) continue;
    for (const i of (await actiunileMele(t)) ?? []) {
      if (!absent && i.status === 'ABSENT') absent = { t, i };
      if (!evaluata && i.notaMea != null) evaluata = { t, i };
      if (!expirata && i.status === 'VALIDAT' && i.notaMea == null && !i.poateEvalua) expirata = { t, i };
    }
  }

  if (absent) {
    const r = await evalueaza(absent.t, absent.i.id, { nota: 5 });
    verifica('Voluntar absent: 409', r.status === 409, detalii(r));
  } else {
    sari('Voluntar absent', 'nu există nicio absență în datele demo');
  }

  if (evaluata) {
    const r = await evalueaza(evaluata.t, evaluata.i.id, { nota: 1 });
    verifica('A doua evaluare a aceleiași acțiuni: 409', r.status === 409, detalii(r));
  } else {
    sari('A doua evaluare', 'nu există nicio evaluare în datele demo');
  }

  if (expirata) {
    const r = await evalueaza(expirata.t, expirata.i.id, { nota: 5 });
    verifica('Termenul de 14 zile depășit: 409, cu mesaj despre termen',
      r.status === 409 && /termen/i.test(r.json?.detail ?? ''), detalii(r));
  } else {
    sari('Termenul de 14 zile depășit', 'nu există o participare validată de peste 14 zile, neevaluată');
  }

  sectiune('Evaluarea Anei');
  const deEvaluat = mele?.find(i => i.poateEvalua);
  if (!deEvaluat) {
    sari('Evaluarea, XP-ul și scorul', 'Ana nu mai are nicio acțiune de evaluat (baza nu e resetată sau termenul a trecut)');
    return;
  }

  verifica('Notă 0: 400', (await evalueaza(ana, deEvaluat.id, { nota: 0 })).status === 400);
  verifica('Notă 6: 400', (await evalueaza(ana, deEvaluat.id, { nota: 6 })).status === 400);
  verifica('Fără notă: 400', (await evalueaza(ana, deEvaluat.id, { comentariu: 'fără notă' })).status === 400);
  verifica('Comentariu de 501 caractere: 400',
    (await evalueaza(ana, deEvaluat.id, { nota: 4, comentariu: 'a'.repeat(501) })).status === 400);
  const inca = (await actiunileMele(ana))?.find(i => i.id === deEvaluat.id);
  verifica('Cererile refuzate nu au salvat nimic', inca?.poateEvalua === true && inca?.notaMea == null);

  const coordonatori = {
    'coordonator@greenloot.test': coordonator,
    'coordonator2@greenloot.test': await token('coordonator2@greenloot.test'),
    'coordonator3@greenloot.test': await token('coordonator3@greenloot.test')
  };
  const scorInainte = await scoruri(coordonatori);
  const xpInainte = await xp(ana);

  const r = await evalueaza(ana, deEvaluat.id, { nota: 4, comentariu: '  Bine organizat, ne-am descurcat repede.  ' });
  verifica(`Evaluarea „${deEvaluat.titlu}”: 201, cu nota și 5 XP`,
    r.status === 201 && r.json?.nota === 4 && r.json?.xp === 5, detalii(r));

  const xpDupa = await xp(ana);
  verifica('XP-ul total a crescut cu exact 5', xpDupa === xpInainte + 5, `înainte ${xpInainte}, după ${xpDupa}`);

  const dupa = (await actiunileMele(ana))?.find(i => i.id === deEvaluat.id);
  verifica('În Acțiunile mele apare nota, fără butonul de evaluare',
    dupa?.notaMea === 4 && dupa?.poateEvalua === false && dupa?.evaluarePanaLa == null, JSON.stringify(dupa));

  const aDouaOara = await evalueaza(ana, deEvaluat.id, { nota: 5 });
  verifica('A doua trimitere: 409', aDouaOara.status === 409, detalii(aDouaOara));
  verifica('A doua trimitere nu dă XP din nou', (await xp(ana)) === xpDupa);

  if (!scorInainte) {
    sari('Nota intră în scorul coordonatorului (F)', 'GET /api/coordonator/scor nu există încă pe acest branch');
    return;
  }
  const scorDupa = await scoruri(coordonatori);
  const schimbati = Object.keys(coordonatori).filter(e =>
    scorInainte[e] && scorDupa[e] && scorDupa[e].nrNote === scorInainte[e].nrNote + 1);
  verifica('Nota intră în scorul coordonatorului (F): exact un coordonator are o notă în plus',
    schimbati.length === 1,
    Object.keys(coordonatori).map(e => `${e}: ${scorInainte[e]?.nrNote} -> ${scorDupa[e]?.nrNote}`).join('; '));
  if (schimbati.length === 1) {
    const e = schimbati[0];
    verifica('Media notelor și componenta F s-au recalculat',
      scorDupa[e].notaMedie !== scorInainte[e].notaMedie || scorDupa[e].componente?.feedback !== scorInainte[e].componente?.feedback,
      `medie ${scorInainte[e].notaMedie} -> ${scorDupa[e].notaMedie}, F ${scorInainte[e].componente?.feedback} -> ${scorDupa[e].componente?.feedback}`);
  }
}

main()
  .catch(e => {
    console.log(`${ROSU}Eroare neașteptată: ${e.message}${RESET}`);
    rezultate.push('fail');
  })
  .finally(rezumat);
