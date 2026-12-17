// GreenLoot, teste automate pentru panoul coordonatorului (W07), anularea acțiunii
// și completările de la cererea de coordonator (motivul la login, retrimiterea, contul de voluntar)
//
// Rulare, cu serverul pornit, din folderul 'tests', pe o bază de date resetată:
//   node sp2-panou-coordonator.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:PAROLA_DEMO="<parola conturilor demo = Demo:Parola>"
//
// Scriptul anulează o acțiune aprobată a lui coordonator@greenloot.test și respinge acțiunea PROPUSA
// din datele demo, deci după rulare baza de date se resetează dacă testele trebuie repetate.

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
const STATUSURI = ['PROPUSA', 'APROBATA', 'RESPINSA', 'ANULATA', 'DESFASURATA', 'VALIDATA', 'NEVALIDATA'];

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

const e2xx = (r) => r.status >= 200 && r.status < 300;
const detalii = (r) => `status ${r.status}${r.text ? `: ${r.text.slice(0, 250)}` : ''}`;
const autentificare = (email, parola) => cerere('POST', '/api/auth/autentificare', { body: { email, parola } });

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

const panou = async (tok) => (await cerere('GET', '/api/coordonator/actiuni', { token: tok })).json ?? [];
const viitoare = (a) => new Date(a.inceput).getTime() > Date.now();

function butoaneCorecte(a) {
  const poateModifica = a.status === 'PROPUSA' || a.status === 'RESPINSA' || (a.status === 'APROBATA' && viitoare(a));
  const poateAnula = a.status === 'APROBATA' && viitoare(a);
  const poateValida = a.status === 'DESFASURATA';
  return a.poateModifica === poateModifica && a.poateAnula === poateAnula && a.poateValida === poateValida;
}

