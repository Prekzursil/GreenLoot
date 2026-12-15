// GreenLoot, teste suplimentare pentru notificări și e-mailuri: clopoțelul (necitite, marcare ca citite),
// modificarea cu și fără schimbarea orei, retragerea înainte de anulare, motivele anulării, înscrierea
// cu mai puțin de 24 h înainte, reamintirea trimisă de job și cererea de coordonator retrimisă după respingere
//
// Rulare, cu serverul pornit (docker compose up -d --build), din folderul 'tests':
//   node sp3-notificari-extins.mjs
//
// Opțional, în PowerShell înainte de rulare:
//   $env:BASE_URL="https://127.0.0.1:7080"
//   $env:MAILPIT_URL="http://localhost:8025"
//   $env:PAROLA_DEMO="Demo1234!"
//   $env:ASTEPTARE_JOB="330"   (secunde de așteptat reamintirea jobului; 0 o sare)
//
// La fiecare rulare se creează doi voluntari noi, trei acțiuni ale lui coordonator@ (toate anulate la final)
// și o cerere de coordonator. Conturile demo ale voluntarilor nu sunt atinse.

process.env.NODE_TLS_REJECT_UNAUTHORIZED = '0';

const BASE = (process.env.BASE_URL ?? 'https://127.0.0.1:7080').replace(/\/$/, '');
const MAILPIT = (process.env.MAILPIT_URL ?? 'http://localhost:8025').replace(/\/$/, '');
const PAROLA = process.env.PAROLA_DEMO ?? 'Demo1234!';
const ASTEPTARE_JOB = Number(process.env.ASTEPTARE_JOB ?? 330);
const PAROLA_TEST = 'Test1234!';
const ZI = 24 * 60 * 60 * 1000;
const ORA = 60 * 60 * 1000;

const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GALBEN = '\x1b[33m', GRI = '\x1b[90m', RESET = '\x1b[0m';
const sectiuni = [];

const curenta = () => sectiuni[sectiuni.length - 1];

function sectiune(titlu) {
  sectiuni.push({ titlu, ok: 0, fail: 0, skip: 0 });
  console.log(`\n${titlu}`);
}

