import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { MESES } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { EstadoDePata, OperacionDto, OperacionesDelMesDto, OperacionesService, PorSubirDto, SentidoDeOperacion } from './operaciones.service';
import { PatasComponent } from './patas.component';
import { CirculoComponent } from './circulo.component';
import { Circulo, circulosDe, completa, grupoDe } from './circulos';
import { SELECTOR_DE_CLIENTE_ARRIBA } from './selector-de-cliente';

type Filtro = 'todas' | 'faltan' | 'completas';

/**
 * «Mi información → Todo»: cada operación del mes con sus tres círculos (factura · transacción · control interno),
 * las más completas primero. Al abrir una se contesta lo que le falta.
 */
@Component({
  selector: 'app-todo',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe, PatasComponent, CirculoComponent],
  templateUrl: './todo.component.html',
  styleUrls: ['./todo.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TodoComponent implements OnInit {
  /** Dentro de «Mi información» el selector de cliente está arriba, no aquí. */
  readonly selectorArriba = inject(SELECTOR_DE_CLIENTE_ARRIBA, { optional: true }) ?? false;
  private readonly api = inject(OperacionesService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES;
  readonly Estado = EstadoDePata;
  readonly Sentido = SentidoDeOperacion;
  readonly anios = Array.from({ length: 4 }, (_, i) => new Date().getFullYear() - i);
  readonly nombreDePata = ['Factura', 'Comprobante de la transacción', 'Ticket o control interno'];

  /** Lo que el cliente dijo que subiría después (recordatorio arriba de la lista). */
  readonly porSubir = signal<PorSubirDto[]>([]);

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly cliente = computed(() => this.clientes()?.find(c => c.id === this.clienteId()) ?? null);
  anio = new Date().getFullYear();
  mes = new Date().getMonth() + 1;

  readonly datos = signal<OperacionesDelMesDto | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  readonly filtro = signal<Filtro>('todas');
  readonly abierta = signal<string | null>(null);

  // Nueva operación a mano (p. ej. un gasto sin nada subido todavía).
  readonly creando = signal(false);
  nuevaDescripcion = '';
  nuevoImporte: number | null = null;
  nuevoSentido = SentidoDeOperacion.Salida;
  nuevaFecha = new Date().toISOString().substring(0, 10);

  readonly visibles = computed(() => {
    const lista = this.datos()?.operaciones ?? [];
    switch (this.filtro()) {
      case 'faltan':
        return lista.filter(o => !completa(o));
      case 'completas':
        return lista.filter(o => completa(o));
      default:
        return lista;
    }
  });

  readonly cuentas = computed(() => {
    const lista = this.datos()?.operaciones ?? [];
    return {
      todas: lista.length,
      faltan: lista.filter(o => !completa(o)).length,
      completas: lista.filter(o => completa(o)).length,
    };
  });

  ngOnInit(): void {
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const pedido = this.ruta.snapshot.queryParamMap.get('cliente');
        const elegido = lista.find(c => c.id === pedido) ?? (lista.length === 1 ? lista[0] : null);
        if (elegido) {
          this.elegir(elegido.id);
        }
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string | null): void {
    this.clienteId.set(id);
    this.datos.set(null);
    this.porSubir.set([]);
    this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.api.porSubir(id).subscribe({ next: l => this.clienteId() === id && this.porSubir.set(l), error: () => this.porSubir.set([]) });
    this.cargando.set(true);
    this.error.set(null);
    this.api.delMes(id, this.anio, this.mes).subscribe({
      next: d => {
        this.datos.set(d);
        this.cargando.set(false);
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudieron cargar las operaciones.'));
        this.cargando.set(false);
      },
    });
  }

  /** Del recordatorio: va al mes de la operación y la abre. */
  irA(p: PorSubirDto): void {
    const f = new Date(p.fecha);
    this.anio = f.getUTCFullYear();
    this.mes = f.getUTCMonth() + 1;
    this.abierta.set(p.operacionId);
    this.cargar();
  }

  abrir(o: OperacionDto): void {
    this.abierta.set(this.abierta() === o.id ? null : o.id);
  }

  /** Lo que cambió en una operación: se recarga el mes (pudo juntarse con otra o cambiar de lugar). */
  cambio(o: OperacionDto | null): void {
    this.abierta.set(o?.id ?? null);
    this.cargar();
  }

  crear(): void {
    const id = this.clienteId();
    if (!id || !this.nuevaDescripcion.trim()) {
      return;
    }
    this.api
      .crear(id, {
        fecha: this.nuevaFecha,
        sentido: this.nuevoSentido,
        importe: this.nuevoImporte && this.nuevoImporte > 0 ? this.nuevoImporte : null,
        descripcion: this.nuevaDescripcion.trim(),
        contraparte: null,
      })
      .subscribe({
        next: o => {
          this.creando.set(false);
          this.nuevaDescripcion = '';
          this.nuevoImporte = null;
          const f = new Date(o.fecha);
          this.anio = f.getUTCFullYear();
          this.mes = f.getUTCMonth() + 1;
          this.abierta.set(o.id);
          this.cargar();
        },
        error: e => this.error.set(mensajeDeError(e, 'No se pudo crear la operación.')),
      });
  }

  circulos(o: OperacionDto): Circulo[] {
    return circulosDe(o);
  }

  /** El título del grupo si esta operación abre uno nuevo (banco, factura sin banco, solo control, lo demás). */
  encabezado(i: number): string | null {
    const l = this.visibles();
    const g = grupoDe(l[i]);
    return i === 0 || grupoDe(l[i - 1]).clave !== g.clave ? g.titulo : null;
  }

  /** Muestras de la leyenda. */
  readonly leyenda: Circulo[] = [
    { pata: 'factura', nombre: '', avance: 100, tono: 'completo', detalle: 'amarrado', explicacion: 'amarrado' },
    { pata: 'factura', nombre: '', avance: 50, tono: 'completo', detalle: 'a medias', explicacion: 'a medias' },
    { pata: 'transaccion', nombre: '', avance: 100, tono: 'efectivo', detalle: 'efectivo', explicacion: 'efectivo' },
    { pata: 'nomina', nombre: '', avance: 100, tono: 'no_aplica', detalle: 'no aplica', explicacion: 'no aplica' },
    { pata: 'factura', nombre: '', avance: 100, tono: 'no_hay', detalle: 'no habrá', explicacion: 'no habrá' },
    { pata: 'factura', nombre: '', avance: 35, tono: 'revisar', detalle: 'dice que ya lo subió', explicacion: 'dice que ya lo subió' },
    { pata: 'factura', nombre: '', avance: 0, tono: 'pendiente', detalle: 'falta', explicacion: 'falta' },
  ];

  /** Lo que se lee de corrido en el renglón: qué hay en cada pata. */
  resumen(o: OperacionDto): string {
    const partes = [
      o.factura.estado === EstadoDePata.Ligada ? (o.factura.referencia ? 'Factura' : 'Factura solicitada')
        : o.factura.estado === EstadoDePata.NoHay ? o.factura.motivo : 'falta factura',
      o.transaccion.estado === EstadoDePata.Ligada
        ? (o.transaccion.forma === 1 ? 'Efectivo' : o.transaccion.forma === 2 ? 'Crédito' : `Banco${o.transaccion.referencia ? ' ' + o.transaccion.referencia : ''}`)
        : o.transaccion.estado === EstadoDePata.NoHay ? o.transaccion.motivo : 'falta transacción',
      o.controlInterno.estado === EstadoDePata.Ligada ? (o.controlInterno.nombreDelDocumento ?? 'Control interno')
        : o.controlInterno.estado === EstadoDePata.NoHay ? o.controlInterno.motivo : 'falta control interno',
      o.nomina.estado === EstadoDePata.Ligada ? (o.nomina.nombreDelDocumento ?? 'Nómina')
        : o.nomina.estado === EstadoDePata.NoHay ? (o.nominaDetectada ? '' : o.nomina.motivo) : 'falta nómina',
    ].filter(x => !!x);
    return partes.join(' · ');
  }
}
