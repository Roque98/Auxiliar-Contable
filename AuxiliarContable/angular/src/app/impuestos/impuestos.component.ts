import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, HostListener, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { mesPorOmision } from '../concentrado/concentrado';
import {
  ConcentradoService, DeudasFiscalesDto, DetalleDeRenglonDto, FacturaExplicadaDto, GrupoDeFacturasDto, ObligacionFiscalDto,
  IvaPorTasaDelMesDto, PapelDelAnioDto, PapelDelMesDto, PataDelSoporteDto, RenglonDelPapel, SoporteDePolizaDto,
} from '../concentrado/concentrado.service';
import { DocumentosService, MESES, abrirDocumento } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { MESES_CORTOS } from '../contabilidad/libros';
import { BitacoraFiscalService, ComplementosDelMesDto } from '../sistema/bitacora-fiscal.service';
import { ESTADOS, VistaDeImpuestos, agrupar, columnasDelPapel, filasDelPapel, polizasDeLaFactura, vistasQueAplican } from './grupos';

/** Un paso de la bajada: la contribución, el renglón de su cálculo, un grupo de facturas, una clase y la factura. */
type Nivel =
  | { tipo: 'obligacion'; nombre: string; o: ObligacionFiscalDto }
  | { tipo: 'detalle'; nombre: string; d: DetalleDeRenglonDto; clave: string }
  | { tipo: 'grupo'; nombre: string; g: GrupoDeFacturasDto }
  | { tipo: 'facturas'; nombre: string; g: GrupoDeFacturasDto }
  | { tipo: 'factura'; nombre: string; f: FacturaExplicadaDto; soporte: SoporteDePolizaDto | null };

/**
 * «Impuestos por pagar»: cada contribución que le aplica al cliente, como los estados financieros. Se toca una y sale su
 * cálculo; cada renglón baja a cómo se clasifican sus facturas (de contado o a crédito, uso del CFDI, autorizadas y no
 * autorizadas por motivo…), de ahí a la factura con su porqué y su soporte (transacción y control interno).
 */
