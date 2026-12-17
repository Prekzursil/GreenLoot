// GreenLoot, teste automate pentru moderare (W10) și cererea de cont de coordonator (CF-C01)
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp2-moderare.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul își creează singur cererile de coordonator (mod.<timp>.a / .b@greenloot.test).
// Pentru acțiuni folosește acțiunile PROPUSA existente, deci aprobă acțiunea demo din Râmnicu Vâlcea.
// După rulare, baza de date se poate readuce la datele demo (vezi README).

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
const PAROLA_TEST = 'Parola123!';
const GUID_INEXISTENT = '00000000-0000-0000-0000-000000000001';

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

async function autentificare(email, parola) {
  return cerere('POST', '/api/auth/autentificare', { body: { email, parola } });
}

async function token(email, parola) {
  const r = await autentificare(email, parola);
  if (r.status !== 200 || !r.json?.token) {
    throw new Error(`Nu mă pot autentifica cu ${email}: ${detalii(r)}`);
  }
  return r.json.token;
}

async function actiuniPublice() {
  const toate = [];
  for (let pagina = 1; pagina <= 20; pagina++) {
    const r = await cerere('GET', `/api/actiuni?pagina=${pagina}&dimensiunePagina=50`);
    if (r.status !== 200) break;
    toate.push(...(r.json?.elemente ?? []));
    if (toate.length >= (r.json?.total ?? 0)) break;
  }
  return toate;
}

const aInceput = (a) => new Date(a.inceput).getTime() <= Date.now();

