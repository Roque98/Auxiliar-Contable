import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { BarraDeFiltrosComponent } from '../shared/filtros/barra-de-filtros.component';
import { CambioDeFiltro } from '../shared/filtros/barra-de-filtros';
import { BitacoraFiscalDto, BitacoraFiscalService, FacturaFiscalDto } from './bitacora-fiscal.service';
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
  private readonly perfiles = inject(PerfilFiscalService);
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

  readonly visibles = computed(() => { const d = this.datos(); return d ? filtrar(d.facturas, this.filtros()) : []; });
  readonly columnas = computed(() => { const d = this.datos(); return d ? columnasFiscales(d.facturas, this.filtros()) : []; });
  readonly suma = computed(() => totales(this.visibles()));
  readonly tasasDeLaSuma = computed(() => Object.entries(this.suma().iva).sort((a, b) => Number(b[0]) - Number(a[0])));

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    if (q.get('luz') === 'contable') this.luz.set('contable');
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
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) return;
    this.cargando.set(true);
    this.error.set(null);
    this.api.facturas(id, this.anio, this.mes).subscribe({
      next: d => { this.datos.set(d); this.cargando.set(false); },
      error: e => { this.error.set(mensajeDeError(e, 'No se pudieron leer las facturas.')); this.cargando.set(false); },
    });
  }

  buscar(texto: string): void { this.filtros.set({ ...this.filtros(), texto }); }
  fecha(campo: 'desde' | 'hasta', valor: string): void { this.filtros.set({ ...this.filtros(), [campo]: valor ?? '' }); }
  cambiarFiltro(c: CambioDeFiltro): void { this.filtros.set({ ...this.filtros(), [c.columna]: c.seleccion }); }
  limpiar(): void { this.filtros.set(SIN_FILTROS); }
  alternar(f: FacturaFiscalDto): void { this.abierta.set(this.abierta() === f.documentoId ? null : f.documentoId); }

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
    const csv = [enc, ...filas].map(r => r.map(v => `"${String(v ?? '').replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const url = URL.createObjectURL(new Blob(['\ufeff' + csv], { type: 'text/csv;charset=utf-8' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = `bitacora-fiscal-${this.anio}-${this.mes || 'anual'}.csv`;
    a.click();
    URL.revokeObjectURL(url);
  }
}
