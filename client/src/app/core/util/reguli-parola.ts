import { AbstractControl, ValidationErrors } from '@angular/forms';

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
