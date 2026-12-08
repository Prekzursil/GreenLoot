import { MotivAnulare, StatusActiuneCoordonator } from '../../../core/models/panou-coordonator';

export const ETICHETE_STATUS: Record<StatusActiuneCoordonator, string> = {
  PROPUSA: 'În așteptarea aprobării',
  APROBATA: 'Aprobată',
  RESPINSA: 'Respinsă',
  ANULATA: 'Anulată',
  DESFASURATA: 'De validat',
  VALIDATA: 'Validată',
  NEVALIDATA: 'Nevalidată'
};

export const ETICHETE_MOTIV_ANULARE: Record<MotivAnulare, string> = {
  METEO: 'Condiții meteo',
  FORTA_MAJORA: 'Forță majoră',
  ALTUL: 'Alt motiv'
};
