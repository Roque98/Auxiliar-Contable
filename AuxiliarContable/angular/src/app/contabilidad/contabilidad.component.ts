import { DecimalPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { DocumentosService } from '../documentos/documentos.service';
import { TipoDeDocumento } from '../documentos/tipos';
import { mensajeDeError } from '../invitaciones/invitaciones.service';
import { auxiliarDe, RenglonDeBalanzaDto } from '../mesa/auxiliar';
import { renglonesDeResultado, renglonesDeSituacion } from '../mesa/estados';
import { ContabilidadElectronicaDto, MesaService } from '../mesa/mesa.service';
import { RenglonesComponent } from '../mesa/renglones.component';
import { ClienteVisibleDto, PerfilFiscalService } from '../perfil-fiscal/perfil-fiscal.service';
import { BitacoraContableDto, BitacoraFiscalService } from '../sistema/bitacora-fiscal.service';
import { CatalogoContableDto, InventarioDto, LibrosContablesService, MovimientoManualDto, PolizaManualDto, ProductoDeInventarioDto } from './libros.service';
import { MESES_CORTOS, PolizaFormal, aniosDesde, arbol, deManual, mesDisponible, polizas, porFamilia, sumas } from './libros';

type Pestana = 'catalogo' | 'polizas' | 'balanza' | 'estados' | 'auxiliares' | 'inventario';

interface Captura {
  id: string | null;
  tipo: string;
  fecha: string;
  concepto: string;
  movimientos: MovimientoManualDto[];
}

/**
 * «Contabilidad» (hoja «contabilidad y notas» del Excel): la contabilidad ya estructurada y formal, como en un sistema
 * contable. Pestañas de catálogo, pólizas, balanza, estados financieros y auxiliares; abajo, los años desde el inicio de
 * operaciones y los meses. El catálogo se puede subir desde el principio, aunque todavía no haya pólizas.
 */
@Component({
  selector: 'app-contabilidad',
  imports: [FormsModule, DecimalPipe, RouterLink, RenglonesComponent],
  templateUrl: './contabilidad.component.html',
  styleUrl: './contabilidad.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ContabilidadComponent implements OnInit {
  private readonly perfiles = inject(PerfilFiscalService);
  private readonly libros = inject(LibrosContablesService);
  private readonly bitacora = inject(BitacoraFiscalService);
  private readonly mesa = inject(MesaService);
  private readonly documentos = inject(DocumentosService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly meses = MESES_CORTOS;
  readonly hoy = new Date();
  readonly pestanas: { clave: Pestana; titulo: string; icono: string }[] = [
    { clave: 'catalogo', titulo: 'Catálogo de cuentas', icono: 'bi-list-ol' },
    { clave: 'polizas', titulo: 'Pólizas', icono: 'bi-journal-text' },
    { clave: 'balanza', titulo: 'Balanza de comprobación', icono: 'bi-calculator' },
    { clave: 'estados', titulo: 'Estados financieros', icono: 'bi-file-earmark-bar-graph' },
    { clave: 'auxiliares', titulo: 'Auxiliares', icono: 'bi-list-columns' },
    { clave: 'inventario', titulo: 'Inventario', icono: 'bi-box-seam' },
  ];
  readonly tiposDePoliza = ['Diario', 'Ingresos', 'Egresos'];

  readonly clientes = signal<ClienteVisibleDto[] | null>(null);
  readonly clienteId = signal<string | null>(null);
  readonly pestana = signal<Pestana>('polizas');
  readonly anio = signal(new Date().getFullYear());
  readonly mes = signal(new Date().getMonth() + 1);
  readonly tipoPoliza = signal<string>('todas');

  readonly catalogo = signal<CatalogoContableDto | null>(null);
  readonly pol = signal<BitacoraContableDto | null>(null);
  readonly manuales = signal<PolizaManualDto[]>([]);
  readonly captura = signal<Captura | null>(null);
  readonly guardando = signal(false);
  readonly inventario = signal<InventarioDto | null>(null);
  readonly porClave = signal(false);
  readonly claseInv = signal('todas');
  readonly buscarInv = signal('');
  readonly abierto = signal<string | null>(null);
  readonly electronica = signal<ContabilidadElectronicaDto | null>(null);
  readonly cuentaAuxiliar = signal<string | null>(null);
  readonly cargando = signal(false);
  readonly subiendo = signal(false);
  readonly error = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);

  readonly inicio = computed(() => this.catalogo()?.inicioDeOperaciones ?? null);
  readonly anios = computed(() => aniosDesde(this.inicio(), this.hoy));
  readonly cuentas = computed(() => arbol(this.catalogo()?.cuentas ?? []));
  readonly todasLasPolizas = computed(() => polizas([...(this.pol()?.renglones ?? []), ...this.manuales().flatMap(p => deManual(p, this.mes()))]));
  readonly sumasCaptura = computed(() => sumas(this.captura()?.movimientos ?? []));
  readonly cuentasParaCapturar = computed(() => {
    const m = new Map<string, string>();
    for (const c of this.catalogo()?.cuentas ?? []) m.set(c.numCta, c.descripcion);
    for (const b of this.balanza()) if (!m.has(b.cuenta)) m.set(b.cuenta, b.nombre);
    for (const r of this.pol()?.renglones ?? []) if (!m.has(r.cuenta)) m.set(r.cuenta, r.nombre);
    return [...m.entries()].map(([cuenta, nombre]) => ({ cuenta, nombre })).sort((a, b) => a.cuenta.localeCompare(b.cuenta, 'es', { numeric: true }));
  });
  readonly productos = computed(() => {
    const t = this.buscarInv().trim().toLowerCase();
    return (this.inventario()?.productos ?? []).filter(p => (this.claseInv() === 'todas' || p.clase === this.claseInv())
      && (!t || p.descripcion.toLowerCase().includes(t) || p.clave.includes(t) || p.familia.toLowerCase().includes(t)));
  });
  readonly familias = computed(() => porFamilia(this.productos()));
  readonly totalesInv = computed(() => this.productos().reduce((s, p) => ({ valor: s.valor + p.valorFinal, costo: s.costo + p.costoDeVentas, vendido: s.vendido + p.importeVendido }), { valor: 0, costo: 0, vendido: 0 }));
  readonly polizasVisibles = computed(() => this.tipoPoliza() === 'todas' ? this.todasLasPolizas() : this.todasLasPolizas().filter(p => p.tipo === this.tipoPoliza()));
  readonly cuentaPorTipo = computed(() => {
    const c: Record<string, number> = {};
    for (const p of this.todasLasPolizas()) c[p.tipo] = (c[p.tipo] ?? 0) + 1;
    return c;
  });
  readonly balanza = computed(() => this.electronica()?.resultado.balanza ?? []);
  readonly sumasBalanza = computed(() => this.balanza().filter(b => b.nivel === 1).reduce(
    (s, b) => ({ inicial: s.inicial + b.saldoInicial, debe: s.debe + b.debe, haber: s.haber + b.haber, final: s.final + b.saldoFinal }),
    { inicial: 0, debe: 0, haber: 0, final: 0 }));
  readonly resultado = computed(() => { const e = this.electronica()?.resultado.estados; return e ? renglonesDeResultado(e) : []; });
  readonly situacion = computed(() => { const e = this.electronica()?.resultado.estados; return e ? renglonesDeSituacion(e) : []; });
  readonly auxiliar = computed(() => {
    const c = this.balanza().find(b => b.cuenta === this.cuentaAuxiliar());
    return c ? auxiliarDe(c, this.electronica()?.resultado.movimientos ?? []) : null;
  });

  ngOnInit(): void {
    const q = this.ruta.snapshot.queryParamMap;
    const p = q.get('vista') as Pestana | null;
    if (p && this.pestanas.some(x => x.clave === p)) this.pestana.set(p);
    if (Number(q.get('anio'))) this.anio.set(Number(q.get('anio')));
    if (Number(q.get('mes'))) this.mes.set(Number(q.get('mes')));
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
    this.catalogo.set(null);
    this.recordar();
    if (!id) return;
    this.libros.catalogo(id).subscribe({
      next: c => this.catalogo.set(c),
      error: e => this.error.set(mensajeDeError(e, 'No se pudo leer el catálogo de cuentas.')),
    });
    this.cargar();
  }

  ver(p: Pestana): void { this.pestana.set(p); this.recordar(); this.cargar(); }
  periodo(anio: number, mes: number): void {
    if (!mesDisponible(anio, mes, this.inicio(), this.hoy)) return;
    this.anio.set(anio);
    this.mes.set(mes);
    this.recordar();
    this.pol.set(null);
    this.manuales.set([]);
    this.electronica.set(null);
    if (this.inventario()?.anio !== anio) this.inventario.set(null);
    this.captura.set(null);
    this.cargar();
  }
  elegirAnio(anio: number): void {
    let mes = this.mes();
    while (mes > 1 && !mesDisponible(anio, mes, this.inicio(), this.hoy)) mes--;
    while (mes < 12 && !mesDisponible(anio, mes, this.inicio(), this.hoy)) mes++;
    this.periodo(anio, mes);
  }
  disponible(mes: number): boolean { return mesDisponible(this.anio(), mes, this.inicio(), this.hoy); }

  private recordar(): void {
    void this.router.navigate([], {
      queryParams: { cliente: this.clienteId(), vista: this.pestana(), anio: this.anio(), mes: this.mes() }, replaceUrl: true,
    });
  }

  cargar(): void {
    const id = this.clienteId();
    if (!id) return;
    this.error.set(null);
    const p = this.pestana();
    if (p === 'polizas' && !this.pol()) {
      this.cargando.set(true);
      this.bitacora.polizas(id, this.anio(), this.mes()).subscribe({
        next: d => { this.pol.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudieron leer las pólizas.')); this.cargando.set(false); },
      });
      this.cargarManuales();
    } else if (p === 'inventario' && !this.inventario()) {
      this.cargando.set(true);
      this.libros.inventario(id, this.anio(), this.porClave()).subscribe({
        next: d => { this.inventario.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudo armar el inventario.')); this.cargando.set(false); },
      });
    } else if ((p === 'balanza' || p === 'estados' || p === 'auxiliares') && !this.electronica()) {
      this.cargando.set(true);
      this.mesa.contabilidadElectronica(id, this.anio(), this.mes()).subscribe({
        next: d => { this.electronica.set(d); this.cargando.set(false); },
        error: e => { this.error.set(mensajeDeError(e, 'No se pudo armar la balanza de este mes.')); this.cargando.set(false); },
      });
    }
  }

  /** Sube el XML del catálogo (Anexo 24). Desde ese momento las pólizas nuevas usan esas cuentas. */
  subirCatalogo(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0];
    const id = this.clienteId();
    entrada.value = '';
    if (!archivo || !id) return;
    this.subiendo.set(true);
    this.aviso.set(null);
    this.documentos.subir(id, TipoDeDocumento.CatalogoDeCuentas, archivo).subscribe({
      next: () => {
        this.subiendo.set(false);
        this.aviso.set('Catálogo subido. Las pólizas que se generen desde ahora usan tus cuentas.');
        this.libros.catalogo(id).subscribe({ next: c => this.catalogo.set(c) });
      },
      error: e => { this.subiendo.set(false); this.error.set(mensajeDeError(e, 'No se pudo subir el catálogo.')); },
    });
  }

  private cargarManuales(): void {
    const id = this.clienteId();
    if (!id) return;
    this.libros.manuales(id, this.anio(), this.mes()).subscribe({
      next: l => this.manuales.set(l),
      error: e => this.error.set(mensajeDeError(e, 'No se pudieron leer las pólizas a mano.')),
    });
  }

  esManual(p: PolizaFormal): boolean { return p.movimientos[0]?.categoria === 'manual'; }

  private vacio(): MovimientoManualDto { return { cuenta: '', nombre: '', texto: '', debe: 0, haber: 0 }; }

  nuevaPoliza(): void {
    const ultimo = new Date(this.anio(), this.mes(), 0).getDate();
    const dia = this.anio() === this.hoy.getFullYear() && this.mes() === this.hoy.getMonth() + 1 ? this.hoy.getDate() : ultimo;
    const fecha = `${this.anio()}-${String(this.mes()).padStart(2, '0')}-${String(dia).padStart(2, '0')}`;
    this.captura.set({ id: null, tipo: 'Diario', fecha, concepto: '', movimientos: [this.vacio(), this.vacio()] });
    this.aviso.set(null);
  }

  editarPoliza(p: PolizaFormal): void {
    const m = this.manuales().find(x => 'manual:' + x.id === p.movimientos[0]?.operacion);
    if (!m) return;
    this.captura.set({ id: m.id, tipo: m.tipo, fecha: m.fecha, concepto: m.concepto, movimientos: m.movimientos.map(x => ({ ...x })) });
    this.aviso.set(null);
  }

  cambiarCaptura(cambio: Partial<Captura>): void { this.captura.update(c => c && { ...c, ...cambio }); }

  cambiarMovimiento(i: number, cambio: Partial<MovimientoManualDto>): void {
    this.captura.update(c => {
      if (!c) return c;
      const movimientos = c.movimientos.map((m, j) => (j === i ? { ...m, ...cambio } : m));
      if (cambio.cuenta !== undefined) {
        const nombre = this.cuentasParaCapturar().find(x => x.cuenta === cambio.cuenta)?.nombre;
        if (nombre) movimientos[i] = { ...movimientos[i], nombre };
      }
      return { ...c, movimientos };
    });
  }

  agregarRenglon(): void { this.captura.update(c => c && { ...c, movimientos: [...c.movimientos, this.vacio()] }); }
  quitarRenglon(i: number): void { this.captura.update(c => c && { ...c, movimientos: c.movimientos.filter((_, j) => j !== i) }); }

  /** Pone en el último renglón lo que falta para que cuadre. */
  cuadrar(): void {
    const d = this.sumasCaptura().diferencia;
    const c = this.captura();
    if (!c || !d || !c.movimientos.length) return;
    const i = c.movimientos.length - 1;
    this.cambiarMovimiento(i, d > 0 ? { debe: 0, haber: Math.round(((Number(c.movimientos[i].haber) || 0) + d) * 100) / 100 }
      : { haber: 0, debe: Math.round(((Number(c.movimientos[i].debe) || 0) - d) * 100) / 100 });
  }

  guardarPoliza(): void {
    const id = this.clienteId();
    const c = this.captura();
    if (!id || !c || !this.sumasCaptura().cuadra) return;
    this.guardando.set(true);
    this.error.set(null);
    this.libros.guardar(id, { ...c, movimientos: c.movimientos.map(m => ({ ...m, debe: Number(m.debe) || 0, haber: Number(m.haber) || 0 })) }).subscribe({
      next: p => {
        this.guardando.set(false);
        this.captura.set(null);
        this.electronica.set(null);
        this.aviso.set(`Guardada: ${p.tipo} ${p.numero}. Ya entra en la balanza, los estados y los auxiliares.`);
        if (p.fecha.slice(0, 7) !== `${this.anio()}-${String(this.mes()).padStart(2, '0')}`) {
          this.periodo(Number(p.fecha.slice(0, 4)), Number(p.fecha.slice(5, 7)));
        } else {
          this.cargarManuales();
        }
      },
      error: e => { this.guardando.set(false); this.error.set(mensajeDeError(e, 'No se pudo guardar la póliza.')); },
    });
  }

  borrarPoliza(p: PolizaFormal): void {
    const id = this.clienteId();
    const m = this.manuales().find(x => 'manual:' + x.id === p.movimientos[0]?.operacion);
    if (!id || !m || !confirm(`¿Borrar la póliza ${m.tipo} ${m.numero}?`)) return;
    this.libros.borrar(id, m.id).subscribe({
      next: () => { this.electronica.set(null); this.aviso.set(`Borrada: ${m.tipo} ${m.numero}.`); this.cargarManuales(); },
      error: e => this.error.set(mensajeDeError(e, 'No se pudo borrar la póliza.')),
    });
  }

  agrupar(porClave: boolean): void { this.porClave.set(porClave); this.inventario.set(null); this.cargar(); }

  abrir(p: ProductoDeInventarioDto): void {
    const k = p.clave + p.descripcion;
    this.abierto.set(this.abierto() === k ? null : k);
  }

  exportarInventario(): void {
    const filas = [['Clave SAT', 'Descripción', 'Unidad', 'Familia', 'Clase', 'Existencia inicial', 'Entradas', 'Salidas', 'Existencia final', 'Costo promedio', 'Valor final', 'Costo de ventas', 'Vendido']];
    for (const p of this.productos()) {
      filas.push([p.clave, p.descripcion, p.unidad, p.familia, p.clase, p.existenciaInicial, p.entradas, p.salidas, p.existenciaFinal, p.costoPromedio, p.valorFinal, p.costoDeVentas, p.importeVendido].map(String));
    }
    const csv = '\ufeff' + filas.map(f => f.map(x => `"${x.replace(/"/g, '""')}"`).join(',')).join('\r\n');
    const a = document.createElement('a');
    a.href = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    a.download = `inventario-${this.anio()}.csv`;
    a.click();
    URL.revokeObjectURL(a.href);
  }

  verAuxiliar(b: RenglonDeBalanzaDto): void { this.cuentaAuxiliar.set(b.cuenta); this.pestana.set('auxiliares'); this.recordar(); }

  imprimir(): void { window.print(); }
}
