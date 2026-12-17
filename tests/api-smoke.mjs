// GreenLoot – teste automate pentru API (Sprint 1)
//
// Rulare (serverul trebuie să fie pornit):
//   node api-smoke.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://localhost:7080"
//   $env:COORD_EMAIL="coordonator@..."; $env:COORD_PAROLA="..."   # pentru testul de 403
//
// Scriptul citește /openapi/v1.json ca să găsească singur rutele de auth și câmpurile cerute.
// Creează conturi de test noi la fiecare rulare (test.<timp>@greenloot.test) și își anulează
// înscrierile la final, ca să nu rămână locuri ocupate.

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

const BASE = (process.env.BASE_URL ?? 'https://localhost:7080').replace(/\/$/, '');
const PAROLA_TEST = process.env.PAROLA_TEST ?? 'Test1234!Aa';
const COORD = process.env.COORD_EMAIL
  ? { email: process.env.COORD_EMAIL, parola: process.env.COORD_PAROLA ?? '' }
  : null;

const RUTE = {
  actiuni: '/api/actiuni',
  inscriere: (id) => `/api/actiuni/${id}/inscrieri`,
  inscrierileMele: '/api/eu/inscrieri',
};

// ---------- utilitare ----------

const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GALBEN = '\x1b[33m', GRI = '\x1b[90m', RESET = '\x1b[0m';
const rezultate = [];

