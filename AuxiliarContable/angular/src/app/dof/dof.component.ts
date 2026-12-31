import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro } from '../shared/filtros/barra-de-filtros';
import { DofService, NotasDelDofDto } from './dof.service';
import { ACCIONES, FiltrosDof, RELEVANCIAS, SIN_FILTROS_DOF, columnasDof, filtrarDof, porDia } from './filtros-dof';

const hoyLocal = () => { const d = new Date(); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 10); };
const haceDias = (n: number) => { const d = new Date(); d.setDate(d.getDate() - n); d.setMinutes(d.getMinutes() - d.getTimezoneOffset()); return d.toISOString().slice(0, 10); };

/**
 * «Mis leyes: DOF del día». El servidor lee el Diario Oficial cada 3 horas (matutina, vespertina y extraordinarias) y
 * clasifica cada nota: qué materia toca, qué ley de la biblioteca mueve, si reforma, expide o abroga, y qué tanto importa.
 */
@Component({
  selector: 'app-dof',
  imports: [FormsModule, RouterLink, BarraDeFiltrosComponent],
  templateUrl: './dof.component.html',
  styleUrl: './dof.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DofComponent implements OnInit {
  private readonly api = inject(DofService);

  readonly relevancias = RELEVANCIAS;
  readonly acciones = ACCIONES;
  desde = haceDias(30);
  hasta = hoyLocal();
  /** 1 = esconde licitaciones, edictos y avisos sin relación; 0 = todo lo publicado. */
  minima = 1;

  readonly datos = signal<NotasDelDofDto | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  readonly filtros = signal<FiltrosDof>(SIN_FILTROS_DOF);

  readonly visibles = computed(() => { const d = this.datos(); return d ? filtrarDof(d.notas, this.filtros()) : []; });
  readonly columnas = computed(() => { const d = this.datos(); return d ? columnasDof(d.notas, this.filtros()) : []; });
  readonly dias = computed(() => porDia(this.visibles()));
  readonly nucleo = computed(() => this.visibles().filter(n => n.relevancia >= 3).length);

  ngOnInit(): void { this.cargar(); }

  cargar(): void {
    if (!this.desde || !this.hasta) return;
    this.cargando.set(true);
    this.error.set(null);
    this.api.notas(this.desde, this.hasta, this.minima).subscribe({
      next: d => { this.datos.set(d); this.cargando.set(false); },
      error: e => { this.error.set(mensajeDeError(e, 'No se pudo leer lo publicado en el DOF.')); this.cargando.set(false); },
    });
  }

  buscar(texto: string): void { this.filtros.set({ ...this.filtros(), texto }); }
  cambiarFiltro(c: CambioDeFiltro): void { this.filtros.set({ ...this.filtros(), [c.columna]: c.seleccion }); }
  limpiar(): void { this.filtros.set(SIN_FILTROS_DOF); }

  fechaLarga(f: string): string {
    return new Date(`${f}T12:00:00`).toLocaleDateString('es-MX', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  }
}
