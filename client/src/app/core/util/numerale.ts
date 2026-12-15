const format = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 0 });

export function numar(n: number): string {
  return format.format(n);
}

// „1 acțiune”, „5 acțiuni”, „20 de acțiuni”, „101 acțiuni”
export function cuNumar(n: number, singular: string, plural: string): string {
  if (n === 1) {
    return `1 ${singular}`;
  }
  const rest = Math.abs(n) % 100;
  const cuDe = n !== 0 && (rest === 0 || rest >= 20);
  return `${numar(n)} ${cuDe ? 'de ' : ''}${plural}`;
}
