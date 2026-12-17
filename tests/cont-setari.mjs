// GreenLoot, teste automate pentru pagina Contul meu: datele contului (GET/PUT /api/cont)
// și schimbarea parolei (PUT /api/cont/parola)
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node cont-setari.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Conturile demo sunt doar citite. Modificările se fac pe un cont nou, creat de script la fiecare rulare
// (test.cont.<număr>@greenloot.test), ca datele demo să rămână neatinse. Conturile de test dispar la reset (down -v).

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
const PAROLA_TEST = 'Test1234!';
const PAROLA_NOUA = 'Nou5678?';
const ZI = 24 * 60 * 60 * 1000;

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

// cheile erorilor de validare pot veni cu literă mare sau mică (Nume / nume)
const eroarePe = (r, camp) =>
  r.status === 400 && Object.keys(r.json?.errors ?? {}).some(k => k.toLowerCase() === camp.toLowerCase());

async function autentifica(email, parola) {
  return cerere('POST', '/api/auth/autentificare', { body: { email, parola } });
}

async function token(email) {
  const r = await autentifica(email, PAROLA_DEMO);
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
  const orase = (sanatate.json ?? []).flatMap(r => (r.orase ?? []).map(o => ({ ...o, regiune: r.nume })));

  sectiune('Accesul la /api/cont');
  verifica('GET fără cont: 401', (await cerere('GET', '/api/cont')).status === 401);
  verifica('PUT fără cont: 401', (await cerere('PUT', '/api/cont', { body: { nume: 'X', prenume: 'Y', orasId: 1 } })).status === 401);
  verifica('Schimbarea parolei fără cont: 401',
    (await cerere('PUT', '/api/cont/parola', { body: { parolaCurenta: 'a', parolaNoua: 'b' } })).status === 401);

  for (const [email, rol] of [
    ['voluntar@greenloot.test', 'VOLUNTAR'],
    ['coordonator@greenloot.test', 'COORDONATOR'],
    ['admin@greenloot.test', 'ADMIN']
  ]) {
    const t = await token(email);
    if (!t) { sari(`${rol}: datele contului`, `nu mă pot autentifica cu ${email}`); continue; }
    const r = await cerere('GET', '/api/cont', { token: t });
    verifica(`${rol}: își vede datele (e-mail, rol, oraș, regiune)`,
      r.status === 200 && r.json?.email === email && r.json?.rol === rol && r.json?.orasId > 0 && !!r.json?.oras && !!r.json?.regiune,
      detalii(r));
    if (r.status === 200) {
      verifica(`${rol}: instituția apare doar la coordonator`,
        rol === 'COORDONATOR' ? !!r.json.institutie : r.json.institutie == null, `institutie: ${r.json.institutie}`);
    }
  }

  if (orase.length < 2) {
    sari('Modificarea datelor pe un cont de test', 'în baza de date sunt mai puțin de 2 orașe');
    return;
  }

  sectiune('Contul de test');
  const email = `test.cont.${Date.now()}@greenloot.test`;
  const [orasInitial, orasNou] = orase;
  const inregistrare = await cerere('POST', '/api/auth/inregistrare', {
    body: { nume: 'Test', prenume: 'Cont', email, parola: PAROLA_TEST, orasId: orasInitial.id, consimtamantGdpr: true }
  });
  if (!verifica(`Cont nou creat (${email})`, inregistrare.status === 201 && !!inregistrare.json?.token, detalii(inregistrare))) {
    return;
  }
  const t = inregistrare.json.token;

  const initial = await cerere('GET', '/api/cont', { token: t });
  verifica('Datele de la înregistrare: nume, oraș, consimțământ, orașul se poate schimba',
    initial.status === 200 && initial.json?.nume === 'Test' && initial.json?.prenume === 'Cont' &&
    initial.json?.orasId === orasInitial.id && !!initial.json?.consimtamantLa && initial.json?.orasModificabilDin == null,
    detalii(initial));

  sectiune('Datele contului (PUT /api/cont)');
  const pune = (body) => cerere('PUT', '/api/cont', { token: t, body });

  verifica('Nume gol: 400 pe Nume', eroarePe(await pune({ nume: '', prenume: 'Cont', orasId: orasInitial.id }), 'Nume'));
  verifica('Prenume doar din spații: 400 pe Prenume', eroarePe(await pune({ nume: 'Test', prenume: '   ', orasId: orasInitial.id }), 'Prenume'));
  verifica('Nume de 61 de caractere: 400', eroarePe(await pune({ nume: 'a'.repeat(61), prenume: 'Cont', orasId: orasInitial.id }), 'Nume'));
  verifica('Oraș inexistent: 400 pe OrasId', eroarePe(await pune({ nume: 'Test', prenume: 'Cont', orasId: 999999 }), 'OrasId'));

  const neschimbat = await pune({ nume: 'Test', prenume: 'Cont', orasId: orasInitial.id });
  verifica('Fără nicio schimbare: 200, iar limita orașului nu se consumă',
    neschimbat.status === 200 && neschimbat.json?.orasModificabilDin == null, detalii(neschimbat));

  const nume = await pune({ nume: '  Testescu  ', prenume: ' Ana Maria ', orasId: orasInitial.id });
  verifica('Numele se salvează fără spațiile de la capete',
    nume.status === 200 && nume.json?.nume === 'Testescu' && nume.json?.prenume === 'Ana Maria', detalii(nume));

  const login = await autentifica(email, PAROLA_TEST);
  verifica('La autentificare apare numele nou',
    login.status === 200 && login.json?.utilizator?.nume === 'Testescu' && login.json?.utilizator?.prenume === 'Ana Maria',
    detalii(login));

  const cuEmail = await pune({ nume: 'Testescu', prenume: 'Ana Maria', orasId: orasInitial.id, email: 'alt.email@greenloot.test' });
  const dupaEmail = await cerere('GET', '/api/cont', { token: t });
  verifica('E-mailul nu se poate schimba (câmpul trimis e ignorat)',
    cuEmail.status === 200 && dupaEmail.json?.email === email, detalii(dupaEmail));

  const inainte = Date.now();
  const oras = await pune({ nume: 'Testescu', prenume: 'Ana Maria', orasId: orasNou.id });
  const din = oras.json?.orasModificabilDin ? new Date(oras.json.orasModificabilDin).getTime() : NaN;
  verifica(`Orașul se schimbă din ${orasInitial.nume} în ${orasNou.nume}, cu regiunea lui`,
    oras.status === 200 && oras.json?.orasId === orasNou.id && oras.json?.oras === orasNou.nume && oras.json?.regiune === orasNou.regiune,
    detalii(oras));
  verifica('După schimbare, următoarea e posibilă peste 30 de zile',
    Math.abs(din - (inainte + 30 * ZI)) < 5 * 60 * 1000, `orasModificabilDin: ${oras.json?.orasModificabilDin}`);

  const aDouaOara = await pune({ nume: 'Testescu', prenume: 'Ana Maria', orasId: orasInitial.id });
  const dupaRefuz = await cerere('GET', '/api/cont', { token: t });
  verifica('A doua schimbare de oraș în 30 de zile: 400 pe OrasId, orașul rămâne neschimbat',
    eroarePe(aDouaOara, 'OrasId') && dupaRefuz.json?.orasId === orasNou.id, detalii(aDouaOara));

  const numeBlocat = await pune({ nume: 'Testescu', prenume: 'Maria', orasId: orasNou.id });
  verifica('Numele se poate schimba și cât timp orașul e blocat',
    numeBlocat.status === 200 && numeBlocat.json?.prenume === 'Maria', detalii(numeBlocat));

  sectiune('Parola (PUT /api/cont/parola)');
  const parola = (body) => cerere('PUT', '/api/cont/parola', { token: t, body });

  const gresita = await parola({ parolaCurenta: 'Gresita1!', parolaNoua: PAROLA_NOUA });
  verifica('Parola curentă greșită: 400 pe ParolaCurenta, nu 401', eroarePe(gresita, 'ParolaCurenta'), detalii(gresita));
  verifica('După o parolă greșită, sesiunea rămâne validă', (await cerere('GET', '/api/cont', { token: t })).status === 200);
  verifica('Lipsește parola nouă: 400', eroarePe(await parola({ parolaCurenta: PAROLA_TEST, parolaNoua: '' }), 'ParolaNoua'));
  verifica('Parola nouă identică cu cea curentă: 400 pe ParolaNoua',
    eroarePe(await parola({ parolaCurenta: PAROLA_TEST, parolaNoua: PAROLA_TEST }), 'ParolaNoua'));
  verifica('Parola nouă slabă: 400 pe ParolaNoua', eroarePe(await parola({ parolaCurenta: PAROLA_TEST, parolaNoua: 'abc' }), 'ParolaNoua'));
  verifica('Parola veche merge încă (refuzurile nu au schimbat nimic)', (await autentifica(email, PAROLA_TEST)).status === 200);

  // schimbarea reușită răspunde 200 cu { token, expiraLa }, nu 204 (R-67): parola nouă aduce o ștampă nouă a
  // contului, pe care o poartă numai tokenul din răspuns. Tokenul deținut înainte de schimbare e refuzat din
  // prima cerere de după, fără așteptare, la fel și cel al unei alte sesiuni a contului, iar sesiunea care a
  // schimbat parola rămâne deschisă cu tokenul din răspuns. Corpul răspunsului nu se afișează: are tokenul
  const altaSesiune = (await autentifica(email, PAROLA_TEST)).json?.token;
  const schimbata = await parola({ parolaCurenta: PAROLA_TEST, parolaNoua: PAROLA_NOUA });
  const tNou = schimbata.status === 200 ? schimbata.json?.token : null;
  verifica('Parola corectă: 200 cu { token, expiraLa }, nu 204',
    schimbata.status === 200 && typeof tNou === 'string' && tNou.length > 20 && !Number.isNaN(Date.parse(schimbata.json?.expiraLa)),
    schimbata.status === 200 ? `câmpuri: ${Object.keys(schimbata.json ?? {}).join(',')}` : `status ${schimbata.status}`);
  verifica('Autentificarea cu parola veche nu mai merge', (await autentifica(email, PAROLA_TEST)).status === 401);
  verifica('Autentificarea cu parola nouă merge', (await autentifica(email, PAROLA_NOUA)).status === 200);
  const cuCelVechi = await cerere('GET', '/api/cont', { token: t });
  verifica('Tokenul deținut înainte de schimbare e refuzat din prima cerere (401, fără așteptare)', cuCelVechi.status === 401,
    `status ${cuCelVechi.status}`);
  const cuAltaSesiune = await cerere('GET', '/api/cont', { token: altaSesiune });
  verifica('Și tokenul celeilalte sesiuni a contului, deschisă înainte de schimbare, e refuzat (401)',
    !!altaSesiune && altaSesiune !== t && cuAltaSesiune.status === 401, `status ${cuAltaSesiune.status}`);
  const cuCelNou = await cerere('GET', '/api/cont', { token: tNou });
  verifica('Sesiunea curentă rămâne deschisă, cu tokenul din răspuns', cuCelNou.status === 200, `status ${cuCelNou.status}`);
}

main()
  .catch(e => {
    console.log(`${ROSU}Eroare neașteptată: ${e.message}${RESET}`);
    rezultate.push('fail');
  })
  .finally(rezumat);
