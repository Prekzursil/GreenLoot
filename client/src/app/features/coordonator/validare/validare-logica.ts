import { ListaValidare, ValidareRequest } from '../../../core/models/validare';

// Logica pură a ecranului de validare (W09), fără Angular, ca să poată fi testată unit.
export interface RandValidare {
  inscriereId: string;
  nume: string;
  email: string;
  // null = coordonatorul încă nu a hotărât; true = prezent, false = absent
  prezent: boolean | null;
  ore: number | null;
  recunoastere: boolean;
  mesaj: string;
}

export interface RandCantitate {
  materialId: number;
  denumire: string;
  kg: number | null;
}

// o zecimală, rotunjită în jos, ca să nu depășească durata (serverul acceptă o zecimală)
export function oreImplicite(durata: number): number {
  return Math.floor(durata * 10) / 10;
}

// la început niciun rând nu are decizie: fiecare voluntar trebuie marcat explicit prezent sau absent
export function randuriPentruValidare(l: ListaValidare): RandValidare[] {
  return l.inscrisi.map(i => ({
    inscriereId: i.inscriereId,
    nume: `${i.nume} ${i.prenume}`,
    email: i.email,
    prezent: null,
    ore: null,
    recunoastere: false,
    mesaj: ''
  }));
}

// câte recunoașteri sunt bifate (numai voluntarii prezenți pot primi una)
export function numarRecunoasteri(randuri: RandValidare[]): number {
  return randuri.filter(r => r.prezent === true && r.recunoastere).length;
}

// bifa de recunoaștere se blochează la un rând fără decizie, la absent și după a 3-a recunoaștere
// (serverul și triggerul verifică din nou)
export function esteRecunoastereBlocata(
  r: RandValidare,
  l: ListaValidare,
  randuri: RandValidare[]
): boolean {
  return r.prezent !== true || (!r.recunoastere && numarRecunoasteri(randuri) >= l.maxRecunoasteri);
}

// verificările simple, înainte de trimitere; restul le face serverul
export function problemeValidare(
  randuri: RandValidare[],
  l: ListaValidare,
  cantitati: RandCantitate[]
): string[] {
  const probleme: string[] = [];

  const faraDecizie = randuri.filter(r => r.prezent === null).map(r => r.nume);
  if (faraDecizie.length > 0) {
    probleme.push(`Fără decizie (prezent sau absent): ${faraDecizie.join(', ')}.`);
  }

  for (const r of randuri) {
    if (r.prezent !== true) continue;
    if (r.ore === null || r.ore <= 0) probleme.push(`${r.nume}: completează orele.`);
    else if (r.ore > l.durataOre) {
      probleme.push(`${r.nume}: orele depășesc durata acțiunii (${l.durataOre} ore).`);
    }
  }

  if (numarRecunoasteri(randuri) > l.maxRecunoasteri) {
    probleme.push(`Poți acorda cel mult ${l.maxRecunoasteri} recunoașteri.`);
  }

  if (cantitati.some(c => c.kg !== null && c.kg < 0)) {
    probleme.push('Cantitățile nu pot fi negative.');
  }

  return probleme;
}

// corpul cererii trimise la server; se apelează doar după ce `problemeValidare` nu a găsit nimic
export function cerereValidare(
  randuri: RandValidare[],
  l: ListaValidare,
  cantitati: RandCantitate[]
): ValidareRequest {
  return {
    decizii: randuri.map(r => ({
      inscriereId: r.inscriereId,
      prezent: r.prezent === true,
      ore: r.prezent === true ? r.ore : null
    })),
    cantitati: cantitati
      .filter(c => c.kg !== null)
      .map(c => ({ materialId: c.materialId, kg: c.kg! })),
    recunoasteri: l.poateRecunoaste
      ? randuri
          .filter(r => r.prezent === true && r.recunoastere)
          .map(r => ({ inscriereId: r.inscriereId, mesaj: r.mesaj.trim() || null }))
      : []
  };
}
