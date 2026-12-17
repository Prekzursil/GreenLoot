import { AbstractControl, ValidationErrors, Validators } from '@angular/forms';
import { cuNumar } from '../../../core/util/numerale';

// Regulile anunțului coordonatorului (CF-C08), la fel ca pe server (AnunturiService / AnuntRequest):
// mesaj obligatoriu și de cel mult 500 de caractere.
export const LUNGIME_MAXIMA_ANUNT = 500;

// obligatoriu după eliminarea spațiilor de la capete, ca pe server
export function anuntObligatoriu(control: AbstractControl): ValidationErrors | null {
  return ((control.value as string) ?? '').trim() ? null : { required: true };
}

export const VALIDARI_ANUNT = [anuntObligatoriu, Validators.maxLength(LUNGIME_MAXIMA_ANUNT)];

// textul din notificare după trimitere, după câți voluntari au primit anunțul
export function mesajAnuntTrimis(notificari: number): string {
  if (notificari === 1) {
    return 'Anunțul a ajuns la un voluntar.';
  }
  if (notificari > 1) {
    return `Anunțul a ajuns la ${cuNumar(notificari, 'voluntar', 'voluntari')}.`;
  }
  return 'Anunțul nu a fost trimis: nu există voluntari înscriși la această acțiune.';
}

// „1 voluntar înscris”, „3 voluntari înscriși”, „20 de voluntari înscriși”
export function textInscrisi(nrInscrisi: number): string {
  return cuNumar(nrInscrisi, 'voluntar înscris', 'voluntari înscriși');
}
