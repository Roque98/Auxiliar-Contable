import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { SentidoDeOperacion } from '../mi-informacion/guia';
import { OperacionDto, OperacionesService, datosDe } from '../mi-informacion/operaciones.service';
import { PatasComponent } from '../mi-informacion/patas.component';
import { ClaseDeControlDto, ClaseDeControlService } from './clase-de-control.service';
import { CLASES_DE_CONTROL, RELACIONES, Relacion, loQueFalta, patasDeLaRelacion, tituloDeClaseDeControl } from './relacion';

type Paso = 'clase' | 'elegir' | 'datos' | 'relacion' | 'falta';

/**
 * Control interno (Excel «Para claudio», hoja Información): «esto parece un ticket, ¿es correcto?», confirmar o corregir
 * lo leído (con «¿está seguro?»), «¿con qué tiene que ver?» (7 respuestas) y, de lo que falta, «¿ya lo subiste?»: subirlo
 * ahora o decir por qué no (las preguntas de cada pata).
 */
@Component({
  selector: 'app-clasificar-control',
  imports: [FormsModule, CurrencyPipe, RouterLink, PatasComponent],
  templateUrl: './clasificar-control.component.html',
  styleUrl: './clasificar-control.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ClasificarControlComponent implements OnInit {
  private readonly clases = inject(ClaseDeControlService);
  private readonly operaciones = inject(OperacionesService);

  readonly organizacionId = input.required<string>();
  readonly operacion = input.required<OperacionDto>();
  readonly cambio = output<OperacionDto | null>();

  readonly opcionesDeClase = CLASES_DE_CONTROL;
  readonly relaciones = RELACIONES;
  readonly titulo = tituloDeClaseDeControl;
  readonly Sentido = SentidoDeOperacion;

  readonly paso = signal<Paso>('clase');
  readonly info = signal<ClaseDeControlDto | null>(null);
  readonly o = signal<OperacionDto | null>(null);
  readonly ocupado = signal(false);
  readonly error = signal<string | null>(null);
  readonly faltan = signal<string[]>([]);

  readonly corrigiendo = signal(false);
  readonly cambiosPorConfirmar = signal<string[] | null>(null);
  borrador = { descripcion: '', fecha: '', importe: null as number | null, contraparte: '', sentido: SentidoDeOperacion.Salida };

  ngOnInit(): void {
    this.o.set(this.operacion());
    const doc = this.operacion().controlInterno.documentoId;
    if (!doc) {
      this.paso.set('datos');
      return;
    }
    this.clases.obtener(this.organizacionId(), doc).subscribe({
      next: c => {
        this.info.set(c);
        this.paso.set(c.clase ? 'datos' : 'clase');
      },
      error: () => this.paso.set('datos'),
    });
  }

  confirmarClase(clase: string): void {
    const doc = this.o()?.controlInterno.documentoId;
    if (!doc) return;
    this.ocupado.set(true);
    this.clases.clasificar(this.organizacionId(), doc, clase).subscribe({
      next: c => {
        this.info.set(c);
        this.ocupado.set(false);
        this.paso.set('datos');
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
        this.ocupado.set(false);
      },
    });
  }

  corregir(): void {
    const o = this.o()!;
    this.borrador = { descripcion: o.descripcion, fecha: o.fecha.substring(0, 10), importe: o.importe, contraparte: o.contraparte ?? '', sentido: o.sentido };
    this.corrigiendo.set(true);
  }

  /** «¿Está seguro?» con lo que cambia. */
  pedirConfirmacion(): void {
    const o = this.o()!;
    const b = this.borrador;
    const dinero = (n: number | null) => (n == null ? '—' : n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' }));
    const cambios = [
      b.descripcion.trim() !== o.descripcion ? `Qué fue: «${o.descripcion}» → «${b.descripcion.trim()}»` : null,
      b.fecha !== o.fecha.substring(0, 10) ? `Fecha: ${o.fecha.substring(0, 10)} → ${b.fecha}` : null,
      (b.importe ?? null) !== (o.importe ?? null) ? `Importe: ${dinero(o.importe)} → ${dinero(b.importe)}` : null,
      (b.contraparte.trim() || null) !== (o.contraparte || null) ? `Con quién: ${o.contraparte || '—'} → ${b.contraparte.trim() || '—'}` : null,
      b.sentido !== o.sentido ? `Es ${b.sentido === SentidoDeOperacion.Entrada ? 'venta o cobro' : 'compra o gasto'}` : null,
    ].filter((x): x is string => !!x);
    if (!cambios.length) {
      this.corrigiendo.set(false);
      return;
    }
    this.cambiosPorConfirmar.set(cambios);
  }

  siEstoySeguro(): void {
    const o = this.o()!;
    const b = this.borrador;
    this.guardar({
      ...datosDe(o), descripcion: b.descripcion.trim() || o.descripcion, fecha: b.fecha || o.fecha.substring(0, 10),
      importe: b.importe && b.importe > 0 ? b.importe : null, contraparte: b.contraparte.trim() || null, sentido: b.sentido,
    }, () => {
      this.cambiosPorConfirmar.set(null);
      this.corrigiendo.set(false);
    });
  }

  elegirRelacion(r: Relacion): void {
    const o = this.o()!;
    this.guardar({ ...datosDe(o), ...patasDeLaRelacion(r, o) }, () => {
      this.faltan.set(loQueFalta(r));
      this.paso.set('falta');
    });
  }

  private guardar(datos: ReturnType<typeof datosDe>, despues: () => void): void {
    const o = this.o();
    if (!o) return;
    this.ocupado.set(true);
    this.error.set(null);
    this.operaciones.actualizar(this.organizacionId(), o.id, datos).subscribe({
      next: n => {
        this.o.set(n);
        this.cambio.emit(n);
        this.ocupado.set(false);
        despues();
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudo guardar.'));
        this.ocupado.set(false);
      },
    });
  }

  amarrada(n: OperacionDto | null): void {
    this.o.set(n);
    this.cambio.emit(n);
  }
}
