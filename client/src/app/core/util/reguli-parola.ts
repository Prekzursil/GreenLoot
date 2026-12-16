import { AbstractControl, ValidationErrors } from '@angular/forms';

// Aceleași reguli ca pe server (Identity, în GreenLoot.Infrastructure/DependencyInjection.cs):
// cel puțin 8 caractere, o cifră, o literă mare, o literă mică și un caracter care nu e literă
// nici cifră (ASCII, ca la server). Se schimbă doar împreună cu serverul.
export const REGULI_PAROLA = [
  { text: 'cel puțin 8 caractere', test: (p: string) => p.length >= 8 },
  { text: 'o literă mică', test: (p: string) => /[a-z]/.test(p) },
  { text: 'o literă mare', test: (p: string) => /[A-Z]/.test(p) },
  { text: 'o cifră', test: (p: string) => /[0-9]/.test(p) },
  { text: 'un caracter special (ex. !, ?, #)', test: (p: string) => /[^A-Za-z0-9]/.test(p) }
];

export function parolaValida(control: AbstractControl): ValidationErrors | null {
  const parola = (control.value as string) ?? '';
  return REGULI_PAROLA.every(r => r.test(parola)) ? null : { reguliParola: true };
}

// lungimea maximă a parolei, tot ca pe server (InregistrareRequest, CerereCoordonatorRequest și
// SchimbareParolaRequest, SEC-14). Nu apare în lista de reguli de mai sus: la autentificare serverul
// nu are limită de lungime, în mod voit (o limită acolo ar închide conturile cu parole mai lungi).
export const LUNGIME_MAXIMA_PAROLA = 128;