function verifica(nume, conditie, detalii = '') {
  rezultate.push({ nume, stare: conditie ? 'ok' : 'fail' });
  if (conditie) console.log(`  ${VERDE}OK  ${RESET} ${nume}`);
  else console.log(`  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}→ ${detalii}${RESET}` : ''}`);
  return !!conditie;
}

function sari(nume, motiv) {
  rezultate.push({ nume, stare: 'skip' });
  console.log(`  ${GALBEN}SKIP${RESET} ${nume} ${GRI}(${motiv})${RESET}`);
}

function sectiune(titlu) {
  console.log(`\n${titlu}`);
}

async function cerere(metoda, cale, { body, auth } = {}) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (auth?.token) headers.Authorization = `Bearer ${auth.token}`;
  if (auth?.cookie) headers.Cookie = auth.cookie;
  if (auth?.raw) headers.Authorization = auth.raw;

  const res = await fetch(BASE + cale, {
    method: metoda,
    headers,
    body: body !== undefined ? JSON.stringify(body) : undefined,
    redirect: 'manual',
  });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* nu e JSON */ }
  return { status: res.status, json, text, headers: res.headers };
}

const e2xx = (r) => r.status >= 200 && r.status < 300;
const scurt = (r) => `status ${r.status}${r.text ? `: ${acopera(r.text).slice(0, 200)}` : ''}`;

// lista poate veni ca array simplu sau într-un obiect de paginare ({ items: [...] }, { elemente: [...] } etc.)
function elemente(json) {
  if (Array.isArray(json)) return json;
  if (json && typeof json === 'object') {
    for (const v of Object.values(json)) if (Array.isArray(v)) return v;
  }
  return [];
}

// ---------- OpenAPI: găsește rutele și construiește body-urile ----------

async function incarcaOpenApi() {
  for (const p of ['/openapi/v1.json', '/swagger/v1/swagger.json']) {
    try {
      const r = await cerere('GET', p);
      if (r.status === 200 && r.json?.paths) return r.json;
    } catch { /* încearcă următorul */ }
  }
  return null;
}

function rezolva(spec, schema) {
  let s = schema;
  let pasi = 0;
  while (s?.$ref && pasi++ < 10) {
    s = s.$ref.replace(/^#\//, '').split('/').reduce((o, k) => o?.[k], spec);
  }
  if (s?.allOf) return { properties: Object.assign({}, ...s.allOf.map((x) => rezolva(spec, x)?.properties ?? {})) };
  return s;
}

const areTip = (p, tip) => p?.type === tip || (Array.isArray(p?.type) && p.type.includes(tip));

function gasesteRuta(spec, metoda, includ, exclud = []) {
  // dintre potrivirile din OpenAPI ia calea cea mai scurtă: „regiun” se potrivește și la
  // /api/clasamente/regiuni, dar ruta căutată e /api/regiuni
  let ceaMaiScurta = null;
  for (const [cale, ops] of Object.entries(spec?.paths ?? {})) {
    const c = cale.toLowerCase();
    if (ops[metoda] && includ.some((x) => c.includes(x)) && !exclud.some((x) => c.includes(x))) {
      if (!ceaMaiScurta || cale.split('/').length < ceaMaiScurta.cale.split('/').length) {
        ceaMaiScurta = { cale, op: ops[metoda] };
      }
    }
  }
  return ceaMaiScurta;
}

function construiesteBody(spec, op, { email, parola }) {
  const continut = op?.requestBody?.content ?? {};
  const schema = rezolva(spec, (continut['application/json'] ?? Object.values(continut)[0])?.schema);
  const props = schema?.properties ?? {};
  if (!Object.keys(props).length) return { email, parola };

  const body = {};
  for (const [nume, propRaw] of Object.entries(props)) {
    const n = nume.toLowerCase();
    const p = rezolva(spec, propRaw);
    if (n.includes('mail')) body[nume] = email;
    else if (n.includes('confirm')) body[nume] = parola;
    else if (n.includes('parola') || n.includes('password')) body[nume] = parola;
    else if (n === 'rol' || n === 'role') continue; // lăsăm rolul implicit
    else if (areTip(p, 'boolean')) body[nume] = true; // ex. acord termeni
    else if (n.includes('telefon') || n.includes('phone')) body[nume] = '0712345678';
    else if (areTip(p, 'integer') || areTip(p, 'number')) body[nume] = 1;
    else if (p?.format === 'date' || n.includes('nastere')) body[nume] = '2000-01-01';
    else body[nume] = 'Test';
  }
  return body;
}

function extrageAuth(r) {
  const cauta = (o) => {
    if (!o || typeof o !== 'object') return null;
    for (const [k, v] of Object.entries(o)) {
      if (typeof v === 'string' && /token|jwt/i.test(k) && !/refresh/i.test(k)) return v;
      if (v && typeof v === 'object') {
        const x = cauta(v);
        if (x) return x;
      }
    }
    return null;
  };
  const token = cauta(r.json);
  const cookies = (r.headers.getSetCookie?.() ?? []).map((c) => c.split(';')[0]).join('; ');
  if (!token && !cookies) return null;
  return { token: token ?? undefined, cookie: cookies || undefined };
}

// ---------- teste ----------

async function main() {
  console.log(`GreenLoot – teste API pe ${BASE}`);

  try {
    await fetch(BASE + RUTE.actiuni, { redirect: 'manual' });
  } catch (e) {
    console.log(`\n${ROSU}Nu mă pot conecta la ${BASE}.${RESET} Pornește serverul (dotnet run --project GreenLoot.Api) sau setează BASE_URL.`);
    console.log(GRI + (e.cause?.message ?? e.message) + RESET);
    process.exit(1);
  }

  const spec = await incarcaOpenApi();
  if (!spec) console.log(`${GALBEN}Nu am găsit /openapi/v1.json – testele de auth vor fi sărite.${RESET}`);

  // ===== 1. Lista de acțiuni =====
  sectiune('1. Lista de acțiuni');

  const lista = await cerere('GET', `${RUTE.actiuni}?pagina=1&dimensiunePagina=10`);
  verifica('GET /api/actiuni → 200', lista.status === 200, scurt(lista));
  const actiuni = elemente(lista.json);
  verifica('Lista conține acțiuni (date demo prezente)', actiuni.length > 0, 'lista e goală – rulează datele demo');
  verifica('Lista respectă dimensiunePagina=10', actiuni.length <= 10, `a venit ${actiuni.length}`);

  if (actiuni.length) {
    const probleme = [];
    for (const a of actiuni) {
      const id = a.slug ?? a.id;
      if (!a.id) probleme.push(`${id}: lipsește id`);
      if (!a.slug) probleme.push(`${id}: lipsește slug`);
      if (!a.titlu) probleme.push(`${id}: titlu gol`);
      if (!a.oras) probleme.push(`${id}: oras gol`);
      if (!a.regiune) probleme.push(`${id}: regiune goală`);
      if (!a.organizatie) probleme.push(`${id}: organizatie goală`);
      if (!Array.isArray(a.materiale)) probleme.push(`${id}: materiale nu e listă`);
      if (a.locuriLibere > a.nrLocuri) probleme.push(`${id}: locuriLibere > nrLocuri`);
      if (a.locuriLibere < 0) probleme.push(`${id}: locuriLibere negativ`);
      if (typeof a.inceput !== 'string' || !a.inceput.endsWith('Z')) probleme.push(`${id}: inceput fără Z (${a.inceput})`);
      if (new Date(a.sfarsit) <= new Date(a.inceput)) probleme.push(`${id}: sfarsit <= inceput`);
    }
    verifica('Câmpurile fiecărei acțiuni sunt completate și coerente', probleme.length === 0, probleme.slice(0, 5).join('; '));
  }

  for (const [nume, qs] of [
    ['pagina=0 → 400', 'pagina=0&dimensiunePagina=10'],
    ['dimensiunePagina=0 → 400', 'pagina=1&dimensiunePagina=0'],
    ['dimensiunePagina=101 → 400 (limita e 100)', 'pagina=1&dimensiunePagina=101'],
    ['dataDe > dataPana → 400', 'pagina=1&dimensiunePagina=10&dataDe=2026-12-31&dataPana=2026-12-01'],
  ]) {
    const r = await cerere('GET', `${RUTE.actiuni}?${qs}`);
    verifica(nume, r.status === 400, scurt(r));
  }

  const fara = await cerere('GET', RUTE.actiuni);
  verifica('Fără parametri → 200 (valori implicite)', fara.status === 200, scurt(fara));

  const p1 = elemente((await cerere('GET', `${RUTE.actiuni}?pagina=1&dimensiunePagina=1`)).json);
  const p2 = elemente((await cerere('GET', `${RUTE.actiuni}?pagina=2&dimensiunePagina=1`)).json);
  if (actiuni.length >= 2) {
    verifica('Paginare: pagina 1 ≠ pagina 2', p1[0] && p2[0] && p1[0].id !== p2[0].id, `p1=${p1[0]?.slug} p2=${p2[0]?.slug}`);
  } else sari('Paginare: pagina 1 ≠ pagina 2', 'mai puțin de 2 acțiuni');

  const pDeparte = await cerere('GET', `${RUTE.actiuni}?pagina=9999&dimensiunePagina=10`);
  verifica('Pagină după ultima → 200 cu listă goală', pDeparte.status === 200 && elemente(pDeparte.json).length === 0, scurt(pDeparte));

  if (actiuni[0]?.regiuneId != null) {
    const rid = actiuni[0].regiuneId;
    const r = elemente((await cerere('GET', `${RUTE.actiuni}?regiuneId=${rid}&dimensiunePagina=50`)).json);
    verifica(`Filtru regiuneId=${rid} → doar acea regiune`, r.length > 0 && r.every((a) => a.regiuneId === rid), `${r.length} rezultate`);
  } else sari('Filtru pe regiune', 'nu am regiuneId');

  if (actiuni[0]?.orasId != null) {
    const oid = actiuni[0].orasId;
    const r = elemente((await cerere('GET', `${RUTE.actiuni}?orasId=${oid}&dimensiunePagina=50`)).json);
    verifica(`Filtru orasId=${oid} → doar acel oraș`, r.length > 0 && r.every((a) => a.orasId === oid), `${r.length} rezultate`);
  } else sari('Filtru pe oraș', 'nu am orasId');

  const inexistent = elemente((await cerere('GET', `${RUTE.actiuni}?regiuneId=999999`)).json);
  verifica('Filtru pe regiune inexistentă → listă goală', inexistent.length === 0, `${inexistent.length} rezultate`);

  // ===== 2. Detalii =====
  sectiune('2. Detalii acțiune');

  if (actiuni[0]?.slug) {
    const d = await cerere('GET', `${RUTE.actiuni}/${actiuni[0].slug}`);
    verifica(`GET /api/actiuni/${actiuni[0].slug} → 200`, d.status === 200, scurt(d));
    verifica('Detaliile au același slug', d.json?.slug === actiuni[0].slug);
    verifica('Detaliile au câmpurile extra (descriere, instructiuni, lat/lng)',
      d.json && ['descriere', 'instructiuni', 'lat', 'lng'].every((k) => k in d.json),
      `chei: ${Object.keys(d.json ?? {}).join(', ')}`);
  } else sari('Detalii acțiune', 'nu am niciun slug');

  const d404 = await cerere('GET', `${RUTE.actiuni}/nu-exista-${Date.now()}`);
  verifica('Slug inexistent → 404', d404.status === 404, scurt(d404));

  // ===== 3. Regiuni =====
  sectiune('3. Regiuni');
  const rutaRegiuni = spec && gasesteRuta(spec, 'get', ['regiun'], ['{']);
  if (rutaRegiuni) {
    const r = await cerere('GET', rutaRegiuni.cale);
    verifica(`GET ${rutaRegiuni.cale} → 200`, r.status === 200, scurt(r));
    verifica('Regiunile nu sunt goale', elemente(r.json).length > 0);
  } else sari('Regiuni', 'nu am găsit ruta în OpenAPI');

  // ===== 4. Autentificare =====
  sectiune('4. Autentificare');

  const rutaRegister = spec && gasesteRuta(spec, 'post', ['register', 'inregistr', 'signup', 'cont-nou']);
  const rutaLogin = spec && gasesteRuta(spec, 'post', ['login', 'conectare', 'signin', 'autentificare'], ['register', 'inregistr', 'logout', 'refresh']);

  if (!rutaRegister || !rutaLogin) {
    sari('Toate testele de auth și înscriere', 'nu am găsit rutele de register/login în OpenAPI');
    if (spec) console.log(GRI + '       Rute disponibile: ' + Object.keys(spec.paths).join(', ') + RESET);
    return;
  }
  console.log(GRI + `  (register: ${rutaRegister.cale}, login: ${rutaLogin.cale})` + RESET);

  const marca = Date.now();
  const user1 = { email: `test.${marca}@greenloot.test`, parola: PAROLA_TEST };
  const user2 = { email: `test.${marca}.b@greenloot.test`, parola: PAROLA_TEST };

  const inregistreaza = (u) => cerere('POST', rutaRegister.cale, { body: construiesteBody(spec, rutaRegister.op, u) });
  const logheaza = (u) => cerere('POST', rutaLogin.cale, { body: construiesteBody(spec, rutaLogin.op, u) });

  const reg = await inregistreaza(user1);
  if (!verifica('Înregistrare cont nou → 2xx', e2xx(reg), `${scurt(reg)}\n         body trimis: ${acopera(JSON.stringify(construiesteBody(spec, rutaRegister.op, user1)))}`)) {
    sari('Restul testelor de auth și înscriere', 'înregistrarea a eșuat – verifică body-ul de mai sus');
    return;
  }

  const regDublu = await inregistreaza(user1);
  verifica('Același email a doua oară → 400/409', [400, 409].includes(regDublu.status), scurt(regDublu));

  const regEmailInvalid = await inregistreaza({ email: 'nu-e-email', parola: PAROLA_TEST });
  verifica('Email invalid → 400', regEmailInvalid.status === 400, scurt(regEmailInvalid));

  const regParolaScurta = await inregistreaza({ email: `scurta.${marca}@greenloot.test`, parola: 'a' });
  verifica('Parolă prea scurtă → 400', regParolaScurta.status === 400, scurt(regParolaScurta));

  const login1 = await logheaza(user1);
  verifica('Login corect → 200', login1.status === 200, scurt(login1));
  const auth1 = extrageAuth(login1);
  if (!verifica('Login-ul întoarce token sau cookie', !!auth1, scurt(login1))) {
    sari('Testele care cer login', 'nu am token');
    return;
  }

  const gresit = await logheaza({ email: user1.email, parola: 'Gresita123!' });
  const necunoscut = await logheaza({ email: `nimeni.${marca}@greenloot.test`, parola: PAROLA_TEST });
  verifica('Parolă greșită → 400/401', [400, 401].includes(gresit.status), scurt(gresit));
  verifica('Email necunoscut → 400/401', [400, 401].includes(necunoscut.status), scurt(necunoscut));
  verifica('Parolă greșită și email necunoscut dau același răspuns (nu dezvăluie dacă emailul există)',
    gresit.status === necunoscut.status && (gresit.json?.detail ?? gresit.text) === (necunoscut.json?.detail ?? necunoscut.text),
    `"${gresit.json?.detail ?? gresit.text}" vs "${necunoscut.json?.detail ?? necunoscut.text}"`);

  const faraToken = await cerere('GET', RUTE.inscrierileMele);
  verifica('GET /api/eu/inscrieri fără login → 401', faraToken.status === 401, scurt(faraToken));
  const tokenFals = await cerere('GET', RUTE.inscrierileMele, { auth: { raw: 'Bearer abc.def.ghi' } });
  verifica('GET /api/eu/inscrieri cu token fals → 401', tokenFals.status === 401, scurt(tokenFals));
  const cuToken = await cerere('GET', RUTE.inscrierileMele, { auth: auth1 });
  verifica('GET /api/eu/inscrieri logat → 200', cuToken.status === 200, scurt(cuToken));

  // ===== 5. Înscriere / retragere =====
  sectiune('5. Înscriere, retragere, Acțiunile mele');

  const toate = elemente((await cerere('GET', `${RUTE.actiuni}?pagina=1&dimensiunePagina=50`)).json);
  const acum = new Date();
  const candidate = toate.filter((a) => a.locuriLibere >= 2 && new Date(a.inceput) > acum);
  const tinta = candidate[0];

  if (!tinta) {
    sari('Testele de înscriere', 'nicio acțiune viitoare cu cel puțin 2 locuri libere');
  } else {
    console.log(GRI + `  (acțiune folosită: ${tinta.slug}, ${tinta.locuriLibere}/${tinta.nrLocuri} locuri)` + RESET);
    const locuri = async () => (await cerere('GET', `${RUTE.actiuni}/${tinta.slug}`)).json?.locuriLibere;
    const inscrie = (auth) => cerere('POST', RUTE.inscriere(tinta.id), { auth });
    const retrage = (auth) => cerere('DELETE', RUTE.inscriere(tinta.id), { auth });

    const inainte = await locuri();

    const anonim = await inscrie(undefined);
    verifica('Înscriere fără login → 401', anonim.status === 401, scurt(anonim));

    const ins = await inscrie(auth1);
    verifica('Înscriere → 2xx', e2xx(ins), scurt(ins));
    verifica('Locuri libere scad cu 1', (await locuri()) === inainte - 1, `înainte ${inainte}, acum ${await locuri()}`);

    const insDublu = await inscrie(auth1);
    verifica('A doua înscriere la aceeași acțiune → 409', insDublu.status === 409, scurt(insDublu));
    verifica('Locurile nu au scăzut a doua oară', (await locuri()) === inainte - 1);

    const mele = await cerere('GET', RUTE.inscrierileMele, { auth: auth1 });
    verifica('Acțiunea apare în Acțiunile mele', mele.text.includes(tinta.id) || mele.text.includes(tinta.slug), scurt(mele));

    const ret = await retrage(auth1);
    verifica('Retragere → 2xx', e2xx(ret), scurt(ret));
    verifica('Locurile revin după retragere', (await locuri()) === inainte, `înainte ${inainte}, acum ${await locuri()}`);

    const retDublu = await retrage(auth1);
    verifica('A doua retragere → 4xx (nu 500)', retDublu.status >= 400 && retDublu.status < 500, scurt(retDublu));

    const reins = await inscrie(auth1);
    verifica('Reînscriere după retragere → 2xx', e2xx(reins), scurt(reins));
    await retrage(auth1);

    // dublu-click: două cereri exact în același timp
    const [c1, c2] = await Promise.all([inscrie(auth1), inscrie(auth1)]);
    const reusite = [c1, c2].filter(e2xx).length;
    verifica('Două înscrieri simultane (dublu-click) → exact una reușește', reusite === 1, `statusuri: ${c1.status}, ${c2.status}`);
    verifica('După dublu-click locurile au scăzut o singură dată', (await locuri()) === inainte - 1, `înainte ${inainte}, acum ${await locuri()}`);
    await retrage(auth1);
    verifica('Curățenie: locurile sunt ca la început', (await locuri()) === inainte);

    const idFals = '00000000-0000-0000-0000-000000000001';
    const insFals = await cerere('POST', RUTE.inscriere(idFals), { auth: auth1 });
    verifica('Înscriere la acțiune inexistentă → 404', insFals.status === 404, scurt(insFals));

    // suprapunere: altă acțiune viitoare care se intersectează în timp
    const suprapusa = toate.find((a) => a.id !== tinta.id && a.locuriLibere > 0
      && new Date(a.inceput) < new Date(tinta.sfarsit) && new Date(a.sfarsit) > new Date(tinta.inceput));
    if (suprapusa) {
      await inscrie(auth1);
      const r = await cerere('POST', RUTE.inscriere(suprapusa.id), { auth: auth1 });
      verifica(`Înscriere suprapusă (${suprapusa.slug}) → 4xx`, r.status >= 400 && r.status < 500, scurt(r));
      if (e2xx(r)) await cerere('DELETE', RUTE.inscriere(suprapusa.id), { auth: auth1 });
      await retrage(auth1);
    } else sari('Suprapunere cu altă acțiune', 'nu există două acțiuni cu intervale suprapuse în date');

    // ultimul loc: două conturi pe o acțiune cu 1 loc liber
    const unLoc = toate.find((a) => a.locuriLibere === 1 && new Date(a.inceput) > acum);
    if (unLoc) {
      await inregistreaza(user2);
      const auth2 = extrageAuth(await logheaza(user2));
      const [u1, u2] = await Promise.all([
        cerere('POST', RUTE.inscriere(unLoc.id), { auth: auth1 }),
        cerere('POST', RUTE.inscriere(unLoc.id), { auth: auth2 }),
      ]);
      verifica(`Ultimul loc (${unLoc.slug}), două conturi simultan → exact unul reușește`,
        [u1, u2].filter(e2xx).length === 1, `statusuri: ${u1.status}, ${u2.status}`);
      if (e2xx(u1)) await cerere('DELETE', RUTE.inscriere(unLoc.id), { auth: auth1 });
      if (e2xx(u2)) await cerere('DELETE', RUTE.inscriere(unLoc.id), { auth: auth2 });
    } else sari('Ultimul loc cu două conturi', 'nicio acțiune viitoare cu exact 1 loc liber');

    // coordonator
    if (COORD) {
      const authC = extrageAuth(await logheaza(COORD));
      if (authC) {
        const r = await inscrie(authC);
        verifica('Coordonator încearcă înscriere → 403', r.status === 403, scurt(r));
        if (e2xx(r)) await retrage(authC);
      } else sari('Coordonator → 403', 'login coordonator eșuat');
    } else sari('Coordonator → 403', 'setează COORD_EMAIL și COORD_PAROLA');
  }
}

try {
  await main();
} catch (e) {
  console.log(`\n${ROSU}Eroare neașteptată în script:${RESET} ${e.stack ?? e}`);
  rezultate.push({ nume: 'script', stare: 'fail' });
}

const n = (s) => rezultate.filter((r) => r.stare === s).length;
console.log(`\nRezultat: ${VERDE}${n('ok')} OK${RESET}, ${ROSU}${n('fail')} FAIL${RESET}, ${GALBEN}${n('skip')} SKIP${RESET}`);
if (n('fail')) {
  console.log('Picate:');
  for (const r of rezultate.filter((x) => x.stare === 'fail')) console.log(`  - ${r.nume}`);
}
console.log(GRI + 'Notă: conturile de test (test.*@greenloot.test) rămân în DB și pot fi șterse oricând.' + RESET);
process.exit(n('fail') ? 1 : 0);

// What is printed on a failure goes to the console and to the suite's log: a session token and the
// value of a password field are covered, as in audit-remediere.mjs
function acopera(text) {
  return String(text ?? '')
    .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
    .replace(/"parola(?:Curenta|Noua)?"\s*:\s*"[^"]*"/gi, m => m.replace(/:\s*"[^"]*"$/, ':"<parolă>"'));
}
