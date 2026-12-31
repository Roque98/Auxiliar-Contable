import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DocumentosService, abrirDocumento } from '../documentos/documentos.service';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { OperacionDto, OperacionesService } from '../mi-informacion/operaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro } from '../shared/filtros/barra-de-filtros';
import { BitacoraContableDto, BitacoraFiscalDto, BitacoraFiscalService, FacturaFiscalDto, RenglonContableDto } from './bitacora-fiscal.service';
import { columnasContables, filtrarContable, polizaDe, porCuenta, sumaContable } from './filtros-contables';
import { FORMAS_DE_PAGO, FiltrosFiscales, SIN_FILTROS, TIPOS, TRATAMIENTOS, columnasFiscales, filtrar, totales } from './filtros-fiscales';

const MESES = ['Enero', 'Febrero', 'Marzo', 'Abril', 'Mayo', 'Junio', 'Julio', 'Agosto', 'Septiembre', 'Octubre', 'Noviembre', 'Diciembre'];

/**
 * «Sistema» (Excel «Para claudio»): la bitácora de lo que el sistema concilió, con muchos filtros y dos luces. La fiscal
 * enseña cada CFDI con todo lo que trae (PPD/PUE, forma de pago, IVA por tasa, exento, no objeto, proporción,
 * retenciones, moneda); la contable lleva al catálogo de cuentas, cada vez más a fondo. Solo el equipo del despacho.
 */
