import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { LeyPorActualizarDto, MisLeyesService } from './mis-leyes.service';

/**
 * Solo el despacho: las leyes que subieron los clientes. No están en la biblioteca por algo (no se encontraron en
 * línea), así que no se pueden bajar solas: aquí se ve cuáles ya cambiaron (la ley de ingresos de un año pasado) o hay
 * que revisar (más de un año), para conseguir la versión nueva y subirla en «Subir ley municipal» del cliente.
 */
@Component({
  selector: 'app-leyes-por-actualizar',
  standalone: true,
  imports: [DatePipe, FormsModule, RouterLink],
  template: `
    <header class="lp-cabecera">
      <h1>Leyes por actualizar</h1>
      <p class="lp-nota">Las leyes y reglamentos que subieron los clientes. No están en nuestra biblioteca porque no se encontraron en línea,
        así que no se actualizan solas: cuando salga la versión nueva, consíguela y súbela en «Subir ley municipal» del cliente, y quita la vieja.</p>
      <label class="lp-campo">
        <span>Mostrar</span>
        <select class="ig-control" [ngModel]="filtro()" (ngModelChange)="filtro.set($event)">
          <option value="pendientes">Por actualizar y por revisar</option>
          <option value="todas">Todas</option>
        </select>
      </label>
    </header>
    @if (error(); as e) {
      <div class="ig-alerta ig-alerta-error" role="alert">{{ e }}</div>
    }
    @if (leyes(); as lista) {
      <ul class="lp-lista">
        @for (l of visibles(); track l.id) {
          <li class="ig-panel lp-ley">
            <div class="lp-cabeza">
              <strong>{{ l.nombre }}</strong>
              <span class="ig-etiqueta" [class.ig-etiqueta-error]="l.situacion === 'por_actualizar'" [class.ig-etiqueta-alerta]="l.situacion === 'revisar'"
                [class.ig-etiqueta-exito]="l.situacion === 'al_dia'">
                {{ l.situacion === 'por_actualizar' ? 'Por actualizar' : l.situacion === 'revisar' ? 'Por revisar' : 'Al día' }}</span>
            </div>
            <p class="lp-nota">{{ l.cliente }} · {{ l.ambito === 'municipal' ? 'Municipal' : 'Estatal' }}{{ l.estado ? ' · ' + l.estado : '' }}{{ l.municipio ? ' · ' + l.municipio : '' }} · subida el {{ l.subida | date: 'd MMM yyyy' }}</p>
            <p class="lp-motivo">{{ l.motivo }}</p>
            <a class="ig-btn ig-btn-secundario ig-btn-chico lp-ir" [routerLink]="['/mis-leyes']" [queryParams]="{ cliente: l.organizacionId }">
              <i class="bi bi-journal-arrow-up" aria-hidden="true"></i> Subir la versión nueva</a>
          </li>
        } @empty {
          <li class="ig-ayuda">{{ lista.length ? 'Nada por actualizar ni por revisar.' : 'Ningún cliente ha subido leyes.' }}</li>
        }
      </ul>
    } @else if (!error()) {
      <div class="ig-esqueleto lp-esqueleto" aria-hidden="true"></div>
    }
  `,
  styles: [`
    .lp-cabecera { display: flex; flex-direction: column; gap: var(--ig-esp-2); margin-bottom: var(--ig-esp-4); }
    h1 { font-size: var(--ig-titulo-2); font-weight: var(--ig-peso-semi); margin: 0; }
    .lp-nota { margin: 0; color: var(--ig-texto-secundario); font-size: var(--ig-texto-sm); max-width: 75ch; }
    .lp-campo { display: flex; flex-direction: column; gap: var(--ig-esp-1); font-size: var(--ig-texto-sm); max-width: 20rem; }
    .lp-lista { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: var(--ig-esp-2); }
    .lp-ley { display: flex; flex-direction: column; gap: var(--ig-esp-1); }
    .lp-cabeza { display: flex; justify-content: space-between; gap: var(--ig-esp-2); flex-wrap: wrap; align-items: baseline; }
    .lp-motivo { margin: 0; font-size: var(--ig-texto-md); }
    .lp-ir { align-self: flex-start; }
    .lp-esqueleto { height: 10rem; }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class LeyesPorActualizarComponent implements OnInit {
  private readonly api = inject(MisLeyesService);

  readonly leyes = signal<LeyPorActualizarDto[] | null>(null);
  readonly filtro = signal<'pendientes' | 'todas'>('pendientes');
  readonly error = signal<string | null>(null);
  readonly visibles = computed(() => {
    const l = this.leyes() ?? [];
    return this.filtro() === 'todas' ? l : l.filter(x => x.situacion !== 'al_dia');
  });

  ngOnInit(): void {
    this.api.porActualizar().subscribe({
      next: l => this.leyes.set(l),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar las leyes.')),
    });
  }
}
