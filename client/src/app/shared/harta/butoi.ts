import * as L from 'leaflet';

export type NivelButoi = 'verde' | 'galben' | 'rosu' | 'gri';

export const CULORI_BUTOI: Record<NivelButoi, string> = {
  verde: '#43a047',
  galben: '#f0a830',
  rosu: '#e0603c',
  gri: '#bdbdbd'
};

// pragurile din legenda hărții (Figura 4b); null = regiunea nu are obiectiv anual
export function nivelButoi(procent: number | null): NivelButoi {
  if (procent === null) return 'gri';
  if (procent >= 60) return 'verde';
  if (procent >= 35) return 'galben';
  return 'rosu';
}

export function procentLimitat(procent: number | null): number {
  return procent === null ? 0 : Math.min(100, Math.max(0, procent));
}

// partea întreagă, ca procentul afișat să cadă mereu în aceeași culoare ca pragurile (59,6% rămâne 59%)
export function textProcent(procent: number | null): string {
  return procent === null ? 'fără obiectiv' : `${Math.floor(procentLimitat(procent))}%`;
}

export function iconButoi(regiuneId: number, nume: string, procent: number | null): L.DivIcon {
  const p = procentLimitat(procent);
  let inaltime = (40 * p) / 100;
  if (p > 0 && inaltime < 2) {
    inaltime = 2;
  }
  const culoare = CULORI_BUTOI[nivelButoi(procent)];
  const text = procent === null ? '–' : `${Math.floor(p)}%`;
  const clip = `gl-butoi-${regiuneId}`;

  const element = document.createElement('div');
  element.innerHTML = `
    <svg viewBox="0 0 40 48" width="40" height="48" aria-hidden="true">
      <defs><clipPath id="${clip}"><rect x="4" y="4" width="32" height="40" rx="8"/></clipPath></defs>
      <rect x="4" y="4" width="32" height="40" rx="8" fill="#fff"/>
      <rect x="4" y="${44 - inaltime}" width="32" height="${inaltime}" fill="${culoare}" clip-path="url(#${clip})"/>
      <path d="M5 14h30M5 34h30" stroke="#4e5d4e" stroke-opacity="0.35" stroke-width="1.5"/>
      <rect x="4" y="4" width="32" height="40" rx="8" fill="none" stroke="#4e5d4e" stroke-width="2"/>
      <rect x="7" y="18.5" width="26" height="11" rx="3" fill="#fff" fill-opacity="0.92"/>
      <text x="20" y="27" text-anchor="middle" font-size="9.5" font-weight="700" fill="#263238">${text}</text>
    </svg>`;

  const eticheta = document.createElement('span');
  eticheta.className = 'gl-eticheta-regiune';
  eticheta.textContent = nume;
  element.appendChild(eticheta);

  return L.divIcon({
    html: element,
    className: 'gl-butoi',
    iconSize: [40, 48],
    iconAnchor: [20, 24],
    popupAnchor: [0, -22]
  });
}

export function iconInCurand(nume: string): L.DivIcon {
  const element = document.createElement('div');
  const eticheta = document.createElement('span');
  eticheta.className = 'gl-eticheta-regiune';
  eticheta.textContent = nume;
  const curand = document.createElement('small');
  curand.textContent = 'În curând';
  eticheta.appendChild(curand);
  element.appendChild(eticheta);

  return L.divIcon({ html: element, className: 'gl-regiune-curand', iconSize: [0, 0], iconAnchor: [0, 12] });
}
