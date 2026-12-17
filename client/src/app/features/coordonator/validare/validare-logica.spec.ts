import { describe, expect, it } from 'vitest';
import { ListaValidare } from '../../../core/models/validare';
import {
  RandCantitate,
  RandValidare,
  cerereValidare,
  esteRecunoastereBlocata,
  numarRecunoasteri,
  oreImplicite,
  problemeValidare,
  randuriPentruValidare
} from './validare-logica';

function lista(completari: Partial<ListaValidare> = {}): ListaValidare {
  return {
    actiuneId: 'a1',
    titlu: 'Ecologizare în Parcul Tineretului',
    status: 'DESFASURATA',
    inceput: '2026-12-12T08:00:00Z',
    sfarsit: '2026-12-12T12:00:00Z',
    durataOre: 4,
    materiale: [
      { id: 1, denumire: 'Plastic' },
      { id: 2, denumire: 'Sticlă' }
    ],
    inscrisi: [
      { inscriereId: 'i1', nume: 'Popescu', prenume: 'Ana', email: 'ana@example.test' },
      { inscriereId: 'i2', nume: 'Ionescu', prenume: 'Mihai', email: 'mihai@example.test' },
      { inscriereId: 'i3', nume: 'Georgescu', prenume: 'Ioana', email: 'ioana@example.test' }
    ],
    poateValida: true,
    motivBlocare: null,
    deAdministrator: false,
    poateRecunoaste: true,
    maxRecunoasteri: 3,
    ...completari
  };
}

// scenariul 7, pasul 3: Ana și voluntar3 prezenți cu 4 ore, voluntar2 absent
function scenariul7(l: ListaValidare): RandValidare[] {
  const [ana, mihai, ioana] = randuriPentruValidare(l);
  return [
    { ...ana, prezent: true, ore: 4 },
    { ...mihai, prezent: false },
    { ...ioana, prezent: true, ore: 4, recunoastere: true, mesaj: '  Frumos lucrat! ' }
  ];
}

// toate rândurile cu decizie (prezent, cu durata întreagă), ca să poată fi schimbate câte unul
function totiPrezenti(l: ListaValidare): RandValidare[] {
  return randuriPentruValidare(l).map(r => ({ ...r, prezent: true, ore: l.durataOre }));
}

describe('randuriPentruValidare', () => {
  it('pornește fiecare rând fără decizie, fără ore și fără recunoaștere', () => {
    const randuri = randuriPentruValidare(lista());
    expect(randuri).toHaveLength(3);
    for (const r of randuri) {
      expect(r.prezent).toBeNull();
      expect(r.ore).toBeNull();
      expect(r.recunoastere).toBe(false);
      expect(r.mesaj).toBe('');
    }
  });

  it('scrie numele ca „Nume Prenume” și păstrează id-ul înscrierii', () => {
    const randuri = randuriPentruValidare(lista());
    expect(randuri[0]).toMatchObject({ inscriereId: 'i1', nume: 'Popescu Ana', email: 'ana@example.test' });
  });
});

describe('problemeValidare', () => {
  it('blochează validarea cât timp există rânduri fără decizie și le numește', () => {
    const l = lista();
    const probleme = problemeValidare(randuriPentruValidare(l), l, []);
    expect(probleme).toEqual([
      'Fără decizie (prezent sau absent): Popescu Ana, Ionescu Mihai, Georgescu Ioana.'
    ]);
  });

  it('numește doar rândurile rămase fără decizie', () => {
    const l = lista();
    const randuri = randuriPentruValidare(l);
    randuri[1] = { ...randuri[1], prezent: false };
    const probleme = problemeValidare(randuri, l, []);
    expect(probleme).toEqual(['Fără decizie (prezent sau absent): Popescu Ana, Georgescu Ioana.']);
  });

  it('nu are ce reproșa la deciziile din scenariul 7', () => {
    const l = lista();
    const cantitati: RandCantitate[] = [
      { materialId: 1, denumire: 'Plastic', kg: 24 },
      { materialId: 2, denumire: 'Sticlă', kg: null }
    ];
    expect(problemeValidare(scenariul7(l), l, cantitati)).toEqual([]);
  });

  it('cere orele pentru un voluntar marcat prezent fără ore', () => {
    const l = lista();
    const randuri = totiPrezenti(l);
    randuri[0] = { ...randuri[0], ore: null };
    expect(problemeValidare(randuri, l, [])).toEqual(['Popescu Ana: completează orele.']);
  });

  it('refuză orele zero și cele negative', () => {
    const l = lista();
    const randuri = totiPrezenti(l);
    randuri[0] = { ...randuri[0], ore: 0 };
    randuri[2] = { ...randuri[2], ore: -1 };
    expect(problemeValidare(randuri, l, [])).toEqual([
      'Popescu Ana: completează orele.',
      'Georgescu Ioana: completează orele.'
    ]);
  });

  it('refuză orele peste durata acțiunii și acceptă exact durata', () => {
    const l = lista();
    const randuri = totiPrezenti(l);
    randuri[0] = { ...randuri[0], ore: 4.5 };
    expect(problemeValidare(randuri, l, [])).toEqual([
      'Popescu Ana: orele depășesc durata acțiunii (4 ore).'
    ]);
  });

  it('nu cere ore unui absent', () => {
    const l = lista();
    const randuri = totiPrezenti(l);
    randuri[0] = { ...randuri[0], prezent: false, ore: null };
    expect(problemeValidare(randuri, l, [])).toEqual([]);
  });

  it('nu permite mai multe recunoașteri decât maximul', () => {
    const l = lista({ inscrisi: [1, 2, 3, 4].map(n => ({
      inscriereId: `i${n}`, nume: 'N', prenume: `P${n}`, email: `p${n}@example.test`
    })) });
    const randuri = randuriPentruValidare(l).map(r => ({ ...r, prezent: true, ore: 4, recunoastere: true }));
    expect(problemeValidare(randuri, l, [])).toEqual(['Poți acorda cel mult 3 recunoașteri.']);
  });

  it('refuză cantitățile negative', () => {
    const l = lista();
    const cantitati: RandCantitate[] = [{ materialId: 1, denumire: 'Plastic', kg: -0.5 }];
    expect(problemeValidare(scenariul7(l), l, cantitati)).toEqual(['Cantitățile nu pot fi negative.']);
  });

  it('permite validarea fără niciun voluntar înscris', () => {
    const l = lista({ inscrisi: [] });
    expect(problemeValidare(randuriPentruValidare(l), l, [])).toEqual([]);
  });
});

