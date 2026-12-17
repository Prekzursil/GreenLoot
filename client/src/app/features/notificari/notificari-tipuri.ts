// Tipurile notificărilor (server: GreenLoot.Domain/Enums/TipuriNotificare.cs, câmpul „tip”),
// cu o iconiță (numele unui simbol Material) și o etichetă scurtă pentru clopoțel.
// Un tip necunoscut se afișează cu iconița și eticheta generale, nu se pierde.
// Toate cele 17 valori ale serverului au propriul aspect (lista e și în notificari-tipuri.spec.ts).
interface AspectTip {
  icon: string;
  eticheta: string;
}

const ASPECT: Record<string, AspectTip> = {
  // gamificare (le primește voluntarul)
  PUNCTE_ACORDATE: { icon: 'stars', eticheta: 'Puncte acordate' },
  INSIGNA_OBTINUTA: { icon: 'military_tech', eticheta: 'Insignă obținută' },
  RECUNOASTERE_PRIMITA: { icon: 'volunteer_activism', eticheta: 'Recunoaștere primită' },
  PARTICIPARE_VALIDATA: { icon: 'check_circle', eticheta: 'Participare validată' },
  RANG_SCHIMBAT: { icon: 'emoji_events', eticheta: 'Rang schimbat' },

  // acțiuni (le primește coordonatorul)
  ACTIUNE_APROBATA: { icon: 'event_available', eticheta: 'Acțiune aprobată' },
  ACTIUNE_RESPINSA: { icon: 'event_busy', eticheta: 'Acțiune respinsă' },
  ACTIUNE_VALIDATA: { icon: 'task_alt', eticheta: 'Acțiune validată' },
  ACTIUNE_DESFASURATA: { icon: 'pending_actions', eticheta: 'Acțiune încheiată' },
  ACTIUNE_NEVALIDATA: { icon: 'warning', eticheta: 'Termen de validare depășit' },

  // acțiuni (le primesc voluntarii înscriși)
  INSCRIERE_CONFIRMATA: { icon: 'playlist_add_check', eticheta: 'Înscriere confirmată' },
  REAMINTIRE_ACTIUNE: { icon: 'notifications_active', eticheta: 'Reamintire de acțiune' },
  ACTIUNE_ANULATA: { icon: 'cancel', eticheta: 'Acțiune anulată' },
  ACTIUNE_MODIFICATA: { icon: 'update', eticheta: 'Acțiune modificată' },

  // cereri de cont de coordonator (le primește solicitantul)
  CERERE_APROBATA: { icon: 'how_to_reg', eticheta: 'Cerere aprobată' },
  CERERE_RESPINSA: { icon: 'block', eticheta: 'Cerere respinsă' },

  // anunțul coordonatorului către voluntarii înscriși (CF-C08)
  ANUNT: { icon: 'campaign', eticheta: 'Anunț' }
};

const NECUNOSCUT: AspectTip = { icon: 'notifications', eticheta: 'Notificare' };

const ASPECTE = new Map<string, AspectTip>(Object.entries(ASPECT));

function aspect(tip: string): AspectTip {
  return ASPECTE.get(tip) ?? NECUNOSCUT;
}

export function iconitaNotificare(tip: string): string {
  return aspect(tip).icon;
}

export function etichetaNotificare(tip: string): string {
  return aspect(tip).eticheta;
}

// linkul din notificare e o rută din aplicație (ex. /a/slug, /coordonator); null = fără destinație
export function linkNotificare(link: string | null): string | null {
  return link && link.startsWith('/') && !link.startsWith('//') ? link : null;
}
