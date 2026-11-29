const O_ZI_MS = 24 * 60 * 60 * 1000;

export function mesajConfirmareRetragere(inceputIso: string): string {
  const panaLaInceput = new Date(inceputIso).getTime() - Date.now();
  return panaLaInceput < O_ZI_MS
    ? 'Acțiunea începe în mai puțin de 24 de ore. O retragere atât de târzie contează la indicele tău de fiabilitate. Sigur te retragi?'
    : 'Sigur te retragi?';
}