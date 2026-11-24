// Culorile materialelor, ca în raport (3.5.5)
const CULORI: Record<string, string> = {
  'Plastic': '#F2C94C',
  'Hârtie și carton': '#2F80ED',
  'Sticlă': '#27AE60',
  'Metal': '#9E9E9E',
  'Deșeuri mixte': '#8D6E63'
};

export function culoareMaterial(denumire: string): string {
  return CULORI[denumire] ?? '#BDBDBD';
}

// formatează o dată ca yyyy-MM-dd (pentru filtre și URL)
export function dataIso(d: Date | null | undefined): string | undefined {
  if (!d) return undefined;
  const luna = String(d.getMonth() + 1).padStart(2, '0');
  const zi = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${luna}-${zi}`;
}