async function main() {
  console.log(`Server: ${BASE}`);

  const sanatate = await cerere('GET', '/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (sanatate.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l din Visual Studio și reîncearcă.${RESET}`);
    console.log(`${GRI}${detalii(sanatate)}${RESET}`);
    process.exit(1);
  }

  const orasId = sanatate.json?.[0]?.orase?.[0]?.id;
  const institutii = await cerere('GET', '/api/institutii');
  const institutieId = institutii.json?.[0]?.id;

  const admin = await token('admin@greenloot.test', PAROLA_DEMO);
  const voluntar = await token('voluntar@greenloot.test', PAROLA_DEMO);
  const coordonator = await token('coordonator@greenloot.test', PAROLA_DEMO);

  // ---------- acces ----------
  sectiune('Acces la moderare');
  for (const cale of ['/api/admin/cereri-coordonator', '/api/admin/actiuni-propuse', '/api/admin/actiuni-nevalidate']) {
    const anonim = await cerere('GET', cale);
    verifica(`${cale} fără autentificare dă 401`, anonim.status === 401, detalii(anonim));
    const vol = await cerere('GET', cale, { token: voluntar });
    verifica(`${cale} ca voluntar dă 403`, vol.status === 403, detalii(vol));
    const coord = await cerere('GET', cale, { token: coordonator });
    verifica(`${cale} ca coordonator dă 403`, coord.status === 403, detalii(coord));
    const adm = await cerere('GET', cale, { token: admin });
    verifica(`${cale} ca admin dă 200 și o listă`, adm.status === 200 && Array.isArray(adm.json), detalii(adm));
  }
  const postVoluntar = await cerere('POST', `/api/admin/actiuni/${GUID_INEXISTENT}/aprobare`, { token: voluntar });
  verifica('Aprobarea unei acțiuni ca voluntar dă 403', postVoluntar.status === 403, detalii(postVoluntar));

  // ---------- cereri de coordonator ----------
  sectiune('Cereri de coordonator (CF-C01)');
  const timp = Date.now();
  const emailA = `mod.${timp}.a@greenloot.test`;
  const emailB = `mod.${timp}.b@greenloot.test`;
  const dateCerere = (email) => ({
    nume: 'Test', prenume: 'Moderare', email, parola: PAROLA_TEST,
    orasId, institutieId, consimtamantGdpr: true
  });

  const faraGdpr = await cerere('POST', '/api/cereri-coordonator', { body: { ...dateCerere(emailA), consimtamantGdpr: false } });
  verifica('Cererea fără GDPR dă 400', faraGdpr.status === 400, detalii(faraGdpr));

  const institutieGresita = await cerere('POST', '/api/cereri-coordonator', { body: { ...dateCerere(emailA), institutieId: 999999 } });
  verifica('Cererea cu instituție inexistentă dă 400', institutieGresita.status === 400, detalii(institutieGresita));

  const cerereA = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailA) });
  verifica('Cererea A se trimite (201)', cerereA.status === 201, detalii(cerereA));
  const cerereB = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailB) });
  verifica('Cererea B se trimite (201)', cerereB.status === 201, detalii(cerereB));

  const aDouaOara = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailA) });
  verifica('A doua cerere cât prima e în așteptare dă 409', aDouaOara.status === 409, detalii(aDouaOara));

  const emailFolosit = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere('voluntar@greenloot.test') });
  verifica('Cererea cu e-mailul unui cont existent dă 409', emailFolosit.status === 409, detalii(emailFolosit));

  const loginInAsteptare = await autentificare(emailA, PAROLA_TEST);
  verifica('Autentificarea cu cererea în așteptare dă 403', loginInAsteptare.status === 403, detalii(loginInAsteptare));

  const lista = await cerere('GET', '/api/admin/cereri-coordonator', { token: admin });
  const gasitaA = lista.json?.find(c => c.email === emailA);
  const gasitaB = lista.json?.find(c => c.email === emailB);
  verifica('Ambele cereri apar în tab-ul adminului', !!gasitaA && !!gasitaB, detalii(lista));
  verifica('Cererea are instituția și orașul completate', !!gasitaA?.institutie && !!gasitaA?.oras, JSON.stringify(gasitaA));

  if (!gasitaA || !gasitaB) {
    sari('Restul testelor pentru cereri', 'cererile nu au apărut în listă');
  } else {
    const idA = gasitaA.utilizatorId;
    const idB = gasitaB.utilizatorId;
    const caleA = `/api/admin/cereri-coordonator/${idA}`;
    const caleB = `/api/admin/cereri-coordonator/${idB}`;

    for (const [nume, body] of [
      ['fără motiv', {}],
      ['cu motiv gol', { motiv: '' }],
      ['cu motiv doar din spații', { motiv: '   ' }],
      ['cu motiv mai lung de 500 de caractere', { motiv: 'x'.repeat(501) }]
    ]) {
      const r = await cerere('POST', `${caleB}/respingere`, { body, token: admin });
      verifica(`Respingerea ${nume} dă 400`, r.status === 400, detalii(r));
    }

    const aprobare = await cerere('POST', `${caleA}/aprobare`, { token: admin });
    verifica('Aprobarea cererii A dă 200', aprobare.status === 200, detalii(aprobare));
    const aprobareDinNou = await cerere('POST', `${caleA}/aprobare`, { token: admin });
    verifica('A doua aprobare a cererii A dă 409', aprobareDinNou.status === 409, detalii(aprobareDinNou));
    const respingereDupaAprobare = await cerere('POST', `${caleA}/respingere`, { body: { motiv: 'test' }, token: admin });
    verifica('Respingerea după aprobare dă 409', respingereDupaAprobare.status === 409, detalii(respingereDupaAprobare));

    const loginAprobat = await autentificare(emailA, PAROLA_TEST);
    verifica('După aprobare, coordonatorul A se autentifică, cu rolul COORDONATOR',
      loginAprobat.status === 200 && loginAprobat.json?.utilizator?.rol === 'COORDONATOR', detalii(loginAprobat));

    const respingere = await cerere('POST', `${caleB}/respingere`, { body: { motiv: 'Instituția nu a putut fi verificată.' }, token: admin });
    verifica('Respingerea cererii B cu motiv dă 200', respingere.status === 200, detalii(respingere));
    const aprobareDupaRespingere = await cerere('POST', `${caleB}/aprobare`, { token: admin });
    verifica('Aprobarea după respingere dă 409', aprobareDupaRespingere.status === 409, detalii(aprobareDupaRespingere));

    const loginRespins = await autentificare(emailB, PAROLA_TEST);
    verifica('După respingere, autentificarea B dă 403 cu mesajul de respingere',
      loginRespins.status === 403 && /respins/i.test(loginRespins.json?.detail ?? ''), detalii(loginRespins));

    const dupaDecizii = await cerere('GET', '/api/admin/cereri-coordonator', { token: admin });
    verifica('Cererile decise nu mai apar în tab',
      !dupaDecizii.json?.some(c => c.utilizatorId === idA || c.utilizatorId === idB), detalii(dupaDecizii));

    const parolaGresita = await cerere('POST', '/api/cereri-coordonator', { body: { ...dateCerere(emailB), parola: 'AltaParola1!' } });
    verifica('Retrimiterea cu altă parolă dă 409 (nu se poate cere în numele altcuiva)', parolaGresita.status === 409, detalii(parolaGresita));

    const retrimitere = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailB) });
    verifica('După respingere, cererea B se poate retrimite (201)', retrimitere.status === 201, detalii(retrimitere));
    const dupaRetrimitere = await cerere('GET', '/api/admin/cereri-coordonator', { token: admin });
    verifica('Cererea retrimisă apare din nou în tab', !!dupaRetrimitere.json?.some(c => c.utilizatorId === idB), detalii(dupaRetrimitere));

    const curatenie = await cerere('POST', `${caleB}/respingere`, { body: { motiv: 'Test automat, curățenie.' }, token: admin });
    verifica('Cererea retrimisă se respinge la loc, ca tab-ul să rămână curat', curatenie.status === 200, detalii(curatenie));
  }

  const cerereInexistenta = await cerere('POST', `/api/admin/cereri-coordonator/${GUID_INEXISTENT}/aprobare`, { token: admin });
  verifica('Aprobarea unei cereri inexistente dă 404', cerereInexistenta.status === 404, detalii(cerereInexistenta));

  // ---------- acțiuni propuse ----------
  sectiune('Acțiuni propuse');
  const propuse = (await cerere('GET', '/api/admin/actiuni-propuse', { token: admin })).json ?? [];
  const viitoare = propuse.filter(a => !aInceput(a));
  const incepute = propuse.filter(aInceput);

  if (viitoare.length === 0) {
    sari('Aprobarea și respingerea acțiunilor', 'nu există acțiuni PROPUSA în viitor; resetează baza de date');
  } else {
    const deAprobat = viitoare[0];
    verifica('Previzualizarea are detaliile acțiunii (descriere, oraș, coordonator)',
      !!deAprobat.descriere && !!deAprobat.oras && !!deAprobat.coordonator, JSON.stringify(deAprobat).slice(0, 250));

    const faraMotiv = await cerere('POST', `/api/admin/actiuni/${deAprobat.id}/respingere`, { body: { motiv: '' }, token: admin });
    verifica('Respingerea unei acțiuni fără motiv dă 400', faraMotiv.status === 400, detalii(faraMotiv));

    if (viitoare.length > 1) {
      const deRespins = viitoare[1];
      const respingere = await cerere('POST', `/api/admin/actiuni/${deRespins.id}/respingere`, { body: { motiv: 'Descrierea e incompletă.' }, token: admin });
      verifica(`Respingerea acțiunii '${deRespins.titlu}' dă 200`, respingere.status === 200, detalii(respingere));
      const aprobareDupa = await cerere('POST', `/api/admin/actiuni/${deRespins.id}/aprobare`, { token: admin });
      verifica('Aprobarea după respingere dă 409', aprobareDupa.status === 409, detalii(aprobareDupa));
      const publice = await actiuniPublice();
      verifica('Acțiunea respinsă nu apare în lista publică', !publice.some(a => a.id === deRespins.id));
    } else {
      sari('Respingerea unei acțiuni cu motiv', 'există o singură acțiune PROPUSA; o propune Daria din W08, sau se testează din pagină');
    }

    const aprobare = await cerere('POST', `/api/admin/actiuni/${deAprobat.id}/aprobare`, { token: admin });
    verifica(`Aprobarea acțiunii '${deAprobat.titlu}' dă 200`, aprobare.status === 200, detalii(aprobare));
    const aprobareDinNou = await cerere('POST', `/api/admin/actiuni/${deAprobat.id}/aprobare`, { token: admin });
    verifica('A doua aprobare dă 409', aprobareDinNou.status === 409, detalii(aprobareDinNou));
    const respingereDupa = await cerere('POST', `/api/admin/actiuni/${deAprobat.id}/respingere`, { body: { motiv: 'test' }, token: admin });
    verifica('Respingerea după aprobare dă 409', respingereDupa.status === 409, detalii(respingereDupa));

    const publice = await actiuniPublice();
    verifica('Acțiunea aprobată apare în lista publică', publice.some(a => a.id === deAprobat.id));
    const propuseDupa = (await cerere('GET', '/api/admin/actiuni-propuse', { token: admin })).json ?? [];
    verifica('Acțiunea aprobată nu mai apare în tab-ul de acțiuni propuse', !propuseDupa.some(a => a.id === deAprobat.id));
  }

  if (incepute.length > 0) {
    const r = await cerere('POST', `/api/admin/actiuni/${incepute[0].id}/aprobare`, { token: admin });
    verifica('Aprobarea unei acțiuni deja începute dă 409', r.status === 409, detalii(r));
  } else {
    sari('Aprobarea unei acțiuni deja începute', 'nu există o astfel de acțiune în date');
  }

  const actiuneInexistenta = await cerere('POST', `/api/admin/actiuni/${GUID_INEXISTENT}/aprobare`, { token: admin });
  verifica('Aprobarea unei acțiuni inexistente dă 404', actiuneInexistenta.status === 404, detalii(actiuneInexistenta));

  // ---------- acțiuni nevalidate ----------
  sectiune('Acțiuni nevalidate');
  const nevalidate = await cerere('GET', '/api/admin/actiuni-nevalidate', { token: admin });
  const listaNevalidate = nevalidate.json ?? [];
  if (listaNevalidate.length === 0) {
    sari('Conținutul tab-ului', 'nu există acțiuni NEVALIDATA; jobul le creează la pornirea serverului din datele demo');
  } else {
    verifica('Fiecare acțiune nevalidată are titlu, sfârșit și coordonator',
      listaNevalidate.every(a => a.titlu && a.sfarsit && a.coordonator), JSON.stringify(listaNevalidate[0]).slice(0, 250));
    verifica('Toate s-au terminat de cel puțin 7 zile',
      listaNevalidate.every(a => Date.now() - new Date(a.sfarsit).getTime() >= 7 * 864e5));
  }

  // ---------- rezumat ----------
  const ok = rezultate.filter(r => r === 'ok').length;
  const esec = rezultate.filter(r => r === 'fail').length;
  const sarite = rezultate.filter(r => r === 'skip').length;
  console.log(`\n${ok} OK, ${esec ? ROSU : ''}${esec} FAIL${RESET}, ${sarite} SKIP`);

  console.log(`\n${GRI}Jurnalul de audit se verifică în MySQL:${RESET}`);
  console.log(`  SELECT operatie, entitate_id, detalii, la FROM jurnal_audit ORDER BY id DESC LIMIT 10;`);

  process.exit(esec ? 1 : 0);
}

main().catch(e => {
  console.log(`${ROSU}Eroare: ${e.message}${RESET}`);
  process.exit(1);
});
