// GreenLoot, teste automate pentru notificări (CF-V10, CF-C08): apelurile din moderare, anulare,
// modificare, înscriere și din jobul de statusuri, plus e-mailurile trimise în Mailpit
//
// Rulare, cu serverul pornit (docker compose up -d --build), din folderul 'tests':
//   node sp3-notificari.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:MAILPIT_URL="http://localhost:8025"
//   $env:PAROLA_DEMO="Demo1234!"
//
// Scriptul creează la fiecare rulare două acțiuni de test ale lui coordonator@ (una respinsă, una anulată)
// și două cereri de coordonator (una aprobată, una respinsă). Partea cu jobul se verifică doar pe o bază
// resetată (docker compose down -v), pentru că jobul trimite acele notificări la prima pornire.

process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';

const BASE = (process.env.BASE_URL ?? 'https://127.0.0.1:7080').replace(/\/$/, '');
const MAILPIT = (process.env.MAILPIT_URL ?? 'http://localhost:8025').replace(/\/$/, '');
const PAROLA = process.env.PAROLA_DEMO ?? 'Demo1234!';
const PAROLA_TEST = 'Test1234!';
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
const asteapta = (ms) => new Promise(r => setTimeout(r, ms));

async function autentifica(email, parola = PAROLA) {
  return cerere('POST', '/api/auth/autentificare', { body: { email, parola } });
}

async function token(email, parola = PAROLA) {
  const r = await autentifica(email, parola);
  return r.status === 200 ? r.json.token : null;
}

async function notificari(t) {
  const r = await cerere('GET', '/api/eu/notificari?max=50', { token: t });
  return r.status === 200 ? r.json.elemente : [];
}

const gaseste = (lista, tip, link) => lista.filter(n => n.tip === tip && (link === undefined || n.link === link));

// Mailpit: lista mesajelor primite; null dacă nu răspunde
async function emailuri() {
  try {
    const res = await fetch(`${MAILPIT}/api/v1/messages?limit=500`);
    if (!res.ok) return null;
    return (await res.json()).messages ?? [];
  } catch {
    return null;
  }
}

// e-mailurile pleacă în fundal, după commit: se așteaptă cel mult câteva secunde
async function emailCatre(adresa, conditie) {
  for (let i = 0; i < 10; i++) {
    const lista = await emailuri();
    if (lista === null) return null;
    const gasit = lista.find(m => (m.To ?? []).some(t => t.Address?.toLowerCase() === adresa.toLowerCase()) && conditie(m));
    if (gasit) return gasit;
    await asteapta(700);
  }
  return undefined;
}

async function textEmail(mesaj) {
  try {
    const res = await fetch(`${MAILPIT}/api/v1/message/${mesaj.ID}`);
    return res.ok ? ((await res.json()).Text ?? '') : '';
  } catch {
    return '';
  }
}

function verificaEmail(nume, gasit) {
  if (gasit === null) {
    sari(nume, `Mailpit nu răspunde la ${MAILPIT}`);
    return false;
  }
  return verifica(nume, !!gasit);
}