async function main() {
  console.log(`Server: ${BASE}`);

  const regiuni = await cerere('GET', '/api/regiuni').catch(e => ({ status: 0, text: e.message }));
  if (regiuni.status !== 200) {
    console.log(`${ROSU}Serverul nu răspunde la ${BASE}. Pornește-l din Visual Studio și reîncearcă.${RESET}`);
    console.log(`${GRI}${detalii(regiuni)}${RESET}`);
    process.exit(1);
  }
  const orasId = regiuni.json?.[0]?.orase?.[0]?.id;
  const institutieId = (await cerere('GET', '/api/institutii')).json?.[0]?.id;

  const admin = await token('admin@greenloot.test', PAROLA_DEMO);
  const voluntar = await token('voluntar@greenloot.test', PAROLA_DEMO);
  const coordonator = await token('coordonator@greenloot.test', PAROLA_DEMO);
  const coordonator2 = await token('coordonator2@greenloot.test', PAROLA_DEMO);

  // ---------- acces ----------
  sectiune('Acces la panou și la anulare');
  const anonim = await cerere('GET', '/api/coordonator/actiuni');
  verifica('Panoul fără autentificare dă 401', anonim.status === 401, detalii(anonim));
  for (const [rol, tok] of [['voluntar', voluntar], ['admin', admin]]) {
    const r = await cerere('GET', '/api/coordonator/actiuni', { token: tok });
    verifica(`Panoul ca ${rol} dă 403`, r.status === 403, detalii(r));
    const a = await cerere('POST', `/api/actiuni/${GUID_INEXISTENT}/anulare`, { body: { motiv: 'METEO' }, token: tok });
    verifica(`Anularea ca ${rol} dă 403`, a.status === 403, detalii(a));
  }
  const anulareAnonima = await cerere('POST', `/api/actiuni/${GUID_INEXISTENT}/anulare`, { body: { motiv: 'METEO' } });
  verifica('Anularea fără autentificare dă 401', anulareAnonima.status === 401, detalii(anulareAnonima));

  // ---------- panoul ----------
  sectiune('Panoul coordonatorului (W07)');
  const lista1 = await panou(coordonator);
  const lista2 = await panou(coordonator2);
  verifica('Panoul ca coordonator dă o listă', Array.isArray(lista1) && lista1.length > 0, JSON.stringify(lista1).slice(0, 200));
  verifica('Doi coordonatori nu văd aceleași acțiuni', !lista1.some(a => lista2.some(b => b.id === a.id)));
  verifica('Statusurile vin ca text cunoscut', lista1.concat(lista2).every(a => STATUSURI.includes(a.status)),
    JSON.stringify(lista1.map(a => a.status)));
  const gresite = lista1.concat(lista2).filter(a => !butoaneCorecte(a));
  verifica('Butoanele permise corespund statusului, la toate acțiunile', gresite.length === 0,
    JSON.stringify(gresite.map(a => ({ titlu: a.titlu, status: a.status, a: a.poateAnula, m: a.poateModifica, v: a.poateValida }))));
  for (const status of ['APROBATA', 'DESFASURATA', 'NEVALIDATA']) {
    if (lista1.some(a => a.status === status)) verifica(`Datele demo au o acțiune ${status} la coordonator@`, true);
    else sari(`Acțiune ${status} la coordonator@`, 'nu există în date; resetează baza de date și repornește serverul');
  }

  // ---------- motivul respingerii ----------
  sectiune('Motivul respingerii în panou');
  const propuse = (await cerere('GET', '/api/admin/actiuni-propuse', { token: admin })).json ?? [];
  const propusaC2 = propuse.find(a => a.coordonatorEmail === 'coordonator2@greenloot.test' && viitoare(a));
  if (!propusaC2) {
    sari('Acțiune respinsă cu motiv în panou', 'nu există o acțiune PROPUSA a lui coordonator2@; resetează baza de date');
  } else {
    const motiv = 'Lipsește punctul de întâlnire.';
    const r = await cerere('POST', `/api/admin/actiuni/${propusaC2.id}/respingere`, { body: { motiv }, token: admin });
    verifica('Adminul respinge acțiunea propusă (200)', r.status === 200, detalii(r));
    const respinsa = (await panou(coordonator2)).find(a => a.id === propusaC2.id);
    verifica('În panou apare RESPINSA, cu motivul și „Modifică”',
      respinsa?.status === 'RESPINSA' && respinsa?.motivRespingere === motiv && respinsa?.poateModifica === true,
      JSON.stringify(respinsa));
  }

  // ---------- anularea ----------
  sectiune('Anularea acțiunii');
  const deAnulat = lista1.find(a => a.status === 'APROBATA' && a.poateAnula);
  if (!deAnulat) {
    sari('Testele de anulare', 'coordonator@ nu are o acțiune APROBATA neîncepută; resetează baza de date');
  } else {
    const email = `panou.${Date.now()}@greenloot.test`;
    const inregistrare = await cerere('POST', '/api/auth/inregistrare', {
      body: { nume: 'Test', prenume: 'Panou', email, parola: PAROLA_TEST, orasId, consimtamantGdpr: true }
    });
    const voluntarNou = e2xx(inregistrare) ? (inregistrare.json?.token ?? await token(email, PAROLA_TEST)) : null;
    const inscriere = voluntarNou
      ? await cerere('POST', `/api/actiuni/${deAnulat.id}/inscrieri`, { token: voluntarNou })
      : { status: 0, text: 'înregistrarea a eșuat' };
    const inscris = verifica('Un voluntar nou se înscrie la acțiune', e2xx(inscriere), detalii(inscriere));
    if (inscris) {
      const dupaInscriere = (await panou(coordonator)).find(a => a.id === deAnulat.id);
      verifica('Numărul de înscriși crește cu 1', dupaInscriere?.nrInscrisi === deAnulat.nrInscrisi + 1,
        `${deAnulat.nrInscrisi} -> ${dupaInscriere?.nrInscrisi}`);
    }

    const cale = `/api/actiuni/${deAnulat.id}/anulare`;
    const altCoordonator = await cerere('POST', cale, { body: { motiv: 'METEO' }, token: coordonator2 });
    verifica('Un coordonator nu poate anula acțiunea altui coordonator (403)', altCoordonator.status === 403, detalii(altCoordonator));

    for (const [nume, body] of [
      ['fără motiv', {}],
      ['cu motiv necunoscut', { motiv: 'PLOAIE' }],
      ['cu motiv numeric', { motiv: '1' }],
      ['cu motiv scris cu litere mici', { motiv: 'meteo' }]
    ]) {
      const r = await cerere('POST', cale, { body, token: coordonator });
      verifica(`Anularea ${nume} dă 400`, r.status === 400, detalii(r));
    }

    const inexistenta = await cerere('POST', `/api/actiuni/${GUID_INEXISTENT}/anulare`, { body: { motiv: 'METEO' }, token: coordonator });
    verifica('Anularea unei acțiuni inexistente dă 404', inexistenta.status === 404, detalii(inexistenta));

    const anulare = await cerere('POST', cale, { body: { motiv: 'METEO' }, token: coordonator });
    verifica(`Anularea acțiunii '${deAnulat.titlu}' cu METEO dă 200`, anulare.status === 200, detalii(anulare));
    const aDouaOara = await cerere('POST', cale, { body: { motiv: 'METEO' }, token: coordonator });
    verifica('A doua anulare dă 409', aDouaOara.status === 409, detalii(aDouaOara));

    const anulata = (await panou(coordonator)).find(a => a.id === deAnulat.id);
    verifica('În panou: ANULATA, cu motivul și data, fără butoane',
      anulata?.status === 'ANULATA' && anulata?.motivAnulare === 'METEO' && !!anulata?.anulataLa
      && !anulata?.poateAnula && !anulata?.poateModifica && !anulata?.poateValida, JSON.stringify(anulata));

    const publice = await actiuniPublice();
    verifica('Acțiunea anulată nu mai apare în lista publică', !publice.some(a => a.id === deAnulat.id));

    if (inscris) {
      const mele = (await cerere('GET', '/api/eu/inscrieri', { token: voluntarNou })).json;
      const aMea = [...(mele?.viitoare ?? []), ...(mele?.incheiate ?? [])].find(i => i.id === deAnulat.id);
      // de la remedierea auditului (CR-1.1): anularea acțiunii anulează și înscrierile, ca slotul
      // voluntarului să nu rămână blocat de o acțiune care nu mai are loc
      verifica('Voluntarul o vede cu statusActiune ANULATA, iar înscrierea a devenit ANULAT',
        aMea?.statusActiune === 'ANULATA' && aMea?.status === 'ANULAT', JSON.stringify(aMea));
    } else {
      sari('Acțiunea anulată în Acțiunile mele', 'înscrierea voluntarului nou a eșuat');
    }

    const inscriereNoua = await cerere('POST', `/api/actiuni/${deAnulat.id}/inscrieri`, { token: voluntar });
    verifica('O înscriere nouă la acțiunea anulată e refuzată', !e2xx(inscriereNoua), detalii(inscriereNoua));
  }

  const desfasurata = lista1.find(a => a.status === 'DESFASURATA');
  if (desfasurata) {
    const r = await cerere('POST', `/api/actiuni/${desfasurata.id}/anulare`, { body: { motiv: 'METEO' }, token: coordonator });
    verifica('Anularea unei acțiuni care nu e APROBATA (DESFASURATA) dă 409', r.status === 409, detalii(r));
  } else {
    sari('Anularea unei acțiuni DESFASURATA', 'nu există în date');
  }

  const inCurs = lista1.find(a => a.status === 'APROBATA' && !viitoare(a));
  if (inCurs) {
    const r = await cerere('POST', `/api/actiuni/${inCurs.id}/anulare`, { body: { motiv: 'METEO' }, token: coordonator });
    verifica('Anularea unei acțiuni care a început dă 409', r.status === 409, detalii(r));
  } else {
    sari('Anularea unei acțiuni care a început', 'datele demo nu au o acțiune APROBATA începută; vezi comanda SQL din README');
  }

  // ---------- cererea de coordonator, completări ----------
  sectiune('Cererea de coordonator: completări');
  const dateCerere = (email, parola = PAROLA_TEST) => ({
    nume: 'Test', prenume: 'Retrimitere', email, parola, orasId, institutieId, consimtamantGdpr: true
  });

  const cuVoluntar = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere('voluntar@greenloot.test', PAROLA_DEMO) });
  verifica('E-mailul și parola unui voluntar: 409 cu mesajul despre contul de voluntar',
    cuVoluntar.status === 409 && /cont de voluntar/.test(cuVoluntar.text), detalii(cuVoluntar));
  const cuAltaParola = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere('voluntar@greenloot.test', 'AltaParola1!') });
  verifica('E-mailul unui voluntar cu altă parolă: 409 general, fără să dezvăluie rolul',
    cuAltaParola.status === 409 && !/voluntar/.test(cuAltaParola.text), detalii(cuAltaParola));

  const emailC = `retrimitere.${Date.now()}@greenloot.test`;
  const trimisa = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailC) });
  verifica('Cererea nouă se trimite (201)', trimisa.status === 201, detalii(trimisa));
  const cereri = (await cerere('GET', '/api/admin/cereri-coordonator', { token: admin })).json ?? [];
  const cererea = cereri.find(c => c.email === emailC);
  verifica('Cererea are data cererii', !!cererea?.dataCererii, JSON.stringify(cererea));

  if (cererea) {
    const motiv = 'Instituția nu a confirmat colaborarea';
    const caleC = `/api/admin/cereri-coordonator/${cererea.utilizatorId}`;
    await cerere('POST', `${caleC}/respingere`, { body: { motiv }, token: admin });
    const login = await autentificare(emailC, PAROLA_TEST);
    verifica('După respingere, mesajul de login conține motivul',
      login.status === 403 && (login.json?.detail ?? '').includes(motiv), detalii(login));

    await new Promise(r => setTimeout(r, 1200));
    const retrimisa = await cerere('POST', '/api/cereri-coordonator', { body: dateCerere(emailC) });
    verifica('Retrimiterea după respingere (201)', retrimisa.status === 201, detalii(retrimisa));
    const dupa = ((await cerere('GET', '/api/admin/cereri-coordonator', { token: admin })).json ?? []).find(c => c.email === emailC);
    verifica('După retrimitere, data cererii e cea nouă',
      !!dupa && new Date(dupa.dataCererii).getTime() > new Date(cererea.dataCererii).getTime(),
      `${cererea.dataCererii} -> ${dupa?.dataCererii}`);

    await cerere('POST', `${caleC}/respingere`, { body: { motiv: 'Test automat, curățenie.' }, token: admin });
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
