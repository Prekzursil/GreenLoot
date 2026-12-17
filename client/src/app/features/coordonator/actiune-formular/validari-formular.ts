import { AbstractControl, ValidationErrors } from '@angular/forms';

// „cel puțin un material” la formularul de acțiune (W08): regula e pe lungimea listei,
// pentru ca trimiterea să fie oprită și înainte de a ajunge la server (scenariul 2, excepția 2a)
export function celPutinUnMaterial(control: AbstractControl): ValidationErrors | null {
  const valoare = control.value;
  return Array.isArray(valoare) && valoare.length > 0 ? null : { celPutinUnMaterial: true };
}

// mesajul de după salvare, după starea în care a rămas acțiunea pe server:
// - o acțiune nouă ajunge de obicei în așteptarea aprobării (PROPUSA);
// - coordonatorul cu rangul „Păzitor al pădurii” o publică direct (APROBATA, CF-A02), deci i se
//   spune că acțiunea a apărut în lista publică fără să mai treacă prin moderare;
// - la modificarea unei acțiuni existente mesajul e despre modificări.
export function mesajSalvareActiune(status: string, esteModificare: boolean): string {
  if (status === 'PROPUSA') return 'Acțiunea a fost trimisă spre aprobare.';
  if (!esteModificare && status === 'APROBATA') return 'Acțiunea a fost publicată direct, fără moderare.';
  return 'Modificările au fost salvate.';
}
