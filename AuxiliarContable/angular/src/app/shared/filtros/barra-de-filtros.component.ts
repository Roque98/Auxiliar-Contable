import { ChangeDetectionStrategy, Component, ElementRef, HostListener, computed, inject, input, output, signal } from '@angular/core';
import { CambioDeFiltro, ColumnaDeFiltro, fichasActivas, opcionesQueCoinciden } from './barra-de-filtros';

/**
 * Barra de filtros como la de Excel: buscador, un desplegable por columna (con buscador interno, «todas» y cuántos
 * quedan con cada opción) y las fichas de lo que está filtrado. Dentro de una columna basta una opción; entre columnas
 * se cumplen todas. La lógica de filtrar es de cada pantalla: aquí solo se presenta.
 */
@Component({
  selector: 'app-barra-de-filtros',
  standalone: true,
  templateUrl: './barra-de-filtros.component.html',
  styleUrls: ['./barra-de-filtros.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BarraDeFiltrosComponent {
  private readonly host = inject(ElementRef<HTMLElement>);

  readonly columnas = input.required<ColumnaDeFiltro[]>();
  readonly texto = input('');
  readonly placeholder = input('Buscar');
  readonly visibles = input(0);
  readonly total = input(0);
  readonly nombre = input('resultados');

  readonly textoCambio = output<string>();
  readonly seleccionCambio = output<CambioDeFiltro>();
  readonly limpiar = output<void>();

  readonly abierta = signal<string | null>(null);
  readonly busquedaInterna = signal('');

  readonly fichas = computed(() => fichasActivas(this.columnas()));
  readonly hayFiltros = computed(() => this.fichas().length > 0 || this.texto().trim().length > 0);

  opciones(c: ColumnaDeFiltro) {
    return opcionesQueCoinciden(c.opciones, this.busquedaInterna());
  }

  alternarMenu(c: ColumnaDeFiltro): void {
    this.busquedaInterna.set('');
    this.abierta.set(this.abierta() === c.clave ? null : c.clave);
  }

  marcar(c: ColumnaDeFiltro, clave: string): void {
    const sel = c.seleccion.includes(clave) ? c.seleccion.filter(x => x !== clave) : [...c.seleccion, clave];
    this.seleccionCambio.emit({ columna: c.clave, seleccion: sel });
  }

  todas(c: ColumnaDeFiltro): void {
    this.seleccionCambio.emit({ columna: c.clave, seleccion: [] });
  }

  solo(c: ColumnaDeFiltro, clave: string): void {
    this.seleccionCambio.emit({ columna: c.clave, seleccion: [clave] });
  }

  quitarFicha(columna: string, clave: string): void {
    const c = this.columnas().find(x => x.clave === columna);
    if (c) {
      this.seleccionCambio.emit({ columna, seleccion: c.seleccion.filter(x => x !== clave) });
    }
  }

  @HostListener('document:click', ['$event'])
  fuera(e: MouseEvent): void {
    if (this.abierta() && !this.host.nativeElement.contains(e.target as Node)) {
      this.abierta.set(null);
    }
  }

  @HostListener('document:keydown.escape')
  escape(): void {
    this.abierta.set(null);
  }
}
