import { GrupoDeTemasDto, TemaDto } from './lo-que-cuenta.service';

/** Las pestañas de «Mi negocio» que tienen su propio «Platícame de…» (lo demás va en «Más sobre mí»). */
export const TEMAS_DE_PESTANA: Record<string, { titulo: string }> = {
  proveedores: { titulo: 'Platícame de tus proveedores' },
  clientes: { titulo: 'Platícame de tus clientes' },
  inventarios: { titulo: 'Platícame de tus inventarios' },
  bancos: { titulo: 'Platícame de tus bancos' },
  rentas: { titulo: 'Platícame de tus rentas' },
};

export const NUEVO: TemaDto = {
  clave: 'nuevo',
  nombre: 'Nuevo',
  pregunta: 'Ponle un título y cuéntalo con tus palabras. Lo revisamos para saber qué es y dónde va en tu contabilidad.',
  agregar: 'Agregar',
  conRfc: false,
};

/** Quita acentos y mayúsculas para buscar. */
export function normalizar(s: string): string {
  return s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();
}

/** Los grupos con solo los temas que contienen lo buscado (en el nombre, la pregunta o la cuenta). */
export function filtrar(grupos: GrupoDeTemasDto[], busqueda: string): GrupoDeTemasDto[] {
  const q = normalizar(busqueda);
  if (!q) {
    return grupos;
  }
  const palabras = q.split(/\s+/);
  return grupos
    .map(g => ({
      ...g,
      temas: g.temas.filter(t => {
        const texto = normalizar(`${t.nombre} ${t.pregunta} ${t.cuenta ?? ''} ${g.seccion}`);
        return palabras.every(p => texto.includes(p));
      }),
    }))
    .filter(g => g.temas.length > 0);
}

/** Busca un tema por su clave en todos los grupos. */
export function temaDe(grupos: GrupoDeTemasDto[], clave: string): TemaDto | undefined {
  return clave === NUEVO.clave ? NUEVO : grupos.flatMap(g => g.temas).find(t => t.clave === clave);
}