describe('esteRecunoastereBlocata', () => {
  it('lasă liberă bifa unui voluntar prezent', () => {
    const l = lista();
    expect(esteRecunoastereBlocata(scenariul7(l)[0], l, scenariul7(l))).toBe(false);
  });

  it('blochează bifa unui rând fără decizie și unui absent', () => {
    const l = lista();
    const randuri = randuriPentruValidare(l);
    randuri[1] = { ...randuri[1], prezent: false };
    expect(esteRecunoastereBlocata(randuri[0], l, randuri)).toBe(true);
    expect(esteRecunoastereBlocata(randuri[1], l, randuri)).toBe(true);
  });

  it('blochează după a 3-a recunoaștere, dar nu dezlege o bifă deja pusă', () => {
    const l = lista({ inscrisi: [1, 2, 3, 4].map(n => ({
      inscriereId: `i${n}`, nume: 'N', prenume: `P${n}`, email: `p${n}@example.test`
    })) });
    const randuri = randuriPentruValidare(l).map((r, i) => ({ ...r, prezent: true, ore: 4, recunoastere: i < 3 }));
    expect(esteRecunoastereBlocata(randuri[3], l, randuri)).toBe(true);
    expect(esteRecunoastereBlocata(randuri[2], l, randuri)).toBe(false);
  });
});

describe('numarRecunoasteri', () => {
  it('numără doar bifele voluntarilor prezenți', () => {
    const l = lista();
    expect(numarRecunoasteri(scenariul7(l))).toBe(1);
    const randuri = randuriPentruValidare(l).map(r => ({ ...r, recunoastere: true }));
    expect(numarRecunoasteri(randuri)).toBe(0);
  });
});

describe('cerereValidare', () => {
  it('trimite câte o decizie pentru fiecare înscriere; absentul nu primește ore', () => {
    const l = lista();
    const cerere = cerereValidare(scenariul7(l), l, [{ materialId: 1, denumire: 'Plastic', kg: 24 }]);
    expect(cerere.decizii).toEqual([
      { inscriereId: 'i1', prezent: true, ore: 4 },
      { inscriereId: 'i2', prezent: false, ore: null },
      { inscriereId: 'i3', prezent: true, ore: 4 }
    ]);
  });

  it('trimite doar cantitățile completate', () => {
    const l = lista();
    const cerere = cerereValidare(scenariul7(l), l, [
      { materialId: 1, denumire: 'Plastic', kg: 24 },
      { materialId: 2, denumire: 'Sticlă', kg: null }
    ]);
    expect(cerere.cantitati).toEqual([{ materialId: 1, kg: 24 }]);
  });

  it('trimite recunoașterile doar pentru prezenți, cu mesajul curățat', () => {
    const l = lista();
    const cerere = cerereValidare(scenariul7(l), l, []);
    expect(cerere.recunoasteri).toEqual([{ inscriereId: 'i3', mesaj: 'Frumos lucrat!' }]);
  });

  it('nu trimite recunoașteri când acțiunea nu mai permite', () => {
    const l = lista({ poateRecunoaste: false });
    expect(cerereValidare(scenariul7(l), l, []).recunoasteri).toEqual([]);
  });

  it('folosește null pentru un mesaj format doar din spații', () => {
    const l = lista();
    const randuri = scenariul7(l);
    randuri[2] = { ...randuri[2], mesaj: '   ' };
    expect(cerereValidare(randuri, l, []).recunoasteri).toEqual([{ inscriereId: 'i3', mesaj: null }]);
  });
});

describe('oreImplicite', () => {
  it('rotunjește în jos la o zecimală, ca să nu depășească durata', () => {
    expect(oreImplicite(4)).toBe(4);
    expect(oreImplicite(2.56)).toBe(2.5);
    expect(oreImplicite(1.19)).toBe(1.1);
    expect(oreImplicite(0)).toBe(0);
  });
});
