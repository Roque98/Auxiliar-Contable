import { describe, expect, it } from 'vitest';
import { TipoDeDocumento } from '../documentos/tipos';
import { clienteMencionado, pidioUnaLey, tipoAlMandar, tipoProbable } from './adjuntos';

const archivo = (nombre: string, tipo = '') => new File(['x'], nombre, { type: tipo });

describe('tipoProbable (qué es lo que adjuntaron al chat)', () => {
  it('un XML siempre es factura', () => {
    expect(tipoProbable(archivo('A1B2-constancia.XML', 'text/xml'))).toBe(TipoDeDocumento.Cfdi);
  });

  it('la constancia se reconoce por su nombre y va al perfil', () => {
    expect(tipoProbable(archivo('CSF_ABC010101XYZ.pdf', 'application/pdf'))).toBe('csf');
    expect(tipoProbable(archivo('Constancia de situación fiscal.pdf', 'application/pdf'))).toBe('csf');
  });

  it('un .zip son facturas; un Excel es nómina o control interno', () => {
    expect(tipoProbable(archivo('Facturas noviembre.ZIP', 'application/zip'))).toBe('zip');
    expect(tipoProbable(archivo('Lista de raya quincena 22.xlsx'))).toBe(TipoDeDocumento.Nomina);
    expect(tipoProbable(archivo('reporte ventas nov.xlsx'))).toBe(TipoDeDocumento.ControlInterno);
  });

  it('la nómina, la transferencia y el control interno se reconocen por su nombre', () => {
    expect(tipoProbable(archivo('SUA noviembre.pdf', 'application/pdf'))).toBe(TipoDeDocumento.Nomina);
    expect(tipoProbable(archivo('Cédula IMSS.pdf', 'application/pdf'))).toBe(TipoDeDocumento.Nomina);
    expect(tipoProbable(archivo('comprobante SPEI BBVA.pdf', 'application/pdf'))).toBe(TipoDeDocumento.ComprobanteDePago);
    expect(tipoProbable(archivo('nota de venta 145.jpg', 'image/jpeg'))).toBe(TipoDeDocumento.ControlInterno);
  });

  it('el estado de cuenta se reconoce por su nombre o el banco', () => {
    expect(tipoProbable(archivo('EdoCta_octubre.pdf', 'application/pdf'))).toBe(TipoDeDocumento.EstadoDeCuenta);
    expect(tipoProbable(archivo('BBVA 2026-10.pdf', 'application/pdf'))).toBe(TipoDeDocumento.EstadoDeCuenta);
  });

  it('una ley o un reglamento se reconocen por su nombre, aunque digan «Estado»', () => {
    expect(tipoProbable(archivo('Ley_de_Hacienda_del_Estado_de_Morelos.pdf', 'application/pdf'))).toBe(TipoDeDocumento.LeyLocal);
    expect(tipoProbable(archivo('Reglamento de Anuncios Cuernavaca.pdf', 'application/pdf'))).toBe(TipoDeDocumento.LeyLocal);
    expect(tipoProbable(archivo('bando-de-policia.pdf', 'application/pdf'))).toBe(TipoDeDocumento.LeyLocal);
    expect(tipoProbable(archivo('Estado de cuenta Banorte.pdf', 'application/pdf'))).toBe(TipoDeDocumento.EstadoDeCuenta);
  });

  it('una foto sin más pistas es ticket; un PDF sin pistas, estado de cuenta', () => {
    expect(tipoProbable(archivo('IMG_2041.jpg', 'image/jpeg'))).toBe(TipoDeDocumento.Ticket);
    expect(tipoProbable(archivo('documento.pdf', 'application/pdf'))).toBe(TipoDeDocumento.EstadoDeCuenta);
  });
});

describe('tipoAlMandar (lo que dice el mensaje corrige lo que adivinó el nombre)', () => {
  const pdf = archivo('RCONSZCMO.pdf', 'application/pdf');

  it('un PDF de nombre críptico va como ley si el mensaje dice que es un reglamento', () => {
    expect(tipoProbable(pdf)).toBe(TipoDeDocumento.EstadoDeCuenta);
    expect(tipoAlMandar(pdf, TipoDeDocumento.EstadoDeCuenta, false, 'Este es el reglamento de construcción de Zacatepec', false))
      .toBe(TipoDeDocumento.LeyLocal);
  });

  it('o si el asistente acababa de pedir el reglamento, salvo que el nombre diga banco', () => {
    expect(tipoAlMandar(pdf, TipoDeDocumento.EstadoDeCuenta, false, '', true)).toBe(TipoDeDocumento.LeyLocal);
    expect(tipoAlMandar(archivo('BBVA octubre.pdf', 'application/pdf'), TipoDeDocumento.EstadoDeCuenta, false, '', true))
      .toBe(TipoDeDocumento.EstadoDeCuenta);
    expect(pidioUnaLey('Ocupo el Reglamento de Construcción de Zacatepec. Me lo puedes mandar aquí con el clip.')).toBe(true);
    expect(pidioUnaLey('Tu ISR del mes es de $1,200.')).toBe(false);
  });

  it('lo elegido a mano, las fotos y un estado de cuenta sin pistas no cambian', () => {
    expect(tipoAlMandar(pdf, TipoDeDocumento.EstadoDeCuenta, true, 'el reglamento', true)).toBe(TipoDeDocumento.EstadoDeCuenta);
    expect(tipoAlMandar(archivo('foto.jpg', 'image/jpeg'), TipoDeDocumento.Ticket, false, 'el reglamento', true)).toBe(TipoDeDocumento.Ticket);
    expect(tipoAlMandar(pdf, TipoDeDocumento.EstadoDeCuenta, false, 'aquí va el de octubre', false)).toBe(TipoDeDocumento.EstadoDeCuenta);
  });
});

describe('clienteMencionado', () => {
  const clientes = [
    { id: 'a', nombre: 'Luz' },
    { id: 'b', nombre: 'Abarrotes Luz Norte' },
    { id: 'c', nombre: 'Panadería Gómez' },
  ];

  it('toma el cliente que nombra el mensaje más reciente, sin acentos ni mayúsculas', () => {
    expect(clienteMencionado(['Listo, di de alta a PANADERIA GOMEZ.', 'Abarrotes Luz Norte va al día'], clientes)).toBe('c');
  });

  it('si nombra a varios, gana el nombre más largo', () => {
    expect(clienteMencionado(['Revisé Abarrotes Luz Norte'], clientes)).toBe('b');
  });

  it('sin mención, nadie: la persona lo elige', () => {
    expect(clienteMencionado(['¿Quién va atrasado?'], clientes)).toBeNull();
  });
});
