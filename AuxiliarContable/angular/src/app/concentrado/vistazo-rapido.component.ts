import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { filtrar } from '../lo-que-cuenta/temas';
import { GrupoDeVistazosDto, VistazoRapidoDto, VistazosService } from './vistazos.service';

/**
 * El resumen del «Vistazo rápido»: lo que el cliente tiene y lo que debe al cierre del mes (contra el mes anterior) y
 * los vistazos que eligió del catálogo, con un buscador. Solo se elige lo del catálogo.
 */
@Component({
  selector: 'app-vistazo-rapido',
  standalone: true,
  imports: [CurrencyPipe, FormsModule],
  templateUrl: './vistazo-rapido.component.html',
  styleUrls: ['./vistazo-rapido.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VistazoRapidoComponent {
  private readonly api = inject(VistazosService);

  readonly organizacionId = input.required<string>();
  readonly anio = input.required<number>();
  readonly mes = input.required<number>();

  readonly datos = signal<VistazoRapidoDto | null>(null);
  readonly catalogo = signal<GrupoDeVistazosDto[]>([]);
  readonly eligiendo = signal(false);
  readonly busqueda = signal('');
  readonly ocupado = signal(false);
  readonly error = signal<string | null>(null);

  /** El catálogo filtrado por lo buscado, sin lo que ya eligió; los temas aparte de las cuentas. */
  readonly filtrados = computed(() => {
    const ya = new Set(this.datos()?.vistazos.map(v => v.clave) ?? []);
    const grupos = this.catalogo().map(g => ({
      estado: g.grupo,
      seccion: g.seccion ?? '',
      temas: g.vistazos.filter(v => !ya.has(v.clave)).map(v => ({ clave: v.clave, nombre: v.nombre, pregunta: v.explicacion, agregar: '', conRfc: false })),
    }));
    return filtrar(grupos, this.busqueda()).filter(g => g.temas.length > 0);
  });
  readonly temas = computed(() => this.filtrados().filter(g => g.estado !== 'Cuentas del catálogo'));
  readonly cuentas = computed(() => this.filtrados().filter(g => g.estado === 'Cuentas del catálogo'));

  constructor() {
    effect(() => this.cargar(this.organizacionId(), this.anio(), this.mes()));
    this.api.catalogo().subscribe({ next: c => this.catalogo.set(c), error: () => undefined });
  }

  private cargar(id: string, anio: number, mes: number): void {
    this.error.set(null);
    this.api.get(id, anio, mes).subscribe({
      next: d => this.datos.set(d),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo armar el vistazo rápido.')),
    });
  }

  agregar(clave: string): void {
    this.cambiar(this.api.agregar(this.organizacionId(), this.anio(), this.mes(), clave));
  }

  quitar(clave: string): void {
    this.cambiar(this.api.quitar(this.organizacionId(), this.anio(), this.mes(), clave));
  }

  private cambiar(peticion: ReturnType<VistazosService['agregar']>): void {
    if (this.ocupado()) {
      return;
    }
    this.ocupado.set(true);
    peticion.subscribe({
      next: d => {
        this.datos.set(d);
        this.ocupado.set(false);
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo cambiar el vistazo.'));
        this.ocupado.set(false);
      },
    });
  }

  /** Cuánto cambió contra el mes anterior, con su signo. */
  cambio(actual: number, antes: number): number {
    return actual - antes;
  }
}
