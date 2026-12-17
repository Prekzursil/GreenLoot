// GreenLoot, teste automate pentru XP și progres (GET /api/eu/progres)
//
// Rulare, cu serverul pornit, din folderul 'tests':
//   node sp2-progres.mjs
//
// Pe o bază de date proaspătă, Ana (voluntar@greenloot.test) are exact 202 XP din datele demo
// (exemplul din raport, 3.5.11, fără boost și feedback). Dacă între timp au fost validate și alte
// acțiuni la care e înscrisă, are mai mult; testul verifică atunci doar că nu are mai puțin.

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
const VERDE = '\x1b[32m', ROSU = '\x1b[31m', GRI = '\x1b[90m', RESET = '\x1b[0m';
const rezultate = [];

function verifica(nume, conditie, detalii = '') {
  rezultate.push(!!conditie);
  console.log(conditie ? `  ${VERDE}OK  ${RESET} ${nume}` : `  ${ROSU}FAIL${RESET} ${nume}${detalii ? `\n       ${GRI}${detalii}${RESET}` : ''}`);
}

async function cerere(metoda, cale, { body, token } = {}) {
  const headers = { Accept: 'application/json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';
  if (token) headers.Authorization = `Bearer ${token}`;
  const res = await fetch(BASE + cale, { method: metoda, headers, body: body !== undefined ? JSON.stringify(body) : undefined });
  const text = await res.text();
  let json = null;
  try { json = text ? JSON.parse(text) : null; } catch { /* nu e JSON */ }
  return { status: res.status, json, text };
}

async function token(email) {
  const r = await cerere('POST', '/api/auth/autentificare', { body: { email, parola: PAROLA_DEMO } });
  if (r.status !== 200) throw new Error(`Nu mă pot autentifica cu ${email}: ${r.status} ${acopera(r.text).slice(0, 200)}`);
  return r.json.token;
}

async function main() {
  console.log(`Server: ${BASE}`);

  console.log('\nAcces');
  const anonim = await cerere('GET', '/api/eu/progres');
  verifica('Fără autentificare dă 401', anonim.status === 401, `status ${anonim.status}`);
  const coord = await cerere('GET', '/api/eu/progres', { token: await token('coordonator@greenloot.test') });
  verifica('Ca coordonator dă 403', coord.status === 403, `status ${coord.status}`);

  console.log('\nProgresul Anei (date demo, raport 3.5.11)');
  const r = await cerere('GET', '/api/eu/progres', { token: await token('voluntar@greenloot.test') });
  verifica('Ca voluntar dă 200', r.status === 200, `status ${r.status}: ${acopera(r.text).slice(0, 250)}`);
  const p = r.json ?? {};
  console.log(`  ${GRI}${JSON.stringify(p)}${RESET}`);

  verifica('Numele e prenumele Anei', p.nume === 'Ana', p.nume);
  verifica('XP: cel puțin 202 (100 + 102)', p.xp >= 202, `xp = ${p.xp}`);
  verifica('Nivelul se potrivește cu pragurile (0 / 150 / 300 / 500 / 1000)',
    p.nivel === [0, 150, 300, 500, 1000].filter(prag => p.xp >= prag).length, `nivel ${p.nivel}, xp ${p.xp}`);
  verifica('Pragul următor e mai mare decât XP-ul', p.xpNivelUrmator === null || p.xpNivelUrmator > p.xp);
  verifica('Sticle: cel puțin 20 (10 + 10)', p.sticleTotal >= 20, `sticleTotal = ${p.sticleTotal}`);
  verifica('Sticle în container = total modulo capacitate',
    p.sticleInContainer === p.sticleTotal % p.capacitate && p.golitDe === Math.floor(p.sticleTotal / p.capacitate));
  verifica('Sticlele sunt Frunzele (⌊XP / 10⌋ pe participare)', p.sticleTotal === p.frunze);
  verifica('Ultimele sticle conțin cele două acțiuni demo, cu câte 10 sticle',
    ['Ecologizare în Parcul Carol', 'Ecologizare în Parcul Titulescu']
      .every(t => p.ultimeleSticle?.some(s => s.actiune === t && s.sticle === 10)), JSON.stringify(p.ultimeleSticle));
  verifica('Fiabilitatea e între 0 și 1', p.fiabilitate > 0 && p.fiabilitate <= 1, `${p.fiabilitate}`);

  if (p.xp === 202) {
    console.log(`\n  ${GRI}Bază proaspătă: verific și valorile exacte din raport${RESET}`);
    verifica('Exact 202 XP și nivelul 2 (Răsad)', p.xp === 202 && p.nivel === 2 && p.numeNivel === 'Răsad');
    verifica('Exact 20 de sticle, seria 1, fiabilitatea 1', p.sticleTotal === 20 && p.serieLuni === 1 && p.fiabilitate === 1,
      `sticle ${p.sticleTotal}, serie ${p.serieLuni}, R ${p.fiabilitate}`);
  }

  const esecuri = rezultate.filter(x => !x).length;
  console.log(`\n${rezultate.length - esecuri} OK, ${esecuri ? ROSU : ''}${esecuri} FAIL${RESET}`);
  console.log(`\n${GRI}Registrul de puncte se verifică în MySQL:${RESET}`);
  console.log('  SELECT moneda, motiv, valoare, creata_la FROM tranzactie_puncte ORDER BY id;');
  process.exit(esecuri ? 1 : 0);
}

main().catch(e => { console.log(`${ROSU}Eroare: ${e.message}${RESET}`); process.exit(1); });

// What is printed on a failure goes to the console and to the suite's log: a session token and the
// value of a password field are covered, as in audit-remediere.mjs
function acopera(text) {
  return String(text ?? '')
    .replace(/eyJ[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}\.[A-Za-z0-9_-]{8,}/g, '<token>')
    .replace(/"parola(?:Curenta|Noua)?"\s*:\s*"[^"]*"/gi, m => m.replace(/:\s*"[^"]*"$/, ':"<parolă>"'));
}
