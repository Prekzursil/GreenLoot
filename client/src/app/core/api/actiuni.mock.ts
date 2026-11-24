import { ActiuneDetalii } from '../models/actiune';

// Date de test, folosite până când endpoint-urile reale (Daria) sunt gata.
// ID-urile de oraș și regiune corespund datelor fixe din baza de date.
export const ACTIUNI_TEST: ActiuneDetalii[] = [
  {
    id: '11111111-0000-0000-0000-000000000001',
    slug: 'ecologizare-parcul-tineretului-1412',
    titlu: 'Ecologizare în Parcul Tineretului',
    orasId: 1, oras: 'București', regiuneId: 1, regiune: 'Muntenia',
    inceput: '2026-12-12T08:00:00Z', sfarsit: '2026-12-12T12:00:00Z',
    nrLocuri: 30, locuriLibere: 12,
    materiale: ['Plastic', 'Hârtie și carton'],
    organizatie: 'Asociația Verde Urban',
    descriere: 'Strângem deșeurile din zona lacului și de pe aleile parcului.',
    instructiuni: 'Ne întâlnim la intrarea dinspre Calea Văcărești.',
    echipament: 'Mănuși și saci (asigurate de organizatori).',
    tinuta: 'Haine comode, încălțăminte închisă.',
    lat: 44.405800, lng: 26.109300
  },
  {
    id: '11111111-0000-0000-0000-000000000002',
    slug: 'colectare-sticla-ploiesti-1912',
    titlu: 'Colectare de sticlă în cartierul Nord',
    orasId: 2, oras: 'Ploiești', regiuneId: 1, regiune: 'Muntenia',
    inceput: '2026-12-19T09:00:00Z', sfarsit: '2026-12-19T13:00:00Z',
    nrLocuri: 15, locuriLibere: 0,
    materiale: ['Sticlă'],
    organizatie: 'Asociația Verde Urban',
    descriere: 'Colectăm sticla din cartier și o predăm la centrul de reciclare.',
    instructiuni: null, echipament: 'Mănuși groase.', tinuta: null,
    lat: 44.957100, lng: 26.020800
  },
  {
    id: '11111111-0000-0000-0000-000000000003',
    slug: 'malurile-jiului-craiova-0901',
    titlu: 'Curățenie pe malurile Jiului',
    orasId: 4, oras: 'Craiova', regiuneId: 2, regiune: 'Oltenia',
    inceput: '2027-01-09T08:30:00Z', sfarsit: '2027-01-09T13:30:00Z',
    nrLocuri: 40, locuriLibere: 25,
    materiale: ['Plastic', 'Metal', 'Deșeuri mixte'],
    organizatie: 'Oltenia Curată',
    descriere: 'Acțiune de ecologizare pe malurile râului Jiu.',
    instructiuni: 'Punct de întâlnire: podul de la Ișalnița.',
    echipament: 'Cizme de cauciuc recomandate.', tinuta: 'Haine de exterior.',
    lat: 44.383300, lng: 23.733300
  },
  {
    id: '11111111-0000-0000-0000-000000000004',
    slug: 'padurea-dumbrava-sibiu-1601',
    titlu: 'Ecologizare în Pădurea Dumbrava',
    orasId: 6, oras: 'Sibiu', regiuneId: 3, regiune: 'Sudul Transilvaniei',
    inceput: '2027-01-16T09:00:00Z', sfarsit: '2027-01-16T14:00:00Z',
    nrLocuri: 25, locuriLibere: 8,
    materiale: ['Plastic', 'Sticlă'],
    organizatie: 'Sibiu Verde',
    descriere: 'Curățăm traseele din Pădurea Dumbrava.',
    instructiuni: null, echipament: null, tinuta: 'Încălțăminte de drumeție.',
    lat: 45.760000, lng: 24.110000
  },
  {
    id: '11111111-0000-0000-0000-000000000005',
    slug: 'tampa-brasov-2301',
    titlu: 'Traseele de pe Tâmpa',
    orasId: 7, oras: 'Brașov', regiuneId: 3, regiune: 'Sudul Transilvaniei',
    inceput: '2027-01-23T08:00:00Z', sfarsit: '2027-01-23T12:00:00Z',
    nrLocuri: 20, locuriLibere: 20,
    materiale: ['Deșeuri mixte'],
    organizatie: 'Sibiu Verde',
    descriere: 'Colectăm deșeurile de pe traseele turistice de pe Tâmpa.',
    instructiuni: 'Ne vedem la baza telecabinei.', echipament: null, tinuta: null,
    lat: 45.636000, lng: 25.590000
  },
  {
    id: '11111111-0000-0000-0000-000000000006',
    slug: 'plaja-mamaia-constanta-3001',
    titlu: 'Curățenie pe plaja din Mamaia',
    orasId: 8, oras: 'Constanța', regiuneId: 4, regiune: 'Dobrogea',
    inceput: '2027-01-30T09:00:00Z', sfarsit: '2027-01-30T12:00:00Z',
    nrLocuri: 50, locuriLibere: 31,
    materiale: ['Plastic', 'Metal'],
    organizatie: 'Asociația Verde Urban',
    descriere: 'Strângem deșeurile de pe plajă înainte de sezon.',
    instructiuni: null, echipament: 'Saci și mănuși asigurate.', tinuta: null,
    lat: 44.250000, lng: 28.620000
  }
];
