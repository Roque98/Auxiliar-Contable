import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { MisLeyesComponent } from './mis-leyes.component';

/**
 * «Subir ley municipal» (menú): «Mis leyes» en su propio apartado (antes era una pestaña de la hoja concentrado). Aquí
 * el cliente sube él mismo la ley o el reglamento que el asistente no conoce; también se la puede mandar al asistente
 * por el chat y él la pasa aquí.
 */
@Component({
  selector: 'app-pagina-mis-leyes',
  standalone: true,
  imports: [FormsModule, RouterLink, MisLeyesComponent],
  template: `
    <header class="pl-cabecera">
      <h1>Subir ley municipal</h1>
      <p class="pl-nota">¿Tu municipio o tu estado tiene un reglamento o ley que el asistente no conoce? Súbelo aquí en PDF y lo leemos para
        que el asistente lo use en sus respuestas. También se lo puedes mandar al asistente por el chat (con el clip) y él lo guarda aquí.</p>
      <a class="btn btn-link btn-sm pl-dof" routerLink="/dof"><i class="bi bi-newspaper" aria-hidden="true"></i> Ver lo que publicó el DOF (reformas y leyes nuevas)</a>
      @if (clientes(); as lista) {
        @if (lista.length > 1) {
          <label class="pl-campo">
            <span>Cliente</span>
            <select class="ig-control" [ngModel]="clienteId()" (ngModelChange)="elegir($event)">
              <option [ngValue]="null" disabled>Elige un cliente…</option>
              @for (c of lista; track c.id) {
                <option [ngValue]="c.id">{{ c.nombre }}</option>
              }
            </select>
          </label>
        } @else if (!lista.length) {
          <p class="ig-ayuda">Todavía no perteneces a ningún cliente. Pide al despacho que te invite.</p>
        }
      }
    </header>
    @if (error(); as e) {
      <div class="ig-alerta ig-alerta-error" role="alert">{{ e }}</div>
    }
    @if (clienteId(); as id) {
      <app-mis-leyes [organizacionId]="id" />
    }
  `,
  styles: [`
    .pl-cabecera { display: flex; flex-direction: column; gap: var(--ig-esp-2); margin-bottom: var(--ig-esp-4); }
    h1 { font-size: var(--ig-titulo-2); font-weight: var(--ig-peso-semi); margin: 0; }
    .pl-dof { align-self: flex-start; padding-left: 0; }
    .pl-nota { margin: 0; color: var(--ig-texto-secundario); font-size: var(--ig-texto-sm); max-width: 70ch; }
    .pl-campo { display: flex; flex-direction: column; gap: var(--ig-esp-1); font-size: var(--ig-texto-sm); max-width: 28rem; }
  `],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PaginaMisLeyesComponent implements OnInit {
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly error = signal<string | null>(null);

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap.get('cliente');
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const elegido = lista.find(c => c.id === q) ?? (lista.length === 1 ? lista[0] : null);
        if (elegido) {
          this.elegir(elegido.id);
        }
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string): void {
    this.clienteId.set(id);
    void this.router.navigate([], { queryParams: { cliente: id }, replaceUrl: true });
  }
}