function verifica(nume, conditie, detalii = '') {
  if (conditie) {
    curenta().ok++;
    console.log(`  ${VERDE}OK  ${RESET} ${nume}`);
  } else {
    curenta().fail++;
    console.log(`  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}${detalii}${RESET}` : ''}`);
  }
  return !!conditie;
}

function sari(nume, motiv) {
  curenta().skip++;
  console.log(`  ${GALBEN}SKIP${RESET} ${nume} ${GRI}(${motiv})${RESET}`);
}

function rezumat() {
  const total = (camp) => sectiuni.reduce((s, x) => s + x[camp], 0);
  console.log('\nCe s-a verificat:');
  for (const s of sectiuni) {
    const stare = s.fail ? `${ROSU}FAIL${RESET}` : s.ok ? `${VERDE}OK  ${RESET}` : `${GALBEN}SKIP${RESET}`;
    const sarite = s.skip ? `, ${s.skip} sărite` : '';
    console.log(`  ${stare} ${s.titlu} ${GRI}(${s.ok}/${s.ok + s.fail}${sarite})${RESET}`);
  }
  const esec = total('fail');
  console.log(`\n${total('ok')} OK, ${esec ? ROSU : ''}${esec} FAIL${RESET}, ${total('skip')} SKIP`);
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

const autentifica = (email, parola = PAROLA) => cerere('POST', '/api/auth/autentificare', { body: { email, parola } });

async function token(email, parola = PAROLA) {
  const r = await autentifica(email, parola);
  return r.status === 200 ? r.json.token : null;
}

async function lista(t, max = 50) {
  const r = await cerere('GET', `/api/eu/notificari?max=${max}`, { token: t });
  return r.status === 200 ? r.json : { necitite: -1, elemente: [] };
}

const notificari = async (t) => (await lista(t)).elemente;
const necitite = async (t) => (await cerere('GET', '/api/eu/notificari/necitite', { token: t })).json?.necitite;
const despre = (elemente, tip, text) => elemente.filter(n => n.tip === tip && n.mesaj.includes(text));

// Mailpit: mesajele primite; null dacă nu răspunde
async function emailuriCatre(adresa) {
  try {
    const res = await fetch(`${MAILPIT}/api/v1/messages?limit=500`);
    if (!res.ok) return null;
    return ((await res.json()).messages ?? [])
      .filter(m => (m.To ?? []).some(t => t.Address?.toLowerCase() === adresa.toLowerCase()));
  } catch {
    return null;
  }
}

async function textEmail(mesaj) {
  try {
    const res = await fetch(`${MAILPIT}/api/v1/message/${mesaj.ID}`);
    return res.ok ? ((await res.json()).Text ?? '') : '';
  } catch {
    return '';
  }
}

// e-mailurile pleacă în fundal, după commit: se caută câteva secunde
async function cautaEmail(adresa, subiect, text, incercari = 12) {
  for (let i = 0; i < incercari; i++) {
    const primite = await emailuriCatre(adresa);
    if (primite === null) return null;
    for (const m of primite.filter(m => subiect.test(m.Subject ?? '')).slice(0, 30)) {
      if (!text || (await textEmail(m)).includes(text)) return m;
    }
    if (i < incercari - 1) await asteapta(700);
  }
  return undefined;
}

function verificaEmail(nume, gasit) {
  if (gasit === null) {
    sari(nume, `Mailpit nu răspunde la ${MAILPIT}`);
    return false;
  }
  return verifica(nume, !!gasit);
}

// absența unui e-mail se verifică după ce coada a avut timp să-l trimită
async function verificaFaraEmail(nume, adresa, subiect, text) {
  await asteapta(3000);
  const gasit = await cautaEmail(adresa, subiect, text, 1);
  if (gasit === null) {
    sari(nume, `Mailpit nu răspunde la ${MAILPIT}`);
    return;
  }
  verifica(nume, gasit === undefined, gasit ? `a sosit „${gasit.Subject}”` : '');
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
  if (!admin || !mihai) {
    console.log(`${ROSU}Nu mă pot autentifica cu conturile demo. Verifică parola (PAROLA_DEMO).${RESET}`);
    process.exitCode = 1;
    return;
  }
  if ((await emailuriCatre('x@x')) === null) {
    console.log(`${GALBEN}Mailpit nu răspunde la ${MAILPIT}: verificările de e-mail apar ca SKIP.${RESET}`);
  }

  const marca = Date.now();
  const materiale = (await cerere('GET', '/api/materiale')).json ?? [];
  const institutii = (await cerere('GET', '/api/institutii')).json ?? [];

  // voluntari noi la fiecare rulare: adrese unice în Mailpit și nicio suprapunere cu rulările anterioare
  sectiune('Pregătirea: doi voluntari noi și trei acțiuni aprobate');
  const v1 = { email: `test.vol1.${marca}@greenloot.test`, prenume: 'Ilinca' };
  const v2 = { email: `test.vol2.${marca}@greenloot.test`, prenume: 'Sorin' };
  for (const v of [v1, v2]) {
    const r = await cerere('POST', '/api/auth/inregistrare', {
      body: { nume: 'Test', prenume: v.prenume, email: v.email, parola: PAROLA_TEST, orasId: 1, consimtamantGdpr: true }
    });
    v.token = r.status === 201 ? await token(v.email, PAROLA_TEST) : null;
    if (!verifica(`Cont nou de voluntar: ${v.email}`, !!v.token, detalii(r))) return;
  }

  const ziua = (zile, ora) => new Date(Math.floor((Date.now() + zile * ZI) / ZI) * ZI + ora * ORA);
  const corp = (titlu, start, instructiuni = null) => ({
    titlu, orasId: 1, descriere: 'Acțiune creată de testele de notificări.', instructiuni,
    inceput: start.toISOString(), sfarsit: new Date(start.getTime() + 2 * ORA).toISOString(),
    nrLocuri: 10, materialeIds: materiale.length ? [materiale[0].id] : [1]
  });

  const actiuni = {
    x: { titlu: `Extins X ${marca}`, start: ziua(50, 8) },
    z: { titlu: `Extins Z ${marca}`, start: ziua(51, 8) },
    s: { titlu: `Extins S ${marca}`, start: new Date(Math.ceil((Date.now() + 3 * ORA) / ORA) * ORA) }
  };
  const { x, z, s } = actiuni;

  try {
    for (const [cheie, a] of Object.entries(actiuni)) {
      const r = await cerere('POST', '/api/actiuni', { token: mihai, body: corp(a.titlu, a.start) });
      if (r.status === 201) {
        a.id = r.json.id;
        a.slug = r.json.slug;
      }
      const ap = r.status === 201 ? await cerere('POST', `/api/admin/actiuni/${a.id}/aprobare`, { token: admin }) : r;
      if (!verifica(`Acțiunea ${cheie.toUpperCase()} propusă și aprobată`, r.status === 201 && ap.status === 200, detalii(ap))) return;
    }

    sectiune('Cont nou și clopoțelul');
    const gol = await lista(v1.token);
    verifica('Un voluntar nou nu are notificări', gol.necitite === 0 && gol.elemente.length === 0, JSON.stringify(gol));
    verifica('Numărul de necitite fără cont: 401', (await cerere('GET', '/api/eu/notificari/necitite')).status === 401);
    verifica('Marcarea ca citite fără cont: 401', (await cerere('POST', '/api/eu/notificari/citite')).status === 401);

    sectiune('Aprobarea acțiunilor');
    const laMihai = await notificari(mihai);
    verifica('Coordonatorul are câte o notificare ACTIUNE_APROBATA pentru fiecare acțiune',
      [x, z, s].every(a => laMihai.filter(n => n.tip === 'ACTIUNE_APROBATA' && n.link === `/a/${a.slug}`).length === 1));
    await verificaFaraEmail('Aprobarea acțiunii nu trimite e-mail coordonatorului (doar în aplicație)',
      'coordonator@greenloot.test', /.*/, x.titlu);

    sectiune('Înscrierea');
    let r = await cerere('POST', `/api/actiuni/${x.id}/inscrieri`, { token: v1.token });
    verifica('Voluntarul 1 se înscrie la X', r.status === 200, detalii(r));
    const conf = despre(await notificari(v1.token), 'INSCRIERE_CONFIRMATA', x.titlu);
    verifica('Confirmarea înscrierii, cu link spre acțiune și anunțul reamintirii',
      conf.length === 1 && conf[0].link === `/a/${x.slug}` && /reamintire cu o zi înainte/.test(conf[0].mesaj), JSON.stringify(conf));
    r = await cerere('POST', `/api/actiuni/${x.id}/inscrieri`, { token: v2.token });
    const r2 = await cerere('POST', `/api/actiuni/${z.id}/inscrieri`, { token: v2.token });
    verifica('Voluntarul 2 se înscrie la X și la Z', r.status === 200 && r2.status === 200, detalii(r.status !== 200 ? r : r2));
    await verificaFaraEmail('Confirmarea înscrierii nu trimite e-mail', v1.email, /.*/);

    sectiune('Clopoțelul: necitite și citite');
    verifica('Voluntarul 1 are o notificare necitită', (await necitite(v1.token)) === 1);
    verifica('Parametrul max limitează lista (max=1)', (await lista(v2.token, 1)).elemente.length === 1);
    const idConf = conf[0]?.id ?? 0;
    r = await cerere('POST', `/api/eu/notificari/${idConf}/citita`, { token: v2.token });
    verifica('Nu poți marca notificarea altcuiva (404)', r.status === 404, detalii(r));
    r = await cerere('POST', `/api/eu/notificari/${idConf}/citita`, { token: v1.token });
    verifica('Voluntarul 1 își marchează notificarea ca citită', r.status === 204, detalii(r));
    const dupa = await lista(v1.token);
    verifica('După marcare: 0 necitite, iar notificarea apare citită',
      dupa.necitite === 0 && dupa.elemente.find(n => n.id === idConf)?.citita === true, JSON.stringify(dupa));
    r = await cerere('POST', '/api/eu/notificari/citite', { token: v2.token });
    verifica('Voluntarul 2 le marchează pe toate ca citite', r.status === 204 && (await necitite(v2.token)) === 0, detalii(r));

    sectiune('Modificarea unei acțiuni aprobate');
    r = await cerere('PUT', `/api/actiuni/${x.id}`, { token: mihai, body: corp(x.titlu, x.start, 'Ne vedem la intrarea principală.') });
    verifica('Coordonatorul schimbă doar instrucțiunile', r.status === 200, detalii(r));
    for (const v of [v1, v2]) {
      const m = despre(await notificari(v.token), 'ACTIUNE_MODIFICATA', x.titlu);
      verifica(`${v.prenume} primește „a actualizat detaliile”`, m.length === 1 && /actualizat detaliile/.test(m[0].mesaj), JSON.stringify(m));
    }
    await verificaFaraEmail('Fără e-mail când ora nu se schimbă', v1.email, /.*/);
    verifica('Coordonatorul nu primește notificarea propriei modificări',
      despre(await notificari(mihai), 'ACTIUNE_MODIFICATA', x.titlu).length === 0);

    const mutata = new Date(x.start.getTime() + 2 * ORA);
    r = await cerere('PUT', `/api/actiuni/${x.id}`, { token: mihai, body: corp(x.titlu, mutata, 'Ne vedem la intrarea principală.') });
    verifica('Coordonatorul mută acțiunea cu două ore', r.status === 200, detalii(r));
    for (const v of [v1, v2]) {
      const m = despre(await notificari(v.token), 'ACTIUNE_MODIFICATA', x.titlu).filter(n => /data sau ora/.test(n.mesaj));
      verifica(`${v.prenume} primește „a schimbat data sau ora”`, m.length === 1, JSON.stringify(m));
    }
    const mail1 = await cautaEmail(v1.email, /data sau ora/, x.titlu);
    if (verificaEmail('E-mail către voluntarul 1 despre noua oră', mail1)) {
      const text = await textEmail(mail1);
      verifica('E-mailul are salutul cu prenumele și linkul spre acțiune',
        text.includes(`Bună, ${v1.prenume},`) && text.includes(`/a/${x.slug}`), text.slice(0, 300));
    }
    verificaEmail('E-mail către voluntarul 2 despre noua oră', await cautaEmail(v2.email, /data sau ora/, x.titlu));
    verifica('Voluntarul 1 are acum 2 notificări necitite', (await necitite(v1.token)) === 2);

    sectiune('Retragerea și anularea');
    r = await cerere('DELETE', `/api/actiuni/${x.id}/inscrieri`, { token: v2.token });
    verifica('Voluntarul 2 se retrage de la X', r.status === 200, detalii(r));
    r = await cerere('POST', `/api/actiuni/${x.id}/anulare`, { token: mihai, body: { motiv: 'FORTA_MAJORA' } });
    verifica('Coordonatorul anulează X (forță majoră)', r.status === 200, detalii(r));
    const an1 = despre(await notificari(v1.token), 'ACTIUNE_ANULATA', x.titlu);
    verifica('Voluntarul înscris primește ACTIUNE_ANULATA cu motivul „forță majoră”',
      an1.length === 1 && /forță majoră/.test(an1[0].mesaj) && an1[0].link === '/actiunile-mele', JSON.stringify(an1));
    verificaEmail('E-mail de anulare către voluntarul înscris', await cautaEmail(v1.email, /anulată/, x.titlu));
    verifica('Voluntarul retras nu primește notificarea de anulare',
      despre(await notificari(v2.token), 'ACTIUNE_ANULATA', x.titlu).length === 0);
    await verificaFaraEmail('Voluntarul retras nu primește e-mail de anulare', v2.email, /anulată/, x.titlu);
    verifica('Coordonatorul nu primește notificarea propriei anulări',
      despre(await notificari(mihai), 'ACTIUNE_ANULATA', x.titlu).length === 0);
    r = await cerere('POST', `/api/actiuni/${x.id}/anulare`, { token: mihai, body: { motiv: 'METEO' } });
    verifica('A doua anulare e refuzată (409) și nu dublează notificarea',
      r.status === 409 && despre(await notificari(v1.token), 'ACTIUNE_ANULATA', x.titlu).length === 1, detalii(r));

    r = await cerere('POST', `/api/actiuni/${z.id}/anulare`, { token: mihai, body: { motiv: 'ALTUL' } });
    verifica('Coordonatorul anulează Z (alt motiv)', r.status === 200, detalii(r));
    const an2 = despre(await notificari(v2.token), 'ACTIUNE_ANULATA', z.titlu);
    verifica('Voluntarul 2 primește ACTIUNE_ANULATA cu motivul „alt motiv”', an2.length === 1 && /alt motiv/.test(an2[0].mesaj),
      JSON.stringify(an2));
    verificaEmail('E-mail de anulare pentru Z', await cautaEmail(v2.email, /anulată/, z.titlu));

    sectiune('Cererea de coordonator: respinsă, retrimisă, aprobată');
    const emailC = `test.coord.x.${marca}@greenloot.test`;
    const cererePentru = () => ({
      nume: 'Test', prenume: 'Coordonator', email: emailC, parola: PAROLA_TEST, orasId: 1,
      institutieId: institutii.length ? institutii[0].id : 1, consimtamantGdpr: true
    });
    const idCerere = async () =>
      ((await cerere('GET', '/api/admin/cereri-coordonator', { token: admin })).json ?? [])
        .find(c => c.email?.toLowerCase() === emailC)?.utilizatorId;

    r = await cerere('POST', '/api/cereri-coordonator', { body: cererePentru() });
    if (verifica('Cererea de coordonator e trimisă', r.status === 201, detalii(r))) {
      r = await autentifica(emailC, PAROLA_TEST);
      verifica('Până la decizie, autentificarea e refuzată (403, „în așteptare”)',
        r.status === 403 && /așteptare/.test(r.json?.detail ?? ''), detalii(r));

      const motiv = `Lipsește acordul instituției ${marca}`;
      r = await cerere('POST', `/api/admin/cereri-coordonator/${await idCerere()}/respingere`, { token: admin, body: { motiv } });
      verifica('Adminul respinge cererea', r.status === 200, detalii(r));
      const resp = await cautaEmail(emailC, /respinsă/);
      if (verificaEmail('E-mail de respingere', resp)) {
        const text = await textEmail(resp);
        verifica('E-mailul de respingere are motivul și spune că se poate retrimite',
          text.includes(motiv) && /cerere nouă/.test(text), text.slice(0, 300));
      }
      r = await autentifica(emailC, PAROLA_TEST);
      verifica('După respingere, autentificarea arată motivul (403)', r.status === 403 && (r.json?.detail ?? '').includes(motiv), detalii(r));

      r = await cerere('POST', '/api/cereri-coordonator', { body: cererePentru() });
      verifica('Cererea e retrimisă cu același e-mail și aceeași parolă', r.status === 201, detalii(r));
      r = await autentifica(emailC, PAROLA_TEST);
      verifica('Cererea retrimisă e din nou în așteptare (403)', r.status === 403 && /așteptare/.test(r.json?.detail ?? ''), detalii(r));

      r = await cerere('POST', `/api/admin/cereri-coordonator/${await idCerere()}/aprobare`, { token: admin });
      verifica('Adminul aprobă cererea retrimisă', r.status === 200, detalii(r));
      verificaEmail('E-mail de aprobare', await cautaEmail(emailC, /aprobată/));
      const toate = await emailuriCatre(emailC);
      if (toate !== null) verifica('Solicitantul a primit exact 2 e-mailuri (respingere, aprobare)', toate.length === 2, `${toate.length} e-mailuri`);

      const tc = await token(emailC, PAROLA_TEST);
      const laC = tc ? await notificari(tc) : [];
      verifica('Noul coordonator se autentifică și vede ambele notificări (respinsă, aprobată)',
        !!tc && laC.filter(n => n.tip === 'CERERE_RESPINSA' && n.link === '/cerere-coordonator').length === 1
        && laC.filter(n => n.tip === 'CERERE_APROBATA' && n.link === '/coordonator').length === 1, JSON.stringify(laC));
    }

    sectiune('Înscrierea cu mai puțin de 24 h înainte și reamintirea jobului');
    r = await cerere('POST', `/api/actiuni/${s.id}/inscrieri`, { token: v1.token });
    verifica('Voluntarul 1 se înscrie la S, care începe în câteva ore', r.status === 200, detalii(r));
    const confS = despre(await notificari(v1.token), 'INSCRIERE_CONFIRMATA', s.titlu);
    verifica('Confirmarea spune că acțiunea începe în mai puțin de 24 de ore',
      confS.length === 1 && /mai puțin de 24 de ore/.test(confS[0].mesaj), JSON.stringify(confS));

    if (ASTEPTARE_JOB <= 0) {
      sari('Reamintirea jobului', 'ASTEPTARE_JOB=0');
    } else {
      console.log(`  ${GRI}Aștept jobul (rulează la 5 minute, cel mult ${ASTEPTARE_JOB} s). Ca să nu aștepți, rulează acum`);
      console.log(`  în alt terminal, în folderul server: docker compose restart api${RESET}`);
      let reamintiri = [];
      const pana = Date.now() + ASTEPTARE_JOB * 1000;
      while (Date.now() < pana) {
        try {
          let rl = await cerere('GET', '/api/eu/notificari?max=50', { token: v1.token });
          if (rl.status === 401) {
            v1.token = await token(v1.email, PAROLA_TEST) ?? v1.token;
            rl = await cerere('GET', '/api/eu/notificari?max=50', { token: v1.token });
          }
          reamintiri = (rl.json?.elemente ?? []).filter(n => n.tip === 'REAMINTIRE_ACTIUNE' && n.link === `/a/${s.slug}`);
          if (reamintiri.length) break;
        } catch { /* API-ul repornește */ }
        process.stdout.write('.');
        await asteapta(10_000);
      }
      process.stdout.write('\n');
      if (verifica('Jobul trimite reamintirea, o singură dată', reamintiri.length === 1, 'nicio reamintire în timpul așteptat')) {
        verificaEmail('E-mail de reamintire', await cautaEmail(v1.email, /începe în curând/, s.titlu));
      }
    }
  } finally {
    // acțiunile de test nu rămân în lista publică
    for (const a of [x, z, s].filter(a => a.id)) {
      await cerere('POST', `/api/actiuni/${a.id}/anulare`, { token: mihai, body: { motiv: 'ALTUL' } }).catch(() => null);
    }
  }
}

main()
  .catch(e => {
    if (!sectiuni.length) sectiune('Eroare');
    verifica(`Eroare neașteptată: ${e.message}`, false);
  })
  .finally(rezumat);