@Component({
  selector: 'app-impuestos',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, FormsModule, RouterLink],
  templateUrl: './impuestos.component.html',
  styleUrls: ['./impuestos.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImpuestosComponent implements OnInit, OnDestroy {
  private readonly api = inject(ConcentradoService);
  private readonly documentos = inject(DocumentosService);
  private readonly bitacora = inject(BitacoraFiscalService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES;
  readonly mesesCortos = MESES_CORTOS;
  private readonly hoy = new Date();
  readonly anios = Array.from({ length: 4 }, (_, i) => new Date().getFullYear() - i);
  readonly estados = ESTADOS;
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  anio = mesPorOmision(new Date()).anio;
  mes = mesPorOmision(new Date()).mes;

  readonly deudas = signal<DeudasFiscalesDto | null>(null);
  readonly grupos = computed(() => agrupar(this.deudas()?.obligaciones ?? []));
  readonly totales = computed(() => {
    const os = this.deudas()?.obligaciones ?? [];
    const suma = (f: (o: ObligacionFiscalDto) => number) => os.reduce((a, o) => a + f(o), 0);
    return {
      total: this.deudas()?.totalAPagar ?? 0,
      federales: suma(o => (o.nivel === 'federal' ? o.total : 0)),
      estatales: suma(o => (o.nivel === 'estatal' ? o.total : 0)),
      aFavor: suma(o => o.aFavor),
    };
  });
  /** Pestaña de arriba: el resumen o el cálculo de un impuesto (ISR, IVA, IEPS, ISN). */
  readonly vista = signal<VistaDeImpuestos>('resumen');
  readonly vistas = computed(() => vistasQueAplican((this.deudas()?.obligaciones ?? []).map(o => o.clave)));
  readonly papel = signal<PapelDelAnioDto | null>(null);
  readonly porTasa = signal<IvaPorTasaDelMesDto | null>(null);
  readonly papelDelMes = signal<PapelDelMesDto | null>(null);
  /** Lo informativo (complementos de pago): se lee solo al abrir su pestaña, porque abre cada XML. */
  readonly complementos = signal<ComplementosDelMesDto | null>(null);
  readonly bajandoZip = signal(false);
  readonly totalesDeComplementos = computed(() => {
    const cs = this.complementos()?.complementos ?? [];
    const suma = (s: string) => cs.filter(c => c.sentido === s).reduce((a, c) => a + c.pagos.reduce((b, p) => b + p.monto, 0), 0);
    return { cobrado: suma('emitido'), pagado: suma('recibido') };
  });
  /** El papel del impuesto de la pestaña, con sus columnas: de enero al mes si acumula, o solo el mes si es definitivo. */
  readonly papelVisto = computed(() => {
    const p = this.papel()?.impuestos.find(i => i.clave === this.vista());
    return p ? { ...p, columnas: columnasDelPapel(p.acumulativo, this.papel()!.mes) } : null;
  });
  /** El ISN no está en el papel del motor: sale de su obligación del mes. */
  readonly isn = computed(() => this.deudas()?.obligaciones.find(o => o.clave === 'isn') ?? null);
  readonly nombreDelCliente = computed(() => this.clientes()?.find(c => c.id === this.clienteId())?.nombre ?? '');
  readonly niveles = signal<Nivel[]>([]);
  readonly nivel = computed(() => this.niveles().at(-1) ?? null);
  /** Las pólizas de la factura que se ve (número, fecha y cuentas). */
  readonly polizasDeLaFactura = computed(() => {
    const n = this.nivel();
    return n?.tipo === 'factura' ? polizasDeLaFactura(n.f.polizas ?? []) : [];
  });
  /** Para los renglones del cálculo: acumulado del año (como se calcula el pago provisional) o solo del mes. */
  readonly soloDelMes = signal(false);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  private saltando = 0;
  private reintento: ReturnType<typeof setTimeout> | null = null;

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    const anio = Number(q.get('anio'));
    const mes = Number(q.get('mes'));
    if (anio > 2000 && mes >= 1 && mes <= 12) {
      this.anio = anio;
      this.mes = mes;
    }
    const vista = q.get('vista');
    if (vista && ['resumen', 'papel', 'informativo', 'isr', 'iva', 'ieps', 'isn'].includes(vista)) {
      this.vista.set(vista as VistaDeImpuestos);
    }
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const elegido = lista.find(c => c.id === q.get('cliente')) ?? (lista.length === 1 ? lista[0] : null);
        if (elegido) {
          this.elegir(elegido.id);
        }
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  ngOnDestroy(): void {
    if (this.reintento) {
      clearTimeout(this.reintento);
    }
  }

  elegir(id: string): void {
    this.clienteId.set(id);
    void this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cambiarMes(): void {
    void this.router.navigate([], { queryParams: { anio: this.anio, mes: this.mes }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cargar(intento = 0): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    if (this.reintento) {
      clearTimeout(this.reintento);
      this.reintento = null;
    }
    if (intento === 0) {
      this.niveles.set([]);
      this.deudas.set(null);
      this.papel.set(null);
      this.porTasa.set(null);
      this.papelDelMes.set(null);
      this.complementos.set(null);
    }
    this.cargando.set(true);
    this.error.set(null);
    this.api.papelDelAnio(id, this.anio, this.mes).subscribe({ next: p => this.papel.set(p), error: () => this.papel.set(null) });
    this.api.ivaPorTasa(id, this.anio, this.mes).subscribe({ next: p => this.porTasa.set(p), error: () => this.porTasa.set(null) });
    this.api.papelDelMes(id, this.anio, this.mes).subscribe({ next: p => this.papelDelMes.set(p), error: () => this.papelDelMes.set(null) });
    if (this.vista() === 'informativo' && intento === 0) {
      this.cargarComplementos();
    }
    this.api.deudasFiscales(id, this.anio, this.mes).subscribe({
      next: d => {
        this.deudas.set(d);
        this.cargando.set(false);
        // El cálculo se rehace en segundo plano: se vuelve a preguntar un rato.
        if (d.actualizando && intento < 20) {
          this.reintento = setTimeout(() => this.cargar(intento + 1), 5000);
        }
      },
      error: e => {
        this.error.set(mensajeDeError(e, 'No se pudieron cargar tus impuestos.'));
        this.cargando.set(false);
      },
    });
  }

  ver(v: VistaDeImpuestos): void {
    this.vista.set(v);
    if (v === 'informativo' && !this.complementos()) {
      this.cargarComplementos();
    }
    this.niveles.set([]);
    void this.router.navigate([], { queryParams: { vista: v === 'resumen' ? null : v }, queryParamsHandling: 'merge', replaceUrl: true });
  }

  private cargarComplementos(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.bitacora.complementos(id, this.anio, this.mes).subscribe({
      next: c => this.complementos.set(c),
      error: e => this.fallo(e, 'No se pudieron leer los complementos de pago.'),
    });
  }

  descargarComplementos(): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.bajandoZip.set(true);
    this.bitacora.complementosZip(id, this.anio, this.mes).subscribe({
      next: blob => {
        const a = document.createElement('a');
        a.href = URL.createObjectURL(blob);
        a.download = `complementos-de-pago-${this.anio}-${String(this.mes).padStart(2, '0')}.zip`;
        a.click();
        setTimeout(() => URL.revokeObjectURL(a.href), 10_000);
        this.bajandoZip.set(false);
      },
      error: e => {
        this.bajandoZip.set(false);
        this.fallo(e, 'No se pudo armar el .zip.');
      },
    });
  }

  /** Descarga el papel del mes (ingresos y egresos con sus facturas) para abrirlo en Excel. */
  descargarPapel(): void {
    const p = this.papelDelMes();
    if (!p) {
      return;
    }
    const csv = '\ufeff' + filasDelPapel(p).map(f => f.map(x => `"${x.replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    a.download = `papel-${this.anio}-${String(this.mes).padStart(2, '0')}.csv`;
    a.click();
    setTimeout(() => URL.revokeObjectURL(a.href), 10_000);
  }

  /** Pestañas de abajo: año y mes. */
  periodo(anio: number, mes: number): void {
    this.anio = anio;
    this.mes = Math.min(mes, this.ultimoMes(anio));
    this.cambiarMes();
  }

  /** Hasta qué mes se puede ver de ese año (el actual, hasta el mes en curso). */
  ultimoMes(anio: number): number {
    return anio < this.hoy.getFullYear() ? 12 : this.hoy.getMonth() + 1;
  }

  nombreDelMes(m: number): string {
    return (MESES[m - 1] ?? '').toLowerCase();
  }

  // ------------------------------------------------ bajar como en una app

  abrirObligacion(o: ObligacionFiscalDto): void {
    this.empujar({ tipo: 'obligacion', nombre: o.nombre, o });
  }

  abrirRenglon(r: RenglonDelPapel): void {
    if (r.detalle) {
      this.traerDetalle(r.detalle, false);
    }
  }

  /** Cambia entre acumulado y solo del mes en el renglón que se ve. */
  alternarAlcance(): void {
    const n = this.nivel();
    if (n?.tipo !== 'detalle') {
      return;
    }
    this.soloDelMes.set(!this.soloDelMes());
    this.traerDetalle(n.clave, true);
  }

  private traerDetalle(clave: string, reemplazar: boolean): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.api.detalle(id, this.anio, this.mes, clave, this.soloDelMes()).subscribe({
      next: d => {
        const nivel: Nivel = { tipo: 'detalle', nombre: d.titulo, d, clave };
        if (reemplazar) {
          this.niveles.set([...this.niveles().slice(0, -1), nivel]);
          this.cargando.set(false);
        } else {
          this.empujar(nivel);
        }
      },
      error: e => this.fallo(e, 'No se pudo abrir ese renglón.'),
    });
  }

  /** Un grupo con varias clases abre sus clases; si no, directo sus facturas. */
  abrirGrupo(g: GrupoDeFacturasDto): void {
    const clases = (g.subgrupos ?? []).filter(s => s.facturas.length);
    if (clases.length > 1) {
      this.empujar({ tipo: 'grupo', nombre: g.titulo, g });
    } else {
      this.empujar({ tipo: 'facturas', nombre: g.titulo, g: clases[0] ?? g });
    }
  }

  abrirClase(g: GrupoDeFacturasDto): void {
    this.empujar({ tipo: 'facturas', nombre: g.titulo, g });
  }

  abrirFactura(uuid: string): void {
    const id = this.clienteId();
    if (!id) {
      return;
    }
    this.cargando.set(true);
    this.api.factura(id, this.anio, this.mes, uuid).subscribe({
      next: f => {
        this.empujar({ tipo: 'factura', nombre: f.factura.nombre || f.factura.rfc || 'Factura', f, soporte: null });
        this.api.soporteDeFactura(id, uuid).subscribe({
          next: s => {
            const n = this.nivel();
            if (n?.tipo === 'factura' && n.f.factura.uuid === f.factura.uuid) {
              this.niveles.set([...this.niveles().slice(0, -1), { ...n, soporte: s }]);
            }
          },
          error: () => undefined,
        });
      },
      error: e => this.fallo(e, 'No se pudo abrir la factura.'),
    });
  }

  verDocumento(documentoId: string, tipo: string): void {
    const id = this.clienteId();
    if (id) {
      abrirDocumento(this.documentos, id, documentoId, tipo, e => this.fallo(e, 'No se pudo abrir el archivo.'));
    }
  }

  verArchivo(p: PataDelSoporteDto): void {
    const id = this.clienteId();
    if (!id || !p.documentoId) {
      return;
    }
    const ventana = window.open('', '_blank');
    this.documentos.descargar(id, p.documentoId).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob.type ? blob : new Blob([blob], { type: p.tipoMime || 'application/octet-stream' }));
        if (ventana) {
          ventana.location.href = url;
        } else {
          window.location.href = url;
        }
        setTimeout(() => URL.revokeObjectURL(url), 60_000);
      },
      error: e => {
        ventana?.close();
        this.fallo(e, 'No se pudo abrir el archivo.');
      },
    });
  }

  volverA(i: number): void {
    const quitar = this.niveles().length - (i + 1);
    if (quitar <= 0) {
      return;
    }
    this.niveles.set(this.niveles().slice(0, i + 1));
    this.saltando = 1;
    history.go(-quitar);
  }

  @HostListener('window:popstate')
  alRegresar(): void {
    if (this.saltando > 0) {
      this.saltando = 0;
      return;
    }
    if (this.niveles().length) {
      this.niveles.set(this.niveles().slice(0, -1));
    }
  }

  private empujar(n: Nivel): void {
    this.niveles.set([...this.niveles(), n]);
    this.cargando.set(false);
    history.pushState({ impNivel: this.niveles().length }, '');
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  private fallo(e: unknown, texto: string): void {
    this.error.set(mensajeDeError(e, texto));
    this.cargando.set(false);
  }
}
