import { describe, expect, it } from 'vitest';
import { TipoDeDocumento } from '../documentos/tipos';
import { destinoDe, mesDelPeriodo, textoDelPeriodo } from './periodo';

describe('subir varios días', () => {
  it('la casilla dice qué es cada archivo', () => {
    expect(destinoDe('facturas', { name: 'a.xml', type: 'text/xml' })).toEqual([TipoDeDocumento.Cfdi, false]);
    expect(destinoDe('facturas', { name: 'a.pdf', type: 'application/pdf' })).toEqual([TipoDeDocumento.Otro, true]);
    expect(destinoDe('banco', { name: 'estado.pdf', type: 'application/pdf' })).toEqual([TipoDeDocumento.EstadoDeCuenta, true]);
    expect(destinoDe('banco', { name: 'spei.png', type: 'image/png' })).toEqual([TipoDeDocumento.ComprobanteDePago, true]);
    expect(destinoDe('control', { name: 'ticket.jpg', type: 'image/jpeg' })).toEqual([TipoDeDocumento.ControlInterno, true]);
  });

  it('el periodo da el mes y se dice en palabras', () => {
    expect(mesDelPeriodo('2026-12-02')).toEqual({ anio: 2026, mes: 12 });
    expect(textoDelPeriodo('semana', '2026-12-02')).toBe('la semana del 2 de diciembre de 2026');
    expect(textoDelPeriodo('quincena', '2026-12-20')).toBe('la segunda quincena de diciembre de 2026');
    expect(textoDelPeriodo('mes', '2026-12-02')).toBe('diciembre de 2026');
  });
});