async function main() {
  console.log(`Server: ${BASE}`);
  console.log(`Mailpit: ${MAILPIT}`);

  const sanatate = await cerere('GET', '/api/regiuni').catch(() => null);
  if (!sanatate || sanatate.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește API-ul (docker compose up -d) și rulează din nou.${RESET}`);
    process.exitCode = 1;
    return;
  }

  const admin = await token('admin@greenloot.test');
  const mihai = await token('coordonator@greenloot.test');
  const ana = await token('voluntar@greenloot.test');
  if (!admin || !mihai || !ana) {
    console.log(`${ROSU}Nu mă pot autentifica cu conturile demo. Verifică parola (PAROLA_DEMO).${RESET}`);
    process.exitCode = 1;
    return;
  }
  if ((await emailuri()) === null) {
    console.log(`${GALBEN}Mailpit nu răspunde la ${MAILPIT}: verificările de e-mail apar ca SKIP.${RESET}`);
  }

  sectiune('Accesul');
  verifica('Lista notificărilor fără cont: 401', (await cerere('GET', '/api/eu/notificari')).status === 401);

  sectiune('Moderarea acțiunilor');
  const materiale = (await cerere('GET', '/api/materiale')).json ?? [];
  const marca = Date.now();
  // la peste 40 de zile, în alt interval la fiecare rulare: înscrierea Anei la acțiunea anulată
  // într-o rulare anterioară rămâne activă și ar bloca o înscriere suprapusă
  const slot = Math.floor(Date.now() / 60000) % 2000;
  const inceput = new Date(Math.floor((Date.now() + 40 * ZI) / ORA) * ORA + slot * 5 * ORA);
  const actiuneNoua = (titlu, start = inceput) => ({
    titlu, orasId: 1, descriere: 'Acțiune creată de testul de notificări.',
    inceput: start.toISOString(), sfarsit: new Date(start.getTime() + 3 * ORA).toISOString(),
    nrLocuri: 10, materialeIds: materiale.length ? [materiale[0].id] : [1]
  });

  const a = await cerere('POST', '/api/actiuni', { token: mihai, body: actiuneNoua(`Test notificări A ${marca}`) });
  const b = await cerere('POST', '/api/actiuni', { token: mihai, body: actiuneNoua(`Test notificări B ${marca}`) });
  if (!verifica('Două acțiuni de test propuse de coordonator@', a.status === 201 && b.status === 201, detalii(a.status !== 201 ? a : b))) {
    return;
  }
  const idA = a.json.id, slugA = a.json.slug, idB = b.json.id;

  const aprobare = await cerere('POST', `/api/admin/actiuni/${idA}/aprobare`, { token: admin });
  verifica('Adminul aprobă acțiunea A', aprobare.status === 200, detalii(aprobare));
  const motivRespingere = `Lipsesc detaliile despre echipament ${marca}`;
  const respingere = await cerere('POST', `/api/admin/actiuni/${idB}/respingere`, { token: admin, body: { motiv: motivRespingere } });
  verifica('Adminul respinge acțiunea B', respingere.status === 200, detalii(respingere));

  let lista = await notificari(mihai);
  verifica('Coordonatorul are o singură notificare ACTIUNE_APROBATA, cu link spre acțiune',
    gaseste(lista, 'ACTIUNE_APROBATA', `/a/${slugA}`).length === 1, JSON.stringify(lista.slice(0, 3)));
  const respinsa = gaseste(lista, 'ACTIUNE_RESPINSA', `/coordonator/actiune/${idB}/modifica`);
  verifica('Coordonatorul are ACTIUNE_RESPINSA, cu motivul și link spre modificare',
    respinsa.length === 1 && respinsa[0].mesaj.includes(motivRespingere), JSON.stringify(respinsa));

  sectiune('Înscriere, modificare și anulare');
  const inscriere = await cerere('POST', `/api/actiuni/${idA}/inscrieri`, { token: ana });
  verifica('Ana se înscrie la acțiunea A', inscriere.status === 200, detalii(inscriere));
  lista = await notificari(ana);
  verifica('Ana primește confirmarea înscrierii (INSCRIERE_CONFIRMATA)',
    gaseste(lista, 'INSCRIERE_CONFIRMATA', `/a/${slugA}`).length === 1);

  const mutata = new Date(inceput.getTime() + ORA);
  const modificare = await cerere('PUT', `/api/actiuni/${idA}`, { token: mihai, body: actiuneNoua(`Test notificări A ${marca}`, mutata) });
  verifica('Coordonatorul mută acțiunea cu o oră', modificare.status === 200, detalii(modificare));
  lista = await notificari(ana);
  const modificata = gaseste(lista, 'ACTIUNE_MODIFICATA', `/a/${slugA}`);
  verifica('Ana primește ACTIUNE_MODIFICATA, care spune că s-a schimbat data sau ora',
    modificata.length === 1 && /data sau ora/.test(modificata[0].mesaj), JSON.stringify(modificata));
  verificaEmail('E-mail către Ana despre schimbarea orei',
    await emailCatre('voluntar@greenloot.test', m => /data sau ora/.test(m.Subject ?? '')));

  const anulare = await cerere('POST', `/api/actiuni/${idA}/anulare`, { token: mihai, body: { motiv: 'METEO' } });
  verifica('Coordonatorul anulează acțiunea A (motiv: condiții meteo)', anulare.status === 200, detalii(anulare));
  lista = await notificari(ana);
  const anulata = gaseste(lista, 'ACTIUNE_ANULATA', '/actiunile-mele')
    .filter(n => n.mesaj.includes(`Test notificări A ${marca}`));
  verifica('Ana primește ACTIUNE_ANULATA, cu motivul', anulata.length === 1 && /condiții meteo/.test(anulata[0].mesaj),
    JSON.stringify(anulata));
  verificaEmail('E-mail către Ana despre anulare',
    await emailCatre('voluntar@greenloot.test', m => /anulată/.test(m.Subject ?? '')));
  verifica('Notificările coordonatorului nu ajung la voluntari',
    gaseste(await notificari(ana), 'ACTIUNE_APROBATA').length === 0);

  sectiune('Cererile de coordonator');
  const institutii = (await cerere('GET', '/api/institutii')).json ?? [];
  const cererePentru = (email) => ({
    nume: 'Test', prenume: 'Coordonator', email, parola: PAROLA_TEST, orasId: 1,
    institutieId: institutii.length ? institutii[0].id : 1, consimtamantGdpr: true
  });
  const idCerere = async (email) =>
    ((await cerere('GET', '/api/admin/cereri-coordonator', { token: admin })).json ?? [])
      .find(c => c.email?.toLowerCase() === email.toLowerCase())?.utilizatorId;

  const emailAprobat = `test.coord.a.${marca}@greenloot.test`;
  const emailRespins = `test.coord.r.${marca}@greenloot.test`;
  const c1 = await cerere('POST', '/api/cereri-coordonator', { body: cererePentru(emailAprobat) });
  const c2 = await cerere('POST', '/api/cereri-coordonator', { body: cererePentru(emailRespins) });
  if (verifica('Două cereri de coordonator trimise', c1.status === 201 && c2.status === 201, detalii(c1.status !== 201 ? c1 : c2))) {
    const id1 = await idCerere(emailAprobat), id2 = await idCerere(emailRespins);
    const ap = await cerere('POST', `/api/admin/cereri-coordonator/${id1}/aprobare`, { token: admin });
    verifica('Adminul aprobă prima cerere', ap.status === 200, detalii(ap));
    const motivCerere = `Instituția nu a confirmat colaborarea ${marca}`;
    const rs = await cerere('POST', `/api/admin/cereri-coordonator/${id2}/respingere`, { token: admin, body: { motiv: motivCerere } });
    verifica('Adminul respinge a doua cerere', rs.status === 200, detalii(rs));

    verificaEmail('E-mail de aprobare către solicitant',
      await emailCatre(emailAprobat, m => /aprobată/.test(m.Subject ?? '')));
    const emailRespingere = await emailCatre(emailRespins, m => /respinsă/.test(m.Subject ?? ''));
    if (verificaEmail('E-mail de respingere către solicitant', emailRespingere)) {
      verifica('E-mailul de respingere conține motivul', (await textEmail(emailRespingere)).includes(motivCerere));
    }

    const t1 = await token(emailAprobat, PAROLA_TEST);
    verifica('Coordonatorul aprobat vede CERERE_APROBATA după autentificare',
      !!t1 && gaseste(await notificari(t1), 'CERERE_APROBATA', '/coordonator').length === 1);
    verifica('Solicitantul respins tot nu se poate autentifica (403)',
      (await autentifica(emailRespins, PAROLA_TEST)).status === 403);
  }

  sectiune('Jobul de statusuri (pe o bază resetată)');
  lista = await notificari(mihai);
  const incheiate = gaseste(lista, 'ACTIUNE_INCHEIATA');
  const nevalidate = gaseste(lista, 'ACTIUNE_NEVALIDATA');
  if (incheiate.length === 0 && nevalidate.length === 0) {
    sari('Notificările jobului', 'nu există; pe o bază resetată, jobul le trimite la pornire pentru „Valea Cascadelor” și „Titan”');
  } else {
    verifica('Coordonatorul are ACTIUNE_INCHEIATA, cu link spre validare',
      incheiate.length > 0 && incheiate.every(n => n.link?.startsWith('/coordonator/validare/')), JSON.stringify(incheiate));
    verifica('Coordonatorul are ACTIUNE_NEVALIDATA', nevalidate.length > 0);
    const laAdmin = gaseste(await notificari(admin), 'ACTIUNE_NEVALIDATA', '/admin/moderare');
    verifica('Adminul are ACTIUNE_NEVALIDATA, cu link spre moderare', laAdmin.length > 0);
  }

  const toate = [...lista, ...(await notificari(ana))];
  const chei = toate
    .filter(n => ['ACTIUNE_INCHEIATA', 'REAMINTIRE_ACTIUNE', 'REAMINTIRE_VALIDARE'].includes(n.tip))
    .map(n => `${n.tip}|${n.link}|${n.mesaj}`);
  verifica('Nicio notificare a jobului nu e dublată (reamintirile se trimit o singură dată)',
    new Set(chei).size === chei.length, chei.join('\n       '));
}

main()
  .catch(e => {
    console.log(`${ROSU}Eroare neașteptată: ${e.message}${RESET}`);
    rezultate.push('fail');
  })
  .finally(rezumat);
