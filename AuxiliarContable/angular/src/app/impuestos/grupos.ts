import { GrupoDeFacturasDto, ObligacionFiscalDto } from '../concentrado/concentrado.service';
import { RenglonContableDto } from '../sistema/bitacora-fiscal.service';

/** Cómo se agrupan las contribuciones en la pantalla, como los grupos del balance. */
export interface GrupoDeContribuciones {
  clave: string;
  titulo: string;
  obligaciones: ObligacionFiscalDto[];
}

const GRUPOS: { clave: string; titulo: string; claves: string[] }[] = [
  { clave: 'propios', titulo: 'Impuestos propios', claves: ['isr', 'iva', 'ieps'] },
  { clave: 'retenciones', titulo: 'Retenciones que enteras', claves: ['ret_isr_salarios', 'ret_isr', 'ret_iva'] },
  { clave: 'seguridad', titulo: 'Seguridad social', claves: ['imss', 'infonavit'] },
];

/** Las que le aplican, en sus grupos; las estatales aparte y lo que no se reconozca en «Otras». */
export function agrupar(obligaciones: ObligacionFiscalDto[]): GrupoDeContribuciones[] {
  const usadas = new Set<string>();
  const r: GrupoDeContribuciones[] = [];
  for (const g of GRUPOS) {
    const os = g.claves.map(c => obligaciones.find(o => o.clave === c && o.nivel === 'federal')).filter((o): o is ObligacionFiscalDto => !!o);
    os.forEach(o => usadas.add(o.clave));
    if (os.length) {
      r.push({ clave: g.clave, titulo: g.titulo, obligaciones: os });
    }
  }
  const estatales = obligaciones.filter(o => o.nivel === 'estatal');
  estatales.forEach(o => usadas.add(o.clave));
  const otras = obligaciones.filter(o => !usadas.has(o.clave));
  if (otras.length) {
    r.push({ clave: 'otras', titulo: 'Otras contribuciones federales', obligaciones: otras });
  }
  if (estatales.length) {
    r.push({ clave: 'estatales', titulo: 'Estatales', obligaciones: estatales });
  }
  return r;
}

export const ESTADOS: Record<string, { texto: string; clase: string }> = {
  por_pagar: { texto: 'Por pagar', clase: 'ig-etiqueta-alerta' },
  vencido: { texto: 'Vencido', clase: 'ig-etiqueta-error' },
  pagado: { texto: 'Pagado', clase: 'ig-etiqueta-exito' },
  a_favor: { texto: 'A favor', clase: 'ig-etiqueta-exito' },
  sin_impuesto: { texto: 'Sin impuesto', clase: 'ig-etiqueta-tinta' },
  sin_calcular: { texto: 'Sin calcular', clase: 'ig-etiqueta-tinta' },
  en_curso: { texto: 'En curso', clase: 'ig-etiqueta-tinta' },
};

/** Una póliza armada con sus renglones (cargos y abonos) para la ficha de la factura. */
export interface PolizaDeLaFactura {
  clave: string;
  tipo: string;
  numero: number;
  fecha: string;
  mes: number;
  concepto: string;
  renglones: RenglonContableDto[];
  debe: number;
  haber: number;
}

/** Junta los renglones por póliza (mes, tipo y número), en el orden en que llegan. */
export function polizasDeLaFactura(renglones: RenglonContableDto[]): PolizaDeLaFactura[] {
  const porClave = new Map<string, PolizaDeLaFactura>();
  for (const r of renglones) {
    const clave = `${r.mes}-${r.tipo}-${r.numero}`;
    let p = porClave.get(clave);
    if (!p) {
      p = { clave, tipo: r.tipo, numero: r.numero, fecha: r.fecha, mes: r.mes, concepto: r.concepto, renglones: [], debe: 0, haber: 0 };
      porClave.set(clave, p);
    }
    p.renglones.push(r);
    p.debe += r.debe;
    p.haber += r.haber;
  }
  return [...porClave.values()];
}

/** Pestañas de la hoja de impuestos: el resumen y el cálculo de cada impuesto que le toca. */
export type VistaDeImpuestos = 'resumen' | 'papel' | 'informativo' | 'isr' | 'iva' | 'ieps' | 'isn';

export const VISTAS: { clave: VistaDeImpuestos; titulo: string }[] = [
  { clave: 'resumen', titulo: 'Resumen' },
  { clave: 'papel', titulo: 'Papel del mes' },
  { clave: 'informativo', titulo: 'Lo informativo' },
  { clave: 'isr', titulo: 'ISR' },
  { clave: 'iva', titulo: 'IVA' },
  { clave: 'ieps', titulo: 'IEPS' },
  { clave: 'isn', titulo: 'ISN' },
];

/** Las pestañas que se ven: el resumen y solo los impuestos que le aplican. */
export function vistasQueAplican(claves: string[]): { clave: VistaDeImpuestos; titulo: string }[] {
  return VISTAS.filter(v => v.clave === 'resumen' || v.clave === 'papel' || v.clave === 'informativo' || claves.includes(v.clave));
}

/** Columnas (índice de mes 0-11) del papel: si acumula, de enero al mes; si es definitivo, solo el mes. */
export function columnasDelPapel(acumulativo: boolean, mes: number): number[] {
  return acumulativo ? Array.from({ length: mes }, (_, i) => i) : [mes - 1];
}

/** Renglones (sección, renglón y factura) para descargar el papel del mes como hoja de cálculo (CSV). */
export function filasDelPapel(papel: { ingresos: GrupoDeFacturasDto[]; egresos: GrupoDeFacturasDto[] }): string[][] {
  const filas = [['Sección', 'Renglón', 'Fecha', 'RFC', 'Nombre', 'Concepto', 'UUID', 'Importe', 'Total de la factura', 'Motivo']];
  for (const [seccion, grupos] of [['Ingresos', papel.ingresos], ['Egresos', papel.egresos]] as const) {
    for (const g of grupos) {
      filas.push([seccion, g.titulo, '', '', '', '', '', g.importe.toFixed(2), '', '']);
      for (const f of g.facturas) {
        filas.push([seccion, g.titulo, f.fecha, f.rfc, f.nombre, f.concepto, f.uuid, f.importe.toFixed(2), f.total.toFixed(2), f.motivo ?? '']);
      }
    }
  }
  return filas;
}
