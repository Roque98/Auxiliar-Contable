import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { DocumentosService, MESES } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { OperacionDto, OperacionesService } from './operaciones.service';

export type CasillaDelMovimiento = 'transaccion' | 'factura' | 'control' | 'nomina';

export interface Casilla {
  clave: CasillaDelMovimiento;
  titulo: string;
  icono: string;
  ayuda: string;
  acepta: string;
  tipo: TipoDeDocumento;
  /** Las facturas van al mes de su XML; lo demás, al mes que se eligió. */
  conMes: boolean;
}

/** Las cuatro formas de subir un movimiento, en el orden en que se piensa: el dinero, la factura, el soporte, la nómina. */
export const CASILLAS_DEL_MOVIMIENTO: Casilla[] = [
  {
    clave: 'transaccion', titulo: 'Transferencia', icono: 'bi-bank',
    ayuda: 'El comprobante del pago o del cobro: la captura de la transferencia o su PDF.',
    acepta: '.pdf,.jpg,.jpeg,.png,application/pdf,image/*', tipo: TipoDeDocumento.ComprobanteDePago, conMes: true,
  },
  {
    clave: 'factura', titulo: 'Factura', icono: 'bi-receipt',
    ayuda: 'El XML de la factura (emitida o recibida).',
    acepta: '.xml,application/xml,text/xml', tipo: TipoDeDocumento.Cfdi, conMes: false,
  },
  {
    clave: 'control', titulo: 'Control interno', icono: 'bi-clipboard-check',
    ayuda: 'El ticket, la nota, la foto de lo que compraste, el contrato o la cotización.',
    acepta: '.pdf,.jpg,.jpeg,.png,.heic,application/pdf,image/*', tipo: TipoDeDocumento.ControlInterno, conMes: true,
  },
  {
    clave: 'nomina', titulo: 'Nómina', icono: 'bi-people',
    ayuda: 'Solo si tiene que ver con nómina: la lista de raya, el recibo o lo del IMSS.',
    acepta: '.pdf,.jpg,.jpeg,.png,.xml,.xlsx,.xls,.csv,application/pdf,image/*', tipo: TipoDeDocumento.Nomina, conMes: true,
  },
];

interface Subido {
  nombre: string;
  estado: 'subiendo' | 'ok' | 'error';
  documentoId?: string;
  yaEstaba?: boolean;
  motivo?: string;
}

/**
 * «Mi información › De una vez»: el contribuyente dice el mes y el año, pica «Subir movimiento» y sube lo de ese
 * movimiento en cuatro casillas (transferencia, factura, control interno y, si tiene que ver, nómina). Con «Ya subí
 * todo» queda en una sola operación de ese mes: conciliado por movimiento y clasificado por mes y año.
 */
@Component({
  selector: 'app-de-una-vez',
  standalone: true,
  imports: [FormsModule, RouterLink, CurrencyPipe],
  templateUrl: './de-una-vez.component.html',
  styleUrls: ['./subir-periodo.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class DeUnaVezComponent {
  private readonly boveda = inject(DocumentosService);
  private readonly operaciones = inject(OperacionesService);
  private readonly ruta = inject(ActivatedRoute);

  readonly casillas = CASILLAS_DEL_MOVIMIENTO;
  readonly meses = MESES;
  readonly hoy = new Date();
  readonly anios = Array.from({ length: 6 }, (_, i) => this.hoy.getFullYear() - i);

  readonly clienteId = signal<string | null>(this.ruta.snapshot.queryParamMap.get('cliente'));
  readonly anio = signal(this.hoy.getFullYear());
  readonly mes = signal(this.hoy.getMonth() + 1);

  /** Hay un movimiento abierto (se picó «Subir movimiento»). */
  readonly abierto = signal(false);
  readonly subidos = signal<Partial<Record<CasillaDelMovimiento, Subido>>>({});
  readonly amarrando = signal(false);
  readonly error = signal<string | null>(null);
  /** Lo que ya quedó conciliado en esta visita (lo más reciente arriba). */
  readonly hechos = signal<OperacionDto[]>([]);

  readonly hayAlgo = computed(() => Object.values(this.subidos()).some(s => s?.estado === 'ok'));
  readonly subiendo = computed(() => Object.values(this.subidos()).some(s => s?.estado === 'subiendo'));

  nombreDelMes(m: number): string {
    return this.meses[m - 1] ?? '';
  }

  empezar(): void {
    this.abierto.set(true);
    this.subidos.set({});
    this.error.set(null);
  }

  cancelar(): void {
    this.abierto.set(false);
    this.subidos.set({});
  }

  async subir(evento: Event, c: Casilla): Promise<void> {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    entrada.value = '';
    const id = this.clienteId();
    if (!id || !archivo) {
      return;
    }
    const poner = (s: Subido) => this.subidos.update(x => ({ ...x, [c.clave]: s }));
    poner({ nombre: archivo.name, estado: 'subiendo' });
    try {
      const r = await firstValueFrom(c.conMes
        ? this.boveda.subir(id, c.tipo, archivo, this.anio(), this.mes())
        : this.boveda.subir(id, c.tipo, archivo));
      poner({ nombre: archivo.name, estado: 'ok', documentoId: r.documento.id, yaEstaba: r.esDuplicado });
    } catch (e) {
      poner({ nombre: archivo.name, estado: 'error', motivo: mensajeDeError(e, 'No se pudo subir.') });
    }
  }

  quitar(c: Casilla): void {
    this.subidos.update(x => {
      const y = { ...x };
      delete y[c.clave];
      return y;
    });
  }

  /** «Ya subí todo»: lo de las casillas queda en una sola operación del mes. */
  async terminar(): Promise<void> {
    const id = this.clienteId();
    if (!id || !this.hayAlgo() || this.subiendo() || this.amarrando()) {
      return;
    }
    const doc = (k: CasillaDelMovimiento) => {
      const s = this.subidos()[k];
      return s?.estado === 'ok' ? s.documentoId ?? null : null;
    };
    this.amarrando.set(true);
    this.error.set(null);
    try {
      const o = await firstValueFrom(this.operaciones.deMovimiento(id, {
        anio: this.anio(), mes: this.mes(),
        transaccionDocumentoId: doc('transaccion'), facturaDocumentoId: doc('factura'),
        controlDocumentoId: doc('control'), nominaDocumentoId: doc('nomina'),
      }));
      this.hechos.update(h => [o, ...h.filter(x => x.id !== o.id)]);
      this.abierto.set(false);
      this.subidos.set({});
    } catch (e) {
      this.error.set(mensajeDeError(e, 'No se pudo conciliar el movimiento.'));
    } finally {
      this.amarrando.set(false);
    }
  }

  /** Qué le falta a un movimiento ya conciliado (para decirlo claro). */
  faltan(o: OperacionDto): string[] {
    const f: string[] = [];
    if (o.transaccion.estado === 0) f.push('la transferencia');
    if (o.factura.estado === 0) f.push('la factura');
    if (o.controlInterno.estado === 0) f.push('el control interno');
    return f;
  }
}
