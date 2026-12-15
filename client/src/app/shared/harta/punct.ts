import * as L from 'leaflet';

// marcajul unei acțiuni; cu un număr când mai multe acțiuni au același loc de întâlnire
export function iconPunct(numar: number): L.DivIcon {
  const marime = numar > 1 ? 28 : 20;
  const cerc = document.createElement('div');
  cerc.className = 'gl-punct-cerc';
  if (numar > 1) {
    cerc.textContent = String(numar);
  }

  return L.divIcon({
    html: cerc,
    className: 'gl-punct',
    iconSize: [marime, marime],
    iconAnchor: [marime / 2, marime / 2],
    popupAnchor: [0, -marime / 2]
  });
}
