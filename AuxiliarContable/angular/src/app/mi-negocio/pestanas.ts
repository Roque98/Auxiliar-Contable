export type Pestana = 'platica' | 'paquete' | 'balance' | 'resultados' | 'flujos' | 'capital' | 'actividades' | 'notas' | 'bancos' | 'inventarios' | 'rentas' | 'proveedores' | 'clientes' | 'precios' | 'riesgos' | 'permisos' | 'entes' | 'personal' | 'contratos' | 'establecimientos' | 'contribuyente';

/** La misma pantalla sirve a dos entradas del menú: «Estados financieros» y «Mi negocio». */
export type Modo = 'estados' | 'negocio';

export interface DefDePestana {
  clave: Pestana;
  etiqueta: string;
  icono: string;
}

export const DE_LOS_ESTADOS: DefDePestana[] = [
  { clave: 'balance', etiqueta: 'Situación financiera', icono: 'bi-diagram-3' },
  { clave: 'resultados', etiqueta: 'Resultado integral', icono: 'bi-graph-up' },
  { clave: 'actividades', etiqueta: 'Actividades', icono: 'bi-heart' },
  { clave: 'capital', etiqueta: 'Cambios en el capital contable', icono: 'bi-pie-chart' },
  { clave: 'flujos', etiqueta: 'Flujos de efectivo', icono: 'bi-arrow-left-right' },
  { clave: 'notas', etiqueta: 'Notas', icono: 'bi-journal-text' },
  { clave: 'paquete', etiqueta: 'Paquete para entregar', icono: 'bi-file-earmark-arrow-down' },
];

export const DEL_NEGOCIO: DefDePestana[] = [
  { clave: 'contribuyente', etiqueta: 'Datos del contribuyente', icono: 'bi-person-lines-fill' },
  { clave: 'entes', etiqueta: 'Entes', icono: 'bi-diagram-2' },
  { clave: 'personal', etiqueta: 'Personal', icono: 'bi-person-badge' },
  { clave: 'contratos', etiqueta: 'Contratos y políticas', icono: 'bi-file-earmark-text' },
  { clave: 'establecimientos', etiqueta: 'Establecimientos', icono: 'bi-shop' },
  { clave: 'platica', etiqueta: 'Platícame de tu negocio', icono: 'bi-chat-quote' },
  { clave: 'riesgos', etiqueta: 'Riesgos', icono: 'bi-shield-exclamation' },
  { clave: 'permisos', etiqueta: 'Permisos', icono: 'bi-patch-check' },
  { clave: 'proveedores', etiqueta: 'Proveedores', icono: 'bi-truck' },
  { clave: 'clientes', etiqueta: 'Clientes', icono: 'bi-people' },
  { clave: 'precios', etiqueta: 'Precios', icono: 'bi-tags' },
  { clave: 'bancos', etiqueta: 'Bancos', icono: 'bi-bank' },
  { clave: 'inventarios', etiqueta: 'Inventarios', icono: 'bi-box-seam' },
  { clave: 'rentas', etiqueta: 'Rentas', icono: 'bi-house-door' },
];

/**
 * Las pestañas de cada entrada. En «Estados financieros», solo los estados básicos que le tocan a la entidad y sus notas
 * (NIF B-1): una lucrativa, situación financiera, resultado integral, cambios en el capital contable y flujos de
 * efectivo; una no lucrativa (NIF B-16), situación financiera, actividades y flujos de efectivo. Mientras no se sabe
 * cuál es, solo las que tienen las dos.
 */
/**
 * Ocultas por ahora a pedido del usuario (30-dic-2026: «Entes es lo importante ahora»). Siguen funcionando: desde un ente
 * se abre la ficha de proveedor o de cliente, y la dirección con ?vista= las sigue abriendo. Para volver a mostrarlas,
 * vaciar esta lista.
 */
export const OCULTAS_POR_AHORA: Pestana[] = ['riesgos', 'permisos', 'proveedores', 'clientes', 'precios', 'bancos', 'inventarios', 'rentas'];

export function pestanasDe(modo: Modo, noLucrativa: boolean | null): DefDePestana[] {
  if (modo === 'negocio') {
    return DEL_NEGOCIO.filter(p => !OCULTAS_POR_AHORA.includes(p.clave));
  }
  return DE_LOS_ESTADOS.filter(p =>
    p.clave === 'actividades' ? noLucrativa === true : p.clave === 'resultados' || p.clave === 'capital' ? noLucrativa === false : true);
}


const MESES_EN_MINUSCULA = ['enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'septiembre', 'octubre', 'noviembre', 'diciembre'];

const TITULOS: Partial<Record<Pestana, string>> = {
  balance: 'Estado de situación financiera',
  resultados: 'Estado de resultado integral',
  actividades: 'Estado de actividades',
  capital: 'Estado de cambios en el capital contable',
  flujos: 'Estado de flujos de efectivo',
  notas: 'Notas a los estados financieros',
  paquete: 'Estados financieros',
};

/**
 * El encabezado formal de un estado (NIF B-1): de quién, qué estado y la fecha o el periodo. El de situación financiera
 * es a una fecha («Al 30 de noviembre de 2026»); los de un periodo van del inicio del ejercicio (o de los saldos de
 * apertura, «AAAA-MM» en <paramref name="desde">) al cierre del mes. Null en las pestañas que no son estados.
 */
export function encabezadoDe(pestana: Pestana, anio: number, mes: number, desde?: string | null): { titulo: string; periodo: string } | null {
  const titulo = TITULOS[pestana];
  if (!titulo) {
    return null;
  }
  const cierre = `${new Date(anio, mes, 0).getDate()} de ${MESES_EN_MINUSCULA[mes - 1]} de ${anio}`;
  const m = /^(\d{4})-(\d{2})/.exec(desde ?? '');
  const mesInicial = m && Number(m[1]) === anio && Number(m[2]) >= 1 && Number(m[2]) <= mes ? Number(m[2]) : 1;
  const del = `Del 1 de ${MESES_EN_MINUSCULA[mesInicial - 1]} al ${cierre}`;
  const periodo = pestana === 'balance' ? `Al ${cierre}`
    : pestana === 'notas' || pestana === 'paquete' ? `Al ${cierre} y por el periodo del 1 de ${MESES_EN_MINUSCULA[mesInicial - 1]} al ${cierre}`
    : del;
  return { titulo, periodo };
}
