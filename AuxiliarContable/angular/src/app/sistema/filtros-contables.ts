import type { ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import type { RenglonContableDto } from './bitacora-fiscal.service';
import type { FiltrosFiscales } from './filtros-fiscales';

const MESES = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'];

/** Primer dígito del código agrupador del SAT (Anexo 24). */
export const GRUPOS: Record<string, string> = {
  '1': 'Activo', '2': 'Pasivo', '3': 'Capital', '4': 'Ingresos', '5': 'Costos', '6': 'Gastos', '7': 'Resultado integral de financiamiento', '8': 'Cuentas de orden',
};

const sinAcentos = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

/** La cuenta de mayor: lo que va antes del primer guion o punto («102-01» → «102»). */
export function mayorDe(cuenta: string): string {
  return cuenta.split(/[-.\s]/)[0] || cuenta;
}

/** Llave de la póliza dentro del periodo (el número se repite cada mes). */
export function polizaDe(r: RenglonContableDto): string {
  return `${r.mes}-${r.tipo}-${r.numero}`;
}

/** Cómo cae cada renglón en cada columna; las de cuenta van del grupo a la subcuenta para ir cada vez más a fondo. */
function columnas(renglones: RenglonContableDto[]) {
  const nombreDeMayor = new Map<string, string>();
  const nombreDeCuenta = new Map<string, string>();
  for (const r of renglones) {
    if (!nombreDeMayor.has(mayorDe(r.cuenta))) nombreDeMayor.set(mayorDe(r.cuenta), r.nombre);
    if (!nombreDeCuenta.has(r.cuenta)) nombreDeCuenta.set(r.cuenta, r.nombre);
  }
  return [
    { clave: 'grupo', titulo: 'Grupo', icono: 'bi-collection', de: (r: RenglonContableDto) => r.cuenta.charAt(0), etiqueta: (k: string) => (GRUPOS[k] ? `${k} ${GRUPOS[k]}` : k || 'Sin cuenta') },
    { clave: 'mayor', titulo: 'Cuenta de mayor', icono: 'bi-journal-bookmark', de: (r: RenglonContableDto) => mayorDe(r.cuenta), etiqueta: (k: string) => `${k} ${nombreDeMayor.get(k) ?? ''}`.trim() },
    { clave: 'cuenta', titulo: 'Subcuenta', icono: 'bi-journal-text', de: (r: RenglonContableDto) => r.cuenta, etiqueta: (k: string) => `${k} ${nombreDeCuenta.get(k) ?? ''}`.trim() },
    { clave: 'tipo', titulo: 'Tipo de póliza', icono: 'bi-file-earmark-ruled', de: (r: RenglonContableDto) => r.tipo || 'sin', etiqueta: (k: string) => (k === 'sin' ? 'Sin tipo' : k) },
    { clave: 'lado', titulo: 'Cargo o abono', icono: 'bi-arrow-left-right', de: (r: RenglonContableDto) => (r.debe ? 'cargo' : 'abono'), etiqueta: (k: string) => (k === 'cargo' ? 'Cargos (debe)' : 'Abonos (haber)') },
    { clave: 'soporte', titulo: 'Soporte', icono: 'bi-paperclip', de: (r: RenglonContableDto) => (r.uuid ? 'cfdi' : 'sin'), etiqueta: (k: string) => (k === 'cfdi' ? 'Con factura (UUID)' : 'Sin factura') },
    { clave: 'categoria', titulo: 'Categoría', icono: 'bi-tag', de: (r: RenglonContableDto) => r.categoria || 'sin', etiqueta: (k: string) => (k === 'sin' ? 'Sin categoría' : k) },
    { clave: 'mes', titulo: 'Mes', icono: 'bi-calendar3', de: (r: RenglonContableDto) => String(r.mes), etiqueta: (k: string) => MESES[Number(k) - 1] ?? k },
  ];
}

function pasa(r: RenglonContableDto, filtros: FiltrosFiscales, cols: ReturnType<typeof columnas>, sinColumna?: string): boolean {
  const t = sinAcentos(filtros.texto.trim());
  if (t && !sinAcentos([r.cuenta, r.nombre, r.concepto, r.texto, r.rfc, r.uuid].filter(Boolean).join(' ')).includes(t)) return false;
  if (filtros.desde && r.fecha.slice(0, 10) < filtros.desde) return false;
  if (filtros.hasta && r.fecha.slice(0, 10) > filtros.hasta) return false;
  return cols.every(c => {
    const sel = (filtros[c.clave] as string[] | undefined) ?? [];
    return c.clave === sinColumna || !sel.length || sel.includes(c.de(r));
  });
}

export function filtrarContable(renglones: RenglonContableDto[], filtros: FiltrosFiscales): RenglonContableDto[] {
  const cols = columnas(renglones);
  return renglones.filter(r => pasa(r, filtros, cols));
}

/** Las columnas de la barra: cada opción dice cuántos movimientos quedarían con los demás filtros puestos. */
export function columnasContables(renglones: RenglonContableDto[], filtros: FiltrosFiscales): ColumnaDeFiltro[] {
  const cols = columnas(renglones);
  return cols.map(c => {
    const base = renglones.filter(r => pasa(r, filtros, cols, c.clave));
    const cuenta = new Map<string, number>();
    for (const r of renglones) if (!cuenta.has(c.de(r))) cuenta.set(c.de(r), 0);
    for (const r of base) cuenta.set(c.de(r), (cuenta.get(c.de(r)) ?? 0) + 1);
    const orden = ['grupo', 'mayor', 'cuenta', 'mes'].includes(c.clave)
      ? (a: [string, number], b: [string, number]) => a[0].localeCompare(b[0], 'es', { numeric: true })
      : (a: [string, number], b: [string, number]) => b[1] - a[1];
    return {
      clave: c.clave, titulo: c.titulo, icono: c.icono,
      seleccion: (filtros[c.clave] as string[] | undefined) ?? [],
      opciones: [...cuenta.entries()].sort(orden).map(([clave, cuantos]) => ({ clave, etiqueta: c.etiqueta(clave), cuantos })),
    };
  }).filter(c => c.opciones.length > 1 || c.seleccion.length);
}

export interface SaldoDeCuenta { cuenta: string; nombre: string; debe: number; haber: number; saldo: number; movimientos: number; }

/** El auxiliar resumido de lo filtrado: una línea por cuenta con su debe, haber y saldo (debe − haber). */
export function porCuenta(renglones: RenglonContableDto[]): SaldoDeCuenta[] {
  const m = new Map<string, SaldoDeCuenta>();
  for (const r of renglones) {
    const s = m.get(r.cuenta) ?? { cuenta: r.cuenta, nombre: r.nombre, debe: 0, haber: 0, saldo: 0, movimientos: 0 };
    s.debe += r.debe;
    s.haber += r.haber;
    s.saldo = s.debe - s.haber;
    s.movimientos++;
    m.set(r.cuenta, s);
  }
  return [...m.values()].sort((a, b) => a.cuenta.localeCompare(b.cuenta, 'es', { numeric: true }));
}

export function sumaContable(renglones: RenglonContableDto[]): { movimientos: number; polizas: number; debe: number; haber: number } {
  return {
    movimientos: renglones.length,
    polizas: new Set(renglones.map(polizaDe)).size,
    debe: renglones.reduce((s, r) => s + r.debe, 0),
    haber: renglones.reduce((s, r) => s + r.haber, 0),
  };
}
