const O_ZI_MS = 24 * 60 * 60 * 1000;

export function mesajConfirmareRetragere(inceputIso: string): string {
  const panaLaInceput = new Date(inceputIso).getTime() - Date.now();
  return panaLaInceput < O_ZI_MS
    ? 'Acțiunea începe în mai puțin de 24 de ore. O retragere atât de târzie contează la indicele tău de fiabilitate. Sigur te retragi?'
    : 'Sigur te retragi?';
}

// după retragere: serverul răspunde și cu retragereTarzie (adevărat la mai puțin de 24 h înainte de început),
// iar voluntarul află atunci că retragerea lui contează la fiabilitate
export function mesajRetragere(retragereTarzie?: boolean): string {
  return retragereTarzie
    ? 'Te-ai retras de la acțiune. Retragerea e târzie (mai puțin de 24 de ore înainte de început), deci contează la indicele tău de fiabilitate.'
    : 'Te-ai retras de la acțiune.';
}