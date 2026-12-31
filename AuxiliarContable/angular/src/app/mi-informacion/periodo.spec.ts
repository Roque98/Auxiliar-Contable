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

describe('carga del contador', () => {
  const a = (name: string, type = '') => ({ name, type });

  it('acomoda solo lo revuelto en las cuatro casillas', async () => {
    const { detectarZona } = await import('./periodo');
    expect(detectarZona(a('ABC123.xml', 'text/xml'))).toBe('facturas');
    expect(detectarZona(a('facturas noviembre.zip'))).toBe('facturas');
    expect(detectarZona(a('Estado de cuenta BBVA nov.pdf'))).toBe('banco');
    expect(detectarZona(a('SPEI 1234.jpg', 'image/jpeg'))).toBe('banco');
    expect(detectarZona(a('Lista de raya sem 48.xlsx'))).toBe('nomina');
    expect(detectarZona(a('cédula SUA bim 6.pdf'))).toBe('nomina');
    expect(detectarZona(a('IMG_2031.jpg', 'image/jpeg'))).toBe('control');
  });

  it('lo revuelto se sube con el tipo de su casilla', async () => {
    const { destinoDe } = await import('./periodo');
    expect(destinoDe('auto', a('acuse IDSE.pdf'))).toEqual([TipoDeDocumento.Nomina, true]);
    expect(destinoDe('auto', a('ticket oxxo.jpg', 'image/jpeg'))).toEqual([TipoDeDocumento.ControlInterno, true]);
  });

  it('no sube la basura de las carpetas', async () => {
    const { esBasura } = await import('./periodo');
    expect(esBasura('.DS_Store')).toBe(true);
    expect(esBasura('Thumbs.db')).toBe(true);
    expect(esBasura('ticket.jpg')).toBe(false);
  });
});
