export type Pestana = 'platica' | 'balance' | 'resultados' | 'flujos' | 'capital' | 'actividades' | 'notas' | 'bancos' | 'inventarios' | 'rentas' | 'proveedores' | 'clientes' | 'precios';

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
];

export const DEL_NEGOCIO: DefDePestana[] = [
  { clave: 'platica', etiqueta: 'Platícame de tu negocio', icono: 'bi-chat-quote' },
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
export function pestanasDe(modo: Modo, noLucrativa: boolean | null): DefDePestana[] {
  if (modo === 'negocio') {
    return DEL_NEGOCIO;
  }
  return DE_LOS_ESTADOS.filter(p =>
    p.clave === 'actividades' ? noLucrativa === true : p.clave === 'resultados' || p.clave === 'capital' ? noLucrativa === false : true);
}

