import { CosaQueCuentaDto } from './lo-que-cuenta.service';

const VACIAS = new Set([
  'EL', 'LA', 'LOS', 'LAS', 'DE', 'DEL', 'Y', 'E', 'EN', 'SA', 'CV', 'S', 'A', 'C', 'V', 'RL', 'R', 'L', 'SAPI', 'SAB', 'SC', 'AC', 'SAS',
  'SOCIEDAD', 'ANONIMA', 'CAPITAL', 'VARIABLE', 'CIA', 'COMPANIA',
]);

/** Las palabras que cuentan de un nombre: sin acentos, signos, régimen societario ni artículos. */
export function palabras(nombre: string | null | undefined): string[] {
  const todas = (nombre ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').toUpperCase().split(/[^A-Z0-9Ñ]+/).filter(Boolean);
  const utiles = todas.filter(p => !VACIAS.has(p));
  return utiles.length ? utiles : todas;
}

/** El RFC con que aparece en las facturas: el que dio el cliente o el que se encontró. */
export function rfcDe(c: CosaQueCuentaDto): string | null {
  return c.rfc || c.identificado?.rfc || null;
}

/** Lo que el cliente contó de quien tiene ese RFC (en una factura del movimiento). */
export function porRfc(cosas: CosaQueCuentaDto[], rfc: string | null | undefined): CosaQueCuentaDto | undefined {
  return rfc ? cosas.find(c => rfcDe(c) === rfc.toUpperCase()) : undefined;
}

/**
 * Lo que el cliente contó que se reconoce en el concepto de un movimiento del banco: todas las palabras de su título
 * (de 4 letras o más) aparecen en el concepto. «Tanda con vecinos» no; «Alcatraces» en «SPEI ALCATRACES 123» sí.
 */
export function enElConcepto(cosas: CosaQueCuentaDto[], concepto: string | null | undefined): CosaQueCuentaDto | undefined {
  const texto = new Set(palabras(concepto));
  if (!texto.size) {
    return undefined;
  }
  return cosas.find(c => {
    const nombres = [c.titulo, c.identificado?.nombre].filter((x): x is string => !!x);
    return nombres.some(n => {
      const ps = palabras(n).filter(p => p.length >= 4);
      return ps.length > 0 && ps.every(p => texto.has(p));
    });
  });
}
