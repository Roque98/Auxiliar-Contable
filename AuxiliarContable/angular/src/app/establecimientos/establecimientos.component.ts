import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnChanges, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { EstablecimientoDto, EstablecimientosDto, EstablecimientosService, GuardarEstablecimientoDto, TIPOS_DE_ESTABLECIMIENTO } from './establecimientos.service';

/**
 * «Mi negocio › Establecimientos»: matriz, sucursales, bodegas y oficinas, con su municipio y estado (de ahí salen los
 * impuestos y permisos locales) y si ya se dio el aviso de apertura al SAT.
 */
@Component({
  selector: 'app-establecimientos',
  standalone: true,
  imports: [FormsModule, DatePipe, NgTemplateOutlet],
  templateUrl: './establecimientos.component.html',
  styleUrls: ['../personal/tabla.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class EstablecimientosComponent implements OnChanges {
  private readonly api = inject(EstablecimientosService);

  readonly organizacionId = input.required<string>();

  readonly tipos = TIPOS_DE_ESTABLECIMIENTO;
  readonly datos = signal<EstablecimientosDto | null>(null);
  readonly error = signal<string | null>(null);
  readonly abierto = signal<string | null>(null);
  readonly borrador = signal<GuardarEstablecimientoDto | null>(null);
  readonly guardando = signal(false);

  ngOnChanges(): void {
    this.cargar();
  }

  cargar(): void {
    this.api.lista(this.organizacionId()).subscribe({
      next: d => this.datos.set(d),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron cargar los establecimientos.')),
    });
  }

  tipo(clave: string): string {
    return TIPOS_DE_ESTABLECIMIENTO.find(t => t.clave === clave)?.etiqueta ?? clave;
  }

  lugar(e: EstablecimientoDto): string {
    return [e.municipio, e.estado].filter(x => !!x).join(', ') || 'Sin municipio';
  }

  abrir(e: EstablecimientoDto): void {
    this.abierto.set(this.abierto() === e.id ? null : e.id);
    this.borrador.set(null);
  }

  nuevo(): void {
    this.abierto.set(null);
    const d = this.datos();
    const primero = (d?.establecimientos.length ?? 0) === 0;
    // El primero suele ser el domicilio fiscal: se llena con la constancia para no capturarlo dos veces
    this.borrador.set(primero
      ? { nombre: 'Matriz', tipo: 'matriz', domicilio: d?.domicilioFiscal, codigoPostal: d?.codigoPostalFiscal, avisoAlSat: true }
      : { nombre: '', tipo: 'sucursal', avisoAlSat: false });
  }

  editar(e: EstablecimientoDto): void {
    this.borrador.set({ ...e, apertura: e.apertura?.slice(0, 10) ?? null, cierre: e.cierre?.slice(0, 10) ?? null });
  }

  guardar(): void {
    const b = this.borrador();
    if (!b) {
      return;
    }
    this.guardando.set(true);
    this.error.set(null);
    this.api.guardar(this.organizacionId(), { ...b, apertura: b.apertura || null, cierre: b.cierre || null }).subscribe({
      next: e => {
        this.guardando.set(false);
        this.borrador.set(null);
        this.abierto.set(e.id);
        this.cargar();
      },
      error: e => {
        this.guardando.set(false);
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
      },
    });
  }

  quitar(e: EstablecimientoDto): void {
    if (!confirm(`¿Quitar «${e.nombre}»? Si solo cerró, mejor ponle fecha de cierre.`)) {
      return;
    }
    this.api.quitar(this.organizacionId(), e.id).subscribe({
      next: () => { this.abierto.set(null); this.cargar(); },
      error: err => this.error.set(mensajeDeError(err, 'No se pudo quitar.')),
    });
  }
}