@Component({
  selector: 'app-sistema',
  imports: [FormsModule, CurrencyPipe, DecimalPipe, RouterLink, BarraDeFiltrosComponent],
  templateUrl: './sistema.component.html',
  styleUrl: './sistema.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SistemaComponent implements OnInit {
  private readonly api = inject(BitacoraFiscalService);
  private readonly documentos = inject(DocumentosService);
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly operaciones = inject(OperacionesService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES;
  readonly anios = [0, 1, 2, 3, 4].map(n => new Date().getFullYear() - n);
  readonly formas = FORMAS_DE_PAGO;
  readonly tipos = TIPOS;
  readonly tratamientos = TRATAMIENTOS;

  readonly luz = signal<'fiscal' | 'contable'>('fiscal');
  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  anio = new Date().getFullYear();
  mes = new Date().getMonth() + 1;
  readonly datos = signal<BitacoraFiscalDto | null>(null);
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  readonly filtros = signal<FiltrosFiscales>(SIN_FILTROS);
  readonly abierta = signal<string | null>(null);
  /** La factura que pidió otra pantalla (por UUID), para abrirla en cuanto carguen. */
  private pedida: string | null = null;

  readonly visibles = computed(() => { const d = this.datos(); return d ? filtrar(d.facturas, this.filtros()) : []; });
  readonly columnas = computed(() => { const d = this.datos(); return d ? columnasFiscales(d.facturas, this.filtros()) : []; });
  readonly suma = computed(() => totales(this.visibles()));
  readonly contable = signal<BitacoraContableDto | null>(null);
  readonly filtrosC = signal<FiltrosFiscales>(SIN_FILTROS);
  readonly polizaAbierta = signal<string | null>(null);
  /** La operación detrás de la póliza abierta, para corregirla aquí mismo. */
  readonly editando = signal<OperacionDto | null>(null);
  readonly guardando = signal(false);
  readonly aviso = signal<string | null>(null);
  edicion = { fecha: '', descripcion: '', contraparte: '', importe: null as number | null };
  readonly visiblesC = computed(() => { const d = this.contable(); return d ? filtrarContable(d.renglones, this.filtrosC()) : []; });
  readonly columnasC = computed(() => { const d = this.contable(); return d ? columnasContables(d.renglones, this.filtrosC()) : []; });
  readonly cuentasC = computed(() => porCuenta(this.visiblesC()));
  readonly sumaC = computed(() => sumaContable(this.visiblesC()));
  readonly mesesSinPolizas = computed(() => (this.contable()?.mesesSinPolizas ?? []).map(m => MESES[m - 1]).join(', '));

  readonly tasasDeLaSuma = computed(() => Object.entries(this.suma().iva).sort((a, b) => Number(b[0]) - Number(a[0])));

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    if (q.get('luz') === 'contable') this.luz.set('contable');
    // Desde «Impuestos»: llega con el año, el mes y el UUID de la factura que se está viendo.
    const anio = Number(q.get('anio'));
    const mes = Number(q.get('mes'));
    if (anio > 2000 && mes >= 0 && mes <= 12 && q.has('mes')) {
      this.anio = anio;
      this.mes = mes;
    }
    // Desde la pestaña IVA de «Impuestos»: las facturas de una tasa (16, 8, 0, exento…), emitidas o recibidas.
    const columnas: Record<string, string[]> = {};
    for (const c of ['sentido', 'iva']) {
      const v = q.get(c);
      if (v) columnas[c] = [v];
    }
    if (Object.keys(columnas).length) this.filtros.set({ ...SIN_FILTROS, ...columnas });
    const uuid = q.get('uuid');
    if (uuid) {
      this.pedida = uuid.toUpperCase();
      this.filtros.set({ ...SIN_FILTROS, texto: uuid });
      this.filtrosC.set({ ...SIN_FILTROS, texto: uuid });
    }
    this.perfiles.clientes().subscribe({
      next: lista => {
        this.clientes.set(lista);
        const c = lista.find(x => x.id === q.get('cliente')) ?? (lista.length === 1 ? lista[0] : null);
        if (c) this.elegir(c.id);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo cargar la lista de clientes.')),
    });
  }

  elegir(id: string | null): void {
    this.clienteId.set(id);
    void this.router.navigate([], { queryParams: { cliente: id }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  ponerLuz(luz: 'fiscal' | 'contable'): void {
    this.luz.set(luz);
    void this.router.navigate([], { queryParams: { luz }, queryParamsHandling: 'merge', replaceUrl: true });
    this.cargar();
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) return;
    this.cargando.set(true);
    this.error.set(null);
    if (this.luz() === 'contable') {
      this.api.polizas(id, this.anio, this.mes).subscribe({
        next: d => { this.contable.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudieron leer las pólizas.')); this.cargando.set(false); },
      });
      return;
    }
    this.api.facturas(id, this.anio, this.mes).subscribe({
      next: d => {
        this.datos.set(d);
        this.cargando.set(false);
        const f = this.pedida ? d.facturas.find(x => x.uuid?.toUpperCase() === this.pedida) : undefined;
        if (f) this.abierta.set(f.documentoId);
        this.pedida = null;
      },
      error: e => { this.error.set(mensajeDeError(e, 'No se pudieron leer las facturas.')); this.cargando.set(false); },
    });
  }

  /** Abre el XML o el PDF de la factura en otra pestaña (se puede guardar desde ahí). */
  verDocumento(documentoId: string, tipo: string): void {
    const id = this.clienteId();
    if (!id) return;
    abrirDocumento(this.documentos, id, documentoId, tipo, e => this.error.set(mensajeDeError(e, 'No se pudo abrir el archivo.')));
  }

  buscar(texto: string): void { this.filtros.set({ ...this.filtros(), texto }); }
  fecha(campo: 'desde' | 'hasta', valor: string): void { this.filtros.set({ ...this.filtros(), [campo]: valor ?? '' }); }
  cambiarFiltro(c: CambioDeFiltro): void { this.filtros.set({ ...this.filtros(), [c.columna]: c.seleccion }); }
  limpiar(): void { this.filtros.set(SIN_FILTROS); }
  alternar(f: FacturaFiscalDto): void { this.abierta.set(this.abierta() === f.documentoId ? null : f.documentoId); }

  buscarC(texto: string): void { this.filtrosC.set({ ...this.filtrosC(), texto }); }
  fechaC(campo: 'desde' | 'hasta', valor: string): void { this.filtrosC.set({ ...this.filtrosC(), [campo]: valor ?? '' }); }
  cambiarFiltroC(c: CambioDeFiltro): void { this.filtrosC.set({ ...this.filtrosC(), [c.columna]: c.seleccion }); }
  limpiarC(): void { this.filtrosC.set(SIN_FILTROS); }

  /** Ir más a fondo: de la línea del resumen a solo los movimientos de esa cuenta. */
  aFondo(cuenta: string): void { this.filtrosC.set({ ...this.filtrosC(), cuenta: [cuenta] }); }

  clavePoliza(r: RenglonContableDto): string { return polizaDe(r); }
  alternarPoliza(r: RenglonContableDto): void {
    const k = polizaDe(r);
    this.polizaAbierta.set(this.polizaAbierta() === k ? null : k);
    this.editando.set(null);
  }

  /** Solo las pólizas que vienen de una operación (las de cierre no) se corrigen desde aquí. */
  editable(r: RenglonContableDto): boolean { return /^[0-9a-f]{8}-[0-9a-f]{4}-/i.test(r.operacion ?? ''); }

  editar(r: RenglonContableDto): void {
    const id = this.clienteId();
    if (!id) return;
    this.aviso.set(null);
    this.operaciones.delMes(id, this.anio, r.mes).subscribe({
      next: d => {
        const o = d.operaciones.find(x => x.id === r.operacion);
        if (!o) { this.error.set('No encontré la operación de esta póliza; quizá se juntó con otra. Ábrela en la mesa.'); return; }
        this.edicion = { fecha: o.fecha.slice(0, 10), descripcion: o.descripcion, contraparte: o.contraparte ?? '', importe: o.importe };
        this.editando.set(o);
      },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo leer la operación.')),
    });
  }

  /**
   * Guarda la corrección en la operación misma: de ahí sale todo lo demás. El sistema marca ese mes y rehace solo su
   * contabilidad y sus impuestos (las facturas, el banco y el control interno ligados no se tocan).
   */
  guardarEdicion(): void {
    const id = this.clienteId();
    const o = this.editando();
    if (!id || !o || !this.edicion.descripcion.trim()) return;
    this.guardando.set(true);
    this.operaciones.actualizar(id, o.id, {
      fecha: this.edicion.fecha, sentido: o.sentido, importe: this.edicion.importe || null,
      descripcion: this.edicion.descripcion.trim(), contraparte: this.edicion.contraparte.trim() || null,
    }).subscribe({
      next: () => {
        this.guardando.set(false);
        this.editando.set(null);
        this.aviso.set('Guardado en la operación. La contabilidad y los impuestos de ese mes se rehacen solos en unos minutos; vuelve a cargar para ver las pólizas nuevas.');
      },
      error: e => { this.guardando.set(false); this.error.set(mensajeDeError(e, 'No se pudo guardar el cambio.')); },
    });
  }

  /** La póliza completa (todos sus cargos y abonos, aunque el filtro deje ver solo uno). */
  polizaCompleta(r: RenglonContableDto): RenglonContableDto[] {
    const k = polizaDe(r);
    return this.contable()?.renglones.filter(x => polizaDe(x) === k) ?? [];
  }

  /** Primer renglón visible de cada póliza: ahí se abre el detalle para no repetirlo. */
  esPrimero(i: number): boolean {
    const v = this.visiblesC();
    return i === v.findIndex(x => polizaDe(x) === polizaDe(v[i]));
  }

  exportarC(): void {
    const enc = ['Mes', 'Póliza', 'Fecha', 'Cuenta', 'Nombre', 'Concepto', 'Detalle', 'Debe', 'Haber', 'UUID', 'RFC', 'Categoría'];
    const filas = this.visiblesC().map(r => [r.mes, `${r.tipo} ${r.numero}`, r.fecha, r.cuenta, r.nombre, r.concepto, r.texto, r.debe, r.haber, r.uuid, r.rfc, r.categoria]);
    this.descargar([enc, ...filas], `bitacora-contable-${this.anio}-${this.mes || 'anual'}.csv`);
  }

  ivaDe(f: FacturaFiscalDto): number { return f.tasas.reduce((s, x) => s + x.iva, 0); }

  etiquetaIva(t: string): string { return this.tratamientos[t] ?? `IVA ${t} %`; }

  /** Descarga lo filtrado como CSV para trabajarlo en Excel. */
  exportar(): void {
    const enc = ['Fecha', 'Sentido', 'Tipo', 'Serie-Folio', 'UUID', 'RFC', 'Nombre', 'Uso', 'Método', 'Forma', 'Moneda', 'T.C.', 'Subtotal', 'Descuento',
      'IVA 16', 'IVA 8', 'IVA 7', 'Base 0', 'Base exenta', 'Base no objeto', 'IVA retenido', 'ISR retenido', 'IEPS', 'Total', 'Proporción %', 'Concepto'];
    const tasa = (f: FacturaFiscalDto, t: string, que: 'iva' | 'base') => f.tasas.find(x => x.tasa === t)?.[que] ?? 0;
    const filas = this.visibles().map(f => [f.fecha, f.sentido, f.tipo, f.serieFolio, f.uuid, f.contraparteRfc, f.contraparteNombre, f.usoCfdi, f.metodoPago,
      f.formaPago, f.moneda, f.tipoDeCambio, f.subTotal, f.descuento, tasa(f, '16', 'iva'), tasa(f, '8', 'iva'), tasa(f, '7', 'iva'), tasa(f, '0', 'base'),
      f.baseExenta, f.baseNoObjeto, f.ivaRetenido, f.isrRetenido, f.ieps, f.total, f.proporcion, f.primerConcepto]);
    this.descargar([enc, ...filas], `bitacora-fiscal-${this.anio}-${this.mes || 'anual'}.csv`);
  }

  private descargar(tabla: unknown[][], nombre: string): void {
    const csv = tabla.map(r => r.map(v => `"${String(v ?? '').replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const url = URL.createObjectURL(new Blob(['\ufeff' + csv], { type: 'text/csv;charset=utf-8' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = nombre;
    a.click();
    URL.revokeObjectURL(url);
  }
}
