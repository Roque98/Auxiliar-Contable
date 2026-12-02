import { describe, expect, it } from 'vitest';
import { CosaQueCuentaDto } from './lo-que-cuenta.service';
import { enElConcepto, palabras, porRfc } from './pistas';

const cosa = (o: Partial<CosaQueCuentaDto>): CosaQueCuentaDto => ({
  id: o.titulo ?? 'x', tema: 'proveedores', nombreDelTema: 'Proveedores', titulo: '', texto: '', esNueva: false, estadoDeRevision: 'no_aplica',
  actualizadoUtc: '', candidatos: [], ...o,
});

describe('pistas para la conciliación', () => {
  const cosas = [
    cosa({ titulo: 'Alcatrases', identificado: { rfc: 'ALC010101AB1', nombre: 'LOS ALCATRACES SA DE CV', parecido: 0.9, facturas: 2, total: 1500 } }),
    cosa({ titulo: 'Harinera', rfc: 'HLE010101AB1' }),
    cosa({ titulo: 'Tanda con vecinos', tema: 'nuevo' }),
  ];

  it('quita acentos, signos, S.A. de C.V. y artículos', () => {
    expect(palabras('Los Alcatraces, S.A. de C.V.')).toEqual(['ALCATRACES']);
  });

  it('encuentra por el RFC que dio o el que se encontró', () => {
    expect(porRfc(cosas, 'alc010101ab1')?.titulo).toBe('Alcatrases');
    expect(porRfc(cosas, 'HLE010101AB1')?.titulo).toBe('Harinera');
    expect(porRfc(cosas, null)).toBeUndefined();
  });

  it('reconoce el nombre en el concepto del banco, también el de las facturas', () => {
    expect(enElConcepto(cosas, 'SPEI ENVIADO ALCATRACES 0034')?.titulo).toBe('Alcatrases');
    expect(enElConcepto(cosas, 'RETIRO CAJERO')).toBeUndefined();
    expect(enElConcepto(cosas, 'TANDA')).toBeUndefined();
    expect(enElConcepto(cosas, 'pago tanda vecinos')?.titulo).toBe('Tanda con vecinos');
  });
});
